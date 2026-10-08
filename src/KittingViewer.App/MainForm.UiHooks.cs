using KittingViewer.App.Controls;
using KittingViewer.Core;

namespace KittingViewer.App;

/// <summary>
/// 画面の自動確認（UiSmoke）から操作するための入り口。
/// 製品としての機能ではなく、検証で同じ手順を再現するために切り出している。
/// </summary>
internal sealed partial class MainForm
{
    internal void SmokeSelectTab(int index)
    {
        _tabs.SelectedIndex = Math.Clamp(index, 0, _tabs.TabPages.Count - 1);
    }

    internal string SmokeCurrentTabText => _tabs.SelectedTab?.Text ?? string.Empty;

    internal void SmokeSelectChapter(int chapterNo, string keyword = "") => SelectChapter(chapterNo, keyword);

    internal void SmokeFilterSpecTree(string keyword)
    {
        _specFilter.Text = keyword;
        ApplySpecFilter();
    }

    internal int SmokeSpecTreeNodeCount => _specTree.Nodes.Count;

    internal int SmokeSpecControlCount => _specView.Controls.Count;

    internal int SmokeSpecTableCount => _specView.Controls.OfType<DataGridView>().Count();

    internal string SmokeSpecHeader => _specHeader.Text;

    internal void SmokeSetParamFilter(string? group = null, string? flag = null, string? keyword = null,
        bool onlyFlagged = false, string? status = null)
    {
        _paramGroup.SelectedIndex = group is null
            ? 0
            : Math.Max(0, _paramGroup.Items.Cast<string>().ToList().FindIndex(s => s.StartsWith(group, StringComparison.Ordinal)));
        _paramFlag.SelectedItem = flag ?? Query.AnyFlag;
        _paramStatus.SelectedItem = status ?? Query.AnyFlag;
        _paramOnlyFlagged.Checked = onlyFlagged;
        _paramKeyword.Text = keyword ?? string.Empty;
        ReloadParamGrid();
    }

    internal int SmokeParamRowCount => _paramRows.Count;

    internal string SmokeParamCountText => _paramCount.Text;

    internal void SmokeSelectParam(string paramId) => SelectParam(paramId);

    internal string SmokeParamDetailName => _detailName.Text;

    internal void SmokeSetReview(string paramId, string status, string memo, string reviewer)
    {
        SelectParam(paramId);
        _reviewStatusBox.SelectedItem = status;
        _reviewMemo.Text = memo;
        _reviewer.Text = reviewer;
        SaveCurrentReview();
    }

    internal string SmokeReviewStatusOf(string paramId) => _review.StatusOf(paramId);

    internal void SmokeSelectSource(string sourceId) => SelectSource(sourceId);

    internal int SmokeSourceParamListCount => _sourceParams.Items.Count;

    internal void SmokeSearch(string keyword)
    {
        _searchBox.Text = keyword;
        RunSearch();
    }

    internal int SmokeHitCount => _hits.Count;

    internal string SmokeSearchCountText => _searchCount.Text;

    internal void SmokeJumpToFirstHit()
    {
        if (_searchGrid.Rows.Count == 0) return;
        _searchGrid.ClearSelection();
        _searchGrid.Rows[0].Selected = true;
        _searchGrid.CurrentCell = _searchGrid.Rows[0].Cells[0];
        JumpToHit();
    }

    internal int SmokeReviewRowCount => _reviewRows.Count;

    internal string SmokeReviewSummary => _reviewSummary.Text;

    internal string SmokeStatusRight => _statusRight.Text ?? string.Empty;

    internal void SmokeReloadReview() => ReloadReviewTab();

    // ---------------- ⑦ 最新仕様の取込 ----------------

    /// <summary>取込を実行する。確認の窓は出さない。</summary>
    internal async Task SmokeRefreshAsync(bool changedOnly = false)
    {
        _suppressPrompts = true;
        try
        {
            await RunRefreshAsync(changedOnly);
        }
        finally
        {
            _suppressPrompts = false;
        }
    }

    internal string SmokeRefreshSummary => _refreshSummary.Text;

    internal string SmokeRefreshProgress => _refreshProgress.Text;

    internal int SmokeFetchRowCount => _fetchRows.Count;

    internal int SmokeCheckRowCount => _checkRows.Count;

    internal IReadOnlyDictionary<string, int> SmokeVerdictCounts => RefreshReport.VerdictCounts(_sourceStatuses);

    internal IReadOnlyDictionary<string, int> SmokeMatchCounts => RefreshReport.MatchCounts(_checks);

    internal void SmokeRefreshFilter(bool onlyChanged, bool onlyNeedsLook)
    {
        _refreshOnlyChanged.Checked = onlyChanged;
        _refreshOnlyNeedsLook.Checked = onlyNeedsLook;
        BindRefreshGrids();
    }

    internal void SmokeSelectCheck(string paramId)
    {
        SelectCheckRow(paramId);
        ShowRevisionEditor(SelectedCheck());
    }

    internal void SmokeSaveRevision(string paramId, string newDefault, string newRange, string reason)
    {
        _suppressPrompts = true;
        try
        {
            SmokeSelectCheck(paramId);
            _revisionDefault.Text = newDefault;
            _revisionRange.Text = newRange;
            _revisionReason.Text = reason;
            SaveRevision();
        }
        finally
        {
            _suppressPrompts = false;
        }
    }

    internal void SmokeRevertRevision(string paramId)
    {
        _suppressPrompts = true;
        try
        {
            SmokeSelectCheck(paramId);
            RevertRevision();
        }
        finally
        {
            _suppressPrompts = false;
        }
    }

    internal void SmokeApplyAllSourceDates()
    {
        _suppressPrompts = true;
        try
        {
            ApplyAllSourceDates();
        }
        finally
        {
            _suppressPrompts = false;
        }
    }

    internal string SmokeParamGridDefaultOf(string paramId) =>
        _paramRows.FirstOrDefault(r => r.Id == paramId)?.Default ?? string.Empty;

    internal string SmokeSourceUpdatedOf(string sourceId) =>
        _sourceRows.FirstOrDefault(r => r.Id == sourceId)?.Updated ?? string.Empty;

    internal int SmokeRevisionCount => _revisions.Count;
}
