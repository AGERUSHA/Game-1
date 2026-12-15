using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Game1.Helpers;

/// <summary>
/// Lesson and material text with a small, safe markup (everything is HTML-encoded first):
/// <c>## heading</c>, <c>- item</c>, <c>1. item</c>, <c>&gt; tip</c>, fenced <c>```lang</c> code blocks,
/// inline <c>`code`</c> and <c>**bold**</c>. Plain paragraphs are separated by a blank line.
/// </summary>
public static partial class RichText
{
    [GeneratedRegex(@"`([^`]+)`")] private static partial Regex InlineCode();
    [GeneratedRegex(@"\*\*(.+?)\*\*")] private static partial Regex Bold();
    [GeneratedRegex(@"^\d+[.)]\s+")] private static partial Regex Numbered();

    public static IHtmlContent Rich(this IHtmlHelper _, string? text) => new HtmlString(Render(text ?? ""));

    public static string Render(string text)
    {
        var lines = text.Replace("\r", "").Split('\n');
        var sb = new StringBuilder("<div class=\"rich-text\">");
        var para = new List<string>();

        void FlushPara()
        {
            if (para.Count == 0) return;
            sb.Append("<p>").Append(string.Join("<br>", para.Select(Inline))).Append("</p>");
            para.Clear();
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var t = line.Trim();

            if (t.StartsWith("```"))
            {
                FlushPara();
                var lang = t[3..].Trim();
                var code = new List<string>();
                while (++i < lines.Length && !lines[i].Trim().StartsWith("```")) code.Add(lines[i]);
                sb.Append("<div class=\"code-window rt-code\"><div class=\"code-bar\"><i></i><i></i><i></i>");
                if (lang.Length > 0) sb.Append("<span class=\"badge\" style=\"margin-left:auto\">").Append(Enc(lang)).Append("</span>");
                sb.Append("</div><pre class=\"code-body\">");
                foreach (var c in code) sb.Append("<span class=\"cl\">").Append(Enc(c)).Append("</span>");
                sb.Append("</pre></div>");
            }
            else if (t.Length == 0) FlushPara();
            else if (t.StartsWith("## ")) { FlushPara(); sb.Append("<h3>").Append(Inline(t[3..])).Append("</h3>"); }
            else if (t.StartsWith("> "))
            {
                FlushPara();
                var tip = new List<string> { t[2..] };
                while (i + 1 < lines.Length && lines[i + 1].Trim().StartsWith("> ")) tip.Add(lines[++i].Trim()[2..]);
                sb.Append("<div class=\"rt-tip\"><i data-lucide=\"lightbulb\" class=\"icon icon-sm\" aria-hidden=\"true\"></i><div>")
                  .Append(string.Join("<br>", tip.Select(Inline))).Append("</div></div>");
            }
            else if (t.StartsWith("- ") || Numbered().IsMatch(t))
            {
                FlushPara();
                var ordered = !t.StartsWith("- ");
                sb.Append(ordered ? "<ol>" : "<ul>");
                i--;
                while (i + 1 < lines.Length && lines[i + 1].Trim() is var n
                       && (ordered ? Numbered().IsMatch(n) : n.StartsWith("- ")))
                {
                    i++;
                    sb.Append("<li>").Append(Inline(ordered ? Numbered().Replace(n, "") : n[2..])).Append("</li>");
                }
                sb.Append(ordered ? "</ol>" : "</ul>");
            }
            else para.Add(t);
        }
        FlushPara();
        return sb.Append("</div>").ToString();
    }

    private static string Enc(string s) => WebUtility.HtmlEncode(s);

    private static string Inline(string s) =>
        Bold().Replace(InlineCode().Replace(Enc(s), "<code>$1</code>"), "<b>$1</b>");
}
