using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Rug;

/// <summary>
/// A drawn slider that only changes while its thumb is dragged. The mouse wheel scrolls the settings page,
/// and clicking the empty track does nothing. It is a plain Control, so there is no native track bar window
/// procedure to subclass or call (the previous subclass caused an access violation).
/// </summary>
internal sealed class DragSlider : Control
{
    private int _minimum;
    private int _maximum = 100;
    private int _value;
    private bool _dragging;

    public DragSlider()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Height = 24;
        Width = 360;
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    public int Minimum
    {
        get => _minimum;
        set
        {
            _minimum = value;
            if (_value < _minimum) Value = _minimum;
            Invalidate();
        }
    }

    public int Maximum
    {
        get => _maximum;
        set
        {
            _maximum = value;
            if (_value > _maximum) Value = _maximum;
            Invalidate();
        }
    }

    public int TickFrequency { get; set; } = 1;

    public int Value
    {
        get => _value;
        set
        {
            int clamped = Math.Clamp(value, _minimum, _maximum);
            if (clamped == _value) return;
            _value = clamped;
            ValueChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }
    }

    public event EventHandler? ValueChanged;

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        int left = 8, right = Math.Max(left + 1, Width - 8), midY = Height / 2;
        int thumbX = ThumbX(left, right);

        using var trackPen = new Pen(Color.FromArgb(190, 190, 190), 4)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        using var fillPen = new Pen(Color.FromArgb(0, 122, 255), 4)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        e.Graphics.DrawLine(trackPen, left, midY, right, midY);
        if (thumbX > left) e.Graphics.DrawLine(fillPen, left, midY, thumbX, midY);

        using var outer = new SolidBrush(Color.FromArgb(0, 122, 255));
        e.Graphics.FillEllipse(outer, thumbX - 8, midY - 8, 16, 16);
        using var inner = new SolidBrush(Color.White);
        e.Graphics.FillEllipse(inner, thumbX - 4, midY - 4, 8, 8);
    }

    private int ThumbX(int left, int right)
    {
        if (_maximum <= _minimum) return left;
        float t = (_value - _minimum) / (float)(_maximum - _minimum);
        return left + (int)Math.Round(t * (right - left));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;

        int left = 8, right = Math.Max(left + 1, Width - 8);
        if (Math.Abs(e.X - ThumbX(left, right)) > 12) return; // only the thumb; track clicks do nothing
        _dragging = true;
        Capture = true;
        Focus();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_dragging) return;

        int left = 8, right = Math.Max(left + 1, Width - 8);
        float t = Math.Clamp((e.X - left) / (float)(right - left), 0f, 1f);
        Value = _minimum + (int)Math.Round(t * (_maximum - _minimum));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e); // the form's MouseUp handler applies the value
        if (e.Button != MouseButtons.Left) return;
        _dragging = false;
        Capture = false;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        // Never change the value; scroll the settings page instead.
        Control? parent = Parent;
        while (parent != null && !(parent is ScrollableControl { AutoScroll: true }))
            parent = parent.Parent;

        if (parent is ScrollableControl scroll)
        {
            int step = Math.Max(20, SystemInformation.MouseWheelScrollLines * 20);
            int target = Math.Clamp(
                scroll.VerticalScroll.Value - e.Delta / 120 * step,
                scroll.VerticalScroll.Minimum,
                Math.Max(scroll.VerticalScroll.Minimum, scroll.VerticalScroll.Maximum - scroll.VerticalScroll.LargeChange + 1));
            scroll.AutoScrollPosition = new Point(0, target);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left)
        {
            Value -= Math.Max(1, TickFrequency);
            e.Handled = true;
            return;
        }
        if (e.KeyCode == Keys.Right)
        {
            Value += Math.Max(1, TickFrequency);
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }
}
