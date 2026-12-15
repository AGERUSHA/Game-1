using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;

namespace Game1.Services;

/// <summary>
/// The AI of the platform: the students' tutor chat, explanations of test mistakes, mistake analysis,
/// quiz generation and draft reviews of submitted work for teachers.
///
/// Three providers, picked by what is configured (user-secrets or environment), in this order:
/// - any OpenAI-compatible server ("Ai:BaseUrl", "Ai:Model", optional "Ai:ApiKey") — free and local with Ollama
///   (BaseUrl http://localhost:11434/v1, Model qwen2.5:7b) or a free hosted API;
/// - Google Gemini ("Gemini:ApiKey" / GEMINI_API_KEY) — has a free tier, used first when present;
/// - Claude ("Anthropic:ApiKey" / ANTHROPIC_API_KEY) — paid.
/// Without any key every call returns a "not configured" result and the pages say so.
/// </summary>
public class AiTutor(IConfiguration config, ILogger<AiTutor> log)
{
    public const string Model = "claude-opus-5-5";

    private readonly string? key = config["Anthropic:ApiKey"] is { Length: > 0 } k ? k : Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
    private readonly string? geminiKey = config["Gemini:ApiKey"] is { Length: > 0 } g ? g : Environment.GetEnvironmentVariable("GEMINI_API_KEY");
    // Tried in order: when one hangs, hits the free-tier limit or is retired, the next one answers.
    private readonly string[] geminiModels = config["Gemini:Model"] is { Length: > 0 } m
        ? [m, "gemini-3.5-flash", "gemini-3.1-flash-lite"] : ["gemini-3.5-flash", "gemini-3.1-flash-lite"];
    private AnthropicClient? client;
    private static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(60) };

    private readonly string? openBase = (config["Ai:BaseUrl"] ?? Environment.GetEnvironmentVariable("AI_BASE_URL"))?.TrimEnd('/');
    private readonly string openModel = config["Ai:Model"] is { Length: > 0 } om ? om : "qwen2.5:7b";
    private readonly string? openKey = config["Ai:ApiKey"] ?? Environment.GetEnvironmentVariable("AI_API_KEY");

    private bool UseOpen => !string.IsNullOrWhiteSpace(openBase);
    private bool UseGemini => !UseOpen && !string.IsNullOrWhiteSpace(geminiKey);

    public bool IsConfigured => UseOpen || UseGemini || !string.IsNullOrWhiteSpace(key);

    /// <summary>"Ollama" / the model name, "Gemini" or "Claude" — shown on the tutor page.</summary>
    public string Provider => UseOpen ? (openBase!.Contains(":11434") ? "Ollama · " + openModel : openModel) : UseGemini ? "Gemini" : "Claude";

    private AnthropicClient Client => client ??= new AnthropicClient { ApiKey = key };

    /// <summary>Text answer, or Error: "off" (no key), "refusal", "busy" (rate limit), "failed".</summary>
    public record Reply(string? Text, string? Error = null);

    public record Turn(bool FromUser, string Text);

    /// <summary>One answer in a conversation. Effort "low" keeps chat replies quick; heavier tasks pass "medium".</summary>
    public async Task<Reply> AskAsync(string system, IReadOnlyList<Turn> turns, string effort = "low", int maxTokens = 2000, CancellationToken ct = default)
    {
        if (!IsConfigured) return new(null, "off");
        if (UseOpen)
        {
            var (t, e) = await OpenAsync(system, turns, maxTokens, null, ct);
            return new(t, e);
        }
        if (UseGemini)
        {
            var (text, error) = await GeminiAsync(system, turns, effort, maxTokens, null, ct);
            return new(text, error);
        }
        try
        {
            var msg = await Client.Beta.Messages.Create(new MessageCreateParams
            {
                Model = Model,
                MaxTokens = maxTokens,
                System = system,
                OutputConfig = new BetaOutputConfig { Effort = ParseEffort(effort) },
                // A safety classifier may decline a harmless study question; "default" retries it on Anthropic's recommended model.
                Betas = ["server-side-fallback-2026-07-01"],
                Fallbacks = new Default(),
                Messages = [.. turns.Select(t => t.FromUser ? (BetaMessageParam)new BetaUserMessageParam { Content = t.Text } : new BetaAssistantMessageParam { Content = t.Text })],
            }, ct);
            if (msg.StopReason == "refusal") return new(null, "refusal");
            var text = string.Concat(msg.Content.Select(b => b.TryPickText(out var t) ? t.Text : ""));
            return string.IsNullOrWhiteSpace(text) ? new(null, "failed") : new(text.Trim());
        }
        catch (AnthropicRateLimitException) { return new(null, "busy"); }
        catch (Exception e) when (e is AnthropicApiException or HttpRequestException or TaskCanceledException)
        {
            log.LogWarning(e, "Claude request failed");
            return new(null, "failed");
        }
    }

    /// <summary>A single structured answer: the model must return JSON matching <paramref name="schema"/>.</summary>
    public async Task<(T? Value, string? Error)> JsonAsync<T>(string system, string prompt, object schema, int maxTokens = 8000, CancellationToken ct = default)
    {
        if (!IsConfigured) return (default, "off");
        if (UseOpen)
        {
            var (json, error) = await OpenAsync(system, [new(true, prompt)], maxTokens, schema, ct);
            if (json == null) return (default, error);
            try { return (JsonSerializer.Deserialize<T>(StripFence(json), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }), null); }
            catch (JsonException e) { log.LogWarning(e, "The AI server returned invalid JSON"); return (default, "failed"); }
        }
        if (UseGemini)
        {
            var (json, error) = await GeminiAsync(system, [new(true, prompt)], "medium", maxTokens, schema, ct);
            if (json == null) return (default, error);
            try { return (JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }), null); }
            catch (JsonException e) { log.LogWarning(e, "Gemini returned invalid JSON"); return (default, "failed"); }
        }
        try
        {
            var msg = await Client.Beta.Messages.Create(new MessageCreateParams
            {
                Model = Model,
                MaxTokens = maxTokens,
                System = system,
                OutputConfig = new BetaOutputConfig
                {
                    Effort = ParseEffort("medium"),
                    Format = new BetaJsonOutputFormat { Schema = JsonSerializer.SerializeToElement(schema).EnumerateObject().ToDictionary(p => p.Name, p => p.Value) },
                },
                Betas = ["server-side-fallback-2026-07-01"],
                Fallbacks = new Default(),
                Messages = [new BetaUserMessageParam { Content = prompt }],
            }, ct);
            if (msg.StopReason == "refusal") return (default, "refusal");
            if (msg.StopReason == "max_tokens") return (default, "failed");
            var json = string.Concat(msg.Content.Select(b => b.TryPickText(out var t) ? t.Text : ""));
            return (JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }), null);
        }
        catch (AnthropicRateLimitException) { return (default, "busy"); }
        catch (Exception e) when (e is AnthropicApiException or HttpRequestException or TaskCanceledException or JsonException)
        {
            log.LogWarning(e, "Claude structured request failed");
            return (default, "failed");
        }
    }

    // ------------------------------------------------------------------ OpenAI-compatible (Ollama, hosted APIs)

    private static string StripFence(string s)
    {
        s = s.Trim();
        if (!s.StartsWith("```")) return s;
        var start = s.IndexOf('\n'); var end = s.LastIndexOf("```", StringComparison.Ordinal);
        return start > 0 && end > start ? s[(start + 1)..end].Trim() : s;
    }

    /// <summary>POST {BaseUrl}/chat/completions. A schema is put into the prompt and JSON mode is asked for.</summary>
    private async Task<(string? Text, string? Error)> OpenAsync(string system, IReadOnlyList<Turn> turns, int maxTokens, object? schema, CancellationToken ct)
    {
        var sys = schema == null ? system : system + "\n\nОтвечай только JSON по этой схеме, без пояснений:\n" +JsonSerializer.Serialize(schema);
        var messages = new JsonArray(new JsonObject { ["role"] = "system", ["content"] = sys });
        foreach (var t in turns) messages.Add(new JsonObject { ["role"] = t.FromUser ? "user" : "assistant", ["content"] = t.Text });
        var body = new JsonObject { ["model"] = openModel, ["messages"] = messages, ["max_tokens"] = maxTokens, ["temperature"] = schema != null ? 0.3 : 0.7 };
        if (schema != null) body["response_format"] = new JsonObject { ["type"] = "json_object" };
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(schema != null ? 90 : 30));
            using var req = new HttpRequestMessage(HttpMethod.Post, openBase + "/chat/completions")
            { Content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json") };
            if (!string.IsNullOrWhiteSpace(openKey)) req.Headers.Authorization = new("Bearer", openKey);
            using var res = await http.SendAsync(req, cts.Token);
            var raw = await res.Content.ReadAsStringAsync(cts.Token);
            if (res.StatusCode is HttpStatusCode.TooManyRequests) return (null, "busy");
            if (!res.IsSuccessStatusCode)
            {
                log.LogWarning("AI server {Status}: {Body}", (int)res.StatusCode, raw.Length > 500 ? raw[..500] : raw);
                return (null, "failed");
            }
            var text = JsonNode.Parse(raw)?["choices"]?[0]?["message"]?["content"]?.GetValue<string>();
            return string.IsNullOrWhiteSpace(text) ? (null, "failed") : (text.Trim(), null);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            log.LogWarning(e, "AI server request failed");
            return (null, "failed");
        }
    }

    // ------------------------------------------------------------------ Gemini (REST)

    /// <summary>
    /// One generateContent call. Thinking tokens count towards the output limit, so the budget is added to it.
    /// With a schema the answer is JSON; if the API rejects the schema, the call is repeated with the schema in the prompt.
    /// </summary>
    private async Task<(string? Text, string? Error)> GeminiAsync(string system, IReadOnlyList<Turn> turns, string effort, int maxTokens,
        object? schema, CancellationToken ct, bool schemaInPrompt = false)
    {
        var thinking = effort switch { "high" => 8192, "medium" => 4096, _ => 1024 };
        var generation = new JsonObject
        {
            ["maxOutputTokens"] = maxTokens + thinking,
            ["temperature"] = schema != null ? 0.4 : 0.7,
            ["thinkingConfig"] = new JsonObject { ["thinkingBudget"] = thinking },
        };
        var sys = system;
        if (schema != null)
        {
            generation["responseMimeType"] = "application/json";
            if (schemaInPrompt) sys += "\n\nОтвечай только JSON по этой схеме:\n" + JsonSerializer.Serialize(schema);
            else generation["responseJsonSchema"] = JsonSerializer.SerializeToNode(schema);
        }
        var body = new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = sys }) },
            ["contents"] = new JsonArray([.. turns.Select(t => (JsonNode)new JsonObject
            {
                ["role"] = t.FromUser ? "user" : "model",
                ["parts"] = new JsonArray(new JsonObject { ["text"] = t.Text }),
            })]),
            ["generationConfig"] = generation,
        };

        string? lastError = "failed";
        foreach (var model in geminiModels.Distinct())
        {
            var (text, error, retry) = await GeminiModelAsync(model, body, schema != null, ct);
            if (text != null || !retry) return (text, error) switch
            {
                (null, "schema") when !schemaInPrompt => await GeminiAsync(system, turns, effort, maxTokens, schema, ct, schemaInPrompt: true),
                (null, "schema") => (null, "failed"),
                var r => r,
            };
            lastError = error;
        }
        return (null, lastError);
    }

    /// <summary>One model. Retry = true when another model may succeed (timeout, limit, model retired, server error).</summary>
    private async Task<(string? Text, string? Error, bool Retry)> GeminiModelAsync(string model, JsonObject body, bool json, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent")
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
            };
            req.Headers.Add("x-goog-api-key", geminiKey);
            using var res = await http.SendAsync(req, ct);
            var raw = await res.Content.ReadAsStringAsync(ct);
            if (!res.IsSuccessStatusCode)
                log.LogWarning("Gemini {Model} failed: {Status} {Body}", model, (int)res.StatusCode, raw.Length > 500 ? raw[..500] : raw);
            if (res.StatusCode is HttpStatusCode.TooManyRequests) return (null, "busy", true);
            if (res.StatusCode is HttpStatusCode.NotFound || (int)res.StatusCode >= 500) return (null, "failed", true);
            if (res.StatusCode == HttpStatusCode.BadRequest && json) return (null, "schema", false);
            if (!res.IsSuccessStatusCode) return (null, "failed", false);

            var doc = JsonNode.Parse(raw);
            if (doc?["promptFeedback"]?["blockReason"] != null) return (null, "refusal", false);
            var cand = doc?["candidates"]?[0];
            var finish = cand?["finishReason"]?.GetValue<string>();
            if (finish is "SAFETY" or "PROHIBITED_CONTENT" or "BLOCKLIST") return (null, "refusal", false);
            var text = string.Concat((cand?["content"]?["parts"]?.AsArray() ?? [])
                .Where(p => p?["thought"]?.GetValue<bool>() != true)
                .Select(p => p?["text"]?.GetValue<string>() ?? ""));
            if (json && finish == "MAX_TOKENS") return (null, "failed", true);
            return string.IsNullOrWhiteSpace(text) ? (null, "failed", true) : (text.Trim(), null, false);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            log.LogWarning("Gemini {Model} timed out", model);
            return (null, "busy", true);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or InvalidOperationException)
        {
            log.LogWarning(e, "Gemini {Model} request failed", model);
            return (null, "failed", true);
        }
    }

    private static Effort ParseEffort(string e) => e switch { "medium" => Effort.Medium, "high" => Effort.High, _ => Effort.Low };

    /// <summary>User-facing text for an error code.</summary>
    public static string ErrorText(string? error, LangService L) => error switch
    {
        "off" => L.T("AI не подключён: администратор может включить бесплатную локальную Ollama, ключ Gemini (бесплатно) или Anthropic API.", "AI қосылмаған: әкімші тегін жергілікті Ollama, Gemini кілтін (тегін) немесе Anthropic API қоса алады.", "AI is not connected: an admin can turn on a free local Ollama, a Gemini key (free) or the Anthropic API."),
        "busy" => L.T("AI сейчас перегружен. Попробуйте через минуту.", "AI қазір бос емес. Бір минуттан кейін көріңіз.", "AI is busy. Try again in a minute."),
        "refusal" => L.T("AI не может ответить на этот запрос. Попробуйте переформулировать.", "AI бұл сұраққа жауап бере алмайды.", "AI can't answer this request. Try rephrasing."),
        _ => L.T("Не удалось получить ответ AI. Попробуйте ещё раз.", "AI жауабын алу мүмкін болмады.", "Couldn't get an AI answer. Try again."),
    };
}
