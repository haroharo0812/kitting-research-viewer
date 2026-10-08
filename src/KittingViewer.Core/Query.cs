namespace KittingViewer.Core;

/// <summary>パラメータ一覧の絞り込み条件。</summary>
public sealed record ParamFilter(
    string? Group = null,
    string? Flag = null,
    string? Keyword = null,
    bool OnlyFlagged = false,
    string? ReviewStatus = null);

/// <summary>横断検索の 1 件。</summary>
public sealed record SearchHit(
    string Kind,          // 技術仕様書 / パラメータ / 出典
    string Location,      // 第3章 3.1 方式一覧 など
    string Text,          // 該当箇所（抜粋）
    int ChapterNo = 0,
    string? ParamId = null,
    string? SourceId = null);

public static class Query
{
    public const string AnyGroup = "（すべての区分）";
    public const string AnyFlag = "（すべて）";

    /// <summary>キーワードを空白区切りの AND で判定する。</summary>
    public static bool Matches(string haystack, string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword)) return true;
        var words = keyword.Split([' ', '　'], StringSplitOptions.RemoveEmptyEntries);
        return words.All(w => haystack.Contains(w, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// パラメータを絞り込む。extraHaystack を渡すと、その文字列も検索対象に加える
    /// （⑦で書き換えた値を検索に載せるため）。
    /// </summary>
    public static IReadOnlyList<ParamItem> FilterParams(
        IEnumerable<ParamItem> source,
        ParamFilter filter,
        Func<string, string>? statusOf = null,
        Func<ParamItem, string>? extraHaystack = null)
    {
        var list = source.Where(p =>
        {
            if (!string.IsNullOrEmpty(filter.Group) && filter.Group != AnyGroup &&
                !string.Equals(p.Group, filter.Group, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (filter.OnlyFlagged && p.Flags.Count == 0) return false;

            if (!string.IsNullOrEmpty(filter.Flag) && filter.Flag != AnyFlag &&
                !p.Flags.Contains(filter.Flag))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(filter.ReviewStatus) && filter.ReviewStatus != AnyFlag)
            {
                var status = statusOf?.Invoke(p.Id) ?? ReviewStatus.NotStarted;
                if (!string.Equals(status, filter.ReviewStatus, StringComparison.Ordinal)) return false;
            }

            var haystack = extraHaystack is null ? p.Haystack : p.Haystack + ' ' + extraHaystack(p);
            return Matches(haystack, filter.Keyword);
        });

        return list.ToList();
    }

    /// <summary>技術仕様書・パラメータ・出典をまとめて検索する。</summary>
    public static IReadOnlyList<SearchHit> SearchAll(ResearchData data, string keyword, int limitPerKind = 300)
    {
        var hits = new List<SearchHit>();
        if (string.IsNullOrWhiteSpace(keyword)) return hits;

        // 技術仕様書
        foreach (var chapter in data.Chapters)
        {
            var section = string.Empty;
            var found = 0;
            foreach (var block in chapter.Blocks)
            {
                if (block.Kind is "h3" or "h4")
                {
                    section = block.Text;
                }

                foreach (var text in BlockTexts(block))
                {
                    if (!Matches(text, keyword)) continue;
                    var where = string.IsNullOrEmpty(section)
                        ? $"第{chapter.No}章 {chapter.ShortTitle}"
                        : $"第{chapter.No}章 {chapter.ShortTitle} ＞ {section}";
                    hits.Add(new SearchHit("技術仕様書", where, Excerpt(text, keyword), chapter.No));
                    if (++found >= limitPerKind) break;
                }

                if (found >= limitPerKind) break;
            }
        }

        // パラメータ
        foreach (var p in data.Params.Where(p => Matches(p.Haystack, keyword)).Take(limitPerKind))
        {
            hits.Add(new SearchHit(
                "パラメータ",
                $"{p.Id}（{p.Group}）",
                $"{p.Name}／既定 {p.Default}／{p.Range}".Trim(),
                ParamId: p.Id));
        }

        // 出典
        foreach (var s in data.Sources.Where(s => Matches(s.Haystack, keyword)).Take(limitPerKind))
        {
            hits.Add(new SearchHit("出典", s.Id, $"{s.Title}（{s.Updated}）", SourceId: s.Id));
        }

        return hits;
    }

    /// <summary>ブロックから検索対象の文字列を取り出す。表は行単位、注意枠は入れ子で。</summary>
    public static IEnumerable<string> BlockTexts(Block block)
    {
        switch (block.Kind)
        {
            case "p":
            case "h3":
            case "h4":
            case "tagline":
                var t = Run.Plain(block.Runs);
                if (!string.IsNullOrWhiteSpace(t)) yield return t;
                break;

            case "list":
                foreach (var item in block.Items ?? [])
                {
                    var line = Run.Plain(item);
                    if (!string.IsNullOrWhiteSpace(line)) yield return line;
                }
                break;

            case "table":
                foreach (var row in (block.Head ?? []).Concat(block.Rows ?? []))
                {
                    var line = string.Join(" ｜ ", row.Select(c => Run.Plain(c.Runs)));
                    if (!string.IsNullOrWhiteSpace(line)) yield return line;
                }
                break;

            case "note":
            case "warn":
                foreach (var inner in block.Blocks ?? [])
                {
                    foreach (var line in BlockTexts(inner)) yield return line;
                }
                break;
        }
    }

    /// <summary>該当語の周辺だけを切り出す。</summary>
    public static string Excerpt(string text, string keyword, int width = 110)
    {
        var word = keyword.Split([' ', '　'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? keyword;
        var at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase);
        if (at < 0 || text.Length <= width) return text.Length <= width ? text : text[..width] + "…";

        var start = Math.Max(0, at - width / 3);
        var length = Math.Min(width, text.Length - start);
        var body = text.Substring(start, length);
        return (start > 0 ? "…" : string.Empty) + body + (start + length < text.Length ? "…" : string.Empty);
    }
}
