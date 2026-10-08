using System.Diagnostics;
using System.Drawing;
using KittingViewer.App.Controls;
using KittingViewer.Core;

namespace KittingViewer.App;

/// <summary>調査結果ビューアーの主画面。6 つのタブで調査結果を確認する。</summary>
internal sealed partial class MainForm : Form
{
    private readonly ResearchData _data;
    private readonly ReviewStore _review;
    private readonly string _dataPath;
    private readonly RevisionStore _revisions;
    private readonly RefreshStore _refreshStore;
    private readonly ILearnClient _learn;

    private TabControl _tabs = null!;
    private StatusStrip _status = null!;
    private ToolStripStatusLabel _statusLeft = null!;
    private ToolStripStatusLabel _statusRight = null!;

    private TabPage _pageSpec = null!;
    private TabPage _pageParams = null!;
    private TabPage _pageSources = null!;
    private TabPage _pageSearch = null!;
    private TabPage _pageSummary = null!;
    private TabPage _pageReview = null!;
    private TabPage _pageRefresh = null!;

    public MainForm(
        ResearchData data,
        ReviewStore review,
        string dataPath,
        RevisionStore revisions,
        RefreshStore refreshStore,
        ILearnClient learn)
    {
        _data = data;
        _review = review;
        _dataPath = dataPath;
        _revisions = revisions;
        _refreshStore = refreshStore;
        _learn = learn;

        Text = "Windows 端末キッティング方式 調査結果ビューアー";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1100, 700);
        Size = new Size(1500, 950);
        Font = new Font("Yu Gothic UI", 9F);
        BackColor = Color.White;

