using KittingViewer.Core;

namespace KittingViewer.Tests;

/// <summary>取得したページから本文と更新日を取り出せるか。</summary>
public class LearnHtmlTests
{
    private const string Html = """
        <!DOCTYPE html>
        <html lang="en-us">
        <head>
        <title>Sysprep (Generalize) a Windows installation | Microsoft Learn</title>
        <meta name="ms.date" content="2026-07-14T00:00:00Z" />
        <meta content="2026-07-21T09:20:00Z" name="updated_at" />
        <meta name="ms.topic" content="article" />
        <script>var hidden = "SCRIPTの中身";</script>
        <style>.a { color: red; }</style>
        </head>
        <body>
        <nav>ナビの文字</nav>
        <main id="main">
          <h1>Sysprep</h1>
          <p>You can run Sysprep &amp; generalize up to 1,001 times.</p>
          <table><tr><td>Limit</td><td>1001</td></tr></table>
          <!-- コメントの中身 -->
        </main>
        <footer>フッターの文字</footer>
        </body>
        </html>
        """;

    [Fact]
    public void 本文はmainの中だけを取る()
    {
        var text = LearnHtml.ExtractText(Html);

        Assert.Contains("generalize up to 1,001 times", text);
        Assert.DoesNotContain("ナビの文字", text);
        Assert.DoesNotContain("フッターの文字", text);
        Assert.DoesNotContain("SCRIPT", text);
        Assert.DoesNotContain("color: red", text);
        Assert.DoesNotContain("コメントの中身", text);
        Assert.DoesNotContain("<", text);
    }

    [Fact]
    public void 実体参照を戻し空白をまとめる()
    {
        var text = LearnHtml.ExtractText("<main><p>A &amp; B&nbsp;&nbsp;C</p>\n\n<p>D</p></main>");
        Assert.Equal("A & B C D", text);
    }

    [Fact]
    public void 更新日と表題を読む()
    {
        var page = LearnHtml.Parse(Html);

        Assert.Equal("2026-07-14", page.MsDate);
        Assert.Equal("2026-07-21", page.UpdatedAt);
        Assert.Equal("Sysprep (Generalize) a Windows installation", page.Title);
        Assert.False(page.IsEmpty);
    }

    [Fact]
    public void mainが無いページは全体を本文にする()
    {
        var text = LearnHtml.ExtractText("<html><body><p>本文だけ</p></body></html>");
        Assert.Equal("本文だけ", text);
    }

    [Fact]
    public void 空のHTMLは空の結果になる()
    {
        var page = LearnHtml.Parse(null);
        Assert.True(page.IsEmpty);
        Assert.Null(page.MsDate);
    }

    [Theory]
    [InlineData("2026-07-14T00:00:00Z", "2026-07-14")]
    [InlineData("07/14/2026", "2026-07-14")]
    [InlineData("2026-07-14", "2026-07-14")]
    public void 日付の書き方をそろえる(string raw, string expected) =>
        Assert.Equal(expected, LearnHtml.Date(raw));
}

public class SourceDateTests
{
    [Fact]
    public void 出典一覧と同じ書き方に組み立てる()
    {
        Assert.Equal("2026-07-14 （更新 2026-07-21）", SourceDate.Format("2026-07-14", "2026-07-21"));
        Assert.Equal("2026-07-14", SourceDate.Format("2026-07-14", "2026-07-14"));
        Assert.Equal("2026-07-14", SourceDate.Format("2026-07-14", null));
    }

    [Fact]
    public void 空白や括弧の違いは同じと見る()
    {
        Assert.True(SourceDate.Same("2026-07-14 （更新 2026-07-21）", "2026-07-14（更新 2026-07-21）"));
        Assert.False(SourceDate.Same("2026-07-14 （更新 2026-07-21）", "2026-07-14 （更新 2026-08-21）"));
        Assert.False(SourceDate.Same("2026-07-14", string.Empty));
    }
}

