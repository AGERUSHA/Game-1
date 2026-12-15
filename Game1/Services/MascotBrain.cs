using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.ML;
using Microsoft.ML.Data;

namespace Game1.Services;

/// <summary>
/// Mysykai's own "brain" — no LLM decides anything here:
/// 1) <see cref="Bkt"/>: Bayesian Knowledge Tracing — the probability the kitten knows a concept, updated after every explanation;
/// 2) <see cref="ExplanationClassifier"/>: an ML.NET multiclass model (correct / partial / wrong) trained on explanations
///    the teachers labeled. Until it has enough labels, the LLM of AiTutor (or, without AI, a keyword rule) labels instead.
/// The LLM only gives the kitten a voice: it gets P(know), the label and the transcript.
/// </summary>
public static class Bkt
{
    /// <summary>Defaults (Corbett &amp; Anderson style): low prior, fast learner, few slips, a guess of one in four.</summary>
    public const double PInit = 0.1, PLearn = 0.25, PSlip = 0.1, PGuess = 0.25;

    /// <summary>
    /// One observation. <paramref name="evidence"/> is 1 for a correct explanation, 0 for a wrong one, 0.5 for a partial one
    /// (the posterior is then the mix of both cases). Returns P(know) after the learning step.
    /// </summary>
    public static double Update(double pKnow, double evidence, double pLearn = PLearn, double pSlip = PSlip, double pGuess = PGuess)
    {
        pKnow = Math.Clamp(pKnow, 0, 1);
        evidence = Math.Clamp(evidence, 0, 1);
        var right = pKnow * (1 - pSlip) / (pKnow * (1 - pSlip) + (1 - pKnow) * pGuess);
        var wrong = pKnow * pSlip / (pKnow * pSlip + (1 - pKnow) * (1 - pGuess));
        var posterior = evidence * right + (1 - evidence) * wrong;
        return Math.Clamp(posterior + (1 - posterior) * pLearn, 0, 1);
    }

    /// <summary>Chance the kitten answers a question on this concept correctly.</summary>
    public static double PCorrect(double pKnow, double pSlip = PSlip, double pGuess = PGuess) =>
        Math.Clamp(pKnow * (1 - pSlip) + (1 - pKnow) * pGuess, 0, 1);

    public static double Evidence(string label) => label switch { "correct" => 1, "partial" => 0.5, _ => 0 };
}

/// <summary>Features of one explanation (also the training row: Label = teacher's label).</summary>
public class ExplanationInput
{
    public string Text { get; set; } = "";
    public string Topic { get; set; } = "";
    public float Length { get; set; }
    public float HasCode { get; set; }
    /// <summary>Share of the concept's key terms used in the explanation (0..1).</summary>
    public float TermOverlap { get; set; }
    public string Label { get; set; } = "";
}

public class ExplanationPrediction
{
    [ColumnName("PredictedLabel")] public string PredictedLabel { get; set; } = "";
    public float[] Score { get; set; } = [];
}

/// <summary>Metrics of the last training, shown on Admin → Mysykai's model.</summary>
public record ClassifierMetrics(DateTime TrainedAt, int Labels, Dictionary<string, int> PerClass, double Accuracy, double MacroF1,
    Dictionary<string, double> F1, string[] Classes, long[][] Confusion, int Folds, string? Note = null);

public static partial class ExplanationFeatures
{
    [GeneratedRegex(@"[\p{L}\p{N}_]+")] private static partial Regex WordRe();
    [GeneratedRegex(@"[{};=()<>]|\bSELECT\b|\bfunction\b|=>|\breturn\b", RegexOptions.IgnoreCase)] private static partial Regex CodeRe();

    public static IEnumerable<string> Words(string text) => WordRe().Matches(text.ToLowerInvariant()).Select(m => m.Value);

    /// <summary>Key terms of a concept: frequent words (4+ letters) of its name, questions and explanations.</summary>
    public static HashSet<string> KeyTerms(string topic, IEnumerable<string> texts, int take = 25) =>
        Words(topic).Concat(texts.SelectMany(Words)).Where(w => w.Length >= 4).GroupBy(w => w)
            .OrderByDescending(g => g.Count()).Take(take).Select(g => g.Key).ToHashSet();

    public static ExplanationInput Build(string text, string topic, HashSet<string> terms, string label = "")
    {
        var words = Words(text).ToHashSet();
        var overlap = terms.Count == 0 ? 0 : (float)words.Count(terms.Contains) / Math.Min(10, terms.Count);
        return new ExplanationInput
        {
            Text = text, Topic = topic, Label = label,
            Length = Math.Min(1f, text.Length / 400f),
            HasCode = CodeRe().IsMatch(text) ? 1 : 0,
            TermOverlap = Math.Min(1f, overlap),
        };
    }

    /// <summary>Fallback without a model and without AI: enough of the concept's own words and some length.</summary>
    public static (string Label, double Confidence) Rule(ExplanationInput x)
    {
        var words = Words(x.Text).Count();
        if (words < 4) return ("wrong", 0.6);
        if (x.TermOverlap >= 0.3 && words >= 12) return ("correct", 0.55);
        if (x.TermOverlap >= 0.1 || words >= 15) return ("partial", 0.5);
        return ("wrong", 0.5);
    }
}

/// <summary>
/// The ML.NET classifier. Stored in App_Data/ml (model.zip + metrics.json), loaded at start, retrained on demand.
/// Prediction engines are not thread-safe, so predictions go through a lock (one prediction takes microseconds).
/// </summary>
public class ExplanationClassifier
{
    public const int MinLabels = 20;
    private readonly string dir;
    private readonly MLContext ml = new(seed: 7);
    private readonly Lock gate = new();
    private ITransformer? model;
    private PredictionEngine<ExplanationInput, ExplanationPrediction>? engine;
    private string[] classes = [];

