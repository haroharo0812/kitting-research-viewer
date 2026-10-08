namespace KittingViewer.Core;

/// <summary>取込の進みぐあい。</summary>
public sealed record RefreshProgress(int Done, int Total, string SourceId, string Message);

/// <summary>
/// 出典の URL をひとつずつ取り直し、本文と更新日を保存する。
/// 取り込んだ結果をどう使うか（照合・反映）は呼び出し側の判断に任せる。
/// </summary>
public sealed class RefreshRunner
{
    private readonly ILearnClient _client;
    private readonly RefreshStore _store;

    public RefreshRunner(ILearnClient client, RefreshStore store)
    {
        _client = client;
        _store = store;
    }

    /// <summary>同時に投げる本数。配信元に負荷をかけないよう少なめにする。</summary>
    public int Parallelism { get; init; } = 4;

    public async Task<FetchState> RunAsync(
        IReadOnlyList<SourceItem> sources,
        IProgress<RefreshProgress>? progress = null,
        CancellationToken cancel = default)
    {
        var results = new SourceFetch[sources.Count];
        var done = 0;
        using var gate = new SemaphoreSlim(Math.Max(1, Parallelism));

        var tasks = sources.Select(async (source, index) =>
        {
            await gate.WaitAsync(cancel).ConfigureAwait(false);
            try
            {
                results[index] = await FetchOneAsync(source, cancel).ConfigureAwait(false);
            }
            finally
            {
                gate.Release();
            }

            var count = Interlocked.Increment(ref done);
            var record = results[index];
            progress?.Report(new RefreshProgress(count, sources.Count, source.Id,
                record.Ok ? $"{source.Id} 取得（{record.TextLength:N0} 文字）" : $"{source.Id} 失敗（{record.Error}）"));
        }).ToList();

        await Task.WhenAll(tasks).ConfigureAwait(false);

        var state = _store.State;
        foreach (var record in results)
        {
            var existing = state.Find(record.SourceId);
            if (existing is not null) state.Sources.Remove(existing);
            state.Sources.Add(record);
        }

        state.Sources.Sort((a, b) => string.Compare(a.SourceId, b.SourceId, StringComparison.Ordinal));
        state.LastRun = DateTime.Now;
        state.Ok = state.Sources.Count(s => s.Ok);
        state.Failed = state.Sources.Count(s => !s.Ok);
        _store.Save();
        return state;
    }

    private async Task<SourceFetch> FetchOneAsync(SourceItem source, CancellationToken cancel)
    {
        var record = new SourceFetch
        {
            SourceId = source.Id,
            Url = source.Url,
            FetchedAt = DateTime.Now,
        };

        if (string.IsNullOrWhiteSpace(source.Url))
        {
            record.Error = "URL が空です";
            return record;
        }

        var response = await _client.GetAsync(source.Url, cancel).ConfigureAwait(false);
        record.Status = response.Status;

        if (!response.Ok)
        {
            record.Error = response.Error ?? $"HTTP {response.Status}";
            return record;
        }

        var page = LearnHtml.Parse(response.Html);
        if (page.IsEmpty)
        {
            record.Error = "本文を取り出せませんでした";
            return record;
        }

        record.MsDate = page.MsDate;
        record.UpdatedAt = page.UpdatedAt;
        record.TextLength = page.Text.Length;
        record.Hash = RefreshStore.Hash(page.Text);
        _store.SavePage(source.Id, page.Text);
        return record;
    }
}
