using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace KittingViewer.Core;

/// <summary>照合の判定。</summary>
public static class MatchKind
{
    public const string Match = "一致";
    public const string Partial = "一部一致";
    public const string Missing = "見当たらない";
    public const string Unchecked = "照合不能";
    public const string NotFetched = "未取込";

    public static readonly string[] All = [Match, Partial, Missing, Unchecked, NotFetched];
}

/// <summary>
/// 照合語 1 つ。同じ内容の別の書き方（日付の英語表記、略語の正式名など）をまとめて持つ。
/// どれか 1 つでも本文にあれば「その語はある」と見なす。
/// </summary>
public sealed record MatchToken(string Display, IReadOnlyList<string> Alternatives)
{
    public static MatchToken Plain(string text) => new(text, [text]);

    /// <summary>
    /// 本文に出てくる書き方を返す。無ければ null。
    /// loosePage はハイフンを空白に置き換えた本文で、「Long-Term」と「long term」の違いを吸収する。
    /// </summary>
    public string? FoundIn(string page, string? loosePage = null)
    {
        foreach (var alternative in Alternatives)
        {
            if (page.Contains(alternative, StringComparison.OrdinalIgnoreCase)) return alternative;

            // 日付や数値はハイフンに意味があるので、英字を含む語だけ緩める
            if (loosePage is null || !alternative.Any(char.IsLetter)) continue;

            var loose = alternative.Replace('-', ' ');
            if (loosePage.Contains(loose, StringComparison.OrdinalIgnoreCase)) return loose;
        }

        return null;
    }
}

/// <summary>1 パラメータの照合結果。</summary>
public sealed record MatchResult(string Kind, int Found, int Total, string Tokens, string Excerpt)
{
    public string Score => Total == 0 ? "—" : $"{Found}/{Total}";

    public static MatchResult NotFetched() => new(MatchKind.NotFetched, 0, 0, string.Empty, string.Empty);

    public static MatchResult Unchecked(string reason) => new(MatchKind.Unchecked, 0, 0, string.Empty, reason);
}

/// <summary>
/// 記録している値が、取り直した出典ページの本文にまだ載っているかを照合する。
/// 値は日本語、ページは英語なので、照合できるのは数値と英字の語だけ。
/// 日本語だけで書かれた値は「照合不能」として人の目に回す。
///
/// 同じ内容でも書き方が違うだけの不一致を拾わないよう、次の 3 つを吸収する。
///   ・日付      2026-01-06 ↔ January 6, 2026 ／ 2024-05 ↔ May 2024
///   ・略語      ConfigMgr ↔ Configuration Manager、HKLM ↔ HKEY_LOCAL_MACHINE など
///   ・ハイフン  Long-Term Servicing Channel ↔ long term servicing channel
///   ・概数      「18 エクサバイト（約 1,880 万テラバイト）」の括弧内は照合しない
/// </summary>
public static partial class ValueMatcher
{
    /// <summary>照合語として意味を持たない一般語。</summary>
    private static readonly HashSet<string> Stop = new(StringComparer.OrdinalIgnoreCase)
    {
        "and", "the", "for", "only", "windows", "microsoft", "with", "per", "nan", "true", "false",
        "yes", "not", "none", "all", "any", "gb", "mb", "kb", "tb", "bit", "bits",
    };

