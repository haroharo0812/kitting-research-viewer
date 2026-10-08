using System.Drawing;
using KittingViewer.App.Controls;
using KittingViewer.Core;

namespace KittingViewer.App;

/// <summary>④ 横断検索タブ。技術仕様書・パラメータ・出典をまとめて探し、該当箇所へ飛ぶ。</summary>
internal sealed partial class MainForm
{
    private sealed class HitRow
    {
        public required SearchHit Hit { get; init; }
        public string Kind => Hit.Kind;
        public string Location => Hit.Location;
        public string Text => Hit.Text;
    }

    private TextBox _searchBox = null!;
    private DataGridView _searchGrid = null!;
    private Label _searchCount = null!;
    private CheckedListBox _searchKinds = null!;
    private List<HitRow> _hits = [];

    private void BuildSearchTab(TabPage page)
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 40 };

        _searchBox = new TextBox
        {
            Left = 4,
            Top = 6,
            Width = 520,
            Font = new Font("Yu Gothic UI", 11F),
            PlaceholderText = "調べたい語（例: Sysprep 1001／TPM／MDT／180 日）",
        };
        _searchBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                RunSearch();
            }
        };

        var run = new Button { Text = "検索（Enter）", Left = 532, Top = 5, Width = 110, Height = 26 };
        run.Click += (_, _) => RunSearch();

        var csv = new Button { Text = "結果を CSV 出力", Left = 652, Top = 5, Width = 120, Height = 26 };
        csv.Click += (_, _) =>
        {
            if (_hits.Count == 0)
            {
                MessageBox.Show(this, "検索結果がありません。", "CSV 出力", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var path = AskSavePath($"横断検索_{DateTime.Now:yyyyMMdd_HHmm}.csv");
            if (path is null) return;
            Exporter.WriteCsv(path, Exporter.HitsToCsv(_hits.Select(h => h.Hit)));
            Notify($"{_hits.Count} 件を書き出しました。", path);
        };

        _searchCount = new Label
        {
            Left = 784,
            Top = 10,
            Width = 360,
            ForeColor = BlockView.Accent,
            Font = new Font("Yu Gothic UI", 9F, FontStyle.Bold),
        };

        bar.Controls.AddRange([_searchBox, run, csv, _searchCount]);

        _searchKinds = new CheckedListBox
        {
            Dock = DockStyle.Left,
            Width = 150,
            CheckOnClick = true,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Yu Gothic UI", 9F),
        };
        _searchKinds.Items.Add("技術仕様書", true);
        _searchKinds.Items.Add("パラメータ", true);
        _searchKinds.Items.Add("出典", true);
        _searchKinds.ItemCheck += (_, _) => BeginInvoke(RunSearch);

        _searchGrid = NewGrid();
        _searchGrid.Columns.AddRange(
            Col("種別", nameof(HitRow.Kind), 90),
            Col("場所", nameof(HitRow.Location), 300),
            Col("該当箇所", nameof(HitRow.Text), 700, DataGridViewAutoSizeColumnMode.Fill, wrap: true));
        _searchGrid.RowTemplate.Height = 38;
        _searchGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0) JumpToHit();
        };
        _searchGrid.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                JumpToHit();
            }
        };

        var jump = new Button { Text = "この結果へ移動（ダブルクリック／Enter）", Dock = DockStyle.Bottom, Height = 30 };
        jump.Click += (_, _) => JumpToHit();

        var kindsPanel = new Panel { Dock = DockStyle.Left, Width = 150 };
        kindsPanel.Controls.Add(_searchKinds);
        kindsPanel.Controls.Add(SectionLabel("対象"));

        var gridPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 0, 0) };
        gridPanel.Controls.Add(_searchGrid);
        gridPanel.Controls.Add(jump);

        page.Controls.Add(gridPanel);
        page.Controls.Add(kindsPanel);
        page.Controls.Add(bar);
    }

    private void RunSearch()
    {
        var keyword = _searchBox.Text.Trim();
        var kinds = _searchKinds.CheckedItems.Cast<string>().ToHashSet(StringComparer.Ordinal);

        var hits = Query.SearchAll(_data, keyword)
            .Where(h => kinds.Contains(h.Kind))
            .Select(h => new HitRow { Hit = h })
            .ToList();

        _hits = hits;
        _searchGrid.DataSource = null;
        _searchGrid.DataSource = _hits;

        if (string.IsNullOrWhiteSpace(keyword))
        {
            _searchCount.Text = "検索語を入れて Enter";
        }
        else
        {
            var spec = hits.Count(h => h.Kind == "技術仕様書");
            var prm = hits.Count(h => h.Kind == "パラメータ");
            var src = hits.Count(h => h.Kind == "出典");
            _searchCount.Text = $"{hits.Count} 件（仕様書 {spec}／パラメータ {prm}／出典 {src}）";
        }

        if (_searchGrid.Rows.Count > 0) _searchGrid.Rows[0].Selected = true;
    }

    private void JumpToHit()
    {
        if (_searchGrid.CurrentRow?.DataBoundItem is not HitRow row) return;

        var hit = row.Hit;
        var keyword = _searchBox.Text.Trim();

        if (hit.ParamId is not null)
        {
            GoToParam(hit.ParamId);
        }
        else if (hit.SourceId is not null)
        {
            GoToSource(hit.SourceId);
        }
        else if (hit.ChapterNo > 0)
        {
            GoToChapter(hit.ChapterNo, keyword);
        }
    }
}