        BuildUi();
        RefreshStatus();
    }

    private void BuildUi()
    {
        var menu = BuildMenu();

        // 各タブの初期表示から RefreshStatus() を呼ぶので、状態バーを先に作る
        _statusLeft = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusRight = new ToolStripStatusLabel { TextAlign = ContentAlignment.MiddleRight };
        _status = new StatusStrip();
        _status.Items.Add(_statusLeft);
        _status.Items.Add(_statusRight);

        _tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(14, 5),
        };

        _pageSpec = new TabPage("① 技術仕様書");
        _pageParams = new TabPage("② パラメータ一覧");
        _pageSources = new TabPage("③ 出典一覧");
        _pageSearch = new TabPage("④ 横断検索");
        _pageSummary = new TabPage("⑤ サマリ");
        _pageReview = new TabPage("⑥ 確認状況");
        _pageRefresh = new TabPage("⑦ 最新仕様の取込");

        foreach (var page in new[]
                 { _pageSpec, _pageParams, _pageSources, _pageSearch, _pageSummary, _pageReview, _pageRefresh })
        {
            page.BackColor = Color.White;
            page.Padding = new Padding(8);
            _tabs.TabPages.Add(page);
        }

        BuildSpecTab(_pageSpec);
        BuildParamsTab(_pageParams);
        BuildSourcesTab(_pageSources);
        BuildSearchTab(_pageSearch);
        // ⑤サマリが⑦の取込結果を載せるので、⑦を先に組み立てる
        BuildRefreshTab(_pageRefresh);
        BuildSummaryTab(_pageSummary);
        BuildReviewTab(_pageReview);

        Controls.Add(_tabs);
        Controls.Add(_status);
        Controls.Add(menu);
        MainMenuStrip = menu;

        _tabs.SelectedIndexChanged += (_, _) =>
        {
            // ⑤サマリと⑥確認状況は、他タブで入力した確認状況を映すため開くたびに読み直す
            if (_tabs.SelectedTab == _pageSummary) LoadSummary();
            if (_tabs.SelectedTab == _pageReview) ReloadReviewTab();
            if (_tabs.SelectedTab == _pageRefresh) ReloadRefreshTab();
            RefreshStatus();
        };
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip { Dock = DockStyle.Top };

        var file = new ToolStripMenuItem("ファイル(&F)");
        file.DropDownItems.Add(NewItem("パラメータ一覧を CSV 出力(&P)...", ExportParamsCsv));
        file.DropDownItems.Add(NewItem("出典一覧を CSV 出力(&S)...", ExportSourcesCsv));
        file.DropDownItems.Add(NewItem("確認状況を CSV 出力(&R)...", ExportReviewCsv));
        file.DropDownItems.Add(NewItem("取込結果を CSV 出力(&U)...", ExportRefreshCsv));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(NewItem("表示中の章をテキスト出力(&T)...", ExportChapterText));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(NewItem("終了(&X)", () => Close()));

        var tool = new ToolStripMenuItem("確認(&R)");
        tool.DropDownItems.Add(NewItem("確認状況を保存(&S)", SaveReview));
        tool.DropDownItems.Add(NewItem("確認状況の保存先を開く(&O)", OpenReviewFolder));
        tool.DropDownItems.Add(new ToolStripSeparator());
        tool.DropDownItems.Add(NewItem("確認状況をすべて消去(&C)...", ClearReview));

        var update = new ToolStripMenuItem("最新仕様(&U)");
        update.DropDownItems.Add(NewItem("Microsoft Learn から取り込む(&D)", () =>
        {
            _tabs.SelectedTab = _pageRefresh;
            _ = RunRefreshAsync(changedOnly: false);
        }));
        update.DropDownItems.Add(NewItem("前回失敗・更新ありだけ取り直す(&R)", () =>
        {
            _tabs.SelectedTab = _pageRefresh;
            _ = RunRefreshAsync(changedOnly: true);
        }));
        update.DropDownItems.Add(new ToolStripSeparator());
        update.DropDownItems.Add(NewItem("出典の更新日をまとめて反映(&A)...", ApplyAllSourceDates));
        update.DropDownItems.Add(NewItem("更新をすべて取り消す(&C)...", ClearRevisions));
        update.DropDownItems.Add(new ToolStripSeparator());
        update.DropDownItems.Add(NewItem("取込結果の保存先を開く(&O)", OpenRefreshFolder));

        var help = new ToolStripMenuItem("ヘルプ(&H)");
        help.DropDownItems.Add(NewItem("元の HTML 版を開く(&H)", OpenSourceHtml));
        help.DropDownItems.Add(NewItem("このアプリについて(&A)", ShowAbout));

        menu.Items.Add(file);
        menu.Items.Add(tool);
        menu.Items.Add(update);
        menu.Items.Add(help);
        return menu;
    }

    private static ToolStripMenuItem NewItem(string text, Action action)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += (_, _) => action();
        return item;
    }

    // ---------------- 共通部品 ----------------

    /// <summary>見出し付きの箱を作る。各タブの小見出しに使う。</summary>
    private static Label SectionLabel(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Top,
        Height = 26,
        Font = new Font("Yu Gothic UI", 10F, FontStyle.Bold),
        ForeColor = BlockView.Accent,
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(2, 0, 0, 0),
    };

    private static DataGridView NewGrid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            GridColor = BlockView.LineColor,
            EnableHeadersVisualStyles = false,
            AutoGenerateColumns = false,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
        };
        grid.DefaultCellStyle.Font = new Font("Yu Gothic UI", 9F);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0xDC, 0xE7, 0xF4);
        grid.DefaultCellStyle.SelectionForeColor = Color.Black;
        grid.ColumnHeadersDefaultCellStyle.BackColor = BlockView.HeadBack;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Yu Gothic UI", 9F, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = BlockView.HeadBack;
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        grid.RowTemplate.Height = 22;
        return grid;
    }

    private static DataGridViewTextBoxColumn Col(string header, string prop, int width,
        DataGridViewAutoSizeColumnMode mode = DataGridViewAutoSizeColumnMode.None, bool wrap = false)
    {
        var col = new DataGridViewTextBoxColumn
        {
            HeaderText = header,
            DataPropertyName = prop,
            Name = prop,
            Width = width,
            AutoSizeMode = mode,
            SortMode = DataGridViewColumnSortMode.Programmatic,
        };
        if (wrap) col.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        return col;
    }

    private static TextBox NewReadOnlyBox(bool multiline = true) => new()
    {
        ReadOnly = true,
        Multiline = multiline,
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Color.White,
        ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None,
        Font = new Font("Yu Gothic UI", 9F),
    };

    private void RefreshStatus()
    {
        if (_statusLeft is null || _statusRight is null) return;

        var progress = _review.Progress(_data.Params);
        var done = progress.TryGetValue(ReviewStatus.Done, out var d) ? d : 0;
        var doing = progress.TryGetValue(ReviewStatus.InProgress, out var w) ? w : 0;

        // 状態バーは右側が長いので、左はファイル名だけにして全体の道筋はヒントで見せる
        var lastRun = _refreshStore.State.LastRun;
        _statusLeft.Text = $"データ: {Path.GetFileName(_dataPath)}（参照日 {_data.ReferenceDate}）" +
            (lastRun is null ? "　｜ 最新仕様の取込: 未実行" : $"　｜ 最終取込 {lastRun:yyyy-MM-dd HH:mm}");
        _statusLeft.ToolTipText = _dataPath;
        _statusRight.Text =
            $"章 {_data.Chapters.Count}／パラメータ {_data.Params.Count}（要確認 {Stats.FlaggedParamCount(_data)}）／出典 {_data.Sources.Count}　" +
            $"｜ 確認済 {done}・確認中 {doing}" +
            (_revisions.Count == 0 ? string.Empty : $"　｜ 更新 パラメータ {_revisions.ParamCount}・出典 {_revisions.SourceCount}");
    }

    // ---------------- タブ間の移動 ----------------

    internal void GoToChapter(int chapterNo, string keyword = "")
    {
        _tabs.SelectedTab = _pageSpec;
        SelectChapter(chapterNo, keyword);
    }

    internal void GoToParam(string paramId)
    {
        _tabs.SelectedTab = _pageParams;
        SelectParam(paramId);
    }

    internal void GoToSource(string sourceId)
    {
        _tabs.SelectedTab = _pageSources;
        SelectSource(sourceId);
    }

    // ---------------- 外部を開く ----------------

    private void OpenUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"URL を開けませんでした。{Environment.NewLine}{url}{Environment.NewLine}{ex.Message}",
                "エラー", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OpenSourceHtml()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "windows-kitting-spec-sheets", "index.html"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Calude", "windows-kitting-spec-sheets", "index.html"),
        };

        var found = candidates.Select(Path.GetFullPath).FirstOrDefault(File.Exists);
        if (found is null)
        {
            MessageBox.Show(this,
                "HTML 版が見つかりませんでした。windows-kitting-spec-sheets フォルダーを直接開いてください。",
                "HTML 版", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        OpenUrl(found);
    }

    private void ShowAbout()
    {
        var lines = new List<string>
        {
            _data.Title,
            string.Empty,
            $"参照日: {_data.ReferenceDate}（出典はすべて Microsoft Learn）",
            $"データ: {_dataPath}",
            $"確認状況: {_review.Path}",
            $"更新: {_revisions.Path}",
            $"取込結果: {_refreshStore.Path}",
            string.Empty,
        };
        lines.AddRange(_data.Documents.Select(d => $"・{d.Name}（{d.No}）{d.Detail}"));
        lines.Add(string.Empty);
        lines.Add("原本（research-data.json）は書き換えません。");
        lines.Add("⑥確認状況の入力と、⑦最新仕様の取込で書き換えた値は、この端末の上記ファイルに持ちます。");

        MessageBox.Show(this, string.Join(Environment.NewLine, lines), "このアプリについて",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // ---------------- 書き出し ----------------

    private string? AskSavePath(string suggested, string filter = "CSV ファイル (*.csv)|*.csv|すべてのファイル (*.*)|*.*")
    {
        using var dialog = new SaveFileDialog
        {
            FileName = suggested,
            Filter = filter,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            OverwritePrompt = true,
        };
        return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
    }

    private void ExportParamsCsv()
    {
        var rows = CurrentParamRows();
        var path = AskSavePath($"パラメータ一覧_{DateTime.Now:yyyyMMdd}.csv");
        if (path is null) return;

        Exporter.WriteCsv(path, Exporter.ParamsToCsv(rows, _data, _review, _revisions));
        Notify($"{rows.Count} 件を書き出しました。", path);
    }

    private void ExportSourcesCsv()
    {
        var path = AskSavePath($"出典一覧_{DateTime.Now:yyyyMMdd}.csv");
        if (path is null) return;

        Exporter.WriteCsv(path, Exporter.SourcesToCsv(_data.Sources, _revisions));
        Notify($"{_data.Sources.Count} 件を書き出しました。", path);
    }

    private void ExportReviewCsv()
    {
        var reviewed = _data.Params.Where(p => !_review.Get(p.Id).IsEmpty).ToList();
        if (reviewed.Count == 0)
        {
            MessageBox.Show(this, "確認状況が入力されたパラメータはありません。", "確認状況の書き出し",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var path = AskSavePath($"確認状況_{DateTime.Now:yyyyMMdd}.csv");
        if (path is null) return;

        Exporter.WriteCsv(path, Exporter.ParamsToCsv(reviewed, _data, _review, _revisions));
        Notify($"{reviewed.Count} 件を書き出しました。", path);
    }

    private void ExportChapterText()
    {
        var chapter = _specView.Chapter;
        if (chapter is null)
        {
            MessageBox.Show(this, "①技術仕様書のタブで章を選んでから実行してください。", "章のテキスト出力",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var path = AskSavePath($"第{chapter.No}章_{chapter.ShortTitle}.txt",
            "テキストファイル (*.txt)|*.txt|すべてのファイル (*.*)|*.*");
        if (path is null) return;

        File.WriteAllText(path, Exporter.ChapterToText(chapter), new System.Text.UTF8Encoding(true));
        Notify($"{chapter.Title} を書き出しました。", path);
    }

    private void Notify(string message, string path)
    {
        var answer = MessageBox.Show(this,
            $"{message}{Environment.NewLine}{path}{Environment.NewLine}{Environment.NewLine}フォルダーを開きますか？",
            "書き出し完了", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
        if (answer == DialogResult.Yes)
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
        }
    }

    // ---------------- 確認状況の保存 ----------------

    private void SaveReview()
    {
        try
        {
            _review.Save();
            RefreshStatus();
            MessageBox.Show(this, $"確認状況を保存しました。{Environment.NewLine}{_review.Path}", "保存",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"保存できませんでした。{Environment.NewLine}{ex.Message}", "エラー",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenReviewFolder()
    {
        var dir = Path.GetDirectoryName(_review.Path);
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
    }

    private void ClearReview()
    {
        if (_review.Count == 0)
        {
            MessageBox.Show(this, "消去する確認状況はありません。", "確認状況", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var answer = MessageBox.Show(this,
            $"入力済みの確認状況 {_review.Count} 件をすべて消去します。よろしいですか？",
            "確認状況の消去", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;

        _review.Clear();
        _review.Save();
        ReloadReviewTab();
        ReloadParamGrid();
        RefreshStatus();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        try
        {
            _review.Save();
            _revisions.Save();
        }
        catch
        {
            // 保存に失敗しても閉じる操作は妨げない
        }
    }
}
