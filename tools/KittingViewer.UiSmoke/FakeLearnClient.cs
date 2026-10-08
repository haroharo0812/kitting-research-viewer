using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using KittingViewer.Core;

namespace KittingViewer.UiSmoke;

/// <summary>
/// 通信せずに⑦の取込を試すための差し替え版。
/// 記録している値をそのまま並べたページを返すので、ふつうは「変更なし・一致」になる。
/// 判定の出し分けを確かめるため、次の 4 つだけわざと違う結果にしている。
///   S-26／S-38 … ページの更新日を進める（→ ページ更新あり）
///   S-51      … 404 を返す（→ 取得失敗）
///   SYS-001   … どのページにも値を載せない（→ 見当たらない）
///   照合語が 2 つ以上ある最初のパラメータ … 1 語だけ載せる（→ 一部一致）
/// </summary>
internal sealed class FakeLearnClient : ILearnClient
{
    private const string ChangedA = "S-26";
    private const string ChangedB = "S-38";
    private const string Failing = "S-51";
    private const string MissingParam = "SYS-001";

    private readonly Dictionary<string, string> _pages = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _failing = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _forbidden = [];

    public FakeLearnClient(ResearchData data)
    {
        var partial = data.Params
            .Where(p => !string.Equals(p.Id, MissingParam, StringComparison.OrdinalIgnoreCase))
            .Where(p => p.SourceIds.Count > 0)
            .OrderBy(p => p.No)
            .FirstOrDefault(p => ValueMatcher.Tokens($"{p.Default} {p.Range}").Count >= 2);

        PartialParamId = partial?.Id ?? string.Empty;
        var partialTokens = partial is null
            ? []
            : ValueMatcher.Tokens($"{partial.Default} {partial.Range}");
        PartialToken = partialTokens.Count > 0 ? partialTokens[0] : string.Empty;

        // 仕込んだ値が他のパラメータの記述にまぎれて一致してしまわないよう、本文から消す語をまとめる
        var missing = data.FindParam(MissingParam);
        if (missing is not null) _forbidden.AddRange(ValueMatcher.Tokens($"{missing.Default} {missing.Range}"));
        _forbidden.AddRange(partialTokens.Skip(1));

        foreach (var source in data.Sources)
        {
            if (string.IsNullOrWhiteSpace(source.Url)) continue;

            if (string.Equals(source.Id, Failing, StringComparison.OrdinalIgnoreCase))
            {
                _failing.Add(source.Url);
                continue;
            }

            _pages[source.Url] = BuildPage(source, data);
        }
    }

    /// <summary>「一部一致」になるように仕込んだパラメータ。</summary>
    public string PartialParamId { get; }

    public string PartialToken { get; }

    public Task<LearnResponse> GetAsync(string url, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();

        if (_failing.Contains(url)) return Task.FromResult(LearnResponse.Failure("HTTP 404 Not Found", 404));

        return Task.FromResult(_pages.TryGetValue(url, out var html)
            ? new LearnResponse(200, html, null)
            : LearnResponse.Failure("模擬データに無い URL", 404));
    }

    private string BuildPage(SourceItem source, ResearchData data)
    {
        var (msDate, updatedAt) = SplitRecorded(source.Updated);

        // Learn 側が更新された状態を作る
        if (source.Id is ChangedA or ChangedB) updatedAt = Shift(updatedAt, 30);

        var body = new StringBuilder();
        body.Append(source.Title).Append(". ").Append(source.Reference).Append(' ');

        foreach (var p in data.Params.Where(p => p.SourceIds.Contains(source.Id, StringComparer.OrdinalIgnoreCase)))
        {
            if (string.Equals(p.Id, MissingParam, StringComparison.OrdinalIgnoreCase)) continue;

            body.Append(p.Name).Append(": ");
            body.Append(string.Equals(p.Id, PartialParamId, StringComparison.OrdinalIgnoreCase)
                ? PartialToken
                : $"{p.Default} {p.Range}");
            body.Append(' ');
        }

        var text = Strip(body.ToString());

        return $"""
                <!DOCTYPE html>
                <html lang="en-us">
                <head>
                <title>{source.Title} | Microsoft Learn</title>
                <meta name="ms.date" content="{msDate}T00:00:00Z" />
                <meta name="updated_at" content="{updatedAt}T00:00:00Z" />
                <script>var ignored = "この文字は本文に入ってはいけない";</script>
                </head>
                <body>
                <nav>ナビゲーションの文字</nav>
                <main id="main"><p>{text}</p></main>
                <footer>フッターの文字</footer>
                </body>
                </html>
                """;
    }

    /// <summary>「2026-07-14 （更新 2026-07-21）」を 2 つの日付に分ける。更新日が無ければ同じ日付にする。</summary>
    private static (string MsDate, string UpdatedAt) SplitRecorded(string recorded)
    {
        var text = recorded ?? string.Empty;
        var msDate = text.Length >= 10 ? text[..10] : "2026-01-01";

        var marker = text.IndexOf("更新", StringComparison.Ordinal);
        if (marker < 0) return (msDate, msDate);

        var rest = text[marker..];
        var start = rest.IndexOfAny(['1', '2']);
        return start < 0 || rest.Length < start + 10 ? (msDate, msDate) : (msDate, rest.Substring(start, 10));
    }

    /// <summary>仕込みのために消す語を本文から取り除く。桁区切りありの表記も消す。</summary>
    private string Strip(string text)
    {
        foreach (var token in _forbidden)
        {
            foreach (var form in Variants(token))
            {
                text = Regex.Replace(text, Regex.Escape(form), " ", RegexOptions.IgnoreCase);
            }
        }

        return text;
    }

    private static IEnumerable<string> Variants(string token)
    {
        yield return token;

        if (token.All(char.IsAsciiDigit) && token.Length > 3)
        {
            yield return long.Parse(token, CultureInfo.InvariantCulture).ToString("#,0", CultureInfo.InvariantCulture);
        }
    }

    private static string Shift(string date, int days) =>
        DateTime.TryParse(date, out var parsed) ? parsed.AddDays(days).ToString("yyyy-MM-dd") : date;
}
