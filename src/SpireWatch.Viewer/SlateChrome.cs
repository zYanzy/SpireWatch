using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Reflection;

namespace SpireWatch.Viewer;

internal enum SlateButtonKind
{
    Standard,
    Primary,
    Chrome,
    ChromeDanger,
}

internal static class SlateChrome
{
    internal static readonly Color SlateTop = Color.FromArgb(32, 45, 57);
    internal static readonly Color SlateMid = Color.FromArgb(24, 34, 44);
    internal static readonly Color SlateBottom = Color.FromArgb(16, 23, 31);
    internal static readonly Color SlateRecessed = Color.FromArgb(14, 20, 27);
    internal static readonly Color SlateRecessedFocus = Color.FromArgb(19, 27, 36);
    internal static readonly Color Gold = Color.FromArgb(239, 200, 81);
    internal static readonly Color Cream = Color.FromArgb(255, 246, 226);
    internal static readonly Color MutedText = Color.FromArgb(146, 158, 170);

    private static readonly Bitmap? SlateTile = LoadEmbeddedBitmap("SpireWatch.Viewer.Ui.slate_tile.png");
    internal static readonly Bitmap? BtnNormal = LoadEmbeddedBitmap("SpireWatch.Viewer.Ui.btn_normal.png");
    internal static readonly Bitmap? BtnHover = LoadEmbeddedBitmap("SpireWatch.Viewer.Ui.btn_hover.png");
    internal static readonly Bitmap? BtnPressed = LoadEmbeddedBitmap("SpireWatch.Viewer.Ui.btn_pressed.png");
    internal static readonly Bitmap? BtnPrimaryNormal = LoadEmbeddedBitmap("SpireWatch.Viewer.Ui.btn_primary_normal.png");
    internal static readonly Bitmap? BtnPrimaryHover = LoadEmbeddedBitmap("SpireWatch.Viewer.Ui.btn_primary_hover.png");
    internal static readonly Bitmap? TroughNormal = LoadEmbeddedBitmap("SpireWatch.Viewer.Ui.trough.png");
    internal static readonly Bitmap? TroughFocus = LoadEmbeddedBitmap("SpireWatch.Viewer.Ui.trough_focus.png");

