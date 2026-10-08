using System.Drawing;
using KittingViewer.App.Controls;
using KittingViewer.Core;

namespace KittingViewer.App;

/// <summary>⑤ サマリタブ。区分別の件数、旗立ての数、出典の使われ方、文書情報をまとめて見る。</summary>
internal sealed partial class MainForm
{
    private BarChart _groupChart = null!;
    private BarChart _flagChart = null!;
    private BarChart _progressChart = null!;
    private BarChart _sourceChart = null!;
    private DataGridView _consistencyGrid = null!;
    private TextBox _metaBox = null!;

    private sealed class ConsistencyRow
    {
        public required string Code { get; init; }
        public required string Name { get; init; }
        public int Declared { get; init; }
        public int Actual { get; init; }
        public string Result { get; init; } = string.Empty;
    }

    private void BuildSummaryTab(TabPage page)
    {
        var left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 8, 0), AutoScroll = true };
        var right = new Panel { Dock = DockStyle.Right, Width = 520, AutoScroll = true };

        // ---- 左：区分別の件数 ----
        _groupChart = new BarChart
        {
            Dock = DockStyle.Top,
            LabelWidth = 210,
            Title = "区分別のパラメータ件数",
        };

        _consistencyGrid = NewGrid();
        _consistencyGrid.Dock = DockStyle.Fill;
        _consistencyGrid.Columns.AddRange(
            Col("区分", nameof(ConsistencyRow.Code), 60),
            Col("区分名", nameof(ConsistencyRow.Name), 240, DataGridViewAutoSizeColumnMode.Fill),
            Col("見出しの件数", nameof(ConsistencyRow.Declared), 100),
            Col("実データ件数", nameof(ConsistencyRow.Actual), 100),
            Col("照合", nameof(ConsistencyRow.Result), 70));

        left.Controls.Add(_consistencyGrid);
        left.Controls.Add(SectionLabel("区分見出しの件数と実データの照合"));
        left.Controls.Add(_groupChart);

        // ---- 右：旗立て・確認状況・出典・文書情報 ----
        // 合計の補足は棒の右に書くと枠外に切れるので見出しへ入れる
        _flagChart = new BarChart { Dock = DockStyle.Top, LabelWidth = 130, Title = "確認が要るパラメータ（フラグ別）" };
        _progressChart = new BarChart { Dock = DockStyle.Top, LabelWidth = 130 };
        _sourceChart = new BarChart { Dock = DockStyle.Top, LabelWidth = 300, Title = "よく使った出典（被参照 上位 12 件）" };

        _metaBox = NewReadOnlyBox();
        _metaBox.Dock = DockStyle.Fill;
        _metaBox.Font = new Font("Yu Gothic UI", 9F);

        right.Controls.Add(_metaBox);
        right.Controls.Add(SectionLabel("文書情報"));
        right.Controls.Add(_sourceChart);
        right.Controls.Add(_progressChart);
        right.Controls.Add(_flagChart);

        page.Controls.Add(left);
        page.Controls.Add(right);

        LoadSummary();
    }

    private void LoadSummary()
    {
        var groups = Stats.GroupCounts(_data);

        _groupChart.SetItems(groups.Select(g => new BarItem(
            $"{g.Code}｜{g.Name}",
            g.Actual,
            g.Consistent ? null : $"（見出しは {g.Declared}）",
            g.Consistent ? BlockView.Accent2 : Color.FromArgb(0xC0, 0x50, 0x4D))));

        _consistencyGrid.DataSource = groups
            .Select(g => new ConsistencyRow
            {
                Code = g.Code,
                Name = g.Name,
                Declared = g.Declared,
                Actual = g.Actual,
                Result = g.Consistent ? "一致" : "不一致",
            })
            .ToList();

        var flags = Stats.FlagCounts(_data);
        var flagItems = flags.Select(f => new BarItem(f.Flag, f.Count, null, f.Flag switch
        {
            "非サポート" => Color.FromArgb(0xC0, 0x50, 0x4D),
            "未確認" => Color.FromArgb(0xD9, 0xA1, 0x2C),
            _ => Color.FromArgb(0x7F, 0x7F, 0x7F),
        })).ToList();
        var flagged = Stats.FlaggedParamCount(_data);
        flagItems.Add(new BarItem("フラグ付き合計", flagged, null, BlockView.Accent));
        _flagChart.Title = $"確認が要るパラメータ（フラグ別／全 {_data.Params.Count} 件中 {flagged} 件）";
        _flagChart.SetItems(flagItems);

        // 件数の桁が違うのでフラグとは別のグラフにする（同じ軸だと母数に潰される）
        var progress = _review.Progress(_data.Params);
        _progressChart.Title = $"確認状況（全 {_data.Params.Count} 件の内訳）";
        _progressChart.SetItems(ReviewStatus.All.Select(status => new BarItem(
            status,
            progress.TryGetValue(status, out var n) ? n : 0,
            null,
            status switch
            {
                ReviewStatus.Done => Color.FromArgb(0x2E, 0x7D, 0x32),
                ReviewStatus.InProgress => Color.FromArgb(0xD9, 0xA1, 0x2C),
                ReviewStatus.NotApplicable => Color.Gray,
                _ => Color.FromArgb(0xB0, 0xBE, 0xCE),
            })));

        _sourceChart.SetItems(Stats.SourceUsage(_data)
            .Take(12)
            .Select(x => new BarItem($"{x.Source.Id}　{Shorten(x.Source.Title, 34)}", x.Used)));

        var lines = new List<string> { _data.Title, string.Empty };
        lines.AddRange(_data.Documents.Select(d => $"{d.Name}（{d.No}）… {d.Detail}"));
        lines.Add(string.Empty);
        lines.AddRange(RefreshSummaryLines());
        lines.Add(string.Empty);
        lines.AddRange(_data.Meta.Select(m => $"■ {m.Key}{Environment.NewLine}{m.Value}{Environment.NewLine}"));
        lines.Add($"■ 章ごとの分量");
        lines.AddRange(Stats.ChapterSizes(_data)
            .Select(x => $"　第{x.Chapter.No}章 {x.Chapter.ShortTitle}… ブロック {x.Blocks} 個／表 {x.Tables} 個"));

        _metaBox.Text = string.Join(Environment.NewLine, lines);
    }

    /// <summary>⑦ 最新仕様の取込の結果を文書情報の欄にも出す。</summary>
    private IEnumerable<string> RefreshSummaryLines()
    {
        var state = _refreshStore.State;
        yield return "■ 最新仕様の取込（⑦）";

        if (state.LastRun is null)
        {
            yield return "　未実行（⑦タブから Microsoft Learn へ取りに行きます）";
        }
        else
        {
            var verdicts = RefreshReport.VerdictCounts(_sourceStatuses);
            var matches = RefreshReport.MatchCounts(_checks);
            yield return $"　最終取込 {state.LastRun:yyyy-MM-dd HH:mm}（成功 {state.Ok} 件／失敗 {state.Failed} 件）";
            yield return $"　出典の判定: 変更なし {verdicts[SourceVerdict.Same]}／ページ更新あり {verdicts[SourceVerdict.Updated]}" +
                         $"／更新日を反映済 {verdicts[SourceVerdict.Applied]}／取得失敗 {verdicts[SourceVerdict.Failed]}" +
                         $"／未取込 {verdicts[SourceVerdict.NotFetched]}";
            yield return $"　値の照合: 一致 {matches[MatchKind.Match]}／一部一致 {matches[MatchKind.Partial]}" +
                         $"／見当たらない {matches[MatchKind.Missing]}／照合不能 {matches[MatchKind.Unchecked]}" +
                         $"／未取込 {matches[MatchKind.NotFetched]}";
        }

        yield return $"　反映した更新: パラメータ {_revisions.ParamCount} 件／出典の更新日 {_revisions.SourceCount} 件";
    }

    private static string Shorten(string text, int max) =>
        text.Length <= max ? text : text[..max] + "…";
}
