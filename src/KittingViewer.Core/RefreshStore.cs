using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KittingViewer.Core;

/// <summary>出典 1 件分の取込結果。</summary>
public sealed class SourceFetch
{
    public string SourceId { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public int Status { get; set; }
    public string? Error { get; set; }
    public DateTime FetchedAt { get; set; }
    public string? MsDate { get; set; }
    public string? UpdatedAt { get; set; }
    public string Hash { get; set; } = string.Empty;
    public int TextLength { get; set; }

    public bool Ok => Status == 200 && Error is null && TextLength > 0;

    /// <summary>取得した日付を、出典一覧と同じ書き方にそろえたもの。</summary>
    public string FetchedUpdated => SourceDate.Format(MsDate, UpdatedAt);
}

/// <summary>取込 1 回分の記録。</summary>
public sealed class FetchState
{
    public DateTime? LastRun { get; set; }
    public int Ok { get; set; }
    public int Failed { get; set; }
    public List<SourceFetch> Sources { get; set; } = new();

    public SourceFetch? Find(string sourceId) =>
        Sources.FirstOrDefault(s => string.Equals(s.SourceId, sourceId, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// 取込結果の保存先。%APPDATA%\KittingViewer\fetch-state.json と pages\{出典ID}.txt。
/// 取ったページ本文をそのまま置いておき、通信せずに照合と抜粋ができるようにする。
/// </summary>
public sealed class RefreshStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public RefreshStore(string path)
    {
        Path = path;
        PagesDir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path) ?? ".", "pages");
    }

    public string Path { get; }

    public string PagesDir { get; }

    public FetchState State { get; private set; } = new();

    public static string DefaultPath() => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "KittingViewer",
        "fetch-state.json");

    public void Load()
    {
        State = new FetchState();
        if (!File.Exists(Path)) return;

        var json = File.ReadAllText(Path, Encoding.UTF8);
        if (string.IsNullOrWhiteSpace(json)) return;

        State = JsonSerializer.Deserialize<FetchState>(json, Options) ?? new FetchState();
    }

    public void Save()
    {
        var dir = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(Path, JsonSerializer.Serialize(State, Options), new UTF8Encoding(false));
    }

    public void SavePage(string sourceId, string text)
    {
        Directory.CreateDirectory(PagesDir);
        File.WriteAllText(PagePath(sourceId), text, new UTF8Encoding(false));
    }

    /// <summary>取り込んだページ本文。未取込なら null。</summary>
    public string? PageText(string sourceId)
    {
        var path = PagePath(sourceId);
        return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
    }

    public void Clear()
    {
        State = new FetchState();
        if (File.Exists(Path)) File.Delete(Path);
        if (Directory.Exists(PagesDir)) Directory.Delete(PagesDir, recursive: true);
    }

    public string PagePath(string sourceId) =>
        System.IO.Path.Combine(PagesDir, Safe(sourceId) + ".txt");

    public static string Hash(string text)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(bytes, 0, 8);
    }

    private static string Safe(string name) =>
        string.Concat(name.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
}

/// <summary>出典一覧の「文書更新日」の書き方をそろえる。</summary>
public static class SourceDate
{
    /// <summary>ms.date と updated_at を「2026-07-14 （更新 2026-07-21）」の形にする。</summary>
    public static string Format(string? msDate, string? updatedAt)
    {
        if (string.IsNullOrWhiteSpace(msDate)) return updatedAt ?? string.Empty;
        if (string.IsNullOrWhiteSpace(updatedAt) || updatedAt == msDate) return msDate;
        return $"{msDate} （更新 {updatedAt}）";
    }

    /// <summary>記録されている書き方と取得した書き方を、空白と括弧の違いを無視して比べる。</summary>
    public static bool Same(string? recorded, string? fetched)
    {
        static string Key(string? text) => new((text ?? string.Empty)
            .Where(char.IsAsciiDigit)
            .ToArray());

        return Key(recorded) == Key(fetched);
    }
}
