using System.Drawing;
using KittingViewer.App.Controls;
using KittingViewer.Core;

namespace KittingViewer.App;

/// <summary>
/// ⑦ 最新仕様の取込タブ。
/// 出典 51 件の URL を Microsoft Learn から取り直し、ページの更新日と、
/// 記録している値が本文にまだ載っているかを照合して、書き換えるかどうかを人が決める。
/// </summary>
internal sealed partial class MainForm
{
    private sealed class FetchRow
    {
        public required SourceStatus Status { get; init; }
        public string Id => Status.Id;
        public string Title => Status.Source.Title;
        public string Verdict => Status.Verdict;
        public string Recorded => Status.RecordedUpdated;
        public string Fetched => Status.FetchedUpdated;
        public string FetchedAt => Status.Fetch?.FetchedAt.ToString("MM-dd HH:mm") ?? string.Empty;
        public string Http => Status.Fetch is null ? string.Empty : Status.Fetch.Status.ToString();
        public string Chars => Status.Fetch?.TextLength.ToString("N0") ?? string.Empty;
        public int Broken => Status.BrokenParams;
        public string Error => Status.Fetch?.Error ?? string.Empty;
    }

    private sealed class CheckRow
    {
        public required ParamCheck Check { get; init; }
        public string Id => Check.Param.Id;
        public string Group => Check.Param.Group;
        public string Name => Check.Param.Name;
        public string Value => Check.Value;
        public string Kind => Check.Kind;
        public string Score => Check.Result.Score;
        public string SourceId => Check.SourceId;
        public string Revised => Check.Revised ? "更新済" : string.Empty;
        public string Excerpt => Check.Result.Excerpt;
    }

    private Button _refreshRun = null!;
    private Button _refreshRetry = null!;
    private Button _refreshStop = null!;
    private ProgressBar _refreshBar = null!;
    private Label _refreshProgress = null!;
    private Label _refreshSummary = null!;
    private CheckBox _refreshOnlyChanged = null!;
    private CheckBox _refreshOnlyNeedsLook = null!;

    private DataGridView _fetchGrid = null!;
    private DataGridView _checkGrid = null!;
    private TextBox _revisionOriginal = null!;
    private TextBox _revisionDefault = null!;
    private TextBox _revisionRange = null!;
    private TextBox _revisionUnit = null!;
    private TextBox _revisionReason = null!;
    private TextBox _revisionExcerpt = null!;
    private Label _revisionState = null!;

    /// <summary>「更新」列を太字にするための 1 本だけのフォント（描画のたびに作らない）。</summary>
    private static readonly Font RevisedFont = new("Yu Gothic UI", 9F, FontStyle.Bold);

    private List<FetchRow> _fetchRows = [];
    private List<CheckRow> _checkRows = [];
    private IReadOnlyList<ParamCheck> _checks = [];
    private IReadOnlyList<SourceStatus> _sourceStatuses = [];
    private CancellationTokenSource? _refreshCancel;
    private bool _refreshing;

    /// <summary>画面の自動確認（UiSmoke）中は問い合わせの窓を出さない。</summary>
    private bool _suppressPrompts;

    private bool Confirm(string text, string caption, bool destructive = false)
    {
        if (_suppressPrompts) return true;

        var answer = MessageBox.Show(this, text, caption, MessageBoxButtons.YesNo,
            destructive ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
            destructive ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1);
        return answer == DialogResult.Yes;
    }

    private void Inform(string text, string caption)
    {
        if (_suppressPrompts) return;
        MessageBox.Show(this, text, caption, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void BuildRefreshTab(TabPage page)
    {
        var bar = BuildRefreshBar();

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterWidth = 6,
        };

        split.Panel1.Controls.Add(BuildFetchPanel());
        split.Panel2.Controls.Add(BuildCheckPanel());

        page.Controls.Add(split);
        page.Controls.Add(bar);

        page.HandleCreated += (_, _) => BeginInvoke(() =>
        {
            split.SplitterDistance = Math.Max(220, (int)(split.Height * 0.42));
            split.Panel1MinSize = 160;
            split.Panel2MinSize = 220;
        });

        ReloadRefreshTab();
    }

    private Control BuildRefreshBar()
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 98, Padding = new Padding(0, 0, 0, 6) };

