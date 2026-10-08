using System.Text;

namespace KittingViewer.Core;

/// <summary>一覧の書き出し。Excel でそのまま開けるよう UTF-8 BOM 付き CSV にする。</summary>
public static class Exporter
{
    public static string ParamsToCsv(
        IEnumerable<ParamItem> rows,
        ResearchData data,
        ReviewStore? review = null,
        RevisionStore? revisions = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', new[]
        {
            "No", "区分", "区分名", "パラメータID", "パラメータ", "既定値", "設定可能範囲・上限",
            "単位", "適用スコープ", "区分フラグ", "出典ID", "出典URL", "確認状況", "確認メモ", "確認者", "確認日時",
            "更新後の既定値", "更新後の設定可能範囲・上限", "更新後の単位", "更新理由", "更新日時",
        }.Select(Escape)));

        foreach (var p in rows)
        {
            var entry = review?.Get(p.Id) ?? new ReviewEntry();
            var url = p.SourceIds.Count > 0 ? data.FindSource(p.SourceIds[0])?.Url ?? string.Empty : string.Empty;
            var revision = revisions?.GetParam(p.Id);
            sb.AppendLine(string.Join(',', new[]
            {
                p.No.ToString(),
                p.Group,
                p.GroupName,
                p.Id,
                p.Name,
                p.Default,
                p.Range,
                p.Unit,
                p.Scope,
                p.FlagText,
                p.SourceText,
                url,
                entry.Status,
                entry.Memo,
                entry.Reviewer,
                entry.UpdatedAt?.ToString("yyyy-MM-dd HH:mm") ?? string.Empty,
                revision?.Default ?? string.Empty,
                revision?.Range ?? string.Empty,
                revision?.Unit ?? string.Empty,
                revision?.Reason ?? string.Empty,
                revision?.UpdatedAt.ToString("yyyy-MM-dd HH:mm") ?? string.Empty,
            }.Select(Escape)));
        }

        return sb.ToString();
    }

    public static string SourcesToCsv(IEnumerable<SourceItem> rows, RevisionStore? revisions = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', new[]
        {
            "出典ID", "原題", "文書更新日", "取得方法", "URL", "主な参照箇所", "更新後の文書更新日",
        }.Select(Escape)));

        foreach (var s in rows)
        {
            sb.AppendLine(string.Join(',', new[]
            {
                s.Id, s.Title, s.Updated, s.How, s.Url, s.Reference,
                revisions?.GetSource(s.Id)?.Updated ?? string.Empty,
            }.Select(Escape)));
        }

        return sb.ToString();
    }

    /// <summary>⑦ 最新仕様の取込：出典ごとの取込結果。</summary>
    public static string SourceStatusToCsv(IEnumerable<SourceStatus> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', new[]
        {
            "出典ID", "原題", "判定", "記録の文書更新日", "取得した文書更新日", "取得日時",
            "HTTP", "本文の文字数", "本文ハッシュ", "要確認パラメータ数", "エラー", "URL",
        }.Select(Escape)));

        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(',', new[]
            {
                r.Id,
                r.Source.Title,
                r.Verdict,
                r.RecordedUpdated,
                r.FetchedUpdated,
                r.Fetch?.FetchedAt.ToString("yyyy-MM-dd HH:mm") ?? string.Empty,
                r.Fetch?.Status.ToString() ?? string.Empty,
                r.Fetch?.TextLength.ToString() ?? string.Empty,
                r.Fetch?.Hash ?? string.Empty,
                r.BrokenParams.ToString(),
                r.Fetch?.Error ?? string.Empty,
                r.Source.Url,
            }.Select(Escape)));
        }

        return sb.ToString();
    }

    /// <summary>⑦ 最新仕様の取込：パラメータごとの照合結果。</summary>
    public static string ParamChecksToCsv(IEnumerable<ParamCheck> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', new[]
        {
            "パラメータID", "区分", "パラメータ", "照合した値", "判定", "一致した語数", "照合語",
            "出典", "更新済", "本文の該当箇所",
        }.Select(Escape)));

        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(',', new[]
            {
                r.Param.Id,
                r.Param.Group,
                r.Param.Name,
                r.Value,
                r.Kind,
                r.Result.Score,
                r.Result.Tokens,
                r.SourceId,
                r.Revised ? "更新済" : string.Empty,
                r.Result.Excerpt,
            }.Select(Escape)));
        }

        return sb.ToString();
    }

    public static string HitsToCsv(IEnumerable<SearchHit> hits)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', new[] { "種別", "場所", "該当箇所" }.Select(Escape)));
        foreach (var h in hits)
        {
            sb.AppendLine(string.Join(',', new[] { h.Kind, h.Location, h.Text }.Select(Escape)));
        }

        return sb.ToString();
    }

    /// <summary>章の本文をテキストへ。印刷や引用のための書き出し。</summary>
    public static string ChapterToText(Chapter chapter)
    {
        var sb = new StringBuilder();
        sb.AppendLine(chapter.Title);
        sb.AppendLine(new string('=', 40));
        foreach (var block in chapter.Blocks)
        {
            switch (block.Kind)
            {
                case "h3":
                    sb.AppendLine();
                    sb.AppendLine("■ " + block.Text);
                    break;
                case "h4":
                    sb.AppendLine();
                    sb.AppendLine("・" + block.Text);
                    break;
                case "p":
                    sb.AppendLine(block.Text);
                    break;
                case "tagline":
                    sb.AppendLine("（" + block.Text + "）");
                    break;
                case "list":
                    var n = 1;
                    foreach (var item in block.Items ?? [])
                    {
                        sb.AppendLine(block.Ordered ? $"  {n++}. {Run.Join(item)}" : $"  - {Run.Join(item)}");
                    }

                    break;
                case "table":
                    foreach (var row in (block.Head ?? []).Concat(block.Rows ?? []))
                    {
                        sb.AppendLine("  | " + string.Join(" | ", row.Select(c => Run.Plain(c.Runs))));
                    }

                    break;
                case "note":
                case "warn":
                    sb.AppendLine();
                    sb.AppendLine(block.Kind == "warn" ? "【注意】" : "【補足】");
                    foreach (var inner in block.Blocks ?? [])
                    {
                        foreach (var line in Query.BlockTexts(inner)) sb.AppendLine("  " + line);
                    }

                    break;
            }
        }

        return sb.ToString();
    }

    public static void WriteCsv(string path, string csv)
    {
        File.WriteAllText(path, csv, new UTF8Encoding(true));
    }

    private static string Escape(string? value)
    {
        // 改行は CSV の 1 セルに収めるため空白へ。CRLF は 2 個の空白にしない。
        var v = (value ?? string.Empty).Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
        return v.Contains(',') || v.Contains('"') ? '"' + v.Replace("\"", "\"\"") + '"' : v;
    }
}
