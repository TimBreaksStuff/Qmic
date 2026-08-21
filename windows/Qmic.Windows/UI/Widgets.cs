using System.ComponentModel;

namespace Qmic.UI;

/// A text or glyph button with no chrome until hovered, then a rounded
/// highlight — the panel's only button style.
sealed class FlatButton : Control
{
    public FlatButton(string text, Font font, Color foreground)
    {
        Text = text;
        Font = font;
        ForeColor = foreground;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
        Height = 24;
        Width = TextRenderer.MeasureText(text, font).Width + 16;
    }

    bool hovering;

    protected override void OnPaint(PaintEventArgs e)
    {
        if (hovering) Theme.FillRounded(e.Graphics, Theme.Hover, new Rectangle(0, 0, Width, Height), 6);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, Width, Height), ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void OnMouseEnter(EventArgs e) { hovering = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { hovering = false; Invalidate(); }
}

/// A flat slider. WinForms' TrackBar cannot be themed, and the panel is dark on
/// most machines.
sealed class SliderControl : Control
{
    public SliderControl()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
        Height = 18;
    }

    float value;
    bool dragging;

    /// 0...1. Setting this does not raise <see cref="ValueChanged"/>.
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float Value
    {
        get => value;
        set { this.value = Math.Clamp(value, 0, 1); Invalidate(); }
    }

    public event Action<float>? ValueChanged;

    protected override void OnPaint(PaintEventArgs e)
    {
        var trackY = Height / 2 - 2;
        var track = new Rectangle(0, trackY, Width, 4);
        Theme.FillRounded(e.Graphics, Theme.Dragged, track, 2);
        var filled = (int)(Width * value);
        if (filled > 4)
            Theme.FillRounded(e.Graphics, Enabled ? Theme.Accent : Theme.Tertiary,
                new Rectangle(0, trackY, filled, 4), 2);
        var knobX = Math.Clamp(filled - 5, 0, Width - 10);
        Theme.FillRounded(e.Graphics, Enabled ? Theme.Text : Theme.Tertiary,
            new Rectangle(knobX, Height / 2 - 5, 10, 10), 5);
    }

    void Apply(int x)
    {
        Value = Width <= 0 ? 0 : x / (float)Width;
        ValueChanged?.Invoke(Value);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (!Enabled || e.Button != MouseButtons.Left) return;
        dragging = true;
        Apply(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (dragging) Apply(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e) => dragging = false;
}
