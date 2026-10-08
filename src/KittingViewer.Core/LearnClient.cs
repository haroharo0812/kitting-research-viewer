using System.Net;
using System.Net.Http;

namespace KittingViewer.Core;

/// <summary>1 ページ分の取得結果。</summary>
public sealed record LearnResponse(int Status, string? Html, string? Error)
{
    public bool Ok => Status == 200 && Html is not null && Error is null;

    public static LearnResponse Failure(string error, int status = 0) => new(status, null, error);
}

/// <summary>
/// Microsoft Learn からページを取る口。
/// 試験では通信しない差し替え版を渡すため、インターフェイスに切っている。
/// </summary>
public interface ILearnClient
{
    Task<LearnResponse> GetAsync(string url, CancellationToken cancel);
}

/// <summary>実際に HTTP で取りに行く実装。</summary>
public sealed class HttpLearnClient : ILearnClient, IDisposable
{
    /// <summary>User-Agent を付けない要求を拒む配信元があるので必ず名乗る。</summary>
    public const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) KittingViewer/1.0 (spec refresh; +local tool)";

    private readonly HttpClient _http;

    public HttpLearnClient(TimeSpan? timeout = null)
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = true,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
        };

        _http = new HttpClient(handler) { Timeout = timeout ?? TimeSpan.FromSeconds(45) };
        _http.DefaultRequestHeaders.Add("User-Agent", UserAgent);
        _http.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml");
        _http.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
    }

    public async Task<LearnResponse> GetAsync(string url, CancellationToken cancel)
    {
        // 一時的な失敗はよくあるので 1 回だけ待って取り直す
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var response = await _http.GetAsync(url, cancel).ConfigureAwait(false);
                var status = (int)response.StatusCode;
                if (!response.IsSuccessStatusCode)
                {
                    if (attempt == 1 && status >= 500)
                    {
                        await Task.Delay(1200, cancel).ConfigureAwait(false);
                        continue;
                    }

                    return LearnResponse.Failure($"HTTP {status} {response.ReasonPhrase}", status);
                }

                var html = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false);
                return new LearnResponse(status, html, null);
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                if (attempt == 1)
                {
                    await Task.Delay(1200, cancel).ConfigureAwait(false);
                    continue;
                }

                return LearnResponse.Failure(ex.Message);
            }
        }
    }

    public void Dispose() => _http.Dispose();
}
