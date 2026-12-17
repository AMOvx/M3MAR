using System;
using System.Windows;
using System.Windows.Media;

namespace M3MAR.UI
{
    /// <summary>
    /// Base for live vector controls:
    /// automatically pauses rendering when invisible or minimized (0% idle GPU).
    /// </summary>
    public abstract class AnimatedElement : FrameworkElement
    {
        protected double T;
        private readonly DateTime _t0 = DateTime.UtcNow;
        private bool _subscribed;
        private Window? _host;

        protected AnimatedElement()
        {
            IsVisibleChanged += (_, _) => UpdateSubscription();
            Loaded += (_, _) =>
            {
                _host = Window.GetWindow(this);
                if (_host != null) _host.StateChanged += Host_StateChanged;
                UpdateSubscription();
            };
            Unloaded += (_, _) =>
            {
                if (_host != null) _host.StateChanged -= Host_StateChanged;
                StopRendering();
            };
        }

        private void Host_StateChanged(object? sender, EventArgs e) => UpdateSubscription();

        private void UpdateSubscription()
        {
            bool active = IsVisible && (_host == null || _host.WindowState != WindowState.Minimized);
            if (active && !_subscribed)
            {
                CompositionTarget.Rendering += Tick;
                _subscribed = true;
            }
            else if (!active && _subscribed)
            {
                StopRendering();
            }
        }

        public void StopRendering()
        {
            if (_subscribed)
            {
                CompositionTarget.Rendering -= Tick;
                _subscribed = false;
            }
        }

        private void Tick(object? sender, EventArgs e)
        {
            T = (DateTime.UtcNow - _t0).TotalSeconds;
            InvalidateVisual();
        }

        protected static Brush B(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFrom(hex)!;
            b.Freeze();
            return b;
        }

        protected static Pen P(Color c, double w)
        {
            var p = new Pen(new SolidColorBrush(c), w)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            p.Freeze();
            return p;
        }
    }

    /// <summary>
    /// Live animated vector twin of our hand-crafted mathematical M3MAR Keystone Arch (assets/logo.svg):
    /// 3 stepped pointed architectural arches framing an equatorial bridge channel where Codex's
    /// neural pulse meets the central Architectural Gold Keystone and exits as Revit's precision datum.
    /// </summary>
    public sealed class M3MARLogoMark : AnimatedElement
    {
        private static readonly (double Hs, double Sy, double Ay, double By, double Sw, double Op)[] Arches =
        {
            (76.0,  280.0, 162.0, 396.0, 15.0, 1.00),
            (116.0, 286.0, 122.0, 396.0, 13.0, 0.56),
            (156.0, 292.0,  84.0, 396.0, 11.0, 0.26),
        };

        private const double BaseY = 396.0;
        private const double KeyY = 286.0;
        private const double ChannelGap = 32.0;

        public bool Tile { get; set; } = true;
        public bool Pulse { get; set; } = true;
        public bool ActiveGold { get; set; } = true;

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size <= 0) return;
            double k = size / 512.0;
            double ox = (ActualWidth - size) / 2.0;
            double oy = (ActualHeight - size) / 2.0;
            double cx = ox + 256.0 * k;
            double keyY = oy + KeyY * k;
            double baseY = oy + BaseY * k;

            Color accent = ActiveGold ? Color.FromRgb(245, 184, 65) : Colors.White;

            if (Tile)
            {
                dc.DrawRoundedRectangle(
                    Brushes.Black,
                    new Pen(B(ActiveGold ? "#3D3118" : "#1D2127"), Math.Max(1.0, 6.0 * k)),
                    new Rect(ox + 3 * k, oy + 3 * k, size - 6 * k, size - 6 * k),
                    109 * k, 109 * k);
            }

            // 1. Three stepped pointed architectural arches with clean negative-space channel
            for (int idx = Arches.Length - 1; idx >= 0; idx--)
            {
                var (hs, sy, ay, by, sw, baseOp) = Arches[idx];
                double breathe = Pulse ? (0.78 + 0.22 * (0.5 + 0.5 * Math.Sin(T * 1.7 - idx * 0.85))) : 1.0;
                byte a = (byte)(255 * Math.Clamp(baseOp * breathe, 0.0, 1.0));
                var pen = P(Color.FromArgb(a, 255, 255, 255), Math.Max(1.0, sw * k));

                DrawPointedCrown(dc, pen, cx, oy, k, hs, sy, ay);
                double legTop = oy + (KeyY + ChannelGap) * k;
                double legBot = oy + by * k;
                dc.DrawLine(pen, new Point(cx - hs * k, legTop), new Point(cx - hs * k, legBot));
                dc.DrawLine(pen, new Point(cx + hs * k, legTop), new Point(cx + hs * k, legBot));
            }

            // 2. Ground architectural datum baseline
            var basePen = P(Color.FromArgb(148, 255, 255, 255), Math.Max(1.0, 10.5 * k));
            dc.DrawLine(basePen, new Point(ox + 76.0 * k, baseY), new Point(ox + 222.0 * k, baseY));
            dc.DrawLine(basePen, new Point(ox + 290.0 * k, baseY), new Point(ox + 436.0 * k, baseY));