    /// <summary>略語と、Microsoft Learn 側の書き方。どちらで書かれていても照合できるようにする。</summary>
    private static readonly Dictionary<string, string[]> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ConfigMgr"] = ["Configuration Manager"],
        ["WinPE"] = ["Windows PE"],
        ["WinRE"] = ["Windows RE", "Windows recovery environment"],
        ["HKLM"] = ["HKEY_LOCAL_MACHINE"],
        ["HKCU"] = ["HKEY_CURRENT_USER"],
        ["PPKG"] = ["provisioning package"],
        ["ESP"] = ["Enrollment Status Page"],
        ["KFM"] = ["known folder move"],
        ["MDT"] = ["Microsoft Deployment Toolkit"],
        ["USMT"] = ["User State Migration Tool"],
        ["ADK"] = ["Assessment and Deployment Kit"],
        ["OOBE"] = ["out-of-box experience", "out of box experience"],
        ["FOD"] = ["Features on Demand"],
        ["LCU"] = ["cumulative update"],
        ["SSU"] = ["servicing stack update"],
        ["MDM"] = ["mobile device management"],
        ["GPO"] = ["Group Policy"],
        ["LAPS"] = ["Local Administrator Password Solution"],
        ["DISM"] = ["Deployment Image Servicing and Management"],
        ["WSIM"] = ["Windows System Image Manager"],
        ["SCEP"] = ["Simple Certificate Enrollment Protocol"],
        ["LTSC"] = ["Long-Term Servicing Channel"],
        ["FFU"] = ["full flash update"],
        ["DoD"] = ["Department of Defense"],
    };

    /// <summary>複数語でひとまとまりの言い回し。先に切り出して 1 語として扱う。</summary>
    private static readonly (string Phrase, string[] Alternatives)[] Phrases =
    [
        ("GCC High", ["GCCH"]),
        ("Features on Demand", ["FOD"]),
        ("Known Folder Move", ["KFM"]),
        ("Configuration Manager", ["ConfigMgr"]),
    ];

    private static readonly string[] Months =
    [
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December",
    ];

    [GeneratedRegex(@"\d+(?:\.\d+)*")]
    private static partial Regex Numbers();

    /// <summary>桁区切りのカンマ（数字に挟まれ、後ろに空白が無いもの）だけを狙う。</summary>
    [GeneratedRegex(@"(?<=\d),(?=\d)")]
    private static partial Regex ThousandSeparator();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"[A-Za-z][A-Za-z0-9_.\-]{2,}")]
    private static partial Regex Words();

    /// <summary>「（約 1,880 万テラバイト）」のような概数の言い換え。</summary>
    [GeneratedRegex(@"[（(]\s*約[^）)]*[）)]")]
    private static partial Regex Approximation();

    /// <summary>2026-01-06／2024-05／2026/1/6。</summary>
    [GeneratedRegex(@"(?<!\d)(?<y>(?:19|20)\d{2})[-/](?<m>\d{1,2})(?:[-/](?<d>\d{1,2}))?(?!\d)")]
    private static partial Regex IsoDate();

    /// <summary>2026年1月6日。</summary>
    [GeneratedRegex(@"(?<!\d)(?<y>(?:19|20)\d{2})年(?<m>\d{1,2})月(?:(?<d>\d{1,2})日)?")]
    private static partial Regex JapaneseDate();

    /// <summary>照合に使う語を取り出す。数値があれば数値を優先し、日付は常に 1 語として扱う。</summary>
    public static IReadOnlyList<MatchToken> Extract(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return [];

        var text = Approximation().Replace(Compact(value), " ");
        var tokens = new List<MatchToken>();

        foreach (var regex in new[] { IsoDate(), JapaneseDate() })
        {
            var builder = new StringBuilder(text);
            foreach (var m in regex.Matches(text).Cast<Match>())
            {
                tokens.Add(DateToken(m));
                for (var i = m.Index; i < m.Index + m.Length; i++) builder[i] = ' ';
            }

            text = builder.ToString();
        }

        // 1 桁の数字はどのページにも出てくるので照合語にしない（「1 GHz 以上」は GHz で照合する）
        var numbers = Numbers().Matches(text).Select(m => m.Value)
            .Where(n => n.Length >= 2)
            .Distinct(StringComparer.Ordinal)
            .Select(MatchToken.Plain)
            .ToList();
        if (numbers.Count > 0)
        {
            tokens.AddRange(numbers);
            return tokens;
        }

        foreach (var (phrase, alternatives) in Phrases)
        {
            var index = text.IndexOf(phrase, StringComparison.OrdinalIgnoreCase);
            if (index < 0) continue;

            tokens.Add(new MatchToken(phrase, [phrase, .. alternatives]));
            text = text.Remove(index, phrase.Length).Insert(index, new string(' ', phrase.Length));
        }

        tokens.AddRange(Words().Matches(text).Select(m => m.Value.Trim('.', '-'))
            .Where(w => w.Length >= 3 && !Stop.Contains(w))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(6)
            .Select(w => new MatchToken(w, Aliases.TryGetValue(w, out var alt) ? [w, .. alt] : [w])));

        return tokens;
    }

    /// <summary>照合語の見た目だけを並べたもの（表示と検証用）。</summary>
    public static IReadOnlyList<string> Tokens(string? value) =>
        Extract(value).Select(t => t.Display).ToList();

    public static MatchResult Check(string? value, string? pageText)
    {
        if (pageText is null) return MatchResult.NotFetched();

        var tokens = Extract(value);
        if (tokens.Count == 0) return MatchResult.Unchecked("数値・英字の語がないため機械照合できません");

        var page = Normalize(pageText);
        var loose = page.Replace('-', ' ');
        var hits = tokens.Select(t => t.FoundIn(page, loose)).ToList();
        var found = hits.Count(h => h is not null);

        var kind = found == tokens.Count
            ? MatchKind.Match
            : found > 0 ? MatchKind.Partial : MatchKind.Missing;

        // 抜粋は「本文に実際にあった書き方」の位置から取る
        var anchor = hits.FirstOrDefault(h => h is not null) ?? tokens[0].Display;
        return new MatchResult(kind, found, tokens.Count,
            string.Join("／", tokens.Select(t => t.Display)), Excerpt(pageText, anchor));
    }

    /// <summary>該当語の前後を切り出す。値の根拠を目で確かめるための抜粋。</summary>
    public static string Excerpt(string pageText, string token, int span = 70)
    {
        var page = Normalize(pageText);
        var index = page.IndexOf(token, StringComparison.OrdinalIgnoreCase);
        if (index < 0) return string.Empty;

        // 正規化で桁区切りや空白を削っているため、元の本文へは割合で当たりを付ける
        var ratio = page.Length == 0 ? 0d : index / (double)page.Length;
        var guess = Math.Clamp((int)(pageText.Length * ratio), 0, Math.Max(0, pageText.Length - 1));
        var near = FindNear(pageText, token, guess);
        var center = near >= 0 ? near : guess;

        var from = Math.Max(0, center - span);
        var to = Math.Min(pageText.Length, center + span);
        var text = pageText[from..to].Trim();
        return (from > 0 ? "…" : string.Empty) + text + (to < pageText.Length ? "…" : string.Empty);
    }

    /// <summary>全角半角・桁区切り・空白の違いを無くす（比較用）。</summary>
    public static string Normalize(string text) => Compact(text).ToLowerInvariant();

    /// <summary>
    /// 全角を半角へ、桁区切りのカンマを外し、空白を 1 個にそろえる（大文字小文字はそのまま）。
    /// 語の区切りである空白は残す。詰めてしまうと「Windows Update」が 1 語に化けて照合できなくなる。
    /// </summary>
    public static string Compact(string text)
    {
        var wide = text.Normalize(NormalizationForm.FormKC)
            .Replace('、', ' ')    // 、は列挙の区切り。消すと「2454、10.1」が 1 つの数値に化ける
            .Replace('・', ' ');   // ・も同じ
        var withoutSeparators = ThousandSeparator().Replace(wide, string.Empty);
        return Spaces().Replace(withoutSeparators, " ").Trim();
    }

    /// <summary>日付 1 つを、英語表記まで含めた照合語にする。</summary>
    private static MatchToken DateToken(Match m)
    {
        var year = m.Groups["y"].Value;
        var month = int.Parse(m.Groups["m"].Value, CultureInfo.InvariantCulture);
        var day = m.Groups["d"].Success ? int.Parse(m.Groups["d"].Value, CultureInfo.InvariantCulture) : 0;
        if (month is < 1 or > 12) return MatchToken.Plain(m.Value);

        var name = Months[month - 1];
        var abbr = name[..3];
        var forms = new List<string> { m.Value };

        if (day > 0)
        {
            forms.AddRange([
                $"{year}-{month:00}-{day:00}",
                $"{year}/{month}/{day}",
                $"{name} {day}, {year}",
                $"{name} {day} {year}",
                $"{day} {name} {year}",
                $"{abbr} {day}, {year}",
                $"{month}/{day}/{year}",
                $"{month:00}/{day:00}/{year}",
            ]);
        }
        else
        {
            forms.AddRange([
                $"{year}-{month:00}",
                $"{year}/{month}",
                $"{name} {year}",
                $"{name}, {year}",
                $"{abbr} {year}",
            ]);
        }

        return new MatchToken(m.Value, forms.Distinct(StringComparer.OrdinalIgnoreCase).ToList());
    }

    private static int FindNear(string text, string token, int guess)
    {
        // 桁区切りありの表記でも当たるよう、数値は 1,001 形式も探す
        var candidates = new List<string> { token };
        if (token.All(char.IsDigit) && token.Length > 3)
        {
            candidates.Add(long.Parse(token, CultureInfo.InvariantCulture).ToString("#,0", CultureInfo.InvariantCulture));
        }

        var best = -1;
        foreach (var candidate in candidates)
        {
            var index = text.IndexOf(candidate, StringComparison.OrdinalIgnoreCase);
            while (index >= 0)
            {
                if (best < 0 || Math.Abs(index - guess) < Math.Abs(best - guess)) best = index;
                index = text.IndexOf(candidate, index + 1, StringComparison.OrdinalIgnoreCase);
            }
        }

        return best;
    }
}
