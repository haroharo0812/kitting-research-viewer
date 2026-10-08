namespace KittingViewer.Core;

public sealed record GroupCount(string Code, string Name, int Declared, int Actual)
{
    public bool Consistent => Declared == Actual;
}

public sealed record FlagCount(string Flag, int Count);

/// <summary>集計。区分別の件数や旗立ての数を出す。</summary>
public static class Stats
{
    public static IReadOnlyList<GroupCount> GroupCounts(ResearchData data)
    {
        var actual = data.Params
            .GroupBy(p => p.Group, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        return data.Groups
            .Select(g => new GroupCount(g.Code, g.Name, g.Count, actual.TryGetValue(g.Code, out var n) ? n : 0))
            .ToList();
    }

    public static IReadOnlyList<FlagCount> FlagCounts(ResearchData data)
    {
        var flags = new[] { "未確認", "非サポート", "変更不可" };
        return flags
            .Select(f => new FlagCount(f, data.Params.Count(p => p.Flags.Contains(f))))
            .ToList();
    }

    public static int FlaggedParamCount(ResearchData data) => data.Params.Count(p => p.Flags.Count > 0);

    /// <summary>出典ごとの被参照数。どの一次情報に依存しているかを見る。</summary>
    public static IReadOnlyList<(SourceItem Source, int Used)> SourceUsage(ResearchData data)
    {
        var used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in data.Params.SelectMany(p => p.SourceIds))
        {
            used[id] = used.TryGetValue(id, out var n) ? n + 1 : 1;
        }

        return data.Sources
            .Select(s => (s, used.TryGetValue(s.Id, out var n) ? n : 0))
            .OrderByDescending(x => x.Item2)
            .ThenBy(x => x.Item1.Id, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>章ごとの分量（ブロック数と表の数）。</summary>
    public static IReadOnlyList<(Chapter Chapter, int Blocks, int Tables)> ChapterSizes(ResearchData data) =>
        data.Chapters
            .Select(c => (c, c.Blocks.Count, c.Blocks.Count(b => b.Kind == "table")))
            .ToList();
}
