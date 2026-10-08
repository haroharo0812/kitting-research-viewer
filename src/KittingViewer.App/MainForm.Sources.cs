using System.Drawing;
using KittingViewer.App.Controls;
using KittingViewer.Core;

namespace KittingViewer.App;

/// <summary>③ 出典一覧タブ。51 件の一次情報と、その出典を使っているパラメータを見る。</summary>
internal sealed partial class MainForm
{
    private sealed class SourceRow
    {
        public required SourceItem Source { get; init; }
        public required RevisionStore Revisions { get; init; }
        public string Id => Source.Id;
        public string Title => Source.Title;

        /// <summary>⑦で反映した更新日があればそれを出す。</summary>
        public string Updated => Revisions.UpdatedOf(Source);

        public string Original => Revisions.GetSource(Source.Id) is null ? string.Empty : Source.Updated;
        public string How => Source.How;
        public string Url => Source.Url;
        public int Used { get; init; }
    }

    private DataGridView _sourceGrid = null!;
    private TextBox _sourceKeyword = null!;
    private TextBox _sourceDetail = null!;
    private TextBox _sourceUrlBox = null!;
    private ListBox _sourceParams = null!;
    private Label _sourceCount = null!;
    private List<SourceRow> _sourceRows = [];

    private void BuildSourcesTab(TabPage page)
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 34 };
        _sourceKeyword = new TextBox
        {
            Left = 56,
            Top = 4,
            Width = 420,
            PlaceholderText = "原題・URL・参照箇所を検索",
        };
        _sourceKeyword.TextChanged += (_, _) => ReloadSourceGrid();

        var csv = new Button { Text = "CSV 出力", Left = 490, Top = 2, Width = 90 };
        csv.Click += (_, _) => ExportSourcesCsv();

        _sourceCount = new Label { Left = 592, Top = 8, Width = 260, ForeColor = BlockView.Accent };

        bar.Controls.AddRange([
            new Label { Text = "検索", Left = 4, Top = 8, Width = 48 },
            _sourceKeyword,
            csv,
            _sourceCount,
        ]);

        _sourceGrid = NewGrid();
        _sourceGrid.Columns.AddRange(
            Col("出典ID", nameof(SourceRow.Id), 66),
            Col("原題", nameof(SourceRow.Title), 380),
            Col("文書更新日", nameof(SourceRow.Updated), 150),
            Col("原本の更新日", nameof(SourceRow.Original), 130),
            Col("取得方法", nameof(SourceRow.How), 110),
            Col("被参照", nameof(SourceRow.Used), 62),
            Col("URL", nameof(SourceRow.Url), 420, DataGridViewAutoSizeColumnMode.Fill));
        _sourceGrid.SelectionChanged += (_, _) => ShowSourceDetail(SelectedSource());
        _sourceGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0) OpenUrl(SelectedSource()?.Url);
        };

        var detail = BuildSourceDetail();

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterWidth = 6,
        };
        split.Panel1.Controls.Add(_sourceGrid);
        split.Panel2.Controls.Add(detail);

        page.Controls.Add(split);
        page.Controls.Add(bar);

        page.HandleCreated += (_, _) => BeginInvoke(() =>
        {
            split.SplitterDistance = Math.Max(240, (int)(split.Height * 0.55));
            split.Panel1MinSize = 180;
            split.Panel2MinSize = 220;
        });

        ReloadSourceGrid();
    }

    private Control BuildSourceDetail()
    {
        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };

        var right = new Panel { Dock = DockStyle.Right, Width = 420 };
        _sourceParams = new ListBox { Dock = DockStyle.Fill, Font = new Font("Yu Gothic UI", 9F) };
        _sourceParams.DoubleClick += (_, _) =>
        {
            if (_sourceParams.SelectedItem is string text)
            {
                GoToParam(text.Split('　')[0].Trim());
            }
        };
        right.Controls.Add(_sourceParams);
        right.Controls.Add(SectionLabel("この出典を根拠にしたパラメータ（ダブルクリックで移動）"));

        var left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 8, 0) };
        _sourceDetail = NewReadOnlyBox();
        _sourceDetail.Dock = DockStyle.Fill;

        _sourceUrlBox = NewReadOnlyBox(false);
        _sourceUrlBox.Dock = DockStyle.Top;
        _sourceUrlBox.Height = 24;
        _sourceUrlBox.ForeColor = BlockView.Accent2;

        var open = new Button { Text = "この URL をブラウザーで開く", Dock = DockStyle.Top, Height = 28 };
        open.Click += (_, _) => OpenUrl(SelectedSource()?.Url);

        left.Controls.Add(_sourceDetail);
        left.Controls.Add(open);
        left.Controls.Add(_sourceUrlBox);
        left.Controls.Add(SectionLabel("主な参照箇所"));

        host.Controls.Add(left);
        host.Controls.Add(right);
        return host;
    }

    private void ReloadSourceGrid()
    {
        var keyword = _sourceKeyword.Text.Trim();
        var usage = Stats.SourceUsage(_data).ToDictionary(x => x.Source.Id, x => x.Used, StringComparer.OrdinalIgnoreCase);

        _sourceRows = _data.Sources
            .Where(s => Query.Matches(s.Haystack, keyword))
            .Select(s => new SourceRow
            {
                Source = s,
                Revisions = _revisions,
                Used = usage.TryGetValue(s.Id, out var n) ? n : 0,
            })
            .ToList();

        _sourceGrid.DataSource = null;
        _sourceGrid.DataSource = _sourceRows;
        _sourceCount.Text = $"{_sourceRows.Count} 件 / 全 {_data.Sources.Count} 件";

        if (_sourceGrid.Rows.Count > 0) _sourceGrid.Rows[0].Selected = true;
        ShowSourceDetail(SelectedSource());
    }

    private SourceItem? SelectedSource() =>
        _sourceGrid?.CurrentRow?.DataBoundItem is SourceRow row ? row.Source : null;

    private void SelectSource(string sourceId)
    {
        var index = _sourceRows.FindIndex(r => string.Equals(r.Id, sourceId, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            _sourceKeyword.Text = string.Empty;
            index = _sourceRows.FindIndex(r => string.Equals(r.Id, sourceId, StringComparison.OrdinalIgnoreCase));
            if (index < 0) return;
        }

        _sourceGrid.ClearSelection();
        _sourceGrid.Rows[index].Selected = true;
        _sourceGrid.CurrentCell = _sourceGrid.Rows[index].Cells[nameof(SourceRow.Title)];
        _sourceGrid.FirstDisplayedScrollingRowIndex = Math.Max(0, index - 3);
        ShowSourceDetail(_sourceRows[index].Source);
    }

    private void ShowSourceDetail(SourceItem? source)
    {
        if (source is null)
        {
            _sourceDetail.Text = string.Empty;
            _sourceUrlBox.Text = string.Empty;
            _sourceParams.Items.Clear();
            return;
        }

        var revised = _revisions.GetSource(source.Id);
        _sourceUrlBox.Text = source.Url;
        _sourceDetail.Text = string.Join(Environment.NewLine + Environment.NewLine, new[]
        {
            $"{source.Id}　{source.Title}",
            revised is null
                ? $"文書更新日: {source.Updated}　／　取得方法: {source.How}"
                : $"文書更新日: {revised.Updated}（原本: {source.Updated}／{revised.UpdatedAt:yyyy-MM-dd HH:mm} に⑦で反映）" +
                  $"　／　取得方法: {source.How}",
            source.Reference,
        });

        _sourceParams.Items.Clear();
        foreach (var p in _data.Params.Where(p => p.SourceIds.Contains(source.Id, StringComparer.OrdinalIgnoreCase)))
        {
            _sourceParams.Items.Add($"{p.Id}　{p.Name}");
        }
    }
}