        _refreshRun = new Button
        {
            Text = $"Microsoft Learn から取り込む（全 {_data.Sources.Count} 件）",
            Left = 2,
            Top = 4,
            Width = 268,
            Height = 28,
        };
        _refreshRun.Click += (_, _) => _ = RunRefreshAsync(changedOnly: false);

        _refreshRetry = new Button
        {
            Text = "更新あり・失敗だけ取り直す",
            Left = 278,
            Top = 4,
            Width = 190,
            Height = 28,
        };
        _refreshRetry.Click += (_, _) => _ = RunRefreshAsync(changedOnly: true);

        _refreshStop = new Button { Text = "中止", Left = 476, Top = 4, Width = 70, Height = 28, Enabled = false };
        _refreshStop.Click += (_, _) => _refreshCancel?.Cancel();

        _refreshBar = new ProgressBar { Left = 556, Top = 7, Width = 280, Height = 22 };
        _refreshProgress = new Label { Left = 846, Top = 10, Width = 420, Height = 20 };

        // 判定の内訳は長くなるので、絞り込みとは行を分けて全幅で出す
        _refreshSummary = new Label
        {
            Left = 2,
            Top = 68,
            Width = 1480,
            Height = 20,
            ForeColor = BlockView.Accent,
            Font = new Font("Yu Gothic UI", 9F, FontStyle.Bold),
            AutoEllipsis = true,
        };

        _refreshOnlyChanged = new CheckBox { Text = "更新・失敗のあった出典だけ", Left = 2, Top = 40, Width = 200 };
        _refreshOnlyChanged.CheckedChanged += (_, _) => BindRefreshGrids();

        _refreshOnlyNeedsLook = new CheckBox { Text = "要確認のパラメータだけ", Left = 210, Top = 40, Width = 180 };
        _refreshOnlyNeedsLook.CheckedChanged += (_, _) => BindRefreshGrids();

        var csv = new Button { Text = "取込結果を CSV 出力", Left = 398, Top = 38, Width = 150, Height = 26 };
        csv.Click += (_, _) => ExportRefreshCsv();