public class ValueMatcherTests
{
    [Fact]
    public void 数値があれば数値を照合語にする()
    {
        var tokens = ValueMatcher.Tokens("1,001 回（Windows 8.1 以降）");
        Assert.Contains("1001", tokens);
        Assert.Contains("8.1", tokens);
    }

    [Fact]
    public void 数値が無ければ英字の語を使う()
    {
        var tokens = ValueMatcher.Tokens("GPT のみ（MBR は非サポート）");
        Assert.Contains("GPT", tokens);
        Assert.Contains("MBR", tokens);
    }

    [Fact]
    public void 一桁の数字は照合語にしない()
    {
        var tokens = ValueMatcher.Tokens("1 GHz 以上");

        Assert.DoesNotContain("1", tokens);
        Assert.Contains("GHz", tokens);
        Assert.Equal(MatchKind.Match, ValueMatcher.Check("1 GHz 以上", "1 gigahertz (GHz) or faster").Kind);
    }

    [Fact]
    public void 語の区切りの空白を残す()
    {
        var tokens = ValueMatcher.Tokens("Windows Update、Delivery Optimization、WNS");

        Assert.Contains("Update", tokens);
        Assert.Contains("Delivery", tokens);
        Assert.Contains("WNS", tokens);
        Assert.DoesNotContain("WindowsUpdateDeliveryOptimization", tokens);
    }

    [Fact]
    public void 版番号の列挙はそれぞれ別の語になる()
    {
        var tokens = ValueMatcher.Tokens("10.1.26100.2454、10.1.22621.1、10.1.20348");

        Assert.Contains("10.1.26100.2454", tokens);
        Assert.Contains("10.1.22621.1", tokens);
        Assert.Contains("10.1.20348", tokens);
    }

    [Fact]
    public void 英字が続く値も照合できる()
    {
        var result = ValueMatcher.Check("GCC High／ソブリンクラウド", "Not available in GCC High or sovereign clouds.");
        Assert.Equal(MatchKind.Match, result.Kind);
    }

    [Fact]
    public void 日本語だけの値は照合語が無い()
    {
        Assert.Empty(ValueMatcher.Tokens("対応（詳細は本文を参照）"));
        Assert.Equal(MatchKind.Unchecked, ValueMatcher.Check("対応", "any page text").Kind);
    }

    [Fact]
    public void 全角と桁区切りの違いを無視して一致させる()
    {
        var result = ValueMatcher.Check("１，００１ 回", "You can generalize up to 1,001 times.");
        Assert.Equal(MatchKind.Match, result.Kind);
        Assert.Equal("1/1", result.Score);
    }

    [Fact]
    public void 一部だけ見つかれば一部一致になる()
    {
        var result = ValueMatcher.Check("350 プロファイル／500 行", "The limit is 350 profiles per tenant.");
        Assert.Equal(MatchKind.Partial, result.Kind);
        Assert.Equal("1/2", result.Score);
    }

    [Fact]
    public void どれも無ければ見当たらないになる()
    {
        var result = ValueMatcher.Check("999 回", "The limit is 350 profiles per tenant.");
        Assert.Equal(MatchKind.Missing, result.Kind);
        Assert.Equal("0/1", result.Score);
    }

    [Fact]
    public void 日付は英語表記でも一致する()
    {
        Assert.Equal(MatchKind.Match,
            ValueMatcher.Check("公式記事の最終更新日は 2026-01-06",
                "This article was last updated on January 6, 2026.").Kind);
        Assert.Equal(MatchKind.Match,
            ValueMatcher.Check("ADK 10.1.26100.1（2024-05）以降",
                "ADK 10.1.26100.1 (May 2024, Dec 2024) or newer is required.").Kind);
        Assert.Equal(MatchKind.Match,
            ValueMatcher.Check("2023年4月11日 更新以降", "devices that received the April 11, 2023 Update").Kind);
    }

