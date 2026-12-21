using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion
{
    // Vites kutusunun araç türüne göre değişen görünümü ve analog devir saati.
    // Yerleşim (yuva konumları) Models/GearboxLayout'ta, motor devri Models/Drivetrain'de hesaplanır;
    // bu dosya yalnızca onları çizer.
    public partial class MainWindow
    {
        private static SolidColorBrush Hex(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        private static Brush KnobGradient(string light, string mid, string dark)
        {
            var brush = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.35, 0.3),
                Center = new Point(0.4, 0.35),
                RadiusX = 0.8,
                RadiusY = 0.8
            };
            brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(light), 0));
            brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(mid), 0.55));
            brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(dark), 1));
            brush.Freeze();
            return brush;
        }

        private static Brush GripGradient()
        {
            // Helikopter kolektif kolunun tırtıklı lastik sapı: yatay şeritler.
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 0.25), SpreadMethod = GradientSpreadMethod.Repeat };
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(0x2A, 0x2D, 0x33), 0));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(0x2A, 0x2D, 0x33), 0.5));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(0x10, 0x12, 0x16), 0.5));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(0x10, 0x12, 0x16), 1));
            brush.Freeze();
            return brush;
        }

        /// <summary>
        /// Şanzıman türüne özgü gövde: plaka, cıvatalar, kol kalınlığı ve rengi, topuz biçimi.
        /// Hepsi gerçek araçlardaki karşılığından esinlenen ama birebir kopyası olmayan sade çizimler:
        /// otomobilde deri topuzlu H plakası, kamyonda menzil dilli uzun kol ve uyarı şeritli plaka,
        /// traktörde kırmızı bilyeli kol, motosiklette ayak pedalı, bisiklette göbek vites tetiği,
        /// trende pirinç kadranlı gaz kolu, helikopterde tırtıklı kolektif sapı.
        /// </summary>
        private void BuildGearboxSkin(GearboxStyle style)
        {
            GearDecorCanvas.Children.Clear();
            bool hPattern = style is GearboxStyle.Manual or GearboxStyle.HeavyRange or GearboxStyle.Tractor;

            // Yuvaları kapsayan plaka.
            double minX = gearLayout.Slots.Values.Min(s => s.X) - 6;
            double maxX = gearLayout.Slots.Values.Max(s => s.X) + GearboxLayout.KnobSize + 6;
            double minY = gearLayout.Slots.Values.Min(s => s.Y) - 5;
            double maxY = gearLayout.Slots.Values.Max(s => s.Y) + GearboxLayout.KnobSize + 5;
            if (gearLayout.IsSingleLane) minX -= 26; // soldaki etiket sütunu da plakada kalsın

            string plate = style switch
            {
                GearboxStyle.HeavyRange => "#2A2618",
                GearboxStyle.Tractor => "#1E2E22",
                GearboxStyle.ThrottleNotch => "#3A2E14",
                GearboxStyle.Collective => "#23281C",
                GearboxStyle.FootShift => "#161A20",
                GearboxStyle.GripShift => "#16202A",
                _ => "#1A2230"
            };
            var plateRect = new Rectangle
            {
                Width = maxX - minX,
                Height = maxY - minY,
                RadiusX = 7,
                RadiusY = 7,
                Fill = Hex(plate),
                Stroke = Hex("#000000"),
                StrokeThickness = 1.5
            };
            Canvas.SetLeft(plateRect, minX);
            Canvas.SetTop(plateRect, minY);
            GearDecorCanvas.Children.Add(plateRect);

            // Cıvatalar (ağır şanzımanlarda daha iri).
            double bolt = style is GearboxStyle.HeavyRange or GearboxStyle.Tractor ? 6 : 4;
            foreach (var (bx, by) in new[] { (minX + 4, minY + 4), (maxX - 4 - bolt, minY + 4), (minX + 4, maxY - 4 - bolt), (maxX - 4 - bolt, maxY - 4 - bolt) })
            {
                var e = new Ellipse { Width = bolt, Height = bolt, Fill = Hex("#5A6576"), Stroke = Hex("#000000"), StrokeThickness = 0.8 };
                Canvas.SetLeft(e, bx);
                Canvas.SetTop(e, by);
                GearDecorCanvas.Children.Add(e);
            }

            // Kamyon: plakanın altında sarı-siyah uyarı şeridi.
            if (style == GearboxStyle.HeavyRange)
            {
                for (double x = minX + 12; x < maxX - 16; x += 10)
                {
                    var stripe = new Rectangle { Width = 5, Height = 3, Fill = Hex("#FBCA1F") };
                    Canvas.SetLeft(stripe, x);
                    Canvas.SetTop(stripe, maxY - 4);
                    GearDecorCanvas.Children.Add(stripe);
                }
            }

            // Tren gaz kolu: her kademe için kadranda bir çentik.
            if (style == GearboxStyle.ThrottleNotch || style == GearboxStyle.Collective)
            {
                foreach (var slot in gearLayout.Slots.Values)
                {
                    var notch = new Line
                    {
                        X1 = slot.X - 1,
                        X2 = slot.X + GearboxLayout.KnobSize + 1,
                        Y1 = slot.Y + GearboxLayout.KnobSize / 2,
                        Y2 = slot.Y + GearboxLayout.KnobSize / 2,
                        Stroke = Hex(style == GearboxStyle.ThrottleNotch ? "#C9A44A" : "#7E8C6A"),
                        StrokeThickness = 1.5
                    };
                    GearDecorCanvas.Children.Add(notch);
                }
            }

            // Motosiklet: motor karteri ve ayak basamağı (pedal mili ile birlikte).
            if (style == GearboxStyle.FootShift)
            {
                var crankcase = new Rectangle { Width = 40, Height = 52, RadiusX = 10, RadiusY = 10, Fill = Hex("#262B33"), Stroke = Hex("#000000"), StrokeThickness = 1 };
                Canvas.SetLeft(crankcase, gearLayout.PivotX - 14);
                Canvas.SetTop(crankcase, gearLayout.PivotY - 26);
                GearDecorCanvas.Children.Add(crankcase);
                var peg = new Rectangle { Width = 22, Height = 7, RadiusX = 3, RadiusY = 3, Fill = Hex("#4A525E"), Stroke = Hex("#000000"), StrokeThickness = 1 };
                Canvas.SetLeft(peg, gearLayout.PivotX - 30);
                Canvas.SetTop(peg, gearLayout.PivotY + 14);
                GearDecorCanvas.Children.Add(peg);
            }

            // Bisiklet: gidon borusu ve tetik yuvası.
            if (style == GearboxStyle.GripShift)
            {
                var bar = new Rectangle { Width = 10, Height = GearShifterCanvas.Height - 16, RadiusX = 5, RadiusY = 5, Fill = Hex("#3A4250"), Stroke = Hex("#000000"), StrokeThickness = 1 };
                Canvas.SetLeft(bar, gearLayout.PivotX - 5);
                Canvas.SetTop(bar, 8);
                GearDecorCanvas.Children.Add(bar);
            }

            // Kol (mil) görünümü.
            (string shaft, double thickness) = style switch
            {
                GearboxStyle.HeavyRange => ("#6C7480", 7.0),
                GearboxStyle.Tractor => ("#B0B6BE", 6.0),
                GearboxStyle.FootShift => ("#8E99A8", 6.0),
                GearboxStyle.GripShift => ("#9AA7BA", 3.0),
                GearboxStyle.ThrottleNotch => ("#A0A8B4", 6.0),
                GearboxStyle.Collective => ("#7C8466", 7.0),
                _ => ("#9AA7BA", 5.0)
            };
            GearShaftLine.Stroke = Hex(shaft);
            GearShaftLine.StrokeThickness = thickness;
            GearShaftLineShadow.StrokeThickness = thickness + 2;
            GearShaftHighlight.Visibility = thickness >= 5 ? Visibility.Visible : Visibility.Collapsed;

            // Topuz biçimi: (genişlik, yükseklik, köşe yarıçapı, dolgu).
            (double kw, double kh, double radius, Brush fill) = style switch
            {
                GearboxStyle.HeavyRange => (22.0, 26.0, 8.0, KnobGradient("#6A707A", "#23262B", "#050607")),
                GearboxStyle.Tractor => (24.0, 24.0, 12.0, KnobGradient("#FF8A7A", "#C0281A", "#4A0A05")),
                GearboxStyle.FootShift => (24.0, 11.0, 5.0, KnobGradient("#4A4E55", "#1A1C20", "#050505")),
                GearboxStyle.GripShift => (22.0, 12.0, 3.0, KnobGradient("#8FD3FF", "#3DA9FC", "#0B3A63")),
                GearboxStyle.ThrottleNotch => (26.0, 12.0, 3.0, KnobGradient("#FF7A6A", "#C62F22", "#3C0904")),
                GearboxStyle.Collective => (16.0, 26.0, 4.0, GripGradient()),
                _ => (24.0, 24.0, 12.0, KnobGradient("#6A6F78", "#24262B", "#050505"))
            };
            GearKnobBody.Width = kw;
            GearKnobBody.Height = kh;
            GearKnobBody.CornerRadius = new CornerRadius(radius);
            GearKnobBody.Background = fill;
            GearKnobRangeTab.Visibility = style == GearboxStyle.HeavyRange ? Visibility.Visible : Visibility.Collapsed;

            // Mil yatağı ve körük: H düzenlilerde kauçuk körük, diğerlerinde yalnızca mil cıvatası.
            GearBootPath.Visibility = hPattern ? Visibility.Visible : Visibility.Collapsed;
            GearBootPath.Points = new PointCollection { new Point(), new Point(), new Point(), new Point() };
            GearBootBase.Width = hPattern ? 34 : 14;
            GearBootBase.Height = hPattern ? 14 : 14;
            Canvas.SetLeft(GearBootBase, gearLayout.PivotX - GearBootBase.Width / 2);
            Canvas.SetTop(GearBootBase, gearLayout.PivotY - GearBootBase.Height / 2);

            GearShaftLine.X2 = gearLayout.PivotX;
            GearShaftLine.Y2 = gearLayout.PivotY;
            GearShaftLineShadow.X2 = gearLayout.PivotX + 1.5;
            GearShaftLineShadow.Y2 = gearLayout.PivotY + 1.5;
            GearShaftHighlight.X2 = gearLayout.PivotX - 1.5;
            GearShaftHighlight.Y2 = gearLayout.PivotY - 4;
        }

        // ---------------- Devir saati ----------------

        private const double TachoCenterX = 75, TachoCenterY = 75, TachoRadius = 62, TachoSweep = 135;
        private double tachoMax = 7000;
        private double tachoShiftRpm = 6000;
        private double tachoRedline = 6500;
        private double tachoNeedleAngle = -TachoSweep;
        private int tachoShownValue = -1;
        private bool tachoShowsThousands = true;

        private static readonly Brush TachoShiftOffBrush = Hex("#3A0A0A");
        private static readonly Brush TachoShiftOnBrush = Hex("#FF3B30");
        private static readonly Brush TachoShiftWarnBrush = Hex("#FFB020");

        private static Point TachoPoint(double angleDeg, double radius)
        {
            double a = angleDeg * Math.PI / 180;
            return new Point(TachoCenterX + radius * Math.Sin(a), TachoCenterY - radius * Math.Cos(a));
        }

        private double TachoAngle(double value) => -TachoSweep + 2 * TachoSweep * Math.Clamp(value / tachoMax, 0, 1.04);

        private Path TachoArc(double from, double to, double radius, string color, double thickness)
        {
            double a0 = TachoAngle(from), a1 = TachoAngle(to);
            var figure = new PathFigure { StartPoint = TachoPoint(a0, radius), IsClosed = false };
            figure.Segments.Add(new ArcSegment(TachoPoint(a1, radius), new Size(radius, radius), 0, a1 - a0 > 180, SweepDirection.Clockwise, true));
            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            geometry.Freeze();
            return new Path { Data = geometry, Stroke = Hex(color), StrokeThickness = thickness };
        }

        /// <summary>
        /// Kadranı aracın motoruna göre çizer: benzinli otomobil 7000, süper spor motosiklet 15000,
        /// dizel kamyon 3000 dev/dk'da biter ve kırmızı bölge motorun gerçek devir sınırından başlar.
        /// Dizellerde en verimli tork aralığı yeşil bantla gösterilir. Tren lokomotifinde motor
        /// devri, helikopterde türbin yüzdesi, bisiklette pedal devri gösterilir.
        /// </summary>
        private void BuildTachometer(Vehicle vehicle)
        {
            TachoDialCanvas.Children.Clear();
            var d = vehicle.Drive;
            HeatPanel.Visibility = vehicle.HasEngine && d.Cylinders > 0 ? Visibility.Visible : Visibility.Collapsed;
            heatShown = -1;
            HeatBar.Minimum = 50;
            HeatBar.Maximum = vehicle.Heat.Max;
            string unitKey;
            double major, labelEvery, labelDiv;

            switch (d.Style)
            {
                case GearboxStyle.Collective:
                    tachoMax = 120; major = 10; labelEvery = 20; labelDiv = 1; unitKey = "ui.tacho_percent";
                    break;
                case GearboxStyle.ThrottleNotch:
                    tachoMax = 1000; major = 100; labelEvery = 200; labelDiv = 1; unitKey = "ui.tacho_notch";
                    break;
                case GearboxStyle.GripShift:
                    tachoMax = 150; major = 10; labelEvery = 30; labelDiv = 1; unitKey = "ui.tacho_cadence";
                    break;
                default:
                    if (d.IsDiesel)
                    {
                        tachoMax = Math.Ceiling((d.RedlineRpm + 500) / 500) * 500;
                        major = 250; labelEvery = 500;
                    }
                    else
                    {
                        tachoMax = Math.Ceiling(d.RedlineRpm * 1.08 / 1000) * 1000;
                        major = tachoMax > 10000 ? 1000 : 500;
                        labelEvery = tachoMax > 10000 ? 2000 : 1000;
                    }
                    labelDiv = 1000; unitKey = "ui.tacho_rpm";
                    break;
            }
            tachoShowsThousands = labelDiv > 1;
            tachoRedline = d.RedlineRpm;
            tachoShiftRpm = d.IdleRpm + (d.RedlineRpm - d.IdleRpm) * 0.9;

            // Taban yayı, verimli tork bandı (dizel) ve kırmızı bölge.
            TachoDialCanvas.Children.Add(TachoArc(0, tachoMax, TachoRadius, "#2A3F5F", 2));
            if (d.IsDiesel && !d.NotchControl)
                TachoDialCanvas.Children.Add(TachoArc(d.PeakTorqueRpm * 0.85, Math.Min(d.RedlineRpm * 0.95, d.PeakTorqueRpm * 1.4), TachoRadius - 5, "#2FBF71", 3));
            if (d.Style != GearboxStyle.Collective)
                TachoDialCanvas.Children.Add(TachoArc(d.RedlineRpm, tachoMax, TachoRadius - 2, "#E5383B", 5));
            else
                TachoDialCanvas.Children.Add(TachoArc(100, tachoMax, TachoRadius - 2, "#E5383B", 5));

            // Çentikler ve rakamlar.
            int steps = (int)Math.Round(tachoMax / major);
            for (int i = 0; i <= steps; i++)
            {
                double value = i * major;
                bool labelled = Math.Abs(value / labelEvery - Math.Round(value / labelEvery)) < 1e-6;
                double angle = TachoAngle(value);
                var outer = TachoPoint(angle, TachoRadius + 1);
                var inner = TachoPoint(angle, TachoRadius - (labelled ? 8 : 4));
                TachoDialCanvas.Children.Add(new Line
                {
                    X1 = outer.X, Y1 = outer.Y, X2 = inner.X, Y2 = inner.Y,
                    Stroke = Hex(value >= d.RedlineRpm && d.Style != GearboxStyle.Collective ? "#FF6B6B" : "#C9D6E8"),
                    StrokeThickness = labelled ? 1.6 : 0.9
                });
                if (!labelled) continue;

                var pos = TachoPoint(angle, TachoRadius - 16);
                var label = new TextBlock
                {
                    Text = (value / labelDiv).ToString("0", CultureInfo.InvariantCulture),
                    FontSize = 9,
                    Foreground = Hex("#C9D6E8"),
                    Width = 20,
                    TextAlignment = TextAlignment.Center
                };
                Canvas.SetLeft(label, pos.X - 10);
                Canvas.SetTop(label, pos.Y - 6);
                TachoDialCanvas.Children.Add(label);
            }

            TachoUnitTxt.Text = Loc.T(unitKey);
            BuildSpeedometer(vehicle);
            tachoNeedleAngle = TachoAngle(vehicle.EngineRpm);
            TachoNeedleRotate.Angle = tachoNeedleAngle;
            tachoShownValue = -1;
        }

        /// <summary>Her karede ibreyi motorun o anki devrine yaklaştırır (ibrenin kendi ataleti:
        /// hızlı ama anlık değil) ve vites ışığını yakar.</summary>
        private int heatShown = -1;
        private static readonly Brush HeatOkBrush = Hex("#4ECDC4");
        private static readonly Brush HeatWarmBrush = Hex("#FFB020");
        private static readonly Brush HeatHotBrush = Hex("#FF3B30");

        private void UpdateHeatGauge(Vehicle vehicle)
        {
            if (HeatPanel.Visibility != Visibility.Visible) return;
            int t = (int)Math.Round(vehicle.EngineTempC);
            if (t == heatShown) return;
            heatShown = t;
            HeatBar.Value = Math.Clamp(t, HeatBar.Minimum, HeatBar.Maximum);
            HeatTxt.Text = t.ToString(CultureInfo.InvariantCulture) + "°C";
            var p = vehicle.Heat;
            bool hot = t >= p.Warning;
            HeatBar.Foreground = hot ? HeatHotBrush : t >= p.Normal + (p.Warning - p.Normal) / 2 ? HeatWarmBrush : HeatOkBrush;
            HeatTxt.Foreground = hot ? HeatHotBrush : (Brush)FindResource("UiTextBrush");
        }

        private void UpdateTachometer(Vehicle vehicle, double dt)
        {
            UpdateHeatGauge(vehicle);
            UpdateSpeedoAndFuel(vehicle, dt);
            double rpm = vehicle.EngineRpm;
            double target = TachoAngle(rpm);
            tachoNeedleAngle += (target - tachoNeedleAngle) * (1.0 - Math.Pow(1.0 - 0.35, dt));
            // Devir sınırında ibre gerçek motorlardaki gibi hafifçe titrer.
            double jitter = rpm >= tachoRedline * 0.995 ? MotionComfort.Damp((Random.Shared.NextDouble() - 0.5) * 3) : 0;
            TachoNeedleRotate.Angle = tachoNeedleAngle + jitter;

            int shown = tachoShowsThousands ? (int)(Math.Round(rpm / 50) * 50) : (int)Math.Round(rpm);
            if (shown != tachoShownValue)
            {
                tachoShownValue = shown;
                TachoRpmTxt.Text = shown.ToString(CultureInfo.InvariantCulture);
            }

            Brush light;
            if (vehicle.Drive.NotchControl || vehicle.Drive.Style == GearboxStyle.GripShift)
                light = TachoShiftOffBrush;
            else if (rpm >= tachoRedline * 0.985)
                light = (Environment.TickCount64 / 90) % 2 == 0 ? TachoShiftOnBrush : TachoShiftOffBrush;
            else if (rpm >= tachoShiftRpm)
                light = TachoShiftWarnBrush;
            else
                light = TachoShiftOffBrush;
            if (!ReferenceEquals(TachoShiftLight.Fill, light)) TachoShiftLight.Fill = light;
        }
    }
}
