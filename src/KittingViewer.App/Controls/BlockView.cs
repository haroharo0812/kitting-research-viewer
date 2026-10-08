using System.Drawing;
using KittingViewer.Core;

namespace KittingViewer.App.Controls;

/// <summary>
/// 技術仕様書の 1 章分を描く表示領域。
/// 見出し・段落・箇条書き・表・注意枠を、HTML 版と同じ体裁で並べる。
/// </summary>
internal sealed class BlockView : Panel
{
    internal static readonly Color Accent = Color.FromArgb(0x1F, 0x4E, 0x79);
    internal static readonly Color Accent2 = Color.FromArgb(0x2B, 0x6C, 0xB0);
    internal static readonly Color LineColor = Color.FromArgb(0xD7, 0xDE, 0xE7);
    internal static readonly Color HeadBack = Color.FromArgb(0x1F, 0x4E, 0x79);
    internal static readonly Color SubBack = Color.FromArgb(0xE8, 0xEE, 0xF5);
    internal static readonly Color NoteBack = Color.FromArgb(0xEE, 0xF4, 0xFB);
    internal static readonly Color WarnBack = Color.FromArgb(0xFF, 0xF8, 0xE6);
    internal static readonly Color WarnLine = Color.FromArgb(0xE0, 0xB9, 0x5C);
    internal static readonly Color Highlight = Color.FromArgb(0xFF, 0xF1, 0x76);

    private const int Gap = 14;

    private readonly Font _body = new("Yu Gothic UI", 10F);
    private readonly Font _bodyBold = new("Yu Gothic UI", 10F, FontStyle.Bold);
    private readonly Font _mono = new("Consolas", 9.5F);
    private readonly Font _monoBold = new("Consolas", 9.5F, FontStyle.Bold);
    private readonly Font _h3 = new("Yu Gothic UI", 12F, FontStyle.Bold);
    private readonly Font _h4 = new("Yu Gothic UI", 10.5F, FontStyle.Bold);
    private readonly Font _small = new("Yu Gothic UI", 9F);
    private readonly Font _cell = new("Yu Gothic UI", 9F);
    private readonly Font _cellBold = new("Yu Gothic UI", 9F, FontStyle.Bold);

    private Chapter? _chapter;
    private string _keyword = string.Empty;
    private int _renderedWidth = -1;

    public BlockView()
    {
        AutoScroll = true;
        BackColor = Color.White;
        DoubleBuffered = true;
        Padding = new Padding(0);
    }

    /// <summary>いま表示している章。</summary>
    public Chapter? Chapter => _chapter;

    /// <summary>章を表示する。keyword を渡すと該当箇所を黄色くする。</summary>
    public void Show(Chapter? chapter, string keyword = "")
    {
        _chapter = chapter;
        _keyword = keyword ?? string.Empty;
        Rebuild();
    }

    public void SetKeyword(string keyword)
    {
        _keyword = keyword ?? string.Empty;
        Rebuild();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);