    [Fact]
    public void 日付が違えば見当たらないままになる()
    {
        Assert.Equal(MatchKind.Missing,
            ValueMatcher.Check("最終更新日は 2026-01-06", "This article was last updated on March 9, 2026.").Kind);
    }

    [Fact]
    public void 日付は１語として数える()
    {
        var tokens = ValueMatcher.Tokens("2026-01-06 に公表");

        Assert.Single(tokens);
        Assert.Equal("2026-01-06", tokens[0]);
    }

    [Theory]
    [InlineData("ConfigMgr サイトのインストール前に手動で導入", "Install the ADK before Configuration Manager setup.")]
    [InlineData("HKLM\\SYSTEM\\CurrentControlSet\\Control\\BitLocker", "Path HKEY_LOCAL_MACHINE\\SYSTEM\\CurrentControlSet\\Control\\BitLocker")]
    [InlineData("WinPE 起動時は検索されない", "If Windows Setup starts from Windows PE, the directory is not searched.")]
    [InlineData("OOBE の終わり（ESP のデバイス構成フェーズ完了後）",
        "Encryption starts at the end of OOBE. You can use the Enrollment Status Page to control when it begins.")]
    [InlineData("GCC High／ソブリンクラウドおよび中国", "This feature is not available for GCCH/Sovereign clouds or China.")]
    public void 略語はページ側の書き方でも一致する(string value, string page) =>
        Assert.Equal(MatchKind.Match, ValueMatcher.Check(value, page).Kind);

    [Fact]
    public void 括弧の中の概数は照合しない()
    {
        var tokens = ValueMatcher.Tokens("18 エクサバイト（約 1,880 万テラバイト）");

        Assert.Equal(["18"], tokens);
        Assert.Equal(MatchKind.Match,
            ValueMatcher.Check("18 エクサバイト（約 1,880 万テラバイト）",
                "Each partition can have a maximum of 18 exabytes (~18.8 million terabytes) of space.").Kind);
    }

    [Fact]
    public void ハイフンと空白の違いを無視する()
    {
        // 値は LTSC、ページは "long term servicing channel"（ハイフンなし）
        Assert.Equal(MatchKind.Match,
            ValueMatcher.Check("LTSC は対象外", "This benefit doesn't include the long term servicing channel.").Kind);
        Assert.Equal(MatchKind.Match,
            ValueMatcher.Check("Wi-Fi 接続情報", "keeps the Wi Fi connection details").Kind);
    }

    [Fact]
    public void 日付のハイフンは緩めない()
    {
        // 「2026-01-06」が「2026 01 06」として当たってしまわないこと
        Assert.Equal(MatchKind.Missing,
            ValueMatcher.Check("最終更新日は 2026-01-06", "version 2026 01 06 is not a date").Kind);
    }

    [Fact]
    public void 本文に無い語は略語表があっても見つからない()
    {
        // LTSC は正式名も略語もページに無い、という状況
        var result = ValueMatcher.Check("最大 5 台。LTSC は対象外", "Subscription activation supports up to five devices.");
        Assert.Equal(MatchKind.Missing, result.Kind);
    }

    [Fact]
    public void 未取込のページはnullで渡す()
    {
        Assert.Equal(MatchKind.NotFetched, ValueMatcher.Check("1001", null).Kind);
    }

    [Fact]
    public void 抜粋は該当箇所の前後を返す()
    {
        var page = new string('あ', 200) + " You can generalize up to 1,001 times. " + new string('い', 200);
        var result = ValueMatcher.Check("1,001 回", page);

        Assert.Equal(MatchKind.Match, result.Kind);
        Assert.Contains("1,001", result.Excerpt);
        Assert.True(result.Excerpt.Length < 200, $"抜粋が長すぎる: {result.Excerpt.Length}");
    }
}

public class RefreshStoreTests
{
    private static string TempDir() =>
        Path.Combine(Path.GetTempPath(), "KittingViewerTest", Guid.NewGuid().ToString("N"));

