using Qmic.Audio;

namespace Qmic.UI;

/// The priority list for one direction: owner-drawn rows, click to switch,
/// drag to reorder, right-click for the per-device actions. One control paints
/// every row itself rather than nesting child controls, because the drag maths
/// wants a single coordinate space.
sealed class DeviceListControl : Control
{
    public const int RowHeight = 26;

    List<DeviceRow> rows = [];
    int hoverIndex = -1;
    int dragIndex = -1;
    int dragOffset;
    int pressIndex = -1;
    int pressY;
    bool dragging;

    public event Action<string>? RowSelected;
    public event Action<string>? RowPromoted;
    public event Action<string>? RowIgnored;
    public event Action<int, int>? RowMoved;

    public DeviceListControl()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
    }

    public void SetRows(List<DeviceRow> value)
    {
        rows = value;
        Height = PreferredHeight;
        Invalidate();
    }

    public int PreferredHeight => Math.Max(RowHeight, rows.Count * RowHeight);

    int IndexAt(int y) => rows.Count == 0 ? -1 : Math.Clamp(y / RowHeight, 0, rows.Count - 1);

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        if (rows.Count == 0)
        {
            TextRenderer.DrawText(graphics, "No devices", Theme.DeviceFont,
                new Point(10, 4), Theme.Secondary);
            return;
        }

        for (var index = 0; index < rows.Count; index++)
        {
            if (dragging && index == dragIndex) continue;
            PaintRow(graphics, index, index * RowHeight);
        }
        if (dragging && dragIndex >= 0 && dragIndex < rows.Count)
            PaintRow(graphics, dragIndex, dragIndex * RowHeight + dragOffset);
    }

    void PaintRow(Graphics graphics, int index, int y)
    {
        var row = rows[index];
        var bounds = new Rectangle(0, y, Width, RowHeight - 2);

        if (dragging && index == dragIndex) Theme.FillRounded(graphics, Theme.Dragged, bounds, 6);
        else if (index == hoverIndex) Theme.FillRounded(graphics, Theme.Hover, bounds, 6);

        if (row.IsDefault)
            TextRenderer.DrawText(graphics, Theme.GlyphCheck, Theme.GlyphFont,
                new Rectangle(8, y, 16, RowHeight - 2), Theme.Accent,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);

        var trailing = row.IsPresent ? "" : "not connected";
        var trailingWidth = trailing.Length == 0 ? 0
            : TextRenderer.MeasureText(trailing, Theme.SmallFont).Width + 8;

        TextRenderer.DrawText(graphics, row.Name, Theme.DeviceFont,
            new Rectangle(28, y, Math.Max(10, Width - 36 - trailingWidth), RowHeight - 2),
            row.IsPresent ? Theme.Text : Theme.Tertiary,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        if (trailing.Length > 0)
            TextRenderer.DrawText(graphics, trailing, Theme.SmallFont,
                new Rectangle(Width - trailingWidth - 8, y, trailingWidth, RowHeight - 2),
                Theme.Tertiary, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        pressIndex = IndexAt(e.Y);
        pressY = e.Y;
        dragging = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (pressIndex >= 0 && e.Button == MouseButtons.Left)
        {
            if (!dragging && Math.Abs(e.Y - pressY) > 3)
            {
                dragging = true;
                dragIndex = pressIndex;
            }
            if (dragging)
            {
                dragOffset = e.Y - pressY;
                // Each time the pointer crosses a full row height the move is
                // committed and the offset rebased, so the dragged row keeps
                // tracking the cursor instead of drifting away from it.
                var steps = (int)Math.Round(dragOffset / (double)RowHeight);
                var target = Math.Clamp(dragIndex + steps, 0, rows.Count - 1);
                if (target != dragIndex)
                {
                    RowMoved?.Invoke(dragIndex, target);
                    dragOffset -= (target - dragIndex) * RowHeight;
                    pressY += (target - dragIndex) * RowHeight;
                    dragIndex = target;
                }
                Invalidate();
                return;
            }
        }

        var index = IndexAt(e.Y);
        if (index == hoverIndex) return;
        hoverIndex = index;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        var wasDragging = dragging;
        var index = pressIndex;
        pressIndex = -1;
        dragging = false;
        dragIndex = -1;
        dragOffset = 0;
        Invalidate();

        if (e.Button != MouseButtons.Left || wasDragging) return;
        if (index >= 0 && index < rows.Count && rows[index].IsPresent)
            RowSelected?.Invoke(rows[index].Id);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hoverIndex = -1;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right) return;
        var index = IndexAt(e.Y);
        if (index < 0 || index >= rows.Count) return;
        var row = rows[index];

        var menu = new ContextMenuStrip();
        menu.Items.Add("Make Top Priority", null, (_, _) => RowPromoted?.Invoke(row.Id));
        if (row.IsPresent) menu.Items.Add("Use Now", null, (_, _) => RowSelected?.Invoke(row.Id));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Ignore This Device", null, (_, _) => RowIgnored?.Invoke(row.Id));
        menu.Show(this, e.Location);
    }
}
