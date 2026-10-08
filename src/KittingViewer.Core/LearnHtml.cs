using System.Text;
using System.Text.RegularExpressions;

namespace KittingViewer.Core;

/// <summary>取得した 1 ページから読み取った中身。</summary>
public sealed record LearnPage(string Text, string? MsDate, string? UpdatedAt, string? Title)
{
    public bool IsEmpty => string.IsNullOrWhiteSpace(Text);
}

/// <summary>
/// Learn のページ HTML から本文と更新日を取り出す。
/// 記事は main 要素の中にあるので、その範囲だけを本文として扱う。
/// </summary>
public static partial class LearnHtml
{
    [GeneratedRegex(@"<(script|style|nav|svg|noscript|template)\b[^>]*>.*?</\1\s*>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex DropBlocks();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex DropComments();

    [GeneratedRegex(@"<[^>]+>", RegexOptions.Singleline)]
    private static partial Regex DropTags();

    [GeneratedRegex(@"\s+", RegexOptions.Singleline)]
    private static partial Regex Spaces();

    [GeneratedRegex(@"<meta\s+[^>]*name\s*=\s*""(?<name>[^""]+)""[^>]*content\s*=\s*""(?<value>[^""]*)""",
        RegexOptions.IgnoreCase)]
    private static partial Regex MetaNameFirst();

    [GeneratedRegex(@"<meta\s+[^>]*content\s*=\s*""(?<value>[^""]*)""[^>]*name\s*=\s*""(?<name>[^""]+)""",
        RegexOptions.IgnoreCase)]
    private static partial Regex MetaContentFirst();

    [GeneratedRegex(@"<title[^>]*>(?<t>.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleTag();

    public static LearnPage Parse(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return new LearnPage(string.Empty, null, null, null);

        var meta = ReadMeta(html);
        var title = ReadTitle(html, meta);

        return new LearnPage(
            ExtractText(html),
            Date(meta.GetValueOrDefault("ms.date")),
            Date(meta.GetValueOrDefault("updated_at")),
            title);
    }

    /// <summary>本文だけをつないだ 1 行のテキスト。値の照合と抜粋に使う。</summary>
    public static string ExtractText(string html)
    {
        var body = MainRegion(html);
        body = DropComments().Replace(body, " ");
        body = DropBlocks().Replace(body, " ");
        body = DropTags().Replace(body, " ");
        body = WebUtilityDecode(body);
        return Spaces().Replace(body, " ").Trim();
    }

    /// <summary>meta の name と content を拾う（属性の順序はページによって違う）。</summary>
    public static IReadOnlyDictionary<string, string> ReadMeta(string html)
    {
        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var regex in new[] { MetaNameFirst(), MetaContentFirst() })
        {
            foreach (var m in regex.Matches(html).Cast<Match>())
            {
                var name = m.Groups["name"].Value.Trim();
                if (!meta.ContainsKey(name)) meta[name] = m.Groups["value"].Value.Trim();
            }
        }

        return meta;
    }

    /// <summary>ISO 形式でも m/d/yyyy でも yyyy-MM-dd に揃える。</summary>
    public static string? Date(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        if (DateTime.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal, out var parsed))
        {
            return parsed.ToString("yyyy-MM-dd");
        }

        var head = raw.Length >= 10 ? raw[..10] : raw;
        return head.Length == 10 && head[4] == '-' ? head : raw.Trim();
    }

    private static string MainRegion(string html)
    {
        var start = html.IndexOf("<main", StringComparison.OrdinalIgnoreCase);
        if (start < 0) return html;

        var end = html.IndexOf("</main", start, StringComparison.OrdinalIgnoreCase);
        return end > start ? html[start..end] : html[start..];
    }

    private static string? ReadTitle(string html, IReadOnlyDictionary<string, string> meta)
    {
        if (meta.TryGetValue("title", out var fromMeta) && !string.IsNullOrWhiteSpace(fromMeta)) return fromMeta;

        var m = TitleTag().Match(html);
        if (!m.Success) return null;

        var text = WebUtilityDecode(DropTags().Replace(m.Groups["t"].Value, " ")).Trim();
        var cut = text.IndexOf(" | Microsoft Learn", StringComparison.OrdinalIgnoreCase);
        return cut > 0 ? text[..cut].Trim() : text;
    }

    /// <summary>実体参照を戻す。&amp;nbsp; は普通の空白にする。</summary>
    private static string WebUtilityDecode(string text)
    {
        var decoded = System.Net.WebUtility.HtmlDecode(text);
        var sb = new StringBuilder(decoded.Length);
        foreach (var c in decoded)
        {
            sb.Append(c == ' ' || c == '​' ? ' ' : c);
        }

        return sb.ToString();
    }
}