    [Fact]
    public void 取込結果とページ本文を保存して読み直せる()
    {
        var dir = TempDir();
        var store = new RefreshStore(Path.Combine(dir, "fetch-state.json"));
        try
        {
            store.State.LastRun = new DateTime(2026, 9, 29, 12, 0, 0);
            store.State.Sources.Add(new SourceFetch
            {
                SourceId = "S-01", Url = "https://example.test/one", Status = 200,
                MsDate = "2026-07-14", UpdatedAt = "2026-07-21", TextLength = 1234, Hash = "ABCD",
                FetchedAt = DateTime.Now,
            });
            store.Save();
            store.SavePage("S-01", "page body 1,001");

            var again = new RefreshStore(store.Path);
            again.Load();

            Assert.Single(again.State.Sources);
            Assert.True(again.State.Find("s-01")!.Ok);
            Assert.Equal("2026-07-14 （更新 2026-07-21）", again.State.Find("S-01")!.FetchedUpdated);
            Assert.Equal("page body 1,001", again.PageText("S-01"));
            Assert.Null(again.PageText("S-99"));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void 消去すると状態もページも残らない()
    {
        var dir = TempDir();
        var store = new RefreshStore(Path.Combine(dir, "fetch-state.json"));
        try
        {
            store.SavePage("S-01", "body");
            store.Save();
            store.Clear();

            Assert.False(File.Exists(store.Path));
            Assert.Null(store.PageText("S-01"));
            Assert.Empty(store.State.Sources);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void 同じ本文は同じハッシュになる()
    {
        Assert.Equal(RefreshStore.Hash("abc"), RefreshStore.Hash("abc"));
        Assert.NotEqual(RefreshStore.Hash("abc"), RefreshStore.Hash("abd"));
    }
}

public class RevisionStoreTests
{
    private static string TempPath() =>
        Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");

    [Fact]
    public void 更新を保存して読み直せる()
    {
        var data = TestData.Sample();
        var path = TempPath();
        var store = new RevisionStore(path);
        try
        {
            store.SetParam(data.Params[0], new ParamRevision
            {
                Default = "2.0 以上", Range = "3.0 も可", Unit = "—", Reason = "S-01 の記載が変わった",
            });
            store.SetSourceUpdated(data.Sources[0], "2026-09-30");
            store.Save();

            var again = new RevisionStore(path);
            again.Load();

            Assert.Equal(1, again.ParamCount);
            Assert.Equal(1, again.SourceCount);
            Assert.Equal(2, again.Count);
            Assert.Equal("2.0 以上", again.DefaultOf(data.Params[0]));
            Assert.Equal("3.0 も可", again.RangeOf(data.Params[0]));
            Assert.Equal("2026-09-30", again.UpdatedOf(data.Sources[0]));
            Assert.True(again.IsRevised(data.Params[0]));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void 原本と同じ値なら更新として持たない()
    {
        var data = TestData.Sample();
        var store = new RevisionStore(TempPath());
        var p = data.Params[0];

        store.SetParam(p, new ParamRevision { Default = p.Default, Range = p.Range, Unit = p.Unit });

        Assert.Equal(0, store.ParamCount);
        Assert.False(store.IsRevised(p));
        Assert.Equal(p.Default, store.DefaultOf(p));
    }

    [Fact]
    public void 出典の更新日が同じなら持たない()
    {
        var data = TestData.Sample();
        var store = new RevisionStore(TempPath());

        store.SetSourceUpdated(data.Sources[0], data.Sources[0].Updated);

        Assert.Equal(0, store.SourceCount);
    }

    [Fact]
    public void 取り消すと原本の値に戻る()
    {
        var data = TestData.Sample();
        var store = new RevisionStore(TempPath());
        var p = data.Params[0];

        store.SetParam(p, new ParamRevision { Default = "書き換え", Range = p.Range, Unit = p.Unit });
        Assert.Equal("書き換え", store.DefaultOf(p));

        Assert.True(store.RemoveParam(p.Id));
        Assert.Equal(p.Default, store.DefaultOf(p));

        store.SetParam(p, new ParamRevision { Default = "また書き換え", Range = p.Range, Unit = p.Unit });
        store.Clear();
        Assert.Equal(0, store.Count);
    }

    [Fact]
    public void 更新後の値も検索に載る()
    {
        var data = TestData.Sample();
        var store = new RevisionStore(TempPath());
        store.SetParam(data.Params[0], new ParamRevision { Default = "ZZZ特別な値", Range = "—", Unit = "—" });

        Assert.Empty(Query.FilterParams(data.Params, new ParamFilter(Keyword: "ZZZ特別な値")));
        Assert.Single(Query.FilterParams(data.Params, new ParamFilter(Keyword: "ZZZ特別な値"),
            extraHaystack: store.ValueTextOf));
    }
}

/// <summary>通信せずに決まった応答を返す差し替え版。</summary>
internal sealed class StubLearnClient : ILearnClient
{
    private readonly Dictionary<string, LearnResponse> _map = new(StringComparer.OrdinalIgnoreCase);

    public int Calls { get; private set; }

    public StubLearnClient Add(string url, string bodyText, string msDate, string updatedAt)
    {
        _map[url] = new LearnResponse(200, $"""
            <html><head>
            <meta name="ms.date" content="{msDate}T00:00:00Z" />
            <meta name="updated_at" content="{updatedAt}T00:00:00Z" />
            </head><body><main><p>{bodyText}</p></main></body></html>
            """, null);
        return this;
    }

    public StubLearnClient AddFailure(string url, int status = 404)
    {
        _map[url] = LearnResponse.Failure($"HTTP {status}", status);
        return this;
    }

    public Task<LearnResponse> GetAsync(string url, CancellationToken cancel)
    {
        Calls++;
        return Task.FromResult(_map.TryGetValue(url, out var r) ? r : LearnResponse.Failure("未登録", 404));
    }
}

public class RefreshRunnerTests
{
    private static string TempDir() =>
        Path.Combine(Path.GetTempPath(), "KittingViewerTest", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task 取り込むと成功と失敗が記録される()
    {
        var data = TestData.Sample();
        var dir = TempDir();
        var store = new RefreshStore(Path.Combine(dir, "fetch-state.json"));
        try
        {
            var client = new StubLearnClient()
                .Add(data.Sources[0].Url, "TPM 2.0 is required.", "2026-01-01", "2026-01-01")
                .AddFailure(data.Sources[1].Url);

            var reported = new List<RefreshProgress>();
            var state = await new RefreshRunner(client, store).RunAsync(
                data.Sources, new Progress<RefreshProgress>(reported.Add));

            Assert.Equal(2, client.Calls);
            Assert.Equal(1, state.Ok);
            Assert.Equal(1, state.Failed);
            Assert.NotNull(state.LastRun);

            var ok = state.Find("S-01")!;
            Assert.True(ok.Ok);
            Assert.Equal("2026-01-01", ok.MsDate);
            Assert.Contains("TPM 2.0", store.PageText("S-01"));

            var ng = state.Find("S-02")!;
            Assert.False(ng.Ok);
            Assert.Equal(404, ng.Status);
            Assert.Null(store.PageText("S-02"));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task 取り直すと同じ出典の記録が置き換わる()
    {
        var data = TestData.Sample();
        var dir = TempDir();
        var store = new RefreshStore(Path.Combine(dir, "fetch-state.json"));
        try
        {
            var first = new StubLearnClient().Add(data.Sources[0].Url, "old", "2026-01-01", "2026-01-01");
            await new RefreshRunner(first, store).RunAsync([data.Sources[0]]);

            var second = new StubLearnClient().Add(data.Sources[0].Url, "new body", "2026-02-02", "2026-03-03");
            var state = await new RefreshRunner(second, store).RunAsync([data.Sources[0]]);

            Assert.Single(state.Sources);
            Assert.Equal("2026-02-02 （更新 2026-03-03）", state.Find("S-01")!.FetchedUpdated);
            Assert.Equal("new body", store.PageText("S-01"));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}

public class RefreshReportTests
{
    private static string TempPath() =>
        Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");

    private static (ResearchData Data, FetchState State) Fixture()
    {
        var data = TestData.Sample();
        var state = new FetchState
        {
            LastRun = DateTime.Now,
            Sources =
            [
                new SourceFetch
                {
                    SourceId = "S-01", Url = data.Sources[0].Url, Status = 200,
                    MsDate = "2026-01-01", UpdatedAt = "2026-01-01", TextLength = 40, Hash = "AA",
                    FetchedAt = DateTime.Now,
                },
                new SourceFetch
                {
                    SourceId = "S-02", Url = data.Sources[1].Url, Status = 500,
                    Error = "HTTP 500", FetchedAt = DateTime.Now,
                },
            ],
        };
        return (data, state);
    }

    [Fact]
    public void 出典の判定が変更なし取得失敗未取込に分かれる()
    {
        var (data, state) = Fixture();
        data.Sources.Add(new SourceItem { Id = "S-03", Title = "Doc Three", Updated = "2026-03-03", Url = "https://example.test/three" });

        var revisions = new RevisionStore(TempPath());
        var checks = RefreshReport.CheckParams(data, _ => null, revisions);
        var rows = RefreshReport.CheckSources(data, state, revisions, checks);

        Assert.Equal(SourceVerdict.Same, rows.Single(r => r.Id == "S-01").Verdict);
        Assert.Equal(SourceVerdict.Failed, rows.Single(r => r.Id == "S-02").Verdict);
        Assert.Equal(SourceVerdict.NotFetched, rows.Single(r => r.Id == "S-03").Verdict);
    }

    [Fact]
    public void ページが更新されると更新あり反映後は反映済になる()
    {
        var (data, state) = Fixture();
        state.Find("S-01")!.UpdatedAt = "2026-06-06";   // Learn 側が更新された

        var revisions = new RevisionStore(TempPath());
        var checks = RefreshReport.CheckParams(data, _ => null, revisions);

        var before = RefreshReport.CheckSources(data, state, revisions, checks).Single(r => r.Id == "S-01");
        Assert.Equal(SourceVerdict.Updated, before.Verdict);
        Assert.Equal("2026-01-01 （更新 2026-06-06）", before.FetchedUpdated);

        revisions.SetSourceUpdated(data.Sources[0], before.FetchedUpdated);
        var after = RefreshReport.CheckSources(data, state, revisions, checks).Single(r => r.Id == "S-01");
        Assert.Equal(SourceVerdict.Applied, after.Verdict);
    }

    [Fact]
    public void 値の照合が判定ごとに数えられる()
    {
        var data = TestData.Sample();
        var revisions = new RevisionStore(TempPath());

        // S-01 は TPM 2.0 を載せたまま、Legacy の記述を落としたページにする
        var checks = RefreshReport.CheckParams(data,
            id => id == "S-01" ? "TPM 2.0 is required for Windows 11." : null,
            revisions);

        var counts = RefreshReport.MatchCounts(checks);
        Assert.Equal(1, counts[MatchKind.Match]);        // AAA-001（2.0）
        Assert.Equal(1, counts[MatchKind.Missing]);      // AAA-002（Legacy）
        Assert.Equal(1, counts[MatchKind.NotFetched]);   // BBB-001（出典なし）
        Assert.Equal(3, checks.Count);
    }

    [Fact]
    public void 要確認の件数が出典ごとに集まる()
    {
        var (data, state) = Fixture();
        var revisions = new RevisionStore(TempPath());
        var checks = RefreshReport.CheckParams(data, id => id == "S-01" ? "nothing useful here" : null, revisions);
        var rows = RefreshReport.CheckSources(data, state, revisions, checks);

        Assert.True(rows.Single(r => r.Id == "S-01").BrokenParams >= 1);
        Assert.Equal(2, checks.Count(c => c.NeedsLook));
    }

    [Fact]
    public void 更新した値で照合し直す()
    {
        var data = TestData.Sample();
        var revisions = new RevisionStore(TempPath());
        const string page = "The supported value is 3.0 only.";

        var before = RefreshReport.CheckParams(data, _ => page, revisions).Single(c => c.Param.Id == "AAA-001");
        Assert.Equal(MatchKind.Missing, before.Kind);   // 原本は 2.0

        revisions.SetParam(data.Params[0], new ParamRevision { Default = "—", Range = "3.0", Unit = "—" });
        var after = RefreshReport.CheckParams(data, _ => page, revisions).Single(c => c.Param.Id == "AAA-001");

        Assert.Equal(MatchKind.Match, after.Kind);
        Assert.True(after.Revised);
    }

    [Fact]
    public void 取込結果をCSVに書ける()
    {
        var (data, state) = Fixture();
        var revisions = new RevisionStore(TempPath());
        var checks = RefreshReport.CheckParams(data, id => id == "S-01" ? "TPM 2.0" : null, revisions);
        var rows = RefreshReport.CheckSources(data, state, revisions, checks);

        var sourceCsv = Exporter.SourceStatusToCsv(rows);
        var checkCsv = Exporter.ParamChecksToCsv(checks);

        Assert.Contains("判定", sourceCsv);
        Assert.Contains("取得した文書更新日", sourceCsv);
        Assert.Contains("S-02", sourceCsv);
        Assert.Contains("HTTP 500", sourceCsv);
        Assert.Equal(3, sourceCsv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length);

        Assert.Contains("照合した値", checkCsv);
        Assert.Contains("AAA-001", checkCsv);
        Assert.Equal(4, checkCsv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public void パラメータCSVに更新後の値が並ぶ()
    {
        var data = TestData.Sample();
        var revisions = new RevisionStore(TempPath());
        revisions.SetParam(data.Params[0], new ParamRevision
        {
            Default = "更新後の既定値", Range = "更新後の範囲", Unit = "回", Reason = "S-01 が更新された",
        });

        var csv = Exporter.ParamsToCsv(data.Params, data, null, revisions);

        Assert.Contains("更新後の既定値", csv);
        Assert.Contains("更新後の範囲", csv);
        Assert.Contains("S-01 が更新された", csv);
    }
}

/// <summary>実データ 51 出典でも組み立てが崩れないか。</summary>
public class RefreshWithRealDataTests
{
    [Fact]
    public void 未取込でも全件が照合の一覧に並ぶ()
    {
        var revisions = new RevisionStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json"));
        var checks = RefreshReport.CheckParams(TestData.Real, _ => null, revisions);
        var rows = RefreshReport.CheckSources(TestData.Real, new FetchState(), revisions, checks);

        Assert.Equal(TestData.Real.Params.Count, checks.Count);
        Assert.Equal(TestData.Real.Sources.Count, rows.Count);
        Assert.All(rows, r => Assert.Equal(SourceVerdict.NotFetched, r.Verdict));
        Assert.All(checks, c => Assert.Equal(MatchKind.NotFetched, c.Kind));
    }

    [Fact]
    public void 照合語を作れる値が半分以上ある()
    {
        var withTokens = TestData.Real.Params.Count(p => ValueMatcher.Tokens($"{p.Default} {p.Range}").Count > 0);
        Assert.True(withTokens > TestData.Real.Params.Count / 2,
            $"機械照合できる値が {withTokens} 件しかない（全 {TestData.Real.Params.Count} 件）");
    }
}