            // 3. Minimal cardinal blueprint plumb ticks
            var tickPen = P(Color.FromArgb(185, accent.R, accent.G, accent.B), Math.Max(1.0, 8.5 * k));
            dc.DrawLine(tickPen, new Point(cx, oy + 48.0 * k), new Point(cx, oy + 64.0 * k));
            dc.DrawLine(tickPen, new Point(cx, oy + (BaseY - 12.0) * k), new Point(cx, oy + (BaseY + 24.0) * k));

            // 4. Left Codex living neural wave inside clean channel
            double phase = Pulse ? T * 2.8 : 0.0;
            var leftGeo = new StreamGeometry();
            using (var g = leftGeo.Open())
            {
                const int steps = 44;
                for (int i = 0; i <= steps; i++)
                {
                    double t = i / (double)steps;
                    double x = ox + (72.0 + t * (214.0 - 72.0)) * k;
                    double env = Math.Sin(Math.PI * Math.Min(1.0, t * 1.08)) * Math.Pow(1.0 - t, 1.15);
                    double y = keyY - 22.0 * k * env * Math.Sin(t * 2.5 * Math.PI - phase);
                    if (i == 0) g.BeginFigure(new Point(x, y), false, false);
                    else g.LineTo(new Point(x, y), true, true);
                }
            }
            leftGeo.Freeze();
            dc.DrawGeometry(null, P(accent, Math.Max(1.0, 12.5 * k)), leftGeo);

            // 5. Right razor-flat Revit precision horizon
            dc.DrawLine(P(Colors.White, Math.Max(1.0, 12.5 * k)),
                new Point(ox + 298.0 * k, keyY), new Point(ox + 440.0 * k, keyY));

            // 6. Sculpted central Keystone Diamond + luminous heart
            double rx = 21.0 * k;
            double ry = 21.0 * 1.25 * k;
            var diam = new StreamGeometry();
            using (var g = diam.Open())
            {
                g.BeginFigure(new Point(cx, keyY - ry), true, true);
                g.LineTo(new Point(cx + rx, keyY), true, true);
                g.LineTo(new Point(cx, keyY + ry), true, true);
                g.LineTo(new Point(cx - rx, keyY), true, true);
            }
            diam.Freeze();
            dc.DrawGeometry(Brushes.Black, P(accent, Math.Max(1.0, 11.5 * k)), diam);

            var accentBrush = new SolidColorBrush(accent);
            accentBrush.Freeze();
            dc.DrawEllipse(accentBrush, null, new Point(cx, keyY), Math.Max(1.2, 8.5 * k), Math.Max(1.2, 8.5 * k));
            dc.DrawEllipse(accentBrush, null, new Point(ox + 72.0 * k, keyY), Math.Max(1.1, 8.5 * k), Math.Max(1.1, 8.5 * k));
            dc.DrawEllipse(Brushes.White, null, new Point(ox + 440.0 * k, keyY), Math.Max(1.1, 8.5 * k), Math.Max(1.1, 8.5 * k));
        }

        private static void DrawPointedCrown(DrawingContext dc, Pen pen, double cx, double oy, double k,
            double hs, double sy, double ay)
        {
            double h = sy - ay;
            double w = hs;
            double R = (w * w + h * h) / (2.0 * w);
            double d = R - w;
            double channelTop = KeyY - ChannelGap;

            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                const int n = 36;
                bool started = false;
                void Emit(double x, double y)
                {
                    var p = new Point(cx + (x - 256.0) * k, oy + y * k);
                    if (!started) { g.BeginFigure(p, false, false); started = true; }
                    else g.LineTo(p, true, true);
                }

                // Left side from channelTop up to apex
                double xcL = 256.0 + d;
                double aApexL = Math.Atan2(ay - sy, 256.0 - xcL);
                if (aApexL < 0) aApexL += 2.0 * Math.PI;
                double sinA = Math.Clamp((channelTop - sy) / R, -0.98, 0.98);
                double aStartL = Math.PI - Math.Asin(sinA);
                for (int i = 0; i <= n; i++)
                {
                    double a = aStartL + (aApexL - aStartL) * (i / (double)n);
                    Emit(xcL + R * Math.Cos(a), sy + R * Math.Sin(a));
                }

                // Right side from apex down to channelTop
                double xcR = 256.0 - d;
                double aApexR = Math.Atan2(ay - sy, 256.0 - xcR);
                double aStartR = Math.Asin(sinA);
                for (int i = 1; i <= n; i++)
                {
                    double a = aApexR + (aStartR - aApexR) * (i / (double)n);
                    Emit(xcR + R * Math.Cos(a), sy + R * Math.Sin(a));
                }
            }
            geo.Freeze();
            dc.DrawGeometry(null, pen, geo);
        }
    }

    /// <summary>
    /// Subtle obsidian architectural elevation grid background for calm spatial depth.
    /// </summary>
    public sealed class M3MARBlueprintField : AnimatedElement
    {
        public int Lines { get; set; } = 9;

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 0 || h <= 0) return;

            var linePen = P(Color.FromArgb(20, 245, 184, 65), 1.0);
            var finePen = P(Color.FromArgb(14, 255, 255, 255), 1.0);

            int n = Math.Max(4, Lines);
            for (int i = 1; i < n; i++)
            {
                double y = h * i / n + Math.Sin(T * 0.45 + i * 0.7) * 2.5;
                dc.DrawLine(i == n / 2 ? linePen : finePen, new Point(0, y), new Point(w, y));
            }
        }
    }
}