    private static Bitmap? LoadEmbeddedBitmap(string resourceName)
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                return null;
            }
            using var temp = new Bitmap(stream);
            return new Bitmap(temp);
        }
        catch
        {
            return null;
        }
    }

    internal static GraphicsPath BuildSlabPath(int width, int height, int inset = 0)
    {
        var x0 = (float)inset;
        var y0 = (float)inset;
        var w = Math.Max(40f, width - inset * 2f);
        var h = Math.Max(40f, height - inset * 2f);
        var x1 = x0 + w;
        var y1 = y0 + h;
        var c = Math.Min(16f, Math.Min(w, h) * 0.11f);

        // 带斜切角与细微手工凿刻起伏的深石板轮廓
        PointF[] points =
        [
            new(x0, y0 + c),
            new(x0 + c * 0.36f, y0 + c * 0.28f),
            new(x0 + c, y0),
            new(x0 + w * 0.29f, y0 + 1.5f),
            new(x0 + w * 0.58f, y0),
            new(x0 + w * 0.83f, y0 + 1.5f),
            new(x1 - c, y0),
            new(x1 - c * 0.34f, y0 + c * 0.32f),
            new(x1, y0 + c),
            new(x1 - 1.5f, y0 + h * 0.35f),
            new(x1, y0 + h * 0.67f),
            new(x1 - 1.5f, y1 - c),
            new(x1 - c * 0.38f, y1 - c * 0.30f),
            new(x1 - c, y1),
            new(x0 + w * 0.71f, y1 - 1.5f),
            new(x0 + w * 0.42f, y1),
            new(x0 + w * 0.17f, y1 - 1.5f),
            new(x0 + c, y1),
            new(x0 + c * 0.32f, y1 - c * 0.36f),
            new(x0, y1 - c),
            new(x0 + 1.5f, y0 + h * 0.63f),
            new(x0, y0 + h * 0.30f),
        ];

        var path = new GraphicsPath();
        path.AddPolygon(points);
        return path;
    }

    internal static GraphicsPath BuildChamferedRect(Rectangle bounds, float chamfer)
    {
        var c = Math.Min(chamfer, Math.Min(bounds.Width, bounds.Height) * 0.45f);
        float l = bounds.Left, t = bounds.Top, r = bounds.Right, b = bounds.Bottom;
        var path = new GraphicsPath();
        path.AddPolygon(
        [
            new PointF(l + c, t),
            new PointF(r - c, t),
            new PointF(r, t + c),
            new PointF(r, b - c),
            new PointF(r - c, b),
            new PointF(l + c, b),
            new PointF(l, b - c),
            new PointF(l, t + c),
        ]);
        return path;
    }

    internal static void PaintSlateBackdrop(Graphics g, Control target, Form root)
    {
        var origin = target == root ? Point.Empty : root.PointToClient(target.PointToScreen(Point.Empty));
        var fullRect = new Rectangle(-origin.X, -origin.Y, Math.Max(1, root.ClientSize.Width), Math.Max(1, root.ClientSize.Height));

        if (SlateTile is not null)
        {
            using var tileBrush = new TextureBrush(SlateTile, WrapMode.TileFlipXY);
            tileBrush.TranslateTransform(-origin.X, -origin.Y);
            g.FillRectangle(tileBrush, target.ClientRectangle);

            // 柔和垂直光影层次，让手绘石板底纹呈现自然上下明暗
            using var depthWash = new LinearGradientBrush(fullRect, Color.Transparent, Color.Transparent, LinearGradientMode.Vertical)
            {
                WrapMode = WrapMode.TileFlipXY,
                InterpolationColors = new ColorBlend(3)
                {
                    Colors = [Color.FromArgb(24, 155, 188, 214), Color.FromArgb(0, 18, 25, 34), Color.FromArgb(95, 7, 11, 16)],
                    Positions = [0f, 0.35f, 1f],
                },
            };
            g.FillRectangle(depthWash, target.ClientRectangle);
            return;
        }

        using var fallback = new LinearGradientBrush(fullRect, SlateTop, SlateBottom, LinearGradientMode.Vertical)
        {
            WrapMode = WrapMode.TileFlipXY,
            InterpolationColors = new ColorBlend(3)
            {
                Colors = [SlateTop, SlateMid, SlateBottom],
                Positions = [0f, 0.38f, 1f],
            },
        };
        g.FillRectangle(fallback, target.ClientRectangle);
    }

    internal static void PaintSlabEdgeDepth(Graphics g, int width, int height)
    {
        if (width <= 12 || height <= 12)
        {
            return;
        }
        var oldSmoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            // 内层柔和石面高光倒角与外缘暗影收边，减少切角边锯齿感
            using (var innerPath = BuildSlabPath(width, height, inset: 2))
            using (var highlightPen = new Pen(Color.FromArgb(32, 170, 198, 222), 1.6f))
            {
                g.DrawPath(highlightPen, innerPath);
            }

            using (var outerPath = BuildSlabPath(width, height, inset: 0))
            using (var edgePen = new Pen(Color.FromArgb(220, 7, 11, 16), 2.8f))
            {
                g.DrawPath(edgePen, outerPath);
            }
        }
        finally
        {
            g.SmoothingMode = oldSmoothing;
        }
    }

    internal static void DrawNineSlice(Graphics g, Bitmap image, Rectangle dest, int marginX, int marginY)
    {
        if (dest.Width <= 0 || dest.Height <= 0)
        {
            return;
        }
        var mx = Math.Min(marginX, Math.Min(dest.Width / 2, image.Width / 2));
        var my = Math.Min(marginY, Math.Min(dest.Height / 2, image.Height / 2));

        int[] srcX = [0, mx, image.Width - mx, image.Width];
        int[] srcY = [0, my, image.Height - my, image.Height];
        int[] dstX = [dest.Left, dest.Left + mx, dest.Right - mx, dest.Right];
        int[] dstY = [dest.Top, dest.Top + my, dest.Bottom - my, dest.Bottom];

        var oldInterp = g.InterpolationMode;
        var oldOffset = g.PixelOffsetMode;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;

        using var attrs = new ImageAttributes();
        attrs.SetWrapMode(WrapMode.TileFlipXY);
        try
        {
            for (var row = 0; row < 3; row++)
            {
                var sh = srcY[row + 1] - srcY[row];
                var dh = dstY[row + 1] - dstY[row];
                if (sh <= 0 || dh <= 0) continue;
                for (var col = 0; col < 3; col++)
                {
                    var sw = srcX[col + 1] - srcX[col];
                    var dw = dstX[col + 1] - dstX[col];
                    if (sw <= 0 || dw <= 0) continue;
                    g.DrawImage(
                        image,
                        new Rectangle(dstX[col], dstY[row], dw, dh),
                        srcX[col], srcY[row], sw, sh,
                        GraphicsUnit.Pixel,
                        attrs);
                }
            }
        }
        finally
        {
            g.InterpolationMode = oldInterp;
            g.PixelOffsetMode = oldOffset;
        }
    }
}

internal sealed class SlateLayoutPanel : TableLayoutPanel
{
    private readonly Form _root;

    internal SlateLayoutPanel(Form root)
    {
        _root = root;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e) =>
        SlateChrome.PaintSlateBackdrop(e.Graphics, this, _root);
}

