using System.Drawing;
using KittingViewer.App.Controls;
using KittingViewer.Core;

namespace KittingViewer.App;

/// <summary>② パラメータ一覧タブ。区分・フラグ・確認状況・キーワードで絞り、選んだ 1 件を下に詳しく出す。</summary>
internal sealed partial class MainForm
{
    /// <summary>グリッド表示用の 1 行。</summary>
    private sealed class ParamRow
    {
        public required ParamItem Source { get; init; }

        /// <summary>⑦で書き換えた値。なければ原本の値を出す。</summary>
        public required RevisionStore Revisions { get; init; }

        public int No => Source.No;
        public string Group => Source.Group;
        public string Id => Source.Id;
        public string Name => Source.Name;
        public string Default => Revisions.DefaultOf(Source);
        public string Range => Revisions.RangeOf(Source);
        public string Unit => Revisions.UnitOf(Source);
        public string Scope => Source.Scope;
        public string Flags => Source.FlagText;
        public string Sources => Source.SourceText;
        public string Revised => Revisions.IsRevised(Source) ? "更新" : string.Empty;
        public string Review { get; set; } = ReviewStatus.NotStarted;
    }

    private DataGridView _paramGrid = null!;
    private ComboBox _paramGroup = null!;
    private ComboBox _paramFlag = null!;
    private ComboBox _paramStatus = null!;
    private TextBox _paramKeyword = null!;
    private CheckBox _paramOnlyFlagged = null!;
    private Label _paramCount = null!;

    private TextBox _detailName = null!;
    private TextBox _detailDefault = null!;
    private TextBox _detailRange = null!;
    private TextBox _detailMeta = null!;
    private ComboBox _reviewStatusBox = null!;
    private TextBox _reviewMemo = null!;
    private TextBox _reviewer = null!;
    private Label _reviewUpdated = null!;
    private Button _sourceButton = null!;
    private ListBox _sourceList = null!;

    private List<ParamRow> _paramRows = [];
    private string _sortProperty = nameof(ParamRow.No);
    private bool _sortAscending = true;
    private bool _suppressReviewEvents;

