using System.Drawing.Drawing2D;

namespace ReversiHost;

internal sealed class BoardControl : Control
{
    public int[][] Position { get; set; } = Rules.Opening();
    public int[]? LastMove { get; set; }
    private readonly HashSet<Point> legalSquares = new();
    public event Action<int, int>? MoveSelected;

    public void SetInputSide(int? side)
    {
        legalSquares.Clear();
        if (side is int player)
            for (int r = 0; r < 8; r++)
            for (int c = 0; c < 8; c++)
                if (Rules.Flips(Position, player, r, c).Count > 0) legalSquares.Add(new Point(c, r));
        Invalidate();
    }

    private (int Cell, int Left, int Top) Geometry()
    {
        int cell = (Math.Min(ClientSize.Width, ClientSize.Height) - 44) / 8;
        return (cell, (Width - cell * 8) / 2 + 8, (Height - cell * 8) / 2 + 8);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        var (cell, left, top) = Geometry();
        if (e.Button != MouseButtons.Left || cell < 4 || e.X < left || e.Y < top) return;
        var square = new Point((e.X - left) / cell, (e.Y - top) / cell);
        if (legalSquares.Contains(square)) MoveSelected?.Invoke(square.Y, square.X);
    }

    public BoardControl()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        AccessibleName = "リバーシ盤面";
        Dock = DockStyle.Fill;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var (cell, left, top) = Geometry();
        if (cell < 4) return;
        using var green = new SolidBrush(Color.FromArgb(34, 112, 84));
        using var grid = new Pen(Color.FromArgb(18, 76, 57));
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.FillRectangle(green, left, top, cell * 8, cell * 8);
        for (int i = 0; i <= 8; i++)
        {
            g.DrawLine(grid, left, top + i * cell, left + 8 * cell, top + i * cell);
            g.DrawLine(grid, left + i * cell, top, left + i * cell, top + 8 * cell);
            if (i == 8) continue;
            g.DrawString(((char)('a' + i)).ToString(), Font, Brushes.DarkSlateGray, new Rectangle(left+i*cell, top-22, cell, 22), centered);
            g.DrawString((i+1).ToString(), Font, Brushes.DarkSlateGray, new Rectangle(left-22, top+i*cell, 22, cell), centered);
        }
        for (int r = 0; r < 8; r++)
        for (int c = 0; c < 8; c++)
        {
            int stone = Position[r][c];
            if (stone == 0) continue;
            float x = left + c * cell, y = top + r * cell;
            g.FillEllipse(stone == 1 ? Brushes.Black : Brushes.WhiteSmoke, x+cell*.1f, y+cell*.1f, cell*.8f, cell*.8f);
            if (LastMove is { Length: 2 } move && move[0] == r && move[1] == c)
                g.FillEllipse(Brushes.DarkOrange, x+cell*.42f, y+cell*.42f, cell*.16f, cell*.16f);
        }
        using var hint = new Pen(Color.PaleGoldenrod, Math.Max(2f, cell / 20f));
        foreach (var p in legalSquares)
            g.DrawEllipse(hint, left + (p.X + .35f) * cell, top + (p.Y + .35f) * cell, cell * .3f, cell * .3f);
    }
}