        bar.Controls.AddRange(
        [
            _refreshRun, _refreshRetry, _refreshStop, _refreshBar, _refreshProgress,
            _refreshSummary, _refreshOnlyChanged, _refreshOnlyNeedsLook, csv,
        ]);
        return bar;
    }

    private Control BuildFetchPanel()
    {
        var host = new Panel { Dock = DockStyle.Fill };

        _fetchGrid = NewGrid();
        _fetchGrid.Columns.AddRange(
            Col("出典ID", nameof(FetchRow.Id), 66),
            Col("原題", nameof(FetchRow.Title), 300, DataGridViewAutoSizeColumnMode.Fill),
            Col("判定", nameof(FetchRow.Verdict), 106),
            Col("記録の更新日", nameof(FetchRow.Recorded), 178),
            Col("取得した更新日", nameof(FetchRow.Fetched), 178),
            Col("取得日時", nameof(FetchRow.FetchedAt), 90),
            Col("HTTP", nameof(FetchRow.Http), 52),
            Col("本文字数", nameof(FetchRow.Chars), 72),
            Col("要確認", nameof(FetchRow.Broken), 58),
            Col("エラー", nameof(FetchRow.Error), 180));
        _fetchGrid.CellFormatting += FetchGrid_CellFormatting;
        _fetchGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && SelectedFetch() is { } row) GoToSource(row.Status.Id);
        };

        var toolbar = new Panel { Dock = DockStyle.Top, Height = 32 };
        var apply = new Button { Text = "選んだ出典の更新日を反映", Left = 2, Top = 2, Width = 190, Height = 26 };
        apply.Click += (_, _) => ApplySelectedSourceDate();

        var applyAll = new Button { Text = "更新ありをまとめて反映", Left = 200, Top = 2, Width = 176, Height = 26 };
        applyAll.Click += (_, _) => ApplyAllSourceDates();

        var open = new Button { Text = "ページを開く", Left = 384, Top = 2, Width = 110, Height = 26 };
        open.Click += (_, _) => OpenUrl(SelectedFetch()?.Status.Source.Url);

        var note = new Label
        {
            Left = 504,
            Top = 6,
            Width = 700,
            Text = "「判定」が“ページ更新あり”の出典は、記録した時点から Learn 側の記載が変わっています。",
            ForeColor = Color.FromArgb(0x44, 0x55, 0x6A),
        };

        toolbar.Controls.AddRange([apply, applyAll, open, note]);

        host.Controls.Add(_fetchGrid);
        host.Controls.Add(toolbar);
        host.Controls.Add(SectionLabel("出典ごとの取込結果（ダブルクリックで③出典一覧へ）"));
        return host;
    }

    private Control BuildCheckPanel()
    {
        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };

        var right = new Panel { Dock = DockStyle.Right, Width = 430, Padding = new Padding(6, 0, 0, 0) };

        _checkGrid = NewGrid();
        _checkGrid.Columns.AddRange(
            Col("パラメータID", nameof(CheckRow.Id), 96),
            Col("区分", nameof(CheckRow.Group), 52),
            Col("パラメータ", nameof(CheckRow.Name), 230),
            Col("照合した値", nameof(CheckRow.Value), 260),
            Col("判定", nameof(CheckRow.Kind), 96),
            Col("一致", nameof(CheckRow.Score), 48),
            Col("出典", nameof(CheckRow.SourceId), 80),
            Col("更新", nameof(CheckRow.Revised), 56),
            Col("本文の該当箇所", nameof(CheckRow.Excerpt), 360, DataGridViewAutoSizeColumnMode.Fill));
        _checkGrid.SelectionChanged += (_, _) => ShowRevisionEditor(SelectedCheck());
        _checkGrid.CellFormatting += CheckGrid_CellFormatting;
        _checkGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && SelectedCheck() is { } check) GoToParam(check.Param.Id);
        };

        var left = new Panel { Dock = DockStyle.Fill };
        left.Controls.Add(_checkGrid);
        left.Controls.Add(SectionLabel("記録している値と取り直した本文の照合（ダブルクリックで②パラメータ一覧へ）"));

        host.Controls.Add(left);
        host.Controls.Add(right);
        right.Controls.Add(BuildRevisionEditor());
        return host;
    }

    private Control BuildRevisionEditor()
    {
        var host = new Panel { Dock = DockStyle.Fill };

        _revisionOriginal = NewReadOnlyBox();
        _revisionOriginal.Dock = DockStyle.Top;
        _revisionOriginal.Height = 58;

        _revisionExcerpt = NewReadOnlyBox();
        _revisionExcerpt.Dock = DockStyle.Fill;

        _revisionDefault = new TextBox { Dock = DockStyle.Top, Height = 24, PlaceholderText = "更新後の既定値" };
        _revisionRange = new TextBox
        {
            Dock = DockStyle.Top,
            Height = 54,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            PlaceholderText = "更新後の設定可能範囲・上限",
        };
        _revisionUnit = new TextBox { Dock = DockStyle.Top, Height = 24, PlaceholderText = "更新後の単位" };
        _revisionReason = new TextBox
        {
            Dock = DockStyle.Top,
            Height = 24,
            PlaceholderText = "更新の理由（例: S-26 の記載が 350 → 400 に変わった）",
        };

        _revisionState = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 20,
            ForeColor = Color.FromArgb(0x44, 0x55, 0x6A),
            TextAlign = ContentAlignment.MiddleLeft,
        };

        var buttons = new Panel { Dock = DockStyle.Bottom, Height = 32 };
        var save = new Button { Text = "更新を保存", Left = 0, Top = 2, Width = 110, Height = 26 };
        save.Click += (_, _) => SaveRevision();

        var revert = new Button { Text = "原本に戻す", Left = 118, Top = 2, Width = 110, Height = 26 };
        revert.Click += (_, _) => RevertRevision();

        var fill = new Button { Text = "原本の値を入れる", Left = 236, Top = 2, Width = 130, Height = 26 };
        fill.Click += (_, _) => FillRevisionFromOriginal();

        buttons.Controls.AddRange([save, revert, fill]);

        // Dock=Top は後から足した方が上に来るので、下から順に積む
        host.Controls.Add(_revisionExcerpt);
        host.Controls.Add(FieldLabelTop("本文の該当箇所（根拠）"));
        host.Controls.Add(_revisionReason);
        host.Controls.Add(FieldLabelTop("更新の理由"));
        host.Controls.Add(_revisionUnit);
        host.Controls.Add(FieldLabelTop("更新後の単位"));
        host.Controls.Add(_revisionRange);
        host.Controls.Add(FieldLabelTop("更新後の設定可能範囲・上限"));
        host.Controls.Add(_revisionDefault);
        host.Controls.Add(FieldLabelTop("更新後の既定値"));
        host.Controls.Add(_revisionOriginal);
        host.Controls.Add(FieldLabelTop("原本の値"));
        host.Controls.Add(SectionLabel("値の更新（原本は書き換えません）"));
        host.Controls.Add(buttons);
        host.Controls.Add(_revisionState);
        return host;
    }

    // ---------------- 取込 ----------------

    private async Task RunRefreshAsync(bool changedOnly)
    {
        if (_refreshing) return;

        var targets = changedOnly
            ? _sourceStatuses
                .Where(s => s.Verdict is SourceVerdict.Updated or SourceVerdict.Failed or SourceVerdict.NotFetched)
                .Select(s => s.Source)
                .ToList()
            : _data.Sources.ToList();

        if (targets.Count == 0)
        {
            Inform("取り直す出典はありません。", "最新仕様の取込");
            return;
        }

        if (!Confirm(
                $"Microsoft Learn へ {targets.Count} 件のページを取りに行きます。" +
                $"{Environment.NewLine}回線を使い、取得した本文を {_refreshStore.PagesDir} に保存します。" +
                $"{Environment.NewLine}{Environment.NewLine}実行しますか？",
                "最新仕様の取込"))
        {
            return;
        }

        _refreshing = true;
        _refreshCancel = new CancellationTokenSource();
        SetRefreshRunning(true, targets.Count);

        var progress = new Progress<RefreshProgress>(p =>
        {
            _refreshBar.Value = Math.Min(_refreshBar.Maximum, p.Done);
            _refreshProgress.Text = $"{p.Done} / {p.Total}　{p.Message}";
        });

        try
        {
            var runner = new RefreshRunner(_learn, _refreshStore);
            var state = await runner.RunAsync(targets, progress, _refreshCancel.Token);
            _refreshProgress.Text = $"完了　成功 {state.Ok} 件／失敗 {state.Failed} 件";
        }
        catch (OperationCanceledException)
        {
            _refreshProgress.Text = "中止しました（取得できた分は保存しています）";
            try
            {
                _refreshStore.Save();
            }
            catch
            {
                // 中止時の保存失敗は画面の表示だけに留める
            }
        }
        catch (Exception ex)
        {
            _refreshProgress.Text = "失敗しました";
            MessageBox.Show(this, $"取込に失敗しました。{Environment.NewLine}{ex.Message}", "最新仕様の取込",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _refreshCancel.Dispose();
            _refreshCancel = null;
            _refreshing = false;
            SetRefreshRunning(false, targets.Count);
            ReloadRefreshTab();
            RefreshStatus();
        }
    }

    private void SetRefreshRunning(bool running, int total)
    {
        _refreshRun.Enabled = !running;
        _refreshRetry.Enabled = !running;
        _refreshStop.Enabled = running;
        _refreshBar.Maximum = Math.Max(1, total);
        if (running) _refreshBar.Value = 0;
        Cursor = running ? Cursors.AppStarting : Cursors.Default;
    }

    // ---------------- 表示 ----------------

    internal void ReloadRefreshTab()
    {
        if (_fetchGrid is null || _checkGrid is null) return;

        var cache = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        _checks = RefreshReport.CheckParams(_data, id =>
        {
            if (cache.TryGetValue(id, out var text)) return text;
            text = _refreshStore.State.Find(id)?.Ok == true ? _refreshStore.PageText(id) : null;
            cache[id] = text;
            return text;
        }, _revisions);

        _sourceStatuses = RefreshReport.CheckSources(_data, _refreshStore.State, _revisions, _checks);

        var verdicts = RefreshReport.VerdictCounts(_sourceStatuses);
        var matches = RefreshReport.MatchCounts(_checks);
        var lastRun = _refreshStore.State.LastRun;

        _refreshSummary.Text = lastRun is null
            ? "まだ取り込んでいません。左上のボタンで Microsoft Learn から取り直します。"
            : $"最終取込 {lastRun:yyyy-MM-dd HH:mm}　｜　出典 変更なし {verdicts[SourceVerdict.Same]}・" +
              $"ページ更新あり {verdicts[SourceVerdict.Updated]}・反映済 {verdicts[SourceVerdict.Applied]}・" +
              $"失敗 {verdicts[SourceVerdict.Failed]}・未取込 {verdicts[SourceVerdict.NotFetched]}　｜　" +
              $"値 一致 {matches[MatchKind.Match]}・一部一致 {matches[MatchKind.Partial]}・" +
              $"見当たらない {matches[MatchKind.Missing]}・照合不能 {matches[MatchKind.Unchecked]}";

        BindRefreshGrids();
    }

    private void BindRefreshGrids()
    {
        if (_fetchGrid is null || _checkGrid is null) return;

        var keepSource = SelectedFetch()?.Status.Id;
        var keepParam = SelectedCheck()?.Param.Id;

        _fetchRows = _sourceStatuses
            .Where(s => !_refreshOnlyChanged.Checked
                        || s.Verdict is SourceVerdict.Updated or SourceVerdict.Failed or SourceVerdict.Applied)
            .Select(s => new FetchRow { Status = s })
            .ToList();

        _checkRows = _checks
            .Where(c => !_refreshOnlyNeedsLook.Checked || c.NeedsLook)
            .Select(c => new CheckRow { Check = c })
            .ToList();

        _fetchGrid.DataSource = null;
        _fetchGrid.DataSource = _fetchRows;
        _checkGrid.DataSource = null;
        _checkGrid.DataSource = _checkRows;

        SelectFetchRow(keepSource);
        SelectCheckRow(keepParam);
        ShowRevisionEditor(SelectedCheck());
    }

    private void SelectFetchRow(string? sourceId)
    {
        if (_fetchGrid.Rows.Count == 0) return;
        var index = sourceId is null ? 0 : _fetchRows.FindIndex(r => r.Id == sourceId);
        if (index < 0) index = 0;
        _fetchGrid.ClearSelection();
        _fetchGrid.Rows[index].Selected = true;
        _fetchGrid.CurrentCell = _fetchGrid.Rows[index].Cells[nameof(FetchRow.Title)];
    }

    private void SelectCheckRow(string? paramId)
    {
        if (_checkGrid.Rows.Count == 0) return;
        var index = paramId is null ? 0 : _checkRows.FindIndex(r => r.Id == paramId);
        if (index < 0) index = 0;
        _checkGrid.ClearSelection();
        _checkGrid.Rows[index].Selected = true;
        _checkGrid.CurrentCell = _checkGrid.Rows[index].Cells[nameof(CheckRow.Name)];
        _checkGrid.FirstDisplayedScrollingRowIndex = Math.Max(0, index - 4);
    }

    private void FetchGrid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _fetchRows.Count) return;
        e.CellStyle!.BackColor = _fetchRows[e.RowIndex].Verdict switch
        {
            SourceVerdict.Updated => Color.FromArgb(0xFF, 0xF2, 0xCC),
            SourceVerdict.Failed => Color.FromArgb(0xFB, 0xE4, 0xE4),
            SourceVerdict.Applied => Color.FromArgb(0xE6, 0xF4, 0xE6),
            SourceVerdict.NotFetched => Color.FromArgb(0xF3, 0xF5, 0xF8),
            _ => e.CellStyle.BackColor,
        };
    }

    private void CheckGrid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _checkRows.Count) return;
        var row = _checkRows[e.RowIndex];
        e.CellStyle!.BackColor = row.Kind switch
        {
            MatchKind.Missing => Color.FromArgb(0xFB, 0xE4, 0xE4),
            MatchKind.Partial => Color.FromArgb(0xFF, 0xF2, 0xCC),
            MatchKind.NotFetched => Color.FromArgb(0xF3, 0xF5, 0xF8),
            _ => e.CellStyle.BackColor,
        };

        if (row.Revised.Length > 0 && _checkGrid.Columns[e.ColumnIndex].DataPropertyName == nameof(CheckRow.Revised))
        {
            e.CellStyle.ForeColor = Color.FromArgb(0x1F, 0x6B, 0x3B);
            e.CellStyle.Font = RevisedFont;
        }
    }

    private FetchRow? SelectedFetch() =>
        _fetchGrid?.CurrentRow?.DataBoundItem as FetchRow;

    private ParamCheck? SelectedCheck() =>
        (_checkGrid?.CurrentRow?.DataBoundItem as CheckRow)?.Check;

    private void ShowRevisionEditor(ParamCheck? check)
    {
        if (_revisionOriginal is null) return;

        if (check is null)
        {
            _revisionOriginal.Text = _revisionDefault.Text = _revisionRange.Text =
                _revisionUnit.Text = _revisionReason.Text = _revisionExcerpt.Text = string.Empty;
            _revisionState.Text = string.Empty;
            return;
        }

        var p = check.Param;
        _revisionOriginal.Text = string.Join(Environment.NewLine, new[]
        {
            $"{p.Id}　{p.Name}",
            $"既定値: {p.Default}",
            $"範囲・上限: {p.Range}　／　単位: {p.Unit}",
        });

        var revision = _revisions.GetParam(p.Id);
        _revisionDefault.Text = revision?.Default ?? p.Default;
        _revisionRange.Text = revision?.Range ?? p.Range;
        _revisionUnit.Text = revision?.Unit ?? p.Unit;
        _revisionReason.Text = revision?.Reason ?? string.Empty;
        _revisionExcerpt.Text = check.Result.Excerpt.Length > 0
            ? check.Result.Excerpt
            : check.Result.Kind == MatchKind.NotFetched
                ? "この出典はまだ取り込んでいません。"
                : "照合語が本文に見つかりませんでした。";

        _revisionState.Text = revision is null
            ? $"判定 {check.Kind}（照合語 {check.Result.Tokens}）"
            : $"更新済 {revision.UpdatedAt:yyyy-MM-dd HH:mm}　判定 {check.Kind}";
    }

    private void FillRevisionFromOriginal()
    {
        if (SelectedCheck() is not { } check) return;
        _revisionDefault.Text = check.Param.Default;
        _revisionRange.Text = check.Param.Range;
        _revisionUnit.Text = check.Param.Unit;
    }

    private void SaveRevision()
    {
        if (SelectedCheck() is not { } check)
        {
            Inform("更新するパラメータを選んでください。", "値の更新");
            return;
        }

        _revisions.SetParam(check.Param, new ParamRevision
        {
            Default = _revisionDefault.Text,
            Range = _revisionRange.Text,
            Unit = _revisionUnit.Text,
            Reason = _revisionReason.Text.Trim(),
            Evidence = check.Result.Excerpt,
            SourceId = check.SourceId,
        });

        SaveRevisionsQuietly();
        ReloadParamGrid();
        ReloadRefreshTab();
        RefreshStatus();
    }

    private void RevertRevision()
    {
        if (SelectedCheck() is not { } check) return;
        if (!_revisions.IsRevised(check.Param))
        {
            Inform("このパラメータは更新していません。", "値の更新");
            return;
        }

        _revisions.RemoveParam(check.Param.Id);
        SaveRevisionsQuietly();
        ReloadParamGrid();
        ReloadRefreshTab();
        RefreshStatus();
    }

    private void ApplySelectedSourceDate()
    {
        if (SelectedFetch() is not { } row)
        {
            Inform("出典を選んでください。", "出典の更新日");
            return;
        }

        if (string.IsNullOrWhiteSpace(row.Fetched))
        {
            Inform("この出典はまだ取り込めていません。", "出典の更新日");
            return;
        }

        _revisions.SetSourceUpdated(row.Status.Source, row.Fetched);
        SaveRevisionsQuietly();
        ReloadSourceGrid();
        ReloadRefreshTab();
        RefreshStatus();
    }

    private void ApplyAllSourceDates()
    {
        var targets = _sourceStatuses.Where(s => s.Verdict == SourceVerdict.Updated).ToList();
        if (targets.Count == 0)
        {
            Inform("反映する更新日はありません。", "出典の更新日");
            return;
        }

        if (!Confirm($"ページ更新ありの出典 {targets.Count} 件について、文書更新日を取得した日付へ反映します。よろしいですか？",
                "出典の更新日"))
        {
            return;
        }

        foreach (var target in targets)
        {
            _revisions.SetSourceUpdated(target.Source, target.FetchedUpdated);
        }

        SaveRevisionsQuietly();
        ReloadSourceGrid();
        ReloadRefreshTab();
        RefreshStatus();
    }

    private void ClearRevisions()
    {
        if (_revisions.Count == 0)
        {
            Inform("取り消す更新はありません。", "更新の取り消し");
            return;
        }

        if (!Confirm(
                $"パラメータ {_revisions.ParamCount} 件・出典 {_revisions.SourceCount} 件の更新をすべて取り消し、原本の値に戻します。よろしいですか？",
                "更新の取り消し", destructive: true))
        {
            return;
        }

        _revisions.Clear();
        SaveRevisionsQuietly();
        ReloadParamGrid();
        ReloadSourceGrid();
        ReloadRefreshTab();
        RefreshStatus();
    }

    private void ExportRefreshCsv()
    {
        if (_refreshStore.State.LastRun is null)
        {
            Inform("まだ取り込んでいません。⑦タブで取込を実行してください。", "取込結果の書き出し");
            return;
        }

        // ②の CSV 出力と同じく、画面に出ている行をそのまま書き出す。
        // 絞り込みで 0 件になった側は見出しごと省く。
        var sources = _fetchRows.Select(r => r.Status).ToList();
        var checks = _checkRows.Select(r => r.Check).ToList();
        if (sources.Count == 0 && checks.Count == 0)
        {
            Inform("書き出す行がありません。絞り込みを見直してください。", "取込結果の書き出し");
            return;
        }

        var path = AskSavePath($"取込結果_{DateTime.Now:yyyyMMdd}.csv");
        if (path is null) return;

        var parts = new List<string>();
        if (sources.Count > 0) parts.Add(Exporter.SourceStatusToCsv(sources));
        if (checks.Count > 0) parts.Add(Exporter.ParamChecksToCsv(checks));

        Exporter.WriteCsv(path, string.Join(Environment.NewLine, parts));
        Notify($"出典 {sources.Count} 件・パラメータ {checks.Count} 件を書き出しました。", path);
    }

    private void OpenRefreshFolder()
    {
        var dir = Path.GetDirectoryName(_refreshStore.Path);
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{dir}\"")
        {
            UseShellExecute = true,
        });
    }

    private void SaveRevisionsQuietly()
    {
        try
        {
            _revisions.Save();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"更新を保存できませんでした。{Environment.NewLine}{ex.Message}", "更新の保存",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
