using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KittingViewer.Core;

/// <summary>パラメータ 1 件の更新（原本の値を置き換える）。</summary>
public sealed class ParamRevision
{
    public string Default { get; set; } = string.Empty;
    public string Range { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public string SourceId { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }

    public ParamRevision Clone() => new()
    {
        Default = Default,
        Range = Range,
        Unit = Unit,
        Reason = Reason,
        Evidence = Evidence,
        SourceId = SourceId,
        UpdatedAt = UpdatedAt,
    };
}

/// <summary>出典 1 件の更新（今のところ文書更新日だけ）。</summary>
public sealed class SourceRevision
{
    public string Updated { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}

/// <summary>更新の入れ物。JSON に残す形そのまま。</summary>
public sealed class RevisionSet
{
    public Dictionary<string, ParamRevision> Params { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, SourceRevision> Sources { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// 最新仕様の取込を受けて書き換えた値の保存先。既定は %APPDATA%\KittingViewer\revisions.json。
/// 原本（research-data.json）は書き換えず、上に重ねる形で持つ。
/// こうしておけば「原本の値」と「更新後の値」を並べて出せるうえ、いつでも原本へ戻せる。
/// </summary>
public sealed class RevisionStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private RevisionSet _set = new();

    public RevisionStore(string path)
    {
        Path = path;
    }

    public string Path { get; }

    public static string DefaultPath() => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "KittingViewer",
        "revisions.json");

    public int ParamCount => _set.Params.Count;

    public int SourceCount => _set.Sources.Count;

    public int Count => ParamCount + SourceCount;

    public IReadOnlyDictionary<string, ParamRevision> Params => _set.Params;

    public IReadOnlyDictionary<string, SourceRevision> Sources => _set.Sources;

    public void Load()
    {
        _set = new RevisionSet();
        if (!File.Exists(Path)) return;

        var json = File.ReadAllText(Path, Encoding.UTF8);
        if (string.IsNullOrWhiteSpace(json)) return;

        _set = JsonSerializer.Deserialize<RevisionSet>(json, Options) ?? new RevisionSet();
    }

    public void Save()
    {
        var dir = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(Path, JsonSerializer.Serialize(_set, Options), new UTF8Encoding(false));
    }

    public ParamRevision? GetParam(string paramId) =>
        _set.Params.TryGetValue(paramId, out var r) ? r.Clone() : null;

    public SourceRevision? GetSource(string sourceId) =>
        _set.Sources.TryGetValue(sourceId, out var r) ? r : null;

    /// <summary>パラメータの更新を記録する。原本と同じ値なら更新として持たない。</summary>
    public void SetParam(ParamItem original, ParamRevision revision)
    {
        if (string.IsNullOrWhiteSpace(original.Id)) return;

        var same = revision.Default.Trim() == original.Default.Trim()
                   && revision.Range.Trim() == original.Range.Trim()
                   && revision.Unit.Trim() == original.Unit.Trim();
        if (same)
        {
            _set.Params.Remove(original.Id);
            return;
        }

        revision.Default = revision.Default.Trim();
        revision.Range = revision.Range.Trim();
        revision.Unit = revision.Unit.Trim();
        revision.UpdatedAt = DateTime.Now;
        _set.Params[original.Id] = revision;
    }

    public void SetSourceUpdated(SourceItem original, string updated)
    {
        if (string.IsNullOrWhiteSpace(original.Id)) return;

        if (SourceDate.Same(original.Updated, updated) || string.IsNullOrWhiteSpace(updated))
        {
            _set.Sources.Remove(original.Id);
            return;
        }

        _set.Sources[original.Id] = new SourceRevision { Updated = updated.Trim(), UpdatedAt = DateTime.Now };
    }

    public bool RemoveParam(string paramId) => _set.Params.Remove(paramId);

    public bool RemoveSource(string sourceId) => _set.Sources.Remove(sourceId);

    public void Clear() => _set = new RevisionSet();

    // ---------------- 更新を重ねた値 ----------------

    public bool IsRevised(ParamItem p) => _set.Params.ContainsKey(p.Id);

    public string DefaultOf(ParamItem p) => GetParam(p.Id)?.Default ?? p.Default;

    public string RangeOf(ParamItem p) => GetParam(p.Id)?.Range ?? p.Range;

    public string UnitOf(ParamItem p) => GetParam(p.Id)?.Unit ?? p.Unit;

    public string UpdatedOf(SourceItem s) => GetSource(s.Id)?.Updated ?? s.Updated;

    /// <summary>照合や検索に使う「更新後の値」をつないだ文字列。</summary>
    public string ValueTextOf(ParamItem p) => $"{DefaultOf(p)} {RangeOf(p)}";
}