    public ClassifierMetrics? Metrics { get; private set; }
    public bool IsTrained => engine != null;

    public ExplanationClassifier(IWebHostEnvironment env, ILogger<ExplanationClassifier> log)
    {
        dir = Path.Combine(env.ContentRootPath, "App_Data", "ml");
        try
        {
            var path = Path.Combine(dir, "mascot-model.zip");
            if (File.Exists(path))
            {
                model = ml.Model.Load(path, out _);
                engine = ml.Model.CreatePredictionEngine<ExplanationInput, ExplanationPrediction>(model);
                var mpath = Path.Combine(dir, "mascot-metrics.json");
                if (File.Exists(mpath)) Metrics = JsonSerializer.Deserialize<ClassifierMetrics>(File.ReadAllText(mpath));
                classes = Metrics?.Classes ?? [];
            }
        }
        catch (Exception ex) { log.LogError(ex, "Mascot model could not be loaded"); model = null; engine = null; }
    }

    private IEstimator<ITransformer> Pipeline() =>
        ml.Transforms.Conversion.MapValueToKey("Label", "Label", keyOrdinality: Microsoft.ML.Transforms.ValueToKeyMappingEstimator.KeyOrdinality.ByValue)
            .Append(ml.Transforms.Text.FeaturizeText("TextF", nameof(ExplanationInput.Text)))
            .Append(ml.Transforms.Text.FeaturizeText("TopicF", nameof(ExplanationInput.Topic)))
            .Append(ml.Transforms.Concatenate("Features", "TextF", "TopicF", nameof(ExplanationInput.Length), nameof(ExplanationInput.HasCode), nameof(ExplanationInput.TermOverlap)))
            .Append(ml.MulticlassClassification.Trainers.SdcaMaximumEntropy("Label", "Features", maximumNumberOfIterations: 100))
            .Append(ml.Transforms.Conversion.MapKeyToValue("PredictedLabel"));

    /// <summary>Label + confidence, or null when no model is trained.</summary>
    public (string Label, double Confidence)? Predict(ExplanationInput x)
    {
        lock (gate)
        {
            if (engine == null) return null;
            var p = engine.Predict(x);
            var conf = p.Score.Length > 0 ? p.Score.Max() : 0;
            return (p.PredictedLabel, conf);
        }
    }

    /// <summary>
    /// Trains on labeled rows with k-fold cross-validation for honest metrics, then fits the final model on all rows and saves it.
    /// Needs at least <see cref="MinLabels"/> labels of two or more classes.
    /// </summary>
    public ClassifierMetrics Train(IReadOnlyList<ExplanationInput> rows)
    {
        var perClass = rows.GroupBy(r => r.Label).ToDictionary(g => g.Key, g => g.Count());
        if (rows.Count < MinLabels || perClass.Count < 2)
            return new ClassifierMetrics(DateTime.UtcNow, rows.Count, perClass, 0, 0, [], [], [], 0, "not_enough");

        var data = ml.Data.LoadFromEnumerable(rows);
        var folds = Math.Clamp(rows.Count / 10, 2, 5);
        var cv = ml.MulticlassClassification.CrossValidate(data, Pipeline(), numberOfFolds: folds, labelColumnName: "Label");
        var names = perClass.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();   // KeyOrdinality.ByValue
        var n = names.Length;
        var conf = Enumerable.Range(0, n).Select(_ => new long[n]).ToArray();
        foreach (var fold in cv)
        {
            var counts = fold.Metrics.ConfusionMatrix.Counts;
            // a fold may miss a class; its matrix is then smaller — map by the fold's own class count only when complete
            if (counts.Count != n) continue;
            for (var i = 0; i < n; i++) for (var j = 0; j < n; j++) conf[i][j] += (long)counts[i][j];
        }
        var total = conf.Sum(r => r.Sum());
        var accuracy = total == 0 ? cv.Average(f => f.Metrics.MicroAccuracy) : (double)Enumerable.Range(0, n).Sum(i => conf[i][i]) / total;
        var f1 = new Dictionary<string, double>();
        for (var i = 0; i < n; i++)
        {
            var tp = conf[i][i];
            var fp = Enumerable.Range(0, n).Where(r => r != i).Sum(r => conf[r][i]);
            var fn = Enumerable.Range(0, n).Where(c => c != i).Sum(c => conf[i][c]);
            var p = tp + fp == 0 ? 0 : (double)tp / (tp + fp);
            var r = tp + fn == 0 ? 0 : (double)tp / (tp + fn);
            f1[names[i]] = p + r == 0 ? 0 : 2 * p * r / (p + r);
        }

        var final = Pipeline().Fit(data);
        Directory.CreateDirectory(dir);
        ml.Model.Save(final, data.Schema, Path.Combine(dir, "mascot-model.zip"));
        var metrics = new ClassifierMetrics(DateTime.UtcNow, rows.Count, perClass, accuracy, f1.Count == 0 ? 0 : f1.Values.Average(), f1, names, conf, folds);
        File.WriteAllText(Path.Combine(dir, "mascot-metrics.json"), JsonSerializer.Serialize(metrics));
        lock (gate)
        {
            model = final;
            engine = ml.Model.CreatePredictionEngine<ExplanationInput, ExplanationPrediction>(final);
            classes = names;
            Metrics = metrics;
        }
        return metrics;
    }
}
