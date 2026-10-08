using System.Text;
using KittingViewer.Core;

namespace KittingViewer.Tests;

public class ExporterTests
{
    [Fact]
    public void パラメータCSVに見出しと確認欄が入る()
    {
        var data = TestData.Sample();
        var csv = Exporter.ParamsToCsv(data.Params, data);
        var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(4, lines.Length);   // 見出し + 3 件
        Assert.Contains("パラメータID", lines[0]);
        Assert.Contains("確認状況", lines[0]);
        Assert.Contains("確認日時", lines[0]);
        Assert.Contains("AAA-001", lines[1]);
    }

    [Fact]
    public void 出典URLは先頭の出典から埋まる()
    {
        var data = TestData.Sample();
        var csv = Exporter.ParamsToCsv(data.Params, data);
        Assert.Contains("https://example.test/one", csv);
    }

    [Fact]
    public void 確認状況がCSVに反映される()
    {
        var data = TestData.Sample();
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        var review = new ReviewStore(path);
        review.Set("AAA-001", new ReviewEntry { Status = ReviewStatus.Done, Memo = "確認した", Reviewer = "担当A" });

        var csv = Exporter.ParamsToCsv(data.Params, data, review);

        Assert.Contains("確認済", csv);
        Assert.Contains("確認した", csv);
        Assert.Contains("担当A", csv);
    }

    [Fact]
    public void カンマと引用符と改行を含む値を囲む()
    {
        var data = TestData.Sample();
        data.Params[0].Range = "1,000 以上の \"値\"" + Environment.NewLine + "2 行目";
        var csv = Exporter.ParamsToCsv(data.Params, data);

        Assert.Contains("\"1,000 以上の \"\"値\"\" 2 行目\"", csv);
        Assert.Equal(4, csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public void 出典CSVは51件書ける()
    {
        var csv = Exporter.SourcesToCsv(TestData.Real.Sources);
        var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(52, lines.Length);
        Assert.Contains("出典ID", lines[0]);
    }

    [Fact]
    public void 検索結果CSVが書ける()
    {
        var hits = Query.SearchAll(TestData.Real, "Sysprep").Take(5);
        var csv = Exporter.HitsToCsv(hits);
        Assert.Contains("種別", csv);
        Assert.Contains("技術仕様書", csv);
    }

    [Fact]
    public void 章のテキスト出力に見出しと表が入る()
    {
        var chapter = TestData.Real.FindChapter(8)!;
        var text = Exporter.ChapterToText(chapter);

        Assert.StartsWith(chapter.Title, text, StringComparison.Ordinal);
        Assert.Contains("■", text);          // 節見出し
        Assert.Contains("  | ", text);        // 表の行
        Assert.Contains("【注意】", text);     // 注意枠
    }

    [Fact]
    public void CSVはBOM付きUTF8で書き出す()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".csv");
        try
        {
            Exporter.WriteCsv(path, "見出し\r\n値\r\n");
            var bytes = File.ReadAllBytes(path);
            Assert.Equal([0xEF, 0xBB, 0xBF], bytes.Take(3).ToArray());
            Assert.Contains("見出し", Encoding.UTF8.GetString(bytes));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}

public class StatsTests
{
    [Fact]
    public void 区分別の件数は見出しと一致する()
    {
        var counts = Stats.GroupCounts(TestData.Real);
        Assert.Equal(18, counts.Count);
        Assert.All(counts, c => Assert.True(c.Consistent,
            $"{c.Code}: 見出し {c.Declared} 件に対して実データ {c.Actual} 件"));
        Assert.Equal(477, counts.Sum(c => c.Actual));
    }

    [Fact]
    public void フラグの数が取れる()
    {
        var flags = Stats.FlagCounts(TestData.Real);
        Assert.Equal(3, flags.Count);
        Assert.All(flags, f => Assert.True(f.Count > 0, $"{f.Flag} が 0 件"));
        Assert.Equal(30, Stats.FlaggedParamCount(TestData.Real));
    }

    [Fact]
    public void 出典の被参照数は全出典ぶん並ぶ()
    {
        var usage = Stats.SourceUsage(TestData.Real);
        Assert.Equal(51, usage.Count);
        Assert.True(usage[0].Used >= usage[^1].Used, "多い順に並んでいない");
        Assert.Equal(
            TestData.Real.Params.Sum(p => p.SourceIds.Count),
            usage.Sum(u => u.Used));
    }

    [Fact]
    public void 章ごとの分量が取れる()
    {
        var sizes = Stats.ChapterSizes(TestData.Real);
        Assert.Equal(25, sizes.Count);
        Assert.All(sizes, s => Assert.True(s.Blocks > 0));
        Assert.Equal(39, sizes.Sum(s => s.Tables));
    }

    [Fact]
    public void サンプルデータでは区分の件数が合わない場合も検出できる()
    {
        var data = TestData.Sample();
        data.Groups[1].Count = 5;   // わざと食い違わせる
        var counts = Stats.GroupCounts(data);

        Assert.True(counts.First(c => c.Code == "AAA").Consistent);
        Assert.False(counts.First(c => c.Code == "BBB").Consistent);
    }
}
