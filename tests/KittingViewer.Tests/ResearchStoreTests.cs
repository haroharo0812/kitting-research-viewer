using KittingViewer.Core;

namespace KittingViewer.Tests;

public class ResearchStoreTests
{
    [Fact]
    public void 実データが読める()
    {
        var data = TestData.Real;
        Assert.Equal(25, data.Chapters.Count);
        Assert.Equal(477, data.Params.Count);
        Assert.Equal(51, data.Sources.Count);
        Assert.Equal(18, data.Groups.Count);
    }

    [Fact]
    public void 文書情報とメタ情報が入っている()
    {
        var data = TestData.Real;
        Assert.Equal(3, data.Documents.Count);
        Assert.Contains(data.Documents, d => d.No == "WKT-SPEC-2026-01");
        Assert.Contains(data.Documents, d => d.No == "WKT-PARAM-2026-01");
        Assert.Contains(data.Documents, d => d.No == "WKT-SRC-2026-01");
        Assert.NotEmpty(data.Meta);
        Assert.Equal("2026-09-19", data.ReferenceDate);
    }

    [Fact]
    public void 章番号は1から25まで重複なく並ぶ()
    {
        var numbers = TestData.Real.Chapters.Select(c => c.No).ToList();
        Assert.Equal(Enumerable.Range(1, 25), numbers);
    }

    [Fact]
    public void すべての章に本文ブロックがある()
    {
        Assert.All(TestData.Real.Chapters, c => Assert.NotEmpty(c.Blocks));
    }

    [Fact]
    public void パラメータIDは一意で書式が揃っている()
    {
        var ids = TestData.Real.Params.Select(p => p.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(ids, id => Assert.Matches("^[A-Z]{3}-[0-9]{3}$", id));
    }

    [Fact]
    public void パラメータの出典IDはすべて出典一覧に存在する()
    {
        var data = TestData.Real;
        var known = data.Sources.Select(s => s.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unknown = data.Params
            .SelectMany(p => p.SourceIds)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(id => !known.Contains(id))
            .ToList();
        Assert.Empty(unknown);
    }

    [Fact]
    public void 区分コードはすべて区分一覧にある()
    {
        var data = TestData.Real;
        var codes = data.Groups.Select(g => g.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.All(data.Params, p => Assert.Contains(p.Group, codes));
    }

    [Fact]
    public void フラグは3種類しか出てこない()
    {
        var allowed = new[] { "変更不可", "未確認", "非サポート" };
        var flags = TestData.Real.Params.SelectMany(p => p.Flags).Distinct().ToList();
        Assert.All(flags, f => Assert.Contains(f, allowed));
    }

    [Fact]
    public void 出典URLはすべてMicrosoftLearnを指す()
    {
        Assert.All(TestData.Real.Sources, s =>
            Assert.StartsWith("https://learn.microsoft.com/", s.Url, StringComparison.Ordinal));
    }

    [Fact]
    public void 検索で使う索引メソッドが値を返す()
    {
        var data = TestData.Real;
        Assert.NotNull(data.FindChapter(12));
        Assert.Null(data.FindChapter(99));
        Assert.NotNull(data.FindParam("SYS-001"));
        Assert.NotNull(data.FindParam("sys-001"));       // 大文字小文字を区別しない
        Assert.NotNull(data.FindSource("S-21"));
        Assert.NotNull(data.FindGroup("MDT"));
        Assert.Null(data.FindGroup("ZZZ"));
    }

    [Fact]
    public void 章には節見出しが入っている()
    {
        var chapter = TestData.Real.FindChapter(3);
        Assert.NotNull(chapter);
        Assert.NotEmpty(chapter!.Sections);
    }

    [Fact]
    public void ファイルがないときは例外になる()
    {
        Assert.Throws<FileNotFoundException>(() => ResearchStore.Load(Path.Combine(Path.GetTempPath(), "no-such-research.json")));
    }

    [Fact]
    public void 中身が空のデータは受け付けない()
    {
        Assert.Throws<InvalidDataException>(() => ResearchStore.LoadFromJson("{\"title\":\"空\"}"));
    }

    [Fact]
    public void 既定のデータ位置はDataフォルダーを優先する()
    {
        var path = ResearchStore.DefaultPath();
        Assert.EndsWith(ResearchStore.FileName, path, StringComparison.Ordinal);
        Assert.True(File.Exists(path), $"データが見つかりません: {path}");
    }

    [Fact]
    public void ランの連結は改行の印を改行に戻す()
    {
        var runs = new List<Run>
        {
            new() { T = "1 行目" + Run.BreakMark },
            new() { T = "2 行目", B = true },
        };
        Assert.Equal("1 行目\n2 行目", Run.Join(runs));
        Assert.Equal("1 行目 2 行目", Run.Plain(runs));
        Assert.Equal(string.Empty, Run.Join(null));
    }

    [Fact]
    public void セルと段落のテキストが取り出せる()
    {
        var chapter = TestData.Sample().Chapters[0];
        var table = chapter.Blocks.First(b => b.Kind == "table");
        Assert.Equal("項目", table.Head![0][0].Text);
        Assert.Equal("4 GB 以上", table.Rows![0][1].Text);
        Assert.Equal("1.1 目的", chapter.Blocks[0].Text);
    }
}
