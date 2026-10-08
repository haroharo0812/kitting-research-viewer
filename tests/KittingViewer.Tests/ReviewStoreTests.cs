using KittingViewer.Core;

namespace KittingViewer.Tests;

public class ReviewStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "KittingViewerTests", Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_dir, "review.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void 初期状態は未着手()
    {
        var store = new ReviewStore(FilePath);
        store.Load();
        Assert.Equal(0, store.Count);
        Assert.Equal(ReviewStatus.NotStarted, store.StatusOf("AAA-001"));
        Assert.True(store.Get("AAA-001").IsEmpty);
    }

    [Fact]
    public void 記録して読み直しても残る()
    {
        var store = new ReviewStore(FilePath);
        store.Set("AAA-001", new ReviewEntry { Status = ReviewStatus.Done, Memo = "一次情報で確認", Reviewer = "担当A" });
        store.Save();

        var reopened = new ReviewStore(FilePath);
        reopened.Load();

        Assert.Equal(1, reopened.Count);
        var entry = reopened.Get("AAA-001");
        Assert.Equal(ReviewStatus.Done, entry.Status);
        Assert.Equal("一次情報で確認", entry.Memo);
        Assert.Equal("担当A", entry.Reviewer);
        Assert.NotNull(entry.UpdatedAt);
    }

    [Fact]
    public void 中身のない記録は保存しない()
    {
        var store = new ReviewStore(FilePath);
        store.Set("AAA-001", new ReviewEntry());
        Assert.Equal(0, store.Count);
    }

    [Fact]
    public void 未着手へ戻すと記録が消える()
    {
        var store = new ReviewStore(FilePath);
        store.Set("AAA-001", new ReviewEntry { Status = ReviewStatus.Done });
        Assert.Equal(1, store.Count);

        store.Set("AAA-001", new ReviewEntry { Status = ReviewStatus.NotStarted });
        Assert.Equal(0, store.Count);
    }

    [Fact]
    public void メモだけでも記録として残る()
    {
        var store = new ReviewStore(FilePath);
        store.Set("AAA-001", new ReviewEntry { Status = ReviewStatus.NotStarted, Memo = "あとで確認" });
        Assert.Equal(1, store.Count);
    }

    [Fact]
    public void IDの大文字小文字は同じ扱いになる()
    {
        var store = new ReviewStore(FilePath);
        store.Set("aaa-001", new ReviewEntry { Status = ReviewStatus.InProgress });
        Assert.Equal(ReviewStatus.InProgress, store.StatusOf("AAA-001"));
    }

    [Fact]
    public void 取り出した記録を書き換えても保存側は変わらない()
    {
        var store = new ReviewStore(FilePath);
        store.Set("AAA-001", new ReviewEntry { Status = ReviewStatus.Done, Memo = "元のメモ" });

        var copy = store.Get("AAA-001");
        copy.Memo = "書き換え";

        Assert.Equal("元のメモ", store.Get("AAA-001").Memo);
    }

    [Fact]
    public void 状況ごとの件数が出る()
    {
        var data = TestData.Sample();
        var store = new ReviewStore(FilePath);
        store.Set("AAA-001", new ReviewEntry { Status = ReviewStatus.Done });
        store.Set("AAA-002", new ReviewEntry { Status = ReviewStatus.InProgress });

        var progress = store.Progress(data.Params);

        Assert.Equal(1, progress[ReviewStatus.Done]);
        Assert.Equal(1, progress[ReviewStatus.InProgress]);
        Assert.Equal(1, progress[ReviewStatus.NotStarted]);
        Assert.Equal(0, progress[ReviewStatus.NotApplicable]);
        Assert.Equal(data.Params.Count, progress.Values.Sum());
    }

    [Fact]
    public void すべて消去できる()
    {
        var store = new ReviewStore(FilePath);
        store.Set("AAA-001", new ReviewEntry { Status = ReviewStatus.Done });
        store.Clear();
        store.Save();

        var reopened = new ReviewStore(FilePath);
        reopened.Load();
        Assert.Equal(0, reopened.Count);
    }

    [Fact]
    public void 壊れたファイルは例外になる()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "{ これは JSON ではない");
        var store = new ReviewStore(FilePath);
        Assert.ThrowsAny<Exception>(store.Load);
    }

    [Fact]
    public void 空のファイルは空として読む()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "   ");
        var store = new ReviewStore(FilePath);
        store.Load();
        Assert.Equal(0, store.Count);
    }

    [Fact]
    public void 既定の保存先はAppDataの下になる()
    {
        var path = ReviewStore.DefaultPath();
        Assert.Contains("KittingViewer", path);
        Assert.EndsWith("review.json", path, StringComparison.Ordinal);
    }

    [Fact]
    public void 保存時に親フォルダーを作る()
    {
        var nested = Path.Combine(_dir, "a", "b", "review.json");
        var store = new ReviewStore(nested);
        store.Set("AAA-001", new ReviewEntry { Status = ReviewStatus.Done });
        store.Save();
        Assert.True(File.Exists(nested));
    }

    [Fact]
    public void 日本語のメモがそのまま保存される()
    {
        var store = new ReviewStore(FilePath);
        store.Set("AAA-001", new ReviewEntry { Status = ReviewStatus.Done, Memo = "確認済み（一次情報）" });
        store.Save();

        var json = File.ReadAllText(FilePath);
        Assert.Contains("確認済み（一次情報）", json);
    }
}
