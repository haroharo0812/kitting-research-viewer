using System.Drawing;
using KittingViewer.App.Controls;
using KittingViewer.Core;

namespace KittingViewer.App;

/// <summary>① 技術仕様書タブ。左の目次で章・節を選び、右に本文を組んで見せる。</summary>
internal sealed partial class MainForm
{
    private TreeView _specTree = null!;
    private TextBox _specFilter = null!;
    private BlockView _specView = null!;
    private Label _specHeader = null!;
    private Label _specHint = null!;
    private string _specKeyword = string.Empty;

    private void BuildSpecTab(TabPage page)
    {
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterWidth = 6,
        };

        // ---- 左：目次 ----
        var leftPanel = new Panel { Dock = DockStyle.Fill };

        _specFilter = new TextBox
        {
            Dock = DockStyle.Top,
            PlaceholderText = "目次と本文を絞り込む（空白区切りで AND）",
            Font = new Font("Yu Gothic UI", 9F),
        };
        _specFilter.TextChanged += (_, _) => ApplySpecFilter();

        _specTree = new TreeView
        {
            Dock = DockStyle.Fill,
            HideSelection = false,
            ShowLines = true,
            ShowPlusMinus = true,
            ShowRootLines = true,
            Indent = 16,
            ItemHeight = 22,
            Font = new Font("Yu Gothic UI", 9F),
            BorderStyle = BorderStyle.FixedSingle,
        };
        _specTree.AfterSelect += SpecTree_AfterSelect;

        var treeLabel = SectionLabel("目次（全 " + _data.Chapters.Count + " 章）");

        leftPanel.Controls.Add(_specTree);
        leftPanel.Controls.Add(_specFilter);
        leftPanel.Controls.Add(treeLabel);

        // ---- 右：本文 ----
        var rightPanel = new Panel { Dock = DockStyle.Fill };

        _specHeader = new Label
        {
            Dock = DockStyle.Top,
            Height = 28,
            Font = new Font("Yu Gothic UI", 10F, FontStyle.Bold),
            ForeColor = BlockView.Accent,
            TextAlign = ContentAlignment.MiddleLeft,
            Text = "章を選んでください",
        };

        _specHint = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 22,
            ForeColor = Color.FromArgb(0x44, 0x55, 0x6A),
            TextAlign = ContentAlignment.MiddleLeft,
            Text = "本文の表と段落は選択してコピーできます。［ファイル］→［表示中の章をテキスト出力］で保存できます。",
        };

        _specView = new BlockView { Dock = DockStyle.Fill };

        rightPanel.Controls.Add(_specView);
        rightPanel.Controls.Add(_specHint);
        rightPanel.Controls.Add(_specHeader);

        split.Panel1.Controls.Add(leftPanel);
        split.Panel2.Controls.Add(rightPanel);
        page.Controls.Add(split);

        // SplitterDistance は生成時に効かないことがあるので、表示直後に割合で決める
        page.HandleCreated += (_, _) => BeginInvoke(() =>
        {
            split.SplitterDistance = Math.Max(240, (int)(split.Width * 0.26));
            split.Panel1MinSize = 200;
            split.Panel2MinSize = 420;
        });

        BuildSpecTree(string.Empty);
        if (_specTree.Nodes.Count > 0)
        {
            _specTree.SelectedNode = _specTree.Nodes[0];
        }
    }

    private void BuildSpecTree(string keyword)
    {
        _specTree.BeginUpdate();
        _specTree.Nodes.Clear();

        foreach (var chapter in _data.Chapters)
        {
            var chapterHit = Query.Matches(ChapterHaystack(chapter), keyword);
            var sections = chapter.Blocks
                .Where(b => b.Kind == "h3")
                .Select(b => b.Text)
                .ToList();

            var matchedSections = string.IsNullOrWhiteSpace(keyword)
                ? sections
                : sections.Where(s => Query.Matches(s, keyword)).ToList();

            if (!chapterHit && matchedSections.Count == 0) continue;

            var node = new TreeNode($"第{chapter.No}章 {chapter.ShortTitle}") { Tag = chapter.No };
            foreach (var section in string.IsNullOrWhiteSpace(keyword) ? sections : matchedSections)
            {
                node.Nodes.Add(new TreeNode(section) { Tag = chapter.No });
            }

            _specTree.Nodes.Add(node);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            _specTree.ExpandAll();
        }

        _specTree.EndUpdate();
    }

    private static string ChapterHaystack(Chapter chapter)
    {
        var texts = chapter.Blocks.SelectMany(Query.BlockTexts);
        return chapter.Title + " " + string.Join(' ', texts);
    }

    private void ApplySpecFilter()
    {
        _specKeyword = _specFilter.Text.Trim();
        var selected = _specTree.SelectedNode?.Tag as int?;
        BuildSpecTree(_specKeyword);

        var node = FindChapterNode(selected ?? 0) ?? (_specTree.Nodes.Count > 0 ? _specTree.Nodes[0] : null);
        if (node is not null)
        {
            _specTree.SelectedNode = node;
        }
        else
        {
            _specView.Show(null);
            _specHeader.Text = "該当する章がありません";
        }
    }

    private TreeNode? FindChapterNode(int chapterNo) =>
        _specTree.Nodes.Cast<TreeNode>().FirstOrDefault(n => n.Tag is int no && no == chapterNo);

    private void SpecTree_AfterSelect(object? sender, TreeViewEventArgs e)
    {
        if (e.Node?.Tag is not int chapterNo) return;

        var chapter = _data.FindChapter(chapterNo);
        if (chapter is null) return;

        _specHeader.Text = $"{chapter.Title}　（ブロック {chapter.Blocks.Count} 個／表 {chapter.Blocks.Count(b => b.Kind == "table")} 個）";
        _specView.Show(chapter, _specKeyword);
        RefreshStatus();
    }

    /// <summary>章を選び、必要なら検索語で色を付ける。他タブからの移動でも使う。</summary>
    private void SelectChapter(int chapterNo, string keyword = "")
    {
        if (!string.IsNullOrEmpty(keyword))
        {
            _specKeyword = keyword;
            _specFilter.Text = string.Empty;   // 目次は絞らず、本文だけ色を付ける
            BuildSpecTree(string.Empty);
        }

        var node = FindChapterNode(chapterNo);
        if (node is null) return;

        _specTree.SelectedNode = node;
        node.EnsureVisible();
        _specView.Show(_data.FindChapter(chapterNo), _specKeyword);
    }
}
