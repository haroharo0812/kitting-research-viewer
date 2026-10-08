using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KittingViewer.Core;

/// <summary>確認状況の区分。</summary>
public static class ReviewStatus
{
    public const string NotStarted = "未着手";
    public const string InProgress = "確認中";
    public const string Done = "確認済";
    public const string NotApplicable = "対象外";

    public static readonly string[] All = [NotStarted, InProgress, Done, NotApplicable];
}

/// <summary>1 パラメータの確認記録。</summary>
public sealed class ReviewEntry
{
    public string Status { get; set; } = ReviewStatus.NotStarted;
    public string Memo { get; set; } = string.Empty;
    public string Reviewer { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }

    public ReviewEntry Clone() => new()
    {
        Status = Status,
        Memo = Memo,
        Reviewer = Reviewer,
        UpdatedAt = UpdatedAt,
    };

    public bool IsEmpty =>
        Status == ReviewStatus.NotStarted && string.IsNullOrWhiteSpace(Memo) && string.IsNullOrWhiteSpace(Reviewer);
}

/// <summary>
/// 確認状況の保存先。既定は %APPDATA%\KittingViewer\review.json。
/// 調査結果そのものは読み取り専用なので、利用者の入力だけをここに持つ。
/// </summary>
public sealed class ReviewStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly Dictionary<string, ReviewEntry> _entries = new(StringComparer.OrdinalIgnoreCase);

    public ReviewStore(string path)
    {
        Path = path;
    }

    public string Path { get; }

    public static string DefaultPath() => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "KittingViewer",
        "review.json");

    public int Count => _entries.Count;

    public IReadOnlyDictionary<string, ReviewEntry> Entries => _entries;

    public void Load()
    {
        _entries.Clear();
        if (!File.Exists(Path)) return;

        var json = File.ReadAllText(Path, Encoding.UTF8);
        if (string.IsNullOrWhiteSpace(json)) return;

        var loaded = JsonSerializer.Deserialize<Dictionary<string, ReviewEntry>>(json, Options);
        if (loaded is null) return;
        foreach (var (key, value) in loaded)
        {
            if (value is not null) _entries[key] = value;
        }
    }

    public void Save()
    {
        var dir = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(Path, JsonSerializer.Serialize(_entries, Options), new UTF8Encoding(false));
    }

    public ReviewEntry Get(string paramId) =>
        _entries.TryGetValue(paramId, out var e) ? e.Clone() : new ReviewEntry();

    public string StatusOf(string paramId) =>
        _entries.TryGetValue(paramId, out var e) ? e.Status : ReviewStatus.NotStarted;

    /// <summary>記録を更新する。既定値だけの記録は保存しない（ファイルを膨らませない）。</summary>
    public void Set(string paramId, ReviewEntry entry)
    {
        if (string.IsNullOrWhiteSpace(paramId)) return;

        if (entry.IsEmpty)
        {
            _entries.Remove(paramId);
            return;
        }

        entry.UpdatedAt = DateTime.Now;
        _entries[paramId] = entry;
    }

    public void Clear() => _entries.Clear();

    /// <summary>状況ごとの件数。母数は渡したパラメータの全件。</summary>
    public IReadOnlyDictionary<string, int> Progress(IEnumerable<ParamItem> all)
    {
        var counts = ReviewStatus.All.ToDictionary(s => s, _ => 0);
        foreach (var p in all)
        {
            var status = StatusOf(p.Id);
            if (!counts.ContainsKey(status)) counts[status] = 0;
            counts[status]++;
        }

        return counts;
    }
}
