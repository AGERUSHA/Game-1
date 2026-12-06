using Game1.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;

namespace Game1.Tests;

public class MascotBrainTests
{
    [Fact]
    public void Bkt_correct_raises_and_wrong_lowers_knowledge()
    {
        var p = Bkt.PInit;
        var up = Bkt.Update(p, 1);
        Assert.True(up > p);
        var afterWrong = Bkt.Update(0.8, 0);
        Assert.True(afterWrong < Bkt.Update(0.8, 1));
        // partial lies between wrong and correct
        var part = Bkt.Update(0.5, 0.5);
        Assert.InRange(part, Bkt.Update(0.5, 0), Bkt.Update(0.5, 1));
        // repeated good explanations converge towards 1, never above
        for (var i = 0; i < 30; i++) p = Bkt.Update(p, 1);
        Assert.InRange(p, 0.95, 1.0);
    }

    [Fact]
    public void Bkt_known_formula_values()
    {
        // P(L)=0.1, correct: posterior = 0.1*0.9 / (0.09 + 0.9*0.25) = 0.2857…; then + (1-0.2857)*0.25
        Assert.Equal(0.4643, Bkt.Update(0.1, 1), 3);
        Assert.Equal(Bkt.PGuess, Bkt.PCorrect(0), 6);
        Assert.Equal(1 - Bkt.PSlip, Bkt.PCorrect(1), 6);
    }

    [Fact]
    public void Features_and_rule()
    {
        var terms = ExplanationFeatures.KeyTerms("JOIN", ["JOIN соединяет строки двух таблиц по условию", "LEFT JOIN оставляет все строки левой таблицы"]);
        Assert.Contains("join", terms);
        Assert.Contains("таблиц", terms.Select(t => t[..Math.Min(6, t.Length)]));
        var good = ExplanationFeatures.Build("JOIN соединяет строки двух таблиц по условию ON, например SELECT * FROM a JOIN b ON a.id = b.a_id — строки без пары не попадут", "JOIN", terms);
        var bad = ExplanationFeatures.Build("не знаю", "JOIN", terms);
        Assert.Equal(1, good.HasCode);
        Assert.True(good.TermOverlap > bad.TermOverlap);
        Assert.Equal("wrong", ExplanationFeatures.Rule(bad).Label);
        Assert.NotEqual("wrong", ExplanationFeatures.Rule(good).Label);
    }

    private sealed class Env : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "Game1";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Testing";
    }

    [Fact]
    public void Classifier_trains_reports_metrics_and_predicts()
    {
        var dir = Path.Combine(Path.GetTempPath(), "edu-ml-" + Guid.NewGuid().ToString("N"));
        try
        {
            var clf = new ExplanationClassifier(new Env { ContentRootPath = dir }, NullLogger<ExplanationClassifier>.Instance);
            Assert.False(clf.IsTrained);
            var terms = new HashSet<string> { "join", "таблиц", "строки", "условию", "left" };
            var rows = new List<ExplanationInput>();
            string[] good = ["JOIN соединяет строки двух таблиц по условию", "LEFT JOIN оставляет строки левой таблицы даже без пары", "строки таблиц объединяются по условию ON в JOIN",
                "JOIN берёт строки из двух таблиц где условие истинно", "условие JOIN сравнивает ключи строк таблиц", "INNER JOIN оставляет только строки с парой по условию",
                "JOIN склеивает строки таблиц по общему ключу", "LEFT JOIN добавляет NULL если строки справа нет"];
            string[] meh = ["JOIN это про таблицы", "что-то соединяет", "таблицы как-то связываются", "это команда SQL для таблиц", "JOIN нужен для запросов", "соединение таблиц наверное", "JOIN объединяет"];
            string[] bad = ["не знаю", "это кот", "ааааа", "без понятия честно", "погода хорошая", "привет", "мне лень"];
            foreach (var t in good) rows.Add(ExplanationFeatures.Build(t, "JOIN", terms, "correct"));
            foreach (var t in meh) rows.Add(ExplanationFeatures.Build(t, "JOIN", terms, "partial"));
            foreach (var t in bad) rows.Add(ExplanationFeatures.Build(t, "JOIN", terms, "wrong"));

            var m = clf.Train(rows);
            Assert.Null(m.Note);
            Assert.True(clf.IsTrained);
            Assert.Equal(rows.Count, m.Labels);
            Assert.Equal(["correct", "partial", "wrong"], m.Classes);
            Assert.Equal(3, m.Confusion.Length);
            Assert.InRange(m.Accuracy, 0, 1);
            Assert.True(File.Exists(Path.Combine(dir, "App_Data", "ml", "mascot-model.zip")));

            var p = clf.Predict(ExplanationFeatures.Build("JOIN соединяет строки двух таблиц по условию ключа", "JOIN", terms));
            Assert.NotNull(p);
            Assert.Equal("correct", p!.Value.Label);

            // a new instance loads the saved model
            var again = new ExplanationClassifier(new Env { ContentRootPath = dir }, NullLogger<ExplanationClassifier>.Instance);
            Assert.True(again.IsTrained);
            Assert.NotNull(again.Metrics);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void Classifier_refuses_too_few_labels()
    {
        var clf = new ExplanationClassifier(new Env { ContentRootPath = Path.GetTempPath() + Guid.NewGuid() }, NullLogger<ExplanationClassifier>.Instance);
        var m = clf.Train([ExplanationFeatures.Build("a", "T", [], "correct")]);
        Assert.Equal("not_enough", m.Note);
        Assert.False(clf.IsTrained);
    }
}
