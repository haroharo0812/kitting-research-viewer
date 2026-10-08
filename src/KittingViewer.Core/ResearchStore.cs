using System.Text.Json;

namespace KittingViewer.Core;

/// <summary>research-data.json の読み込み。</summary>
public static class ResearchStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>既定のデータファイル名。</summary>
    public const string FileName = "research-data.json";

    /// <summary>実行ファイルの隣（Data フォルダー）から探す。</summary>
    public static string DefaultPath(string? baseDir = null)
    {
        var root = baseDir ?? AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(root, "Data", FileName),
            Path.Combine(root, FileName),
        };
        return candidates.FirstOrDefault(File.Exists) ?? candidates[0];
    }

    public static ResearchData Load(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"調査結果データが見つかりません: {path}", path);
        }

        using var stream = File.OpenRead(path);
        var data = JsonSerializer.Deserialize<ResearchData>(stream, Options)
                   ?? throw new InvalidDataException($"調査結果データを読み取れません: {path}");
        Validate(data);
        return data;
    }

    public static ResearchData LoadFromJson(string json)
    {
        var data = JsonSerializer.Deserialize<ResearchData>(json, Options)
                   ?? throw new InvalidDataException("調査結果データを読み取れません。");
        Validate(data);
        return data;
    }

    private static void Validate(ResearchData data)
    {
        if (data.Chapters.Count == 0 || data.Params.Count == 0 || data.Sources.Count == 0)
        {
            throw new InvalidDataException(
                $"調査結果データが不完全です（章 {data.Chapters.Count} / パラメータ {data.Params.Count} / 出典 {data.Sources.Count}）。");
        }
    }
}