    private void BuildParamsTab(TabPage page)
    {
        var filterBar = BuildParamFilterBar();

        _paramGrid = NewGrid();
        _paramGrid.Columns.AddRange(
            Col("No", nameof(ParamRow.No), 48),
            Col("区分", nameof(ParamRow.Group), 52),
            Col("パラメータID", nameof(ParamRow.Id), 96),
            Col("パラメータ", nameof(ParamRow.Name), 250),
            Col("既定値", nameof(ParamRow.Default), 110),
            Col("設定可能範囲・上限", nameof(ParamRow.Range), 420, DataGridViewAutoSizeColumnMode.Fill),
            Col("単位", nameof(ParamRow.Unit), 58),
            Col("適用スコープ", nameof(ParamRow.Scope), 96),
            Col("フラグ", nameof(ParamRow.Flags), 92),
            Col("出典", nameof(ParamRow.Sources), 84),
            Col("更新", nameof(ParamRow.Revised), 48),
            Col("確認状況", nameof(ParamRow.Review), 88));
        _paramGrid.SelectionChanged += (_, _) => ShowParamDetail(SelectedParam());
        _paramGrid.ColumnHeaderMouseClick += ParamGrid_ColumnHeaderMouseClick;
        _paramGrid.CellFormatting += ParamGrid_CellFormatting;
        _paramGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex < 0) return;
            var item = SelectedParam();
            if (item is not null && item.SourceIds.Count > 0) GoToSource(item.SourceIds[0]);
        };

        var detail = BuildParamDetail();

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterWidth = 6,
        };
        split.Panel1.Controls.Add(_paramGrid);
        split.Panel2.Controls.Add(detail);

        page.Controls.Add(split);
        page.Controls.Add(filterBar);

        page.HandleCreated += (_, _) => BeginInvoke(() =>
        {
            split.SplitterDistance = Math.Max(260, (int)(split.Height * 0.58));
            split.Panel1MinSize = 200;
            split.Panel2MinSize = 240;
        });

        ReloadParamGrid();
    }

    private Control BuildParamFilterBar()
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(0, 0, 0, 6) };

        _paramGroup = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300, Left = 56, Top = 6 };
        _paramGroup.Items.Add(Query.AnyGroup);
        foreach (var g in _data.Groups) _paramGroup.Items.Add($"{g.Code}｜{g.Name}");
        _paramGroup.SelectedIndex = 0;
        _paramGroup.SelectedIndexChanged += (_, _) => ReloadParamGrid();

        _paramFlag = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120, Left = 420, Top = 6 };
        _paramFlag.Items.AddRange([Query.AnyFlag, "未確認", "非サポート", "変更不可"]);
        _paramFlag.SelectedIndex = 0;
        _paramFlag.SelectedIndexChanged += (_, _) => ReloadParamGrid();

        _paramStatus = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120, Left = 610, Top = 6 };
        _paramStatus.Items.Add(Query.AnyFlag);
        _paramStatus.Items.AddRange(ReviewStatus.All.Cast<object>().ToArray());
        _paramStatus.SelectedIndex = 0;
        _paramStatus.SelectedIndexChanged += (_, _) => ReloadParamGrid();

        _paramKeyword = new TextBox
        {
            Left = 56,
            Top = 34,
            Width = 420,
            PlaceholderText = "キーワード（空白区切りで AND。ID・名称・範囲・出典を横断）",
        };
        _paramKeyword.TextChanged += (_, _) => ReloadParamGrid();

        _paramOnlyFlagged = new CheckBox { Text = "要確認（フラグ付き）だけ", Left = 490, Top = 34, Width = 190 };
        _paramOnlyFlagged.CheckedChanged += (_, _) => ReloadParamGrid();

        var clear = new Button { Text = "条件をクリア", Left = 690, Top = 32, Width = 100 };
        clear.Click += (_, _) =>
        {
            _paramGroup.SelectedIndex = 0;
            _paramFlag.SelectedIndex = 0;
            _paramStatus.SelectedIndex = 0;
            _paramOnlyFlagged.Checked = false;
            _paramKeyword.Text = string.Empty;
        };

        var csv = new Button { Text = "CSV 出力", Left = 800, Top = 32, Width = 90 };
        csv.Click += (_, _) => ExportParamsCsv();

        _paramCount = new Label
        {
            Left = 900,
            Top = 36,
            Width = 300,
            ForeColor = BlockView.Accent,
            Font = new Font("Yu Gothic UI", 9F, FontStyle.Bold),
        };

        bar.Controls.AddRange(
        [
            new Label { Text = "区分", Left = 4, Top = 10, Width = 48 },
            _paramGroup,
            new Label { Text = "フラグ", Left = 372, Top = 10, Width = 46 },
            _paramFlag,
            new Label { Text = "確認状況", Left = 550, Top = 10, Width = 58 },
            _paramStatus,
            new Label { Text = "検索", Left = 4, Top = 38, Width = 48 },
            _paramKeyword,
            _paramOnlyFlagged,
            clear,
            csv,
            _paramCount,
        ]);
        return bar;
    }

    private Control BuildParamDetail()
    {
        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };

        var left = new Panel { Dock = DockStyle.Fill };
        var right = new Panel { Dock = DockStyle.Right, Width = 420 };

        // 左：値の詳細
        _detailName = NewReadOnlyBox(false);
        _detailName.Font = new Font("Yu Gothic UI", 10F, FontStyle.Bold);
        _detailDefault = NewReadOnlyBox(false);
        _detailRange = NewReadOnlyBox();
        _detailMeta = NewReadOnlyBox(false);

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4,
            Padding = new Padding(2),
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

        grid.Controls.Add(FieldLabel("パラメータ"), 0, 0);
        grid.Controls.Add(_detailName, 1, 0);
        grid.Controls.Add(FieldLabel("既定値"), 0, 1);
        grid.Controls.Add(_detailDefault, 1, 1);
        grid.Controls.Add(FieldLabel("設定可能範囲・上限"), 0, 2);
        grid.Controls.Add(_detailRange, 1, 2);
        grid.Controls.Add(FieldLabel("区分・単位・出典"), 0, 3);
        grid.Controls.Add(_detailMeta, 1, 3);

        _detailName.Dock = DockStyle.Fill;
        _detailDefault.Dock = DockStyle.Fill;
        _detailRange.Dock = DockStyle.Fill;
        _detailMeta.Dock = DockStyle.Fill;

        left.Controls.Add(grid);
        left.Controls.Add(SectionLabel("選択したパラメータ"));

        // 右：出典と確認状況
        _sourceList = new ListBox { Dock = DockStyle.Top, Height = 54, Font = new Font("Yu Gothic UI", 9F) };
        _sourceList.DoubleClick += (_, _) =>
        {
            if (_sourceList.SelectedItem is string text) GoToSource(text.Split('　')[0].Trim());
        };

        _sourceButton = new Button { Text = "出典の URL を開く", Dock = DockStyle.Top, Height = 28, Enabled = false };
        _sourceButton.Click += (_, _) =>
        {
            var item = SelectedParam();
            if (item is null || item.SourceIds.Count == 0) return;
            var id = _sourceList.SelectedItem is string s ? s.Split('　')[0].Trim() : item.SourceIds[0];
            OpenUrl(_data.FindSource(id)?.Url);
        };

        _reviewStatusBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top, Height = 24 };
        _reviewStatusBox.Items.AddRange(ReviewStatus.All.Cast<object>().ToArray());
        _reviewStatusBox.SelectedIndexChanged += (_, _) => SaveCurrentReview();

        _reviewMemo = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            PlaceholderText = "確認結果のメモ（一次情報で確認した、設計に採用した、など）",
        };
        _reviewMemo.Leave += (_, _) => SaveCurrentReview();

        _reviewer = new TextBox { Dock = DockStyle.Top, Height = 24, PlaceholderText = "確認者" };
        _reviewer.Leave += (_, _) => SaveCurrentReview();

        _reviewUpdated = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 20,
            ForeColor = Color.FromArgb(0x44, 0x55, 0x6A),
            TextAlign = ContentAlignment.MiddleLeft,
        };

        var reviewPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4, 0, 0, 0) };
        reviewPanel.Controls.Add(_reviewMemo);
        reviewPanel.Controls.Add(_reviewUpdated);
        reviewPanel.Controls.Add(_reviewer);
        reviewPanel.Controls.Add(FieldLabelTop("確認者"));
        reviewPanel.Controls.Add(_reviewStatusBox);
        reviewPanel.Controls.Add(FieldLabelTop("確認状況"));
        reviewPanel.Controls.Add(_sourceButton);
        reviewPanel.Controls.Add(_sourceList);
        reviewPanel.Controls.Add(FieldLabelTop("出典"));
        reviewPanel.Controls.Add(SectionLabel("確認の記録（この端末に保存）"));

        right.Controls.Add(reviewPanel);

        host.Controls.Add(left);
        host.Controls.Add(right);
        return host;
    }

    private static Label FieldLabel(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft,
        ForeColor = Color.FromArgb(0x44, 0x55, 0x6A),
    };

    private static Label FieldLabelTop(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Top,
        Height = 18,
        TextAlign = ContentAlignment.MiddleLeft,
        ForeColor = Color.FromArgb(0x44, 0x55, 0x6A),
    };

    private ParamFilter CurrentFilter() => new(
        Group: _paramGroup.SelectedIndex <= 0 ? null : ((string)_paramGroup.SelectedItem!)[..3],
        Flag: _paramFlag.SelectedIndex <= 0 ? null : (string)_paramFlag.SelectedItem!,
        Keyword: _paramKeyword.Text.Trim(),
        OnlyFlagged: _paramOnlyFlagged.Checked,
        ReviewStatus: _paramStatus.SelectedIndex <= 0 ? null : (string)_paramStatus.SelectedItem!);

    private IReadOnlyList<ParamItem> CurrentParamRows() => _paramRows.Select(r => r.Source).ToList();

    private void ReloadParamGrid()
    {
        if (_paramGrid is null) return;

        var keepId = SelectedParam()?.Id;
        var filtered = Query.FilterParams(_data.Params, CurrentFilter(), _review.StatusOf, _revisions.ValueTextOf);

        _paramRows = filtered
            .Select(p => new ParamRow { Source = p, Revisions = _revisions, Review = _review.StatusOf(p.Id) })
            .ToList();
        SortParamRows();

        _paramGrid.DataSource = null;
        _paramGrid.DataSource = _paramRows;
        _paramCount.Text = $"{_paramRows.Count} 件 / 全 {_data.Params.Count} 件";

        if (keepId is not null) SelectParam(keepId, quiet: true);
        if (_paramGrid.CurrentRow is null && _paramGrid.Rows.Count > 0)
        {
            _paramGrid.Rows[0].Selected = true;
        }

        ShowParamDetail(SelectedParam());
        RefreshStatus();
    }

    private void SortParamRows()
    {
        Comparison<ParamRow> compare = _sortProperty switch
        {
            nameof(ParamRow.No) => (a, b) => a.No.CompareTo(b.No),
            nameof(ParamRow.Group) => (a, b) => string.Compare(a.Group, b.Group, StringComparison.Ordinal),
            nameof(ParamRow.Id) => (a, b) => string.Compare(a.Id, b.Id, StringComparison.Ordinal),
            nameof(ParamRow.Name) => (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCulture),
            nameof(ParamRow.Default) => (a, b) => string.Compare(a.Default, b.Default, StringComparison.CurrentCulture),
            nameof(ParamRow.Range) => (a, b) => string.Compare(a.Range, b.Range, StringComparison.CurrentCulture),
            nameof(ParamRow.Unit) => (a, b) => string.Compare(a.Unit, b.Unit, StringComparison.CurrentCulture),
            nameof(ParamRow.Scope) => (a, b) => string.Compare(a.Scope, b.Scope, StringComparison.CurrentCulture),
            nameof(ParamRow.Flags) => (a, b) => string.Compare(a.Flags, b.Flags, StringComparison.CurrentCulture),
            nameof(ParamRow.Sources) => (a, b) => string.Compare(a.Sources, b.Sources, StringComparison.Ordinal),
            nameof(ParamRow.Revised) => (a, b) => string.Compare(b.Revised, a.Revised, StringComparison.Ordinal),
            nameof(ParamRow.Review) => (a, b) => string.Compare(a.Review, b.Review, StringComparison.CurrentCulture),
            _ => (a, b) => a.No.CompareTo(b.No),
        };

        _paramRows.Sort((a, b) =>
        {
            var result = compare(a, b);
            if (result == 0) result = a.No.CompareTo(b.No);
            return _sortAscending ? result : -result;
        });
    }

    private void ParamGrid_ColumnHeaderMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
    {
        var property = _paramGrid.Columns[e.ColumnIndex].DataPropertyName;
        if (string.IsNullOrEmpty(property)) return;

        if (_sortProperty == property)
        {
            _sortAscending = !_sortAscending;
        }
        else
        {
            _sortProperty = property;
            _sortAscending = true;
        }

        ReloadParamGrid();

        foreach (DataGridViewColumn col in _paramGrid.Columns)
        {
            col.HeaderCell.SortGlyphDirection = col.DataPropertyName == _sortProperty
                ? (_sortAscending ? SortOrder.Ascending : SortOrder.Descending)
                : SortOrder.None;
        }
    }

    private void ParamGrid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _paramRows.Count) return;
        var row = _paramRows[e.RowIndex];

        if (row.Flags.Contains("非サポート"))
        {
            e.CellStyle!.BackColor = Color.FromArgb(0xFB, 0xE4, 0xE4);
        }
        else if (row.Flags.Contains("未確認"))
        {
            e.CellStyle!.BackColor = Color.FromArgb(0xFF, 0xF2, 0xCC);
        }

        if (row.Revised.Length > 0 && _paramGrid.Columns[e.ColumnIndex].DataPropertyName == nameof(ParamRow.Revised))
        {
            e.CellStyle!.ForeColor = Color.FromArgb(0x1F, 0x6B, 0x3B);
            e.CellStyle.Font = RevisedFont;
        }

        if (_paramGrid.Columns[e.ColumnIndex].DataPropertyName == nameof(ParamRow.Review))
        {
            e.CellStyle!.ForeColor = row.Review switch
            {
                ReviewStatus.Done => Color.FromArgb(0x1F, 0x6B, 0x3B),
                ReviewStatus.InProgress => Color.FromArgb(0x7A, 0x5A, 0x12),
                ReviewStatus.NotApplicable => Color.Gray,
                _ => Color.Black,
            };
        }
    }

    private ParamItem? SelectedParam()
    {
        if (_paramGrid?.CurrentRow?.DataBoundItem is ParamRow row) return row.Source;
        return null;
    }

    private void SelectParam(string paramId, bool quiet = false)
    {
        var index = _paramRows.FindIndex(r => string.Equals(r.Id, paramId, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            if (quiet) return;

            // 絞り込みで外れている場合は条件を外してから選ぶ
            _paramGroup.SelectedIndex = 0;
            _paramFlag.SelectedIndex = 0;
            _paramStatus.SelectedIndex = 0;
            _paramOnlyFlagged.Checked = false;
            _paramKeyword.Text = string.Empty;
            index = _paramRows.FindIndex(r => string.Equals(r.Id, paramId, StringComparison.OrdinalIgnoreCase));
            if (index < 0) return;
        }

        _paramGrid.ClearSelection();
        _paramGrid.Rows[index].Selected = true;
        _paramGrid.CurrentCell = _paramGrid.Rows[index].Cells[nameof(ParamRow.Name)];
        _paramGrid.FirstDisplayedScrollingRowIndex = Math.Max(0, index - 4);
        ShowParamDetail(_paramRows[index].Source);
    }

    private void ShowParamDetail(ParamItem? item)
    {
        _suppressReviewEvents = true;
        try
        {
            if (item is null)
            {
                _detailName.Text = _detailDefault.Text = _detailRange.Text = _detailMeta.Text = string.Empty;
                _sourceList.Items.Clear();
                _sourceButton.Enabled = false;
                _reviewStatusBox.SelectedItem = ReviewStatus.NotStarted;
                _reviewMemo.Text = string.Empty;
                _reviewer.Text = string.Empty;
                _reviewUpdated.Text = string.Empty;
                return;
            }

            var revision = _revisions.GetParam(item.Id);
            _detailName.Text = $"{item.Id}　{item.Name}" + (revision is null ? string.Empty : "　【更新済】");
            _detailDefault.Text = revision is null
                ? item.Default
                : $"{revision.Default}　（原本: {item.Default}）";
            _detailRange.Text = revision is null
                ? item.Range
                : $"{revision.Range}{Environment.NewLine}{Environment.NewLine}" +
                  $"― 原本 ―{Environment.NewLine}{item.Range}{Environment.NewLine}{Environment.NewLine}" +
                  $"― 更新の理由（{revision.UpdatedAt:yyyy-MM-dd HH:mm}） ―{Environment.NewLine}" +
                  $"{(string.IsNullOrWhiteSpace(revision.Reason) ? "（未記入）" : revision.Reason)}";
            _detailMeta.Text = string.Join("　｜　", new[]
            {
                $"{item.Group}（{item.GroupName}）",
                string.IsNullOrWhiteSpace(_revisions.UnitOf(item)) ? "単位 —" : $"単位 {_revisions.UnitOf(item)}",
                string.IsNullOrWhiteSpace(item.Scope) ? "スコープ —" : $"スコープ {item.Scope}",
                item.Flags.Count == 0 ? "フラグなし" : $"フラグ {item.FlagText}",
                $"出典 {(item.SourceIds.Count == 0 ? "—" : item.SourceText)}",
            });

            _sourceList.Items.Clear();
            foreach (var id in item.SourceIds)
            {
                var source = _data.FindSource(id);
                _sourceList.Items.Add(source is null ? id : $"{id}　{source.Title}");
            }

            if (_sourceList.Items.Count > 0) _sourceList.SelectedIndex = 0;
            _sourceButton.Enabled = _sourceList.Items.Count > 0;

            var entry = _review.Get(item.Id);
            _reviewStatusBox.SelectedItem = entry.Status;
            _reviewMemo.Text = entry.Memo;
            _reviewer.Text = entry.Reviewer;
            _reviewUpdated.Text = entry.UpdatedAt is null
                ? "未記録"
                : $"最終更新 {entry.UpdatedAt:yyyy-MM-dd HH:mm}";
        }
        finally
        {
            _suppressReviewEvents = false;
        }
    }

    private void SaveCurrentReview()
    {
        if (_suppressReviewEvents) return;

        var item = SelectedParam();
        if (item is null) return;

        var entry = new ReviewEntry
        {
            Status = _reviewStatusBox.SelectedItem as string ?? ReviewStatus.NotStarted,
            Memo = _reviewMemo.Text.Trim(),
            Reviewer = _reviewer.Text.Trim(),
        };

        _review.Set(item.Id, entry);
        try
        {
            _review.Save();
        }
        catch
        {
            // 保存に失敗しても画面の操作は続けられるようにする
        }

        var row = _paramRows.FirstOrDefault(r => r.Id == item.Id);
        if (row is not null)
        {
            row.Review = _review.StatusOf(item.Id);
            _paramGrid.InvalidateRow(_paramRows.IndexOf(row));
        }

        _reviewUpdated.Text = $"最終更新 {DateTime.Now:yyyy-MM-dd HH:mm}";
        ReloadReviewTab();
        RefreshStatus();
    }
}
