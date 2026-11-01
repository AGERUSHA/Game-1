using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;

namespace Game1.Services;

/// <summary>
/// Claude for the platform: the students' tutor chat, explanations of test mistakes, mistake analysis,
/// quiz generation and draft reviews of submitted work for teachers.
/// The key comes from configuration ("Anthropic:ApiKey", e.g. user-secrets) or the ANTHROPIC_API_KEY variable;
/// without it every call returns a "not configured" result and the pages say so.
/// </summary>
public class AiTutor(IConfiguration config, ILogger<AiTutor> log)
{
    public const string Model = "claude-opus-5-5";

    private readonly string? key = config["Anthropic:ApiKey"] is { Length: > 0 } k ? k : Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
    private AnthropicClient? client;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(key);

    private AnthropicClient Client => client ??= new AnthropicClient { ApiKey = key };

    /// <summary>Text answer, or Error: "off" (no key), "refusal", "busy" (rate limit), "failed".</summary>
    public record Reply(string? Text, string? Error = null);

    public record Turn(bool FromUser, string Text);

    /// <summary>One answer in a conversation. Effort "low" keeps chat replies quick; heavier tasks pass "medium".</summary>
    public async Task<Reply> AskAsync(string system, IReadOnlyList<Turn> turns, string effort = "low", int maxTokens = 2000, CancellationToken ct = default)
    {
        if (!IsConfigured) return new(null, "off");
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

    private static Effort ParseEffort(string e) => e switch { "medium" => Effort.Medium, "high" => Effort.High, _ => Effort.Low };

    /// <summary>User-facing text for an error code.</summary>
    public static string ErrorText(string? error, LangService L) => error switch
    {
        "off" => L.T("AI ещё не подключён: администратор должен добавить ключ Anthropic API.", "AI әлі қосылмаған: әкімші Anthropic API кілтін қосуы керек.", "AI is not connected yet: an admin must add an Anthropic API key."),
        "busy" => L.T("AI сейчас перегружен. Попробуйте через минуту.", "AI қазір бос емес. Бір минуттан кейін көріңіз.", "AI is busy. Try again in a minute."),
        "refusal" => L.T("AI не может ответить на этот запрос. Попробуйте переформулировать.", "AI бұл сұраққа жауап бере алмайды.", "AI can't answer this request. Try rephrasing."),
        _ => L.T("Не удалось получить ответ AI. Попробуйте ещё раз.", "AI жауабын алу мүмкін болмады.", "Couldn't get an AI answer. Try again."),
    };
}
