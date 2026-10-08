using System.Drawing;
using KittingViewer.App.Controls;
using KittingViewer.Core;

namespace KittingViewer.App;

/// <summary>⑥ 確認状況タブ。要確認パラメータの片付き具合と、入力済みの記録を一覧で見る。</summary>
internal sealed partial class MainForm
{
    private sealed class ReviewRow
    {
        public required ParamItem Param { get; init; }
        public string Id => Param.Id;
        public string Group => Param.Group;
        public string Name => Param.Name;
        public string Flags => Param.FlagText;
        public string Status { get; init; } = ReviewStatus.NotStarted;
        public string Memo { get; init; } = string.Empty;
        public string Reviewer { get; init; } = string.Empty;
        public string Updated { get; init; } = string.Empty;
    }

    private DataGridView _reviewGrid = null!;
    private BarChart _reviewChart = null!;
    private Label _reviewSummary = null!;
    private CheckBox _reviewFlaggedOnly = null!;
    private List<ReviewRow> _reviewRows = [];

    private void BuildReviewTab(TabPage page)
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 34 };

        _reviewFlaggedOnly = new CheckBox
        {
            Text = "要確認（フラグ付き）のパラメータだけ表示",
            Left = 4,
            Top = 6,
            Width = 300,
            Checked = true,
        };
        _reviewFlaggedOnly.CheckedChanged += (_, _) => ReloadReviewTab();

        var csv = new Button { Text = "確認状況を CSV 出力", Left = 316, Top = 3, Width = 150 };
        csv.Click += (_, _) => ExportReviewCsv();

        var save = new Button { Text = "確認状況を保存", Left = 476, Top = 3, Width = 130 };
        save.Click += (_, _) => SaveReview();

        _reviewSummary = new Label
        {
            Left = 620,
            Top = 8,
            Width = 520,
            ForeColor = BlockView.Accent,
            Font = new Font("Yu Gothic UI", 9F, FontStyle.Bold),
        };

        bar.Controls.AddRange([_reviewFlaggedOnly, csv, save, _reviewSummary]);

        _reviewChart = new BarChart
        {
            Dock = DockStyle.Top,
            LabelWidth = 150,
            Title = "確認状況の内訳（要確認パラメータ）",
        };

        _reviewGrid = NewGrid();
        _reviewGrid.Columns.AddRange(
            Col("パラメータID", nameof(ReviewRow.Id), 100),
            Col("区分", nameof(ReviewRow.Group), 54),
            Col("パラメータ", nameof(ReviewRow.Name), 280),
            Col("フラグ", nameof(ReviewRow.Flags), 110),
            Col("確認状況", nameof(ReviewRow.Status), 80),
            Col("メモ", nameof(ReviewRow.Memo), 420, DataGridViewAutoSizeColumnMode.Fill, wrap: true),
            Col("確認者", nameof(ReviewRow.Reviewer), 90),
            Col("最終更新", nameof(ReviewRow.Updated), 120));
        _reviewGrid.RowTemplate.Height = 30;
        _reviewGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _reviewGrid.CurrentRow?.DataBoundItem is ReviewRow row)
            {
                GoToParam(row.Id);
            }
        };
        _reviewGrid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _reviewRows.Count) return;
            var row = _reviewRows[e.RowIndex];
            if (_reviewGrid.Columns[e.ColumnIndex].DataPropertyName != nameof(ReviewRow.Status)) return;

            e.CellStyle!.ForeColor = row.Status switch
            {
                ReviewStatus.Done => Color.FromArgb(0x1F, 0x6B, 0x3B),
                ReviewStatus.InProgress => Color.FromArgb(0x7A, 0x5A, 0x12),
                ReviewStatus.NotApplicable => Color.Gray,
                _ => Color.Black,
            };
        };

        var hint = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 22,
            ForeColor = Color.FromArgb(0x44, 0x55, 0x6A),
            Text = "行をダブルクリックすると②パラメータ一覧へ移動します。記録は " +
                   "％APPDATA％\\KittingViewer\\review.json に保存されます。",
        };

        page.Controls.Add(_reviewGrid);
        page.Controls.Add(hint);
        page.Controls.Add(_reviewChart);
        page.Controls.Add(bar);

        ReloadReviewTab();
    }

    private void ReloadReviewTab()
    {
        if (_reviewGrid is null) return;

        var target = _reviewFlaggedOnly.Checked
            ? _data.Params.Where(p => p.Flags.Count > 0)
            : _data.Params.Where(p => p.Flags.Count > 0 || !_review.Get(p.Id).IsEmpty);

        _reviewRows = target
            .Select(p =>
            {
                var entry = _review.Get(p.Id);
                return new ReviewRow
                {
                    Param = p,
                    Status = entry.Status,
                    Memo = entry.Memo,
                    Reviewer = entry.Reviewer,
                    Updated = entry.UpdatedAt?.ToString("yyyy-MM-dd HH:mm") ?? string.Empty,
                };
            })
            .OrderBy(r => r.Status == ReviewStatus.Done ? 1 : 0)
            .ThenBy(r => r.Id, StringComparer.Ordinal)
            .ToList();

        _reviewGrid.DataSource = null;
        _reviewGrid.DataSource = _reviewRows;

        var flagged = _data.Params.Where(p => p.Flags.Count > 0).ToList();
        var progress = _review.Progress(flagged);
        _reviewChart.SetItems(ReviewStatus.All.Select(status => new BarItem(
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

        var done = progress.TryGetValue(ReviewStatus.Done, out var d) ? d : 0;
        var rate = flagged.Count == 0 ? 0 : done * 100.0 / flagged.Count;
        _reviewSummary.Text = $"要確認 {flagged.Count} 件中 確認済 {done} 件（{rate:0.0}%）／入力済みの記録 {_review.Count} 件";
    }
}