        // 幅が変わったときだけ組み直す（高さ変化やスクロールでは組み直さない）
        if (_chapter is not null && Math.Abs(ContentWidth - _renderedWidth) > 4)
        {
            Rebuild();
        }
    }

    private int ContentWidth => Math.Max(240, ClientSize.Width - SystemInformation.VerticalScrollBarWidth - Gap * 2);

    private void Rebuild()
    {
        SuspendLayout();
        AutoScrollPosition = new Point(0, 0);
        foreach (Control c in Controls)
        {
            c.Dispose();
        }

        Controls.Clear();

        if (_chapter is null)
        {
            ResumeLayout();
            return;
        }

        var width = ContentWidth;
        _renderedWidth = width;
        var y = Gap;

        y = AddChapterTitle(_chapter, y, width);
        y = AddBlocks(this, _chapter.Blocks, y, width, Gap);

        // 末尾の余白
        var spacer = new Panel { Left = Gap, Top = y, Width = width, Height = Gap * 2, BackColor = BackColor };
        Controls.Add(spacer);

        ResumeLayout();
        PerformLayout();
    }

    private int AddChapterTitle(Chapter chapter, int y, int width)
    {
        var label = new Label
        {
            Text = chapter.Title,
            Font = new Font("Yu Gothic UI", 14F, FontStyle.Bold),
            ForeColor = Accent,
            BackColor = SubBack,
            Left = Gap,
            Top = y,
            Width = width,
            Padding = new Padding(10, 8, 8, 8),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        label.Height = TextRenderer.MeasureText(chapter.Title, label.Font, new Size(width - 20, 0),
            TextFormatFlags.WordBreak).Height + 18;
        Controls.Add(label);

        var rule = new Panel { Left = Gap, Top = label.Bottom, Width = width, Height = 3, BackColor = Accent };
        Controls.Add(rule);
        return rule.Bottom + 10;
    }

    /// <summary>ブロック列を親へ積む。戻り値は次の y 座標。</summary>
    private int AddBlocks(Control parent, IEnumerable<Block> blocks, int y, int width, int left)
    {
        foreach (var block in blocks)
        {
            y = AddBlock(parent, block, y, width, left);
        }

        return y;
    }

    private int AddBlock(Control parent, Block block, int y, int width, int left)
    {
        switch (block.Kind)
        {
            case "h3":
                return AddHeading(parent, block.Text, _h3, Accent, y, width, left, underline: true);

            case "h4":
                return AddHeading(parent, block.Text, _h4, Accent2, y, width, left, underline: false);

            case "p":
                return AddRich(parent, rtb => FillRuns(rtb, block.Runs), y, width, left, 8);

            case "tagline":
                return AddRich(parent, rtb =>
                {
                    rtb.SelectionAlignment = HorizontalAlignment.Right;
                    rtb.SelectionColor = Color.FromArgb(0x5A, 0x6B, 0x7D);
                    rtb.SelectionFont = _small;
                    rtb.AppendText(block.Text);
                }, y, width, left, 12);

            case "list":
                return AddRich(parent, rtb => FillList(rtb, block), y, width, left, 10);

            case "table":
                return AddTable(parent, block, y, width, left);

            case "note":
            case "warn":
                return AddCallout(parent, block, y, width, left);

            default:
                return y;
        }
    }

    private int AddHeading(Control parent, string text, Font font, Color color, int y, int width, int left, bool underline)
    {
        var label = new Label
        {
            Text = text,
            Font = font,
            ForeColor = color,
            Left = left,
            Top = y + 8,
            Width = width,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
        };
        label.Height = TextRenderer.MeasureText(text, font, new Size(width, 0), TextFormatFlags.WordBreak).Height + 6;
        parent.Controls.Add(label);

        var bottom = label.Bottom;
        if (underline)
        {
            var rule = new Panel { Left = left, Top = bottom + 2, Width = width, Height = 1, BackColor = LineColor };
            parent.Controls.Add(rule);
            bottom = rule.Bottom;
        }

        return bottom + 6;
    }

    /// <summary>読み取り専用のリッチテキストを 1 段落ぶん置く。高さは中身に合わせる。</summary>
    private int AddRich(Control parent, Action<RichTextBox> fill, int y, int width, int left, int gap)
    {
        var rtb = new RichTextBox
        {
            Left = left,
            Top = y,
            Width = width,
            Height = 24,
            BorderStyle = BorderStyle.None,
            ReadOnly = true,
            BackColor = parent is Panel p && p.BackColor != Color.Empty && p != this ? p.BackColor : Color.White,
            Font = _body,
            WordWrap = true,
            ScrollBars = RichTextBoxScrollBars.None,
            TabStop = false,
            DetectUrls = false,
        };

        var measured = 24;
        void OnResized(object? _, ContentsResizedEventArgs e) => measured = e.NewRectangle.Height;
        rtb.ContentsResized += OnResized;

        parent.Controls.Add(rtb);   // 親に載せてから流し込まないと折り返し幅が決まらない
        fill(rtb);
        HighlightIn(rtb);

        rtb.ContentsResized -= OnResized;
        rtb.Height = Math.Max(20, measured + 6);
        rtb.SelectionStart = 0;
        rtb.SelectionLength = 0;
        return rtb.Bottom + gap;
    }

    private void FillRuns(RichTextBox rtb, IEnumerable<Run>? runs)
    {
        foreach (var run in runs ?? [])
        {
            rtb.SelectionStart = rtb.TextLength;
            rtb.SelectionLength = 0;
            rtb.SelectionFont = run.C ? (run.B ? _monoBold : _mono) : (run.B ? _bodyBold : _body);
            rtb.SelectionColor = run.C ? Color.FromArgb(0x1F, 0x38, 0x64) : Color.Black;
            rtb.SelectionBackColor = run.C ? Color.FromArgb(0xF2, 0xF4, 0xF7) : rtb.BackColor;
            rtb.AppendText(run.T.Replace(Run.BreakMark, '\n'));
        }
    }

    private void FillList(RichTextBox rtb, Block block)
    {
        var index = 1;
        foreach (var item in block.Items ?? [])
        {
            if (rtb.TextLength > 0) rtb.AppendText("\n");
            rtb.SelectionStart = rtb.TextLength;
            rtb.SelectionLength = 0;
            rtb.SelectionIndent = 18;
            rtb.SelectionHangingIndent = 16;
            rtb.SelectionFont = _body;
            rtb.SelectionColor = Accent2;
            rtb.AppendText(block.Ordered ? $"{index++}. " : "■ ");
            FillRuns(rtb, item);
        }
    }

    private int AddTable(Control parent, Block block, int y, int width, int left)
    {
        var headRow = block.Head?.FirstOrDefault();
        var rows = block.Rows ?? [];
        var columnCount = Math.Max(
            headRow?.Sum(c => Math.Max(1, c.Span)) ?? 0,
            rows.Count > 0 ? rows.Max(r => r.Sum(c => Math.Max(1, c.Span))) : 0);
        if (columnCount == 0) return y;

        var grid = new DataGridView
        {
            Left = left,
            Top = y,
            Width = width,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            ScrollBars = ScrollBars.None,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            GridColor = LineColor,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            EnableHeadersVisualStyles = false,
            TabStop = false,
            Font = _cell,
        };
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.DefaultCellStyle.Font = _cell;
        grid.DefaultCellStyle.Padding = new Padding(4, 3, 4, 3);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0xDC, 0xE7, 0xF4);
        grid.DefaultCellStyle.SelectionForeColor = Color.Black;
        grid.ColumnHeadersDefaultCellStyle.BackColor = HeadBack;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Font = _cellBold;
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = HeadBack;

        var weights = Weights(block, columnCount);
        for (var i = 0; i < columnCount; i++)
        {
            var header = headRow is not null && i < headRow.Count ? headRow[i].Text : string.Empty;
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = header,
                FillWeight = weights[i],
                SortMode = DataGridViewColumnSortMode.NotSortable,
            });
        }

        grid.ColumnHeadersVisible = headRow is not null;

        foreach (var row in rows)
        {
            var values = new string[columnCount];
            var index = 0;
            foreach (var cell in row)
            {
                if (index >= columnCount) break;
                values[index] = cell.Text;
                index += Math.Max(1, cell.Span);
            }

            var added = grid.Rows.Add(values.Select(v => (object)(v ?? string.Empty)).ToArray());

            var col = 0;
            foreach (var cell in row)
            {
                if (col >= columnCount) break;
                var target = grid.Rows[added].Cells[col];
                if (cell.Head)
                {
                    target.Style.BackColor = SubBack;
                    target.Style.Font = _cellBold;
                }
                else if (cell.Runs.Count > 0 && cell.Runs.All(r => r.B))
                {
                    target.Style.Font = _cellBold;
                }

                var text = cell.Text;
                if (text.Contains("非サポート"))
                {
                    target.Style.ForeColor = Color.FromArgb(0x8F, 0x2B, 0x2B);
                }
                else if (text.Contains("未確認"))
                {
                    target.Style.ForeColor = Color.FromArgb(0x7A, 0x5A, 0x12);
                }

                if (!string.IsNullOrEmpty(_keyword) && Query.Matches(text, _keyword))
                {
                    target.Style.BackColor = Highlight;
                }

                col += Math.Max(1, cell.Span);
            }
        }

        parent.Controls.Add(grid);
        grid.AutoResizeRows(DataGridViewAutoSizeRowsMode.AllCells);
        grid.ClearSelection();
        grid.CurrentCell = null;   // 先頭セルが選択色で塗られるのを防ぐ

        var height = (grid.ColumnHeadersVisible ? grid.ColumnHeadersHeight : 0) + 2;
        foreach (DataGridViewRow r in grid.Rows) height += r.Height;
        grid.Height = height;

        return grid.Bottom + 12;
    }

    private static float[] Weights(Block block, int columnCount)
    {
        var weights = new float[columnCount];
        var given = block.Widths ?? [];
        var known = 0f;
        var unknown = 0;

        for (var i = 0; i < columnCount; i++)
        {
            var w = i < given.Count ? given[i] : 0;
            weights[i] = w;
            if (w > 0) known += w; else unknown++;
        }

        if (unknown == columnCount)
        {
            for (var i = 0; i < columnCount; i++) weights[i] = 100f / columnCount;
            return weights;
        }

        // 幅指定のない列には残りを均等に割る（指定側は全体の 7 割まで）
        var share = unknown == 0 ? 0 : Math.Max(15f, (known * 0.42f) / unknown);
        for (var i = 0; i < columnCount; i++)
        {
            if (weights[i] <= 0) weights[i] = share;
        }

        return weights;
    }

    private int AddCallout(Control parent, Block block, int y, int width, int left)
    {
        var isWarn = block.Kind == "warn";
        var back = isWarn ? WarnBack : NoteBack;

        var box = new Panel
        {
            Left = left,
            Top = y + 2,
            Width = width,
            BackColor = back,
            Padding = new Padding(0),
        };

        var bar = new Panel
        {
            Left = 0,
            Top = 0,
            Width = 5,
            BackColor = isWarn ? WarnLine : Accent2,
        };
        box.Controls.Add(bar);

        const int inner = 12;
        var innerLeft = bar.Width + inner;
        var innerWidth = Math.Max(160, width - innerLeft - inner);

        var caption = new Label
        {
            Text = isWarn ? "【注意】" : "【補足】",
            Font = _bodyBold,
            ForeColor = isWarn ? Color.FromArgb(0x7A, 0x5A, 0x12) : Accent,
            Left = innerLeft,
            Top = 10,
            Width = innerWidth,
            Height = 22,
            BackColor = back,
        };
        box.Controls.Add(caption);

        var innerY = caption.Bottom + 4;
        innerY = AddBlocks(box, block.Blocks ?? [], innerY, innerWidth, innerLeft);

        box.Height = innerY + 6;
        bar.Height = box.Height;
        parent.Controls.Add(box);
        return box.Bottom + 12;
    }

    private void HighlightIn(RichTextBox rtb)
    {
        if (string.IsNullOrWhiteSpace(_keyword)) return;

        foreach (var word in _keyword.Split([' ', '　'], StringSplitOptions.RemoveEmptyEntries))
        {
            var from = 0;
            while (from < rtb.TextLength)
            {
                var at = rtb.Find(word, from, RichTextBoxFinds.None);
                if (at < 0) break;
                rtb.SelectionStart = at;
                rtb.SelectionLength = word.Length;
                rtb.SelectionBackColor = Highlight;
                from = at + word.Length;
            }
        }

        rtb.SelectionStart = 0;
        rtb.SelectionLength = 0;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _body.Dispose();
            _bodyBold.Dispose();
            _mono.Dispose();
            _monoBold.Dispose();
            _h3.Dispose();
            _h4.Dispose();
            _small.Dispose();
            _cell.Dispose();
            _cellBold.Dispose();
        }

        base.Dispose(disposing);
    }
}
