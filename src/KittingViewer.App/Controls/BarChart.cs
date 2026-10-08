using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace KittingViewer.App.Controls;

internal sealed record BarItem(string Label, int Value, string? Note = null, Color? Color = null);

/// <summary>横棒グラフ。区分別の件数や確認状況の進みぐあいを描く。</summary>
internal sealed class BarChart : Control
{
    private readonly Font _label = new("Yu Gothic UI", 9F);
    private readonly Font _value = new("Yu Gothic UI", 9F, FontStyle.Bold);
    private IReadOnlyList<BarItem> _items = [];

    public BarChart()
    {
        DoubleBuffered = true;
        BackColor = Color.White;
        LabelWidth = 150;
        RowHeight = 22;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int LabelWidth { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int RowHeight { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title { get; set; } = string.Empty;

    public void SetItems(IEnumerable<BarItem> items)
    {
        _items = items.ToList();
        Height = Math.Max(60, _items.Count * RowHeight + (string.IsNullOrEmpty(Title) ? 12 : 34));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        var top = 6;
        if (!string.IsNullOrEmpty(Title))
        {
            using var titleFont = new Font("Yu Gothic UI", 10F, FontStyle.Bold);
            TextRenderer.DrawText(g, Title, titleFont, new Point(4, 4), BlockView.Accent);
            top = 28;
        }

        if (_items.Count == 0) return;

        var max = Math.Max(1, _items.Max(i => i.Value));
        var barLeft = LabelWidth + 8;
        var barArea = Math.Max(40, Width - barLeft - 72);

        for (var i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            var y = top + i * RowHeight;
            var rect = new Rectangle(4, y, LabelWidth, RowHeight - 4);
            TextRenderer.DrawText(g, item.Label, _label, rect, Color.FromArgb(0x16, 0x20, 0x2C),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var barWidth = Math.Max(2, (int)(barArea * (item.Value / (double)max)));
            var bar = new Rectangle(barLeft, y + 3, barWidth, RowHeight - 10);
            using var brush = new SolidBrush(item.Color ?? BlockView.Accent2);
            g.FillRectangle(brush, bar);

            var text = item.Note is null ? item.Value.ToString() : $"{item.Value}　{item.Note}";
            TextRenderer.DrawText(g, text, _value,
                new Rectangle(bar.Right + 6, y, Width - bar.Right - 8, RowHeight - 4),
                Color.FromArgb(0x44, 0x55, 0x6A),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _label.Dispose();
            _value.Dispose();
        }

        base.Dispose(disposing);
    }
}