internal sealed class SlatePanel : Panel
{
    private readonly Form _root;

    internal SlatePanel(Form root)
    {
        _root = root;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e) =>
        SlateChrome.PaintSlateBackdrop(e.Graphics, this, _root);
}

internal sealed class SlateButton : Button
{
    private readonly Form _root;
    private readonly SlateButtonKind _kind;
    private bool _hovered;
    private bool _pressed;

    internal SlateButton(Form root, SlateButtonKind kind)
    {
        _root = root;
        _kind = kind;
        Cursor = Cursors.Hand;
        TabStop = false;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
            true);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        if (mevent.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }
        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(mevent);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        Invalidate();
        base.OnEnabledChanged(e);
    }

    protected override void OnPaintBackground(PaintEventArgs pevent) =>
        SlateChrome.PaintSlateBackdrop(pevent.Graphics, this, _root);

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        SlateChrome.PaintSlateBackdrop(g, this, _root);

        var rect = new Rectangle(0, 0, Width, Height);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var texture = ResolveTexture();
        if (texture is not null)
        {
            SlateChrome.DrawNineSlice(g, texture, rect, marginX: 12, marginY: 10);
            if (!Enabled)
            {
                using var dim = new SolidBrush(Color.FromArgb(115, 14, 20, 28));
                using var path = SlateChrome.BuildChamferedRect(new Rectangle(1, 1, Math.Max(4, Width - 2), Math.Max(4, Height - 2)), 5.5f);
                g.FillPath(dim, path);
            }
        }
        else
        {
            var fill = ResolveFallbackFill();
            if (fill.A > 0)
            {
                using var path = SlateChrome.BuildChamferedRect(new Rectangle(1, 1, Math.Max(4, Width - 3), Math.Max(4, Height - 3)), 4.5f);
                using var brush = new SolidBrush(fill);
                g.FillPath(brush, path);
            }
        }

        var textColor = ResolveTextColor();
        var dy = _pressed && Enabled ? 1 : 0;
        var shadowRect = new Rectangle(1, 1 + dy, Width, Height);
        var textRect = new Rectangle(0, dy, Width, Height);
        const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        TextRenderer.DrawText(g, Text, Font, shadowRect, Color.FromArgb(180, 6, 9, 14), flags);
        TextRenderer.DrawText(g, Text, Font, textRect, textColor, flags);
    }

    private Bitmap? ResolveTexture()
    {
        if (_kind == SlateButtonKind.ChromeDanger)
        {
            return null;
        }
        if (_kind == SlateButtonKind.Chrome)
        {
            if (!Enabled || (!_hovered && !_pressed))
            {
                return null;
            }
            return _pressed ? SlateChrome.BtnPressed : SlateChrome.BtnHover;
        }
        if (_kind == SlateButtonKind.Primary)
        {
            if (!Enabled) return SlateChrome.BtnNormal;
            if (_pressed) return SlateChrome.BtnPressed;
            return _hovered ? SlateChrome.BtnPrimaryHover : SlateChrome.BtnPrimaryNormal;
        }
        if (!Enabled) return SlateChrome.BtnPressed;
        if (_pressed) return SlateChrome.BtnPressed;
        return _hovered ? SlateChrome.BtnHover : SlateChrome.BtnNormal;
    }

    private Color ResolveFallbackFill()
    {
        if (!Enabled)
        {
            return _kind is SlateButtonKind.Chrome or SlateButtonKind.ChromeDanger
                ? Color.Transparent
                : Color.FromArgb(95, 20, 27, 36);
        }
        return _kind switch
        {
            SlateButtonKind.ChromeDanger => _pressed
                ? Color.FromArgb(215, 74, 30, 35)
                : _hovered ? Color.FromArgb(205, 102, 38, 44) : Color.Transparent,
            SlateButtonKind.Chrome => _pressed
                ? Color.FromArgb(190, 22, 30, 41)
                : _hovered ? Color.FromArgb(175, 45, 58, 76) : Color.Transparent,
            SlateButtonKind.Primary => _pressed
                ? Color.FromArgb(220, 42, 35, 23)
                : _hovered ? Color.FromArgb(230, 74, 60, 35) : Color.FromArgb(205, 56, 46, 29),
            _ => _pressed
                ? Color.FromArgb(225, 19, 26, 36)
                : _hovered ? Color.FromArgb(225, 48, 62, 80) : Color.FromArgb(195, 34, 44, 58),
        };
    }

    private Color ResolveTextColor()
    {
        if (!Enabled)
        {
            return SlateChrome.MutedText;
        }
        return _kind switch
        {
            SlateButtonKind.Primary => SlateChrome.Gold,
            SlateButtonKind.ChromeDanger => SlateChrome.Cream,
            _ => _hovered ? SlateChrome.Gold : SlateChrome.Cream,
        };
    }
}
