using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace StockNotice
{
    // Every colour used by the interface lives here. To restyle the app,
    // change a palette below instead of hunting through the forms.
    // Pick a palette at startup with --theme=default|ink|graphite
    // or the STOCKNOTICE_THEME environment variable.
    public static class AppResources
    {
        public static readonly string ThemeName;

        // Windows 缩放比例（96 DPI = 1.0）。程序声明了高 DPI 感知，字体
        // 会按点数自动放大，所以所有以像素写死的尺寸都要乘这个系数，
        // 否则字号变大了、行高没变，文字就会挤在一起。
        public static readonly float ScaleFactor;

        public static readonly Color Background;
        public static readonly Color Surface;
        public static readonly Color Header;
        public static readonly Color HeaderMuted;
        public static readonly Color HeaderText;
        public static readonly Color HeaderLine;
        public static readonly Color HeaderUp;
        public static readonly Color HeaderDown;
        public static readonly Color Text;
        public static readonly Color Muted;
        public static readonly Color Border;
        public static readonly Color Up;
        public static readonly Color Down;
        public static readonly Color Accent;
        public static readonly Color AccentHover;
        public static readonly Color Secondary;

        public static readonly Color GridHeaderBackground;
        public static readonly Color GridRowSelection;
        public static readonly Color GridAltRow;
        public static readonly Color ButtonBorder;
        public static readonly Color FieldBackground;
        public static readonly Color OnAccent;
        public static readonly Color SessionActive;
        public static readonly Color IconCircle;
        public static readonly Color IconGlyph;

        static AppResources()
        {
            ScaleFactor = DetectScaleFactor();

            string theme = ResolveRequestedTheme();
            ThemeName = theme;

            Palette palette;
            if (theme == "ink") palette = Ink();
            else if (theme == "graphite") palette = Graphite();
            else palette = Default();

            Background = palette.Background;
            Surface = palette.Surface;
            Header = palette.Header;
            HeaderMuted = palette.HeaderMuted;
            HeaderText = palette.HeaderText;
            HeaderLine = palette.HeaderLine;
            HeaderUp = palette.HeaderUp;
            HeaderDown = palette.HeaderDown;
            Text = palette.Text;
            Muted = palette.Muted;
            Border = palette.Border;
            Up = palette.Up;
            Down = palette.Down;
            Accent = palette.Accent;
            AccentHover = palette.AccentHover;
            Secondary = palette.Secondary;
            GridHeaderBackground = palette.GridHeaderBackground;
            GridRowSelection = palette.GridRowSelection;
            GridAltRow = palette.GridAltRow;
            ButtonBorder = palette.ButtonBorder;
            FieldBackground = palette.FieldBackground;
            OnAccent = palette.OnAccent;
            SessionActive = palette.SessionActive;
            IconCircle = palette.IconCircle;
            IconGlyph = palette.IconGlyph;
        }

        private static float DetectScaleFactor()
        {
            float dpi = 96f;
            try
            {
                using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero))
                {
                    if (graphics.DpiX > 0f) dpi = graphics.DpiX;
                }
            }
            catch
            {
                // Fall back to 100% when the display context is unavailable.
            }
            return dpi / 96f;
        }

        public static int S(int value)
        {
            return (int)Math.Round(value * ScaleFactor);
        }

        public static float SF(float value)
        {
            return value * ScaleFactor;
        }

        public static Point SP(int x, int y)
        {
            return new Point(S(x), S(y));
        }

        public static Size SS(int width, int height)
        {
            return new Size(S(width), S(height));
        }

        public static Padding SPad(int left, int top, int right, int bottom)
        {
            return new Padding(S(left), S(top), S(right), S(bottom));
        }

        private sealed class Palette
        {
            public Color Background;
            public Color Surface;
            public Color Header;
            public Color HeaderMuted;
            public Color HeaderText;
            public Color HeaderLine;
            public Color HeaderUp;
            public Color HeaderDown;
            public Color Text;
            public Color Muted;
            public Color Border;
            public Color Up;
            public Color Down;
            public Color Accent;
            public Color AccentHover;
            public Color Secondary;
            public Color GridHeaderBackground;
            public Color GridRowSelection;
            public Color GridAltRow;
            public Color ButtonBorder;
            public Color FieldBackground;
            public Color OnAccent;
            public Color SessionActive;
            public Color IconCircle;
            public Color IconGlyph;
        }

        private static Palette Default()
        {
            Palette p = new Palette();
            p.Background = Color.FromArgb(244, 247, 251);
            p.Surface = Color.White;
            p.Header = Color.FromArgb(17, 24, 39);
            p.HeaderMuted = Color.FromArgb(177, 186, 201);
            p.HeaderText = Color.White;
            p.HeaderLine = Color.FromArgb(55, 65, 81);
            p.HeaderUp = Color.FromArgb(255, 122, 122);
            p.HeaderDown = Color.FromArgb(86, 220, 158);
            p.Text = Color.FromArgb(24, 32, 44);
            p.Muted = Color.FromArgb(102, 112, 133);
            p.Border = Color.FromArgb(220, 227, 236);
            p.Up = Color.FromArgb(211, 58, 58);
            p.Down = Color.FromArgb(7, 133, 82);
            p.Accent = Color.FromArgb(37, 99, 235);
            p.AccentHover = Color.FromArgb(29, 78, 216);
            p.Secondary = Color.FromArgb(72, 84, 103);
            p.GridHeaderBackground = Color.FromArgb(248, 250, 252);
            p.GridRowSelection = Color.FromArgb(234, 240, 255);
            p.GridAltRow = Color.FromArgb(252, 253, 254);
            p.ButtonBorder = Color.FromArgb(203, 213, 225);
            p.FieldBackground = Color.FromArgb(248, 250, 252);
            p.OnAccent = Color.White;
            p.SessionActive = Color.FromArgb(105, 240, 174);
            p.IconCircle = Color.FromArgb(17, 24, 39);
            p.IconGlyph = Color.White;
            return p;
        }

        private static Palette Ink()
        {
            Palette p = new Palette();
            p.Background = Color.FromArgb(14, 22, 36);
            p.Surface = Color.FromArgb(21, 32, 51);
            p.Header = Color.FromArgb(8, 17, 31);
            p.HeaderMuted = Color.FromArgb(145, 161, 184);
            p.HeaderText = Color.FromArgb(230, 237, 247);
            p.HeaderLine = Color.FromArgb(39, 52, 73);
            p.HeaderUp = Color.FromArgb(255, 110, 110);
            p.HeaderDown = Color.FromArgb(110, 231, 183);
            p.Text = Color.FromArgb(230, 237, 247);
            p.Muted = Color.FromArgb(145, 161, 184);
            p.Border = Color.FromArgb(39, 52, 73);
            p.Up = Color.FromArgb(255, 107, 107);
            p.Down = Color.FromArgb(110, 231, 183);
            p.Accent = Color.FromArgb(79, 124, 255);
            p.AccentHover = Color.FromArgb(105, 145, 255);
            p.Secondary = Color.FromArgb(174, 187, 204);
            p.GridHeaderBackground = Color.FromArgb(26, 39, 58);
            p.GridRowSelection = Color.FromArgb(31, 51, 87);
            p.GridAltRow = Color.FromArgb(18, 29, 46);
            p.ButtonBorder = Color.FromArgb(52, 69, 94);
            p.FieldBackground = Color.FromArgb(26, 39, 58);
            p.OnAccent = Color.White;
            p.SessionActive = Color.FromArgb(110, 231, 183);
            p.IconCircle = Color.FromArgb(21, 32, 51);
            p.IconGlyph = Color.FromArgb(230, 237, 247);
            return p;
        }

        private static Palette Graphite()
        {
            Palette p = new Palette();
            p.Background = Color.FromArgb(238, 241, 244);
            p.Surface = Color.White;
            p.Header = Color.FromArgb(21, 24, 29);
            p.HeaderMuted = Color.FromArgb(174, 183, 194);
            p.HeaderText = Color.White;
            p.HeaderLine = Color.FromArgb(48, 54, 63);
            p.HeaderUp = Color.FromArgb(255, 120, 120);
            p.HeaderDown = Color.FromArgb(76, 214, 150);
            p.Text = Color.FromArgb(21, 24, 29);
            p.Muted = Color.FromArgb(100, 112, 127);
            p.Border = Color.FromArgb(213, 220, 229);
            p.Up = Color.FromArgb(197, 58, 71);
            p.Down = Color.FromArgb(8, 127, 91);
            p.Accent = Color.FromArgb(15, 159, 138);
            p.AccentHover = Color.FromArgb(11, 129, 111);
            p.Secondary = Color.FromArgb(60, 68, 80);
            p.GridHeaderBackground = Color.FromArgb(241, 244, 247);
            p.GridRowSelection = Color.FromArgb(225, 244, 240);
            p.GridAltRow = Color.FromArgb(249, 250, 252);
            p.ButtonBorder = Color.FromArgb(176, 184, 194);
            p.FieldBackground = Color.FromArgb(244, 246, 249);
            p.OnAccent = Color.White;
            p.SessionActive = Color.FromArgb(22, 140, 90);
            p.IconCircle = Color.FromArgb(22, 24, 28);
            p.IconGlyph = Color.White;
            return p;
        }

        private static string ResolveRequestedTheme()
        {
            // The product now intentionally uses one visual identity.
            return "default";
        }

        public static Font Font(float size, FontStyle style)
        {
            return new Font("Microsoft YaHei UI", size, style, GraphicsUnit.Point);
        }

        public static Icon CreateAppIcon()
        {
            using (Bitmap bitmap = CreateIconBitmap(64))
            {
                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (Icon temporary = Icon.FromHandle(handle))
                    {
                        return (Icon)temporary.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(handle);
                }
            }
        }

        public static Icon CreateTrayIcon()
        {
            using (Bitmap bitmap = CreateIconBitmap(32))
            {
                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (Icon temporary = Icon.FromHandle(handle))
                    {
                        return (Icon)temporary.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(handle);
                }
            }
        }

        private static Bitmap CreateIconBitmap(int size)
        {
            Bitmap bitmap = new Bitmap(size, size);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.Clear(Color.Transparent);

                RectangleF bounds = new RectangleF(0.5f, 0.5f, size - 1f, size - 1f);
                using (GraphicsPath shape = CreateRoundedRectangle(bounds, size * 0.22f))
                {
                    using (LinearGradientBrush background = new LinearGradientBrush(
                        bounds,
                        Color.FromArgb(48, 96, 255),
                        Color.FromArgb(11, 21, 44),
                        45f))
                    {
                        graphics.FillPath(background, shape);
                    }
                    using (Pen outline = new Pen(Color.FromArgb(72, 255, 255, 255), Math.Max(1f, size * 0.01f)))
                    {
                        graphics.DrawPath(outline, shape);
                    }
                }

                using (Pen chartPen = new Pen(Color.White, Math.Max(2f, size * 0.085f)))
                {
                    chartPen.StartCap = LineCap.Round;
                    chartPen.EndCap = LineCap.Round;
                    chartPen.LineJoin = LineJoin.Round;
                    PointF[] points = new PointF[]
                    {
                        new PointF(size * 0.20f, size * 0.69f),
                        new PointF(size * 0.38f, size * 0.53f),
                        new PointF(size * 0.53f, size * 0.58f),
                        new PointF(size * 0.78f, size * 0.31f)
                    };
                    graphics.DrawLines(chartPen, points);
                }

                float badge = size * 0.22f;
                RectangleF badgeBounds = new RectangleF(
                    size * 0.67f,
                    size * 0.13f,
                    badge,
                    badge);
                using (SolidBrush accent = new SolidBrush(Color.FromArgb(255, 99, 92)))
                {
                    graphics.FillEllipse(accent, badgeBounds);
                }
                using (Pen ring = new Pen(Color.White, Math.Max(1f, size * 0.025f)))
                {
                    graphics.DrawEllipse(ring, badgeBounds);
                }
            }
            return bitmap;
        }

        private static GraphicsPath CreateRoundedRectangle(RectangleF bounds, float radius)
        {
            float diameter = radius * 2f;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180f, 90f);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270f, 90f);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0f, 90f);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static string FormatPrice(decimal value)
        {
            if (value <= 0m) return "--";
            return value.ToString("0.00");
        }

        public static string FormatPercent(decimal value)
        {
            return (value >= 0m ? "+" : string.Empty) + value.ToString("0.00") + "%";
        }

        public static string FormatTime(DateTime value)
        {
            if (value == DateTime.MinValue) return "--";
            return value.ToString("HH:mm:ss");
        }

        public static string FormatDateTime(DateTime value)
        {
            if (value == DateTime.MinValue) return "--";
            return value.ToString("MM-dd HH:mm:ss");
        }

        public static Color ChangeColor(decimal value)
        {
            if (value > 0m) return Up;
            if (value < 0m) return Down;
            return Muted;
        }

        public static string DirectionText(string direction)
        {
            return direction == "down" ? "下跌" : "上涨";
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);
    }
}
