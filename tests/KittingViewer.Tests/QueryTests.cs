using KittingViewer.Core;

namespace KittingViewer.Tests;

public class QueryTests
{
    [Fact]
    public void キーワードなしはすべて通る()
    {
        Assert.True(Query.Matches("なんでも", null));
        Assert.True(Query.Matches("なんでも", string.Empty));
        Assert.True(Query.Matches("なんでも", "   "));
    }

    [Fact]
    public void 空白区切りはAND判定になる()
    {
        Assert.True(Query.Matches("Sysprep は 1001 回まで", "sysprep 1001"));
        Assert.False(Query.Matches("Sysprep は 1001 回まで", "sysprep 2002"));
    }

    [Fact]
    public void 全角空白でも区切る()
    {
        Assert.True(Query.Matches("WinPE 240 時間", "winpe　240"));
    }

    [Fact]
    public void 大文字小文字は区別しない()
    {
        Assert.True(Query.Matches("Autopilot device preparation", "AUTOPILOT"));
    }

    [Fact]
    public void 区分で絞り込める()
    {
        var sample = TestData.Sample();
        var rows = Query.FilterParams(sample.Params, new ParamFilter(Group: "AAA"));
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal("AAA", r.Group));
    }

    [Fact]
    public void すべての区分を選んだときは絞らない()
    {
        var sample = TestData.Sample();
        var rows = Query.FilterParams(sample.Params, new ParamFilter(Group: Query.AnyGroup));
        Assert.Equal(3, rows.Count);
    }

    [Fact]
    public void フラグで絞り込める()
    {
        var sample = TestData.Sample();
        Assert.Single(Query.FilterParams(sample.Params, new ParamFilter(Flag: "非サポート")));
        Assert.Single(Query.FilterParams(sample.Params, new ParamFilter(Flag: "未確認")));
        Assert.Empty(Query.FilterParams(sample.Params, new ParamFilter(Flag: "変更不可")));
    }

    [Fact]
    public void 要確認だけの指定でフラグ付きに絞れる()
    {
        var sample = TestData.Sample();
        var rows = Query.FilterParams(sample.Params, new ParamFilter(OnlyFlagged: true));
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.NotEmpty(r.Flags));
    }

    [Fact]
    public void キーワードはIDや範囲や出典も見る()
    {
        var sample = TestData.Sample();
        Assert.Single(Query.FilterParams(sample.Params, new ParamFilter(Keyword: "AAA-002")));
        Assert.Single(Query.FilterParams(sample.Params, new ParamFilter(Keyword: "Legacy")));
        Assert.Equal(2, Query.FilterParams(sample.Params, new ParamFilter(Keyword: "S-01")).Count);
        Assert.Single(Query.FilterParams(sample.Params, new ParamFilter(Keyword: "テナント")));
    }

    [Fact]
    public void 確認状況で絞り込める()
    {
        var sample = TestData.Sample();
        var status = new Dictionary<string, string> { ["AAA-001"] = ReviewStatus.Done };
        string StatusOf(string id) => status.TryGetValue(id, out var s) ? s : ReviewStatus.NotStarted;

        var done = Query.FilterParams(sample.Params, new ParamFilter(ReviewStatus: ReviewStatus.Done), StatusOf);
        Assert.Single(done);
        Assert.Equal("AAA-001", done[0].Id);

        var notStarted = Query.FilterParams(sample.Params, new ParamFilter(ReviewStatus: ReviewStatus.NotStarted), StatusOf);
        Assert.Equal(2, notStarted.Count);
    }

    [Fact]
    public void 条件は重ねて効く()
    {
        var sample = TestData.Sample();
        var rows = Query.FilterParams(sample.Params, new ParamFilter(Group: "AAA", OnlyFlagged: true, Keyword: "非サポート"));
        Assert.Single(rows);
        Assert.Equal("AAA-002", rows[0].Id);
    }

    [Fact]
    public void ブロックから検索用の文字列を取り出せる()
    {
        var chapter = TestData.Sample().Chapters[0];

        Assert.Equal(["TPM 2.0 が必要である。"], Query.BlockTexts(chapter.Blocks[1]).ToArray());
        Assert.Equal(["箇条書きの一項目"], Query.BlockTexts(chapter.Blocks[2]).ToArray());

        var tableLines = Query.BlockTexts(chapter.Blocks[3]).ToArray();
        Assert.Equal(2, tableLines.Length);
        Assert.Contains("項目 ｜ 値", tableLines);
        Assert.Contains("メモリ ｜ 4 GB 以上", tableLines);

        Assert.Equal(["注意すべき事項。"], Query.BlockTexts(chapter.Blocks[4]).ToArray());
    }

    [Fact]
    public void 抜粋は該当語の周りを切り出す()
    {
        var text = new string('あ', 200) + "キーワード" + new string('い', 200);
        var excerpt = Query.Excerpt(text, "キーワード");
        Assert.Contains("キーワード", excerpt);
        Assert.True(excerpt.Length < 130, $"長すぎます: {excerpt.Length}");
        Assert.StartsWith("…", excerpt, StringComparison.Ordinal);
        Assert.EndsWith("…", excerpt, StringComparison.Ordinal);
    }

    [Fact]
    public void 短い文はそのまま抜粋になる()
    {
        Assert.Equal("短い文", Query.Excerpt("短い文", "短い"));
    }

    [Fact]
    public void 横断検索は3種類の結果を返す()
    {
        var hits = Query.SearchAll(TestData.Real, "Sysprep");
        Assert.Contains(hits, h => h.Kind == "技術仕様書");
        Assert.Contains(hits, h => h.Kind == "パラメータ");
        Assert.All(hits.Where(h => h.Kind == "技術仕様書"), h => Assert.InRange(h.ChapterNo, 1, 25));
        Assert.All(hits.Where(h => h.Kind == "パラメータ"), h => Assert.NotNull(h.ParamId));
    }

    [Fact]
    public void 横断検索の場所には章と節が入る()
    {
        var hit = Query.SearchAll(TestData.Real, "1,001").First(h => h.Kind == "技術仕様書");
        Assert.StartsWith("第", hit.Location, StringComparison.Ordinal);
        Assert.Contains("章", hit.Location);
    }

    [Fact]
    public void 横断検索は空文字なら何も返さない()
    {
        Assert.Empty(Query.SearchAll(TestData.Real, "   "));
    }

    [Fact]
    public void 実データの主要な事実が検索で見つかる()
    {
        var data = TestData.Real;

        Assert.NotEmpty(Query.SearchAll(data, "MDT 提供終了"));
        Assert.NotEmpty(Query.SearchAll(data, "WinPE-SecureStartup"));
        Assert.NotEmpty(Query.SearchAll(data, "180 日"));
        Assert.NotEmpty(Query.SearchAll(data, "XTS-AES"));
        Assert.NotEmpty(Query.SearchAll(data, "61 USD"));
    }

    [Fact]
    public void 存在しない語は0件になる()
    {
        Assert.Empty(Query.SearchAll(TestData.Real, "存在しないはずの語句ZZZ"));
    }
}
