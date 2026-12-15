using System.Text.RegularExpressions;

namespace Game1.Services;

/// <summary>Turns a YouTube link into an embeddable player URL. Other hosts are not embedded (the iframe src comes from teacher input).</summary>
public static partial class VideoLinks
{
    [GeneratedRegex(@"^https?://(?:www\.|m\.)?(?:youtube\.com/(?:watch\?(?:.*&)?v=|embed/|shorts/)|youtu\.be/)([A-Za-z0-9_-]{11})")]
    private static partial Regex YouTube();

    /// <param name="lang">Player UI and preferred caption language (ru | kk | en).</param>
    /// <param name="captions">Turn captions on by default: used when the video is not in the viewer's language.</param>
    public static string? Embed(string? url, string? lang = null, bool captions = false)
    {
        if (url == null || YouTube().Match(url.Trim()) is not { Success: true } m) return null;
        var src = $"https://www.youtube-nocookie.com/embed/{m.Groups[1].Value}";
        if (lang is null or "") return src;
        src += $"?hl={lang}&cc_lang_pref={lang}";
        return captions ? src + "&cc_load_policy=1" : src;
    }
}
