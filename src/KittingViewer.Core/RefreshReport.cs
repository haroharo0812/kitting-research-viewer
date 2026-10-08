namespace KittingViewer.Core;

/// <summary>出典 1 件の取込判定。</summary>
public static class SourceVerdict
{
    public const string NotFetched = "未取込";
    public const string Failed = "取得失敗";
    public const string Same = "変更なし";
    public const string Updated = "ページ更新あり";
    public const string Applied = "更新日を反映済";
}

/// <summary>出典ごとの取込結果 1 行。</summary>
public sealed record SourceStatus(
    SourceItem Source,
    SourceFetch? Fetch,
    string Verdict,
    string RecordedUpdated,
    string FetchedUpdated,
    int BrokenParams)
{
    public string Id => Source.Id;

    public bool Changed => Verdict is SourceVerdict.Updated or SourceVerdict.Applied;
}

/// <summary>パラメータごとの照合結果 1 行。</summary>
public sealed record ParamCheck(
    ParamItem Param,
    string SourceId,
    string Value,
    MatchResult Result,
    bool Revised)
{
    public string Kind => Result.Kind;

    /// <summary>人が見直したほうがよい行。</summary>
    public bool NeedsLook => Result.Kind is MatchKind.Missing or MatchKind.Partial;
}

/// <summary>取込結果を画面と CSV に出せる形に組み立てる。</summary>
public static class RefreshReport
{
    /// <summary>パラメータの照合。pageTextOf が null を返す出典は未取込として扱う。</summary>
    public static IReadOnlyList<ParamCheck> CheckParams(
        ResearchData data,
        Func<string, string?> pageTextOf,
        RevisionStore revisions)
    {
        var cache = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var checks = new List<ParamCheck>(data.Params.Count);

        foreach (var p in data.Params)
        {
            var value = revisions.ValueTextOf(p);
            var texts = new List<string>();
            var fetched = new List<string>();

            foreach (var id in p.SourceIds)
            {
                if (!cache.TryGetValue(id, out var text))
                {
                    text = pageTextOf(id);
                    cache[id] = text;
                }

                if (text is null) continue;
                texts.Add(text);
                fetched.Add(id);
            }

            var result = texts.Count == 0
                ? MatchResult.NotFetched()
                : ValueMatcher.Check(value, string.Join('\n', texts));

            checks.Add(new ParamCheck(p, fetched.Count == 0 ? p.SourceText : string.Join("／", fetched),
                value.Trim(), result, revisions.IsRevised(p)));
        }

        return checks;
    }

    public static IReadOnlyList<SourceStatus> CheckSources(
        ResearchData data,
        FetchState state,
        RevisionStore revisions,
        IReadOnlyList<ParamCheck> checks)
    {
        var broken = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var check in checks.Where(c => c.NeedsLook))
        {
            foreach (var id in check.Param.SourceIds)
            {
                broken[id] = broken.TryGetValue(id, out var n) ? n + 1 : 1;
            }
        }

        var rows = new List<SourceStatus>(data.Sources.Count);
        foreach (var source in data.Sources)
        {
            var fetch = state.Find(source.Id);
            var recorded = revisions.UpdatedOf(source);
            var fetchedText = fetch?.Ok == true ? fetch.FetchedUpdated : string.Empty;

            var verdict = fetch is null
                ? SourceVerdict.NotFetched
                : !fetch.Ok
                    ? SourceVerdict.Failed
                    : SourceDate.Same(source.Updated, fetchedText)
                        ? SourceVerdict.Same
                        : SourceDate.Same(recorded, fetchedText)
                            ? SourceVerdict.Applied
                            : SourceVerdict.Updated;

            rows.Add(new SourceStatus(source, fetch, verdict, recorded, fetchedText,
                broken.TryGetValue(source.Id, out var n) ? n : 0));
        }

        return rows;
    }

    /// <summary>判定ごとの件数。サマリと状態バーに出す。</summary>
    public static IReadOnlyDictionary<string, int> VerdictCounts(IEnumerable<SourceStatus> rows)
    {
        var counts = new[]
        {
            SourceVerdict.Same, SourceVerdict.Updated, SourceVerdict.Applied,
            SourceVerdict.Failed, SourceVerdict.NotFetched,
        }.ToDictionary(k => k, _ => 0);

        foreach (var row in rows)
        {
            counts[row.Verdict] = counts.TryGetValue(row.Verdict, out var n) ? n + 1 : 1;
        }

        return counts;
    }

    public static IReadOnlyDictionary<string, int> MatchCounts(IEnumerable<ParamCheck> checks)
    {
        var counts = MatchKind.All.ToDictionary(k => k, _ => 0);
        foreach (var check in checks)
        {
            counts[check.Kind] = counts.TryGetValue(check.Kind, out var n) ? n + 1 : 1;
        }

        return counts;
    }
}
