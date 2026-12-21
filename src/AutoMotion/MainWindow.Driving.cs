using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using AutoMotion.Expansions;
using AutoMotion.Models;
using AutoMotion.Services;
using AutoMotion.Views;
using AutoMotion.Utilities;
using Microsoft.Win32;

namespace AutoMotion
{
    // Sürüş modu ve vites kolu.
    // MainWindow.xaml.cs ~6.000 satıra ulaştığı için sorumluluk bazında partial dosyalara bölündü;
    // üyeler olduğu gibi (sırası ve yorumlarıyla) taşındı, davranış değişikliği yok.
    public partial class MainWindow
    {
        /// <summary>
        /// Sürüş Modu aç/kapat: açıldığında seçili araç AI'dan çıkar, oyuncu ok tuşları/WASD ile
        /// 1:1 doğrudan kontrol eder; sağ tarafta araç tipine göre vites arayüzü açılır.
        /// </summary>
        private void ToggleDriveBtn_Click(object sender, RoutedEventArgs e)
        {
            if (drivenVehicle != null)
            {
                StopDriving();
                return;
            }

            if (selectedVehicle == null)
            {
                ShowToast(Loc.T("msg.surus_modu_icin_once_bir_arac"));
                return;
            }

            StartDriving(selectedVehicle);
        }

        /// <summary>Verilen aracı sürüş moduna alır; vites paneli araç tipine göre kurulur.</summary>
        private void StartDriving(Vehicle vehicle)
        {
            if (drivenVehicle != null) drivenVehicle.IsDriven = false;

            drivenVehicle = vehicle;
            drivenVehicle.IsDriven = true;
            drivenVehicle.IsLocked = false;
            pressedDriveKeys.Clear();
            smoothedThrottle = 0;
            smoothedSteerInput = 0;
            SteeringWheelRotate.Angle = 0;

            gearLastColumn = -1;
            BuildGearSlots(drivenVehicle);

            RangeSwitchBtn.Visibility = drivenVehicle.HasRangeSplitter ? Visibility.Visible : Visibility.Collapsed;
            drivenVehicle.RangeHigh = true;
            UpdateRangeSwitchVisual();
            bool canAuto = !drivenVehicle.Drive.NotchControl && drivenVehicle.Drive.ForwardGears > 1;
            AutoShiftBtn.Visibility = canAuto ? Visibility.Visible : Visibility.Collapsed;
            drivenVehicle.AutoShift = canAuto && autoShiftPreferred;
            UpdateAutoShiftVisual();

            int startGear = Drivetrain.StartGear(drivenVehicle.Drive);
            drivenVehicle.Gear = startGear;
            SetGear(startGear, animateKnob: false);
            GearVehicleNameTxt.Text = string.IsNullOrEmpty(drivenVehicle.Name) ? drivenVehicle.Emoji : $"{drivenVehicle.Emoji} {drivenVehicle.Name}";

            selectedVehicle = drivenVehicle;
            VehicleListBox.SelectedItem = drivenVehicle;

            AnimateVisibility(GearPanel, true);
            ShowMasterPanelTab(TabGear);
            UpdateDashClusterMode();
            PlayUiClick();
        }

        /// <summary>Tab: sürüş modundan çıkmadan bir sonraki araca geçer (filo içinde hızlı gezinme).</summary>
        private void SwitchDrivenVehicle()
        {
            var vehicles = gameCore.AutoMotions;
            if (vehicles.Count <= 1 || drivenVehicle == null) return;

            int currentIndex = vehicles.IndexOf(drivenVehicle);
            int nextIndex = (currentIndex + 1) % vehicles.Count;
            StartDriving(vehicles[nextIndex]);
        }

        private void StopDriving()
        {
            if (drivenVehicle != null)
            {
                drivenVehicle.IsDriven = false;
                drivenVehicle.IsBraking = false;
            }
            drivenVehicle = null;
            pressedDriveKeys.Clear();
            smoothedThrottle = 0;
            smoothedSteerInput = 0;
            SteeringWheelRotate.Angle = 0;
            AnimateVisibility(GearPanel, false);
            UpdateDashClusterMode();
            PlayUiClick();
        }

        // Aktif şanzımanın yerleşimi (bkz. Models/GearboxLayout): yuva konumları, kulvarlar, nötr
        // kanalı ve kol mili. Araç türüne göre H düzeni, sıralı (ayak/el) ya da kademeli kol olur.
        private GearboxLayout gearLayout = GearboxLayout.Build(GearboxStyle.Manual, 6);
        private readonly Dictionary<int, TextBlock> gearSlotLabels = new();

        // Vites kolunun GERÇEK bir şanzıman gibi kısıtlı ("kılavuzlu") sürüklenmesi: kol sadece nötr
        // kanalındayken yanlara kayabilir; bir kulvara girince o kulvarın X'ine kilitlenip yalnızca
        // ileri/geri hareket eder ve kulvarın bittiği yerden öteye gidemez (bkz. GearKnob_MouseMove).
        private int gearDragColumn = -1;
        private const double GearNeutralBandTolerance = 15.0;

        /// <summary>Topuzun verilen viteste oturduğu konum (26x26 topuz kutusunun sol-üst köşesi).</summary>
        private Point GetGearSlotPoint(int gear)
        {
            var slot = gearLayout.Slots.TryGetValue(gear, out var s) ? s : gearLayout.Slots[0];
            return new Point(slot.X, slot.Y);
        }

        /// <summary>
        /// Vites kutusunu aracın türüne ve GERÇEK vites sayısına göre baştan kurar: otomobilde H
        /// düzenli 6 ileri manuel, kamyonda menzilli ağır şanzıman, traktörde 8 ileri kutu,
        /// motosiklette "1 aşağı, gerisi yukarı" ayak vitesi, bisiklette göbek vites kolu, trende
        /// kademeli gaz kolu, helikopterde kolektif kol. Görünüm (BuildGearboxSkin) ve devir saati
        /// (BuildTachometer) da aynı anda araca göre yeniden çizilir.
        /// </summary>
        private void BuildGearSlots(Vehicle vehicle)
        {
            GearSlotLabelsCanvas.Children.Clear();
            gearSlotLabels.Clear();
            gearDragColumn = -1;

            var style = GearboxLayout.StyleFor(vehicle.Type);
            gearLayout = GearboxLayout.Build(style, Math.Max(1, vehicle.TopGear), GearShifterCanvas.Width, GearShifterCanvas.Height);
            GearTrackPath.Data = Geometry.Parse(gearLayout.TrackPathData);

            foreach (var (gear, slot) in gearLayout.Slots)
            {
                string text = gear switch { -1 => "R", 0 => "N", _ => gear.ToString() };
                string color = gear switch { -1 => "#FF6B6B", 0 => "#95E1D3", _ => "#3DA9FC" };
                AddGearLabel(gear, slot, text, color, besideLane: gearLayout.IsSingleLane);
            }

            BuildGearboxSkin(style);
            GearboxTypeTxt.Text = Loc.T(GearboxNameKey(style), vehicle.TopGear);
            BuildTachometer(vehicle);
        }

        private static string GearboxNameKey(GearboxStyle style) => style switch
        {
            GearboxStyle.HeavyRange => "gearbox.heavy_range",
            GearboxStyle.Tractor => "gearbox.tractor",
            GearboxStyle.FootShift => "gearbox.foot_shift",
            GearboxStyle.GripShift => "gearbox.grip_shift",
            GearboxStyle.ThrottleNotch => "gearbox.throttle_notch",
            GearboxStyle.Collective => "gearbox.collective",
            _ => "gearbox.manual"
        };

        /// <summary>Yuva etiketi: H düzeninde yuvanın tam ortasına (plakaya kazınmış gibi), tek
        /// kulvarlı kollarda kulvarın soluna hizalı yazılır.</summary>
        private void AddGearLabel(int gear, GearSlot slot, string text, string color, bool besideLane)
        {
            var lbl = new TextBlock
            {
                Text = text,
                FontFamily = (FontFamily)FindResource("PixelFont"),
                FontSize = gear == 0 ? 8 : 9,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)),
                Width = besideLane ? 22 : GearboxLayout.KnobSize,
                TextAlignment = besideLane ? TextAlignment.Right : TextAlignment.Center,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(lbl, besideLane ? slot.X - 26 : slot.X);
            Canvas.SetTop(lbl, slot.Y + 8);
            GearSlotLabelsCanvas.Children.Add(lbl);
            gearSlotLabels[gear] = lbl;
        }

        private bool IsNotchControl => gearLayout.Style is GearboxStyle.ThrottleNotch or GearboxStyle.Collective;

        private void UpdateGearText()
        {
            if (drivenVehicle == null) return;
            int gear = drivenVehicle.Gear;
            string range = drivenVehicle.HasRangeSplitter && gear > 0
                ? Loc.T(drivenVehicle.RangeHigh ? "ui.range_kisa_yuksek" : "ui.range_kisa_dusuk")
                : "";
            string gearText = gear switch { -1 => "R", 0 => "N", _ => (drivenVehicle.AutoShift ? "D" : "") + gear + range };
            GearCurrentTxt.Text = Loc.T(IsNotchControl ? "ui.kademe_etiket" : "ui.vites_etiket") + ": " + gearText;
        }

        /// <summary>Vites geçişinde gücün kesildiği süre (kare): ağır şanzımanlarda kol uzun ve
        /// senkromeç yavaş olduğu için geçiş daha uzun sürer, ayak vitesinde ise neredeyse anlıktır.
        /// Kademeli kollarda (tren, helikopter) güç kesilmez.</summary>
        private static double ShiftPauseFrames(GearboxStyle style) => style switch
        {
            // Ticari araçlarda (kamyon, otobüs, traktör) ağır kol ve büyük debriyaj geçişi uzatır.
            GearboxStyle.HeavyRange => 42,
            GearboxStyle.Tractor => 40,
            GearboxStyle.FootShift => 7,
            GearboxStyle.GripShift => 9,
            GearboxStyle.ThrottleNotch or GearboxStyle.Collective => 0,
            _ => 14
        };

        /// <summary>Kolun hareket hızı çarpanı: kamyon ve traktör kolları uzun ve ağırdır.</summary>
        private static double ShiftAnimScale(GearboxStyle style) => style switch
        {
            GearboxStyle.HeavyRange => 1.45,
            GearboxStyle.Tractor => 1.55,
            GearboxStyle.FootShift or GearboxStyle.GripShift => 0.7,
            _ => 1.0
        };

        /// <summary>Aracın vitesini değiştirir. H düzeninde kulvar değişirken topuz gerçek bir kol
        /// gibi önce kulvardan nötr kanalına çıkar, kanal boyunca yana kayar, sonra yeni kulvara girer.</summary>
        private void SetGear(int gear, bool animateKnob = true)
        {
            if (drivenVehicle == null || !gearLayout.Slots.ContainsKey(gear)) return;

            bool changed = drivenVehicle.Gear != gear;
            if (animateKnob && changed && !drivenVehicle.CanShiftTo(gear))
            {
                // Aşırı devir koruması: vites girmez, kol eski yuvasına döner.
                SetGear(drivenVehicle.Gear);
                return;
            }
            if (animateKnob && changed)
                drivenVehicle.BeginGearShift(gear > drivenVehicle.Gear, ShiftPauseFrames(gearLayout.Style));
            drivenVehicle.Gear = gear;
            UpdateGearText();
            HighlightActiveGearSlot(gear);

            var target = GetGearSlotPoint(gear);
            int currentColumn = GetGearColumn(gear);
            double k = ShiftAnimScale(gearLayout.Style);
            static TimeSpan Ms(double v) => TimeSpan.FromMilliseconds(v);

            bool laneChange = animateKnob && !gearLayout.IsSingleLane
                && gearLastColumn >= 0 && currentColumn >= 0 && currentColumn != gearLastColumn;
            if (laneChange)
            {
                double fromX = gearLayout.ColumnX.TryGetValue(gearLastColumn, out var fx) ? fx : target.X;
                var outOfLane = new Point(fromX, gearLayout.NeutralY);
                var acrossGate = new Point(target.X, gearLayout.NeutralY);
                AnimateKnobTo(outOfLane, Ms(70 * k), () =>
                    AnimateKnobTo(acrossGate, Ms(75 * k), () =>
                        AnimateKnobTo(target, Ms(105 * k)), seat: false), seat: false);
            }
            else if (animateKnob)
            {
                AnimateKnobTo(target, Ms(120 * k));
            }
            else
            {
                // Önceki animasyonlar (HoldEnd) taban değeri ezmeye devam eder; kaldırılmazsa araç
                // değiştirince topuz eski vites yuvasında kalıyordu.
                GearKnob.BeginAnimation(Canvas.LeftProperty, null);
                GearKnob.BeginAnimation(Canvas.TopProperty, null);
                GearKnobRotate.BeginAnimation(RotateTransform.AngleProperty, null);
                Canvas.SetLeft(GearKnob, target.X);
                Canvas.SetTop(GearKnob, target.Y);
                GearKnobRotate.Angle = 0;
            }
            gearLastColumn = currentColumn;

            PopAnimate(GearCurrentTxtScale);
            if (animateKnob && changed)
            {
                soundEngine.PlayGearShift(gearLayout.Style);
                // Havalı şanzımanlı ağır araçlarda büyütmede hava valfi tıslar.
                if (gearLayout.Style == GearboxStyle.HeavyRange && drivenVehicle.GearShiftUp) soundEngine.PlayRangeShift();
            }
        }

        /// <summary>Vitesin H düzenindeki kulvarı; N için -99, bilinmeyen için -1 döner.</summary>
        private int GetGearColumn(int gear) => gearLayout.Slots.TryGetValue(gear, out var s) ? s.Column : -1;

        /// <summary>MudRunner tarzı "ağır" manuel vites kolu hissi: gerçek bir şanzıman kolu direnç
        /// gösterip hafifçe fazla gider (overshoot) sonra yuvaya oturur - basit bir ease-out yerine
        /// bu "hedefi aşıp geri toparlanma" hissi kolun gerçek bir mekanizma gibi ağırlığı olduğunu
        /// hissettirir. Vitese oturunca kısa bir mekanik "click/thunk" sarsıntısı (topuz burulması +
        /// hafif titreşim) eklenir - elle bastırıp yuvaya kilitlenen bir kolun hissi.
        /// </summary>
        private void AnimateKnobTo(Point target, TimeSpan duration, Action onComplete = null, bool seat = true)
        {
            // BackEase: hedefe varmadan önce kısa bir "fazla gitme" (overshoot) sonra geri toparlanma -
            // ağır/dirençli bir mekanik kol hissi verir, düz ease-out'tan çok daha "gerçek". Ara
            // adımlarda (kulvardan çıkış, nötr kanalında kayma) aşma olmaz, kol kılavuzda kayar.
            IEasingFunction easing = seat
                ? new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.65 }
                : new QuadraticEase { EasingMode = EasingMode.EaseInOut };
            var animX = new DoubleAnimation(target.X, duration) { EasingFunction = easing };
            var animY = new DoubleAnimation(target.Y, duration) { EasingFunction = easing };
            if (onComplete != null) animY.Completed += (s, e) => onComplete();
            GearKnob.BeginAnimation(Canvas.LeftProperty, animX);
            GearKnob.BeginAnimation(Canvas.TopProperty, animY);
            if (!seat) return;

            // Topuz burulması (torque wobble): el kolu ittirirken hafifçe burulup yuvaya oturunca
            // düzelen bir dönüş - gerçek bir vites kolunun mekanik direncini/burulmasını taklit eder.
            double wobbleDir = MotionComfort.Damp(Random.Shared.NextDouble() < 0.5 ? 1 : -1);
            var rotWobble = new DoubleAnimationUsingKeyFrames();
            rotWobble.KeyFrames.Add(new EasingDoubleKeyFrame(14 * wobbleDir, KeyTime.FromPercent(0.35), new QuadraticEase()));
            rotWobble.KeyFrames.Add(new EasingDoubleKeyFrame(-6 * wobbleDir, KeyTime.FromPercent(0.65), new QuadraticEase()));
            rotWobble.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1.0), new QuadraticEase()));
            rotWobble.Duration = duration + TimeSpan.FromMilliseconds(90);
            GearKnobRotate.BeginAnimation(RotateTransform.AngleProperty, rotWobble);

            // Mekanik "thunk" - hedefe varınca topuz kısa süreliğine sıkışıp (küçülüp) sonra normale
            // dönerek yuvaya kilitlenme hissi verir (önceki tek yönlü "pop"tan daha sert/mekanik).
            var pop = new DoubleAnimationUsingKeyFrames();
            pop.KeyFrames.Add(new LinearDoubleKeyFrame(0.8, KeyTime.FromPercent(0)));
            pop.KeyFrames.Add(new LinearDoubleKeyFrame(1.18, KeyTime.FromPercent(0.55)));
            pop.KeyFrames.Add(new LinearDoubleKeyFrame(0.95, KeyTime.FromPercent(0.8)));
            pop.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromPercent(1.0)));
            GearKnobScale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
            GearKnobScale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);

            // Vites miline oturma sarsıntısı: kolun gövdesi (GearShaftLine) de birlikte titrer - tüm
            // mekanizmanın sarsıldığı hissini güçlendirir.
            var shaftShake = new DoubleAnimationUsingKeyFrames();
            shaftShake.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromPercent(0)));
            shaftShake.KeyFrames.Add(new LinearDoubleKeyFrame(0.92, KeyTime.FromPercent(0.5)));
            shaftShake.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromPercent(1.0)));
            GearShaftLine.BeginAnimation(OpacityProperty, shaftShake);
        }

        /// <summary>Aktif vitesin yuva etiketini parlak sarı vurguyla işaretler, diğerlerini söndürür.</summary>
        private void HighlightActiveGearSlot(int gear)
        {
            foreach (var (g, lbl) in gearSlotLabels)
            {
                bool active = g == gear;
                lbl.Effect = active ? new DropShadowEffect { Color = Color.FromRgb(0xFB, 0xCA, 0x1F), BlurRadius = 10, ShadowDepth = 0, Opacity = 1.0 } : null;
                lbl.Opacity = active ? 1.0 : 0.55;
            }
        }

        private int gearLastColumn = -1;
        private bool gearKnobDragging;

        /// <summary>Range (Aralık) anahtarına tıklanınca Düşük/Yüksek arasında geçiş yapar - gerçek bir
        /// kamyon şanzımanındaki splitter anahtarı gibi (aynı 6 ana vites, iki farklı hız/tork bandı).</summary>
        private void RangeSwitchBtn_Click(object sender, RoutedEventArgs e)
        {
            if (drivenVehicle == null || !drivenVehicle.HasRangeSplitter) return;
            drivenVehicle.RangeHigh = !drivenVehicle.RangeHigh;
            // Menzil değişimi de gerçek kamyonda olduğu gibi kısa bir güç kesintisiyle olur.
            if (drivenVehicle.Gear != 0) drivenVehicle.BeginGearShift(drivenVehicle.RangeHigh, ShiftPauseFrames(gearLayout.Style));
            UpdateRangeSwitchVisual();
            UpdateGearText();
            soundEngine.PlayRangeShift();
        }

        private bool autoShiftPreferred;

        /// <summary>Otomatik/elle vites anahtarı (Z). Tercih araç değişince de korunur.</summary>
        private void AutoShiftBtn_Click(object sender, RoutedEventArgs e)
        {
            if (drivenVehicle == null || AutoShiftBtn.Visibility != Visibility.Visible) return;
            autoShiftPreferred = drivenVehicle.AutoShift = !drivenVehicle.AutoShift;
            UpdateAutoShiftVisual();
            UpdateGearText();
            PlayUiClick();
        }

        private void UpdateAutoShiftVisual()
        {
            if (drivenVehicle == null) return;
            AutoShiftBtn.Content = Loc.T(drivenVehicle.AutoShift ? "ui.vites_otomatik" : "ui.vites_elle");
        }

        private void UpdateRangeSwitchVisual()
        {
            if (drivenVehicle == null) return;
            RangeSwitchBtn.Content = Loc.T(drivenVehicle.RangeHigh ? "ui.aralik_yuksek" : "ui.range_low");
            // Topuzun yanındaki menzil dili: yukarıda (sarı) yüksek, aşağıda (gri) düşük menzil.
            GearKnobRangeTab.Background = new SolidColorBrush(drivenVehicle.RangeHigh ? Color.FromRgb(0xFB, 0xCA, 0x1F) : Color.FromRgb(0x5A, 0x63, 0x70));
            GearKnobRangeTab.VerticalAlignment = drivenVehicle.RangeHigh ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        }

        // MudRunner'daki fare ile tutulan vites kolunun "sallanan/ağır" hissi: kol imlece ANINDA
        // ışınlanmıyor, bir yay-sönümleyici (spring-damper) fizikle geriden takip ediyor - hızlı
        // hareket ettirince kol geriden sallana sallana yetişiyor, tıpkı gerçek ağır bir kolu elle
        // tutup sallamak gibi. Hedef konum (fareyle kısıtlanmış yuva pozisyonu) ile GÖRÜNEN konum
        // ayrı tutuluyor; her karede (GameLoop_Tick) ikisi arasındaki fark yayla kapatılıyor.
        private double gearKnobTargetX, gearKnobTargetY;
        private double gearKnobActualX, gearKnobActualY;
        private double gearKnobVelX, gearKnobVelY;

        private void GearKnob_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (drivenVehicle == null) return;
            gearKnobDragging = true;
            GearKnob.CaptureMouse();
            // Animasyon kaldırılmadan önce ekrandaki (canlandırılmış) konum okunur; sonra okunursa
            // eski taban değer gelir ve topuz tutulduğu an yerinden sıçrar.
            double currentLeft = Canvas.GetLeft(GearKnob);
            double currentTop = Canvas.GetTop(GearKnob);
            GearKnob.BeginAnimation(Canvas.LeftProperty, null);
            GearKnob.BeginAnimation(Canvas.TopProperty, null);
            Canvas.SetLeft(GearKnob, currentLeft);
            Canvas.SetTop(GearKnob, currentTop);
            GearKnob.BeginAnimation(RotateTransform.AngleProperty, null);
            GearKnobRotate.BeginAnimation(RotateTransform.AngleProperty, null);

            gearKnobTargetX = gearKnobActualX = Canvas.GetLeft(GearKnob);
            gearKnobTargetY = gearKnobActualY = Canvas.GetTop(GearKnob);
            gearKnobVelX = gearKnobVelY = 0;

            // Sürüklemeye, elin şu an içinde bulunduğu kulvardan başlar (gerçek bir vitesi tutup
            // ittirmek gibi) - N'den başlamıyorsa hemen yanlara kaymaz, önce o kulvarda kalır.
            int startCol = GetGearColumn(drivenVehicle.Gear);
            gearDragColumn = startCol == GearboxLayout.NeutralColumn ? -1 : startCol;
        }

        /// <summary>
        /// Vites kolu artık serbest bir 2D top gibi değil, GERÇEK bir şanzıman kolu gibi
        /// sürükleniyor: kol sadece nötr hizasındayken (yatay bar üzerinde) yanlara kayabilir; bir
        /// kulvara girdiğinde o kulvarın X'ine kilitlenip sadece ileri/geri (Y) hareket edebilir.
        /// Bu metod sadece HEDEF konumu günceller - görünen konum UpdateGearKnobDragPhysics'te
        /// (her oyun karesinde) yay fiziğiyle bu hedefi takip eder (bkz. MudRunner sallanma hissi).
        /// </summary>
        private void GearKnob_MouseMove(object sender, MouseEventArgs e)
        {
            if (!gearKnobDragging || drivenVehicle == null) return;
            var pos = e.GetPosition(GearShifterCanvas);
            const double half = GearboxLayout.KnobSize / 2;

            double knobX, knobY;
            if (gearLayout.IsSingleLane)
            {
                // Sıralı kol / kademe kolu: tek kulvar, X sabit - yalnızca ileri/geri serbest.
                knobX = gearLayout.ColumnX[0];
                knobY = Math.Clamp(pos.Y - half, gearLayout.LaneTopY, gearLayout.LaneBottomY);
            }
            else
            {
                double minX = gearLayout.ColumnX.Values.Min();
                double maxX = gearLayout.ColumnX.Values.Max();
                bool nearNeutral = Math.Abs(pos.Y - half - gearLayout.NeutralY) < GearNeutralBandTolerance;
                if (nearNeutral)
                {
                    // Nötr kanalında: kol yanlara kayabilir ama kanalın uçlarından öteye gidemez.
                    gearDragColumn = -1;
                    knobY = gearLayout.NeutralY;
                    knobX = Math.Clamp(pos.X - half, minX, maxX);
                }
                else
                {
                    if (gearDragColumn < 0)
                    {
                        // Kanaldan yeni çıkılıyor: fareye en yakın kulvara "kilitlen".
                        double mouseX = pos.X - half;
                        gearDragColumn = gearLayout.ColumnX.OrderBy(kv => Math.Abs(kv.Value - mouseX)).First().Key;
                    }
                    // Kulvarın içinde: X kilitli, Y yalnızca o kulvarın yuvaları kadar (ör. R kulvarı
                    // aşağı inmez, tek vitesli son kulvar yarıda biter).
                    knobX = gearLayout.ColumnX[gearDragColumn];
                    var (top, bottom) = gearLayout.LaneRange(gearDragColumn);
                    knobY = Math.Clamp(pos.Y - half, top, bottom);
                }
            }

            gearKnobTargetX = Math.Clamp(knobX, 0, GearShifterCanvas.Width - GearboxLayout.KnobSize);
            gearKnobTargetY = knobY;
        }

        /// <summary>SnowRunner/MudRunner tarzı gerçek bir vites kolu hissi: kolun gövdesi (GearShaftLine/
        /// Shadow/Highlight) her karede topuzun O ANKİ (Canvas.GetLeft/Top - storyboard animasyonuyla,
        /// sürüklenirken veya boşta sallanırken FARK ETMEKSİZİN her zaman güncel render değerini verir)
        /// merkezine yeniden çizilir; taban ucu sabit mil yatağında kalır. Böylece topuz H-yuvasında
        /// nereye giderse gitsin kol onu görsel olarak takip edip gerçekçi biçimde eğilir - eskiden kol
        /// XAML'de sabit koordinatlarla çizilmiş tek bir çizgiydi ve topuzdan tamamen kopuk dururdu.</summary>
        private void SyncGearShaftLine()
        {
            if (GearPanel.Visibility != Visibility.Visible) return;

            double knobCenterX = Canvas.GetLeft(GearKnob) + GearKnob.Width / 2.0;
            double knobCenterY = Canvas.GetTop(GearKnob) + GearKnob.Height / 2.0;
            if (double.IsNaN(knobCenterX) || double.IsNaN(knobCenterY)) return;

            GearShaftLine.X1 = knobCenterX;
            GearShaftLine.Y1 = knobCenterY;
            GearShaftLineShadow.X1 = knobCenterX + 1.5;
            GearShaftLineShadow.Y1 = knobCenterY + 1.5;

            // Parlama çizgisi kolun gövdesine paralel, hafif içeride kalır - metal bir çubuğun üstündeki
            // ışık yansımasını taklit eder.
            GearShaftHighlight.X1 = knobCenterX - 1.5;
            GearShaftHighlight.Y1 = knobCenterY + 2;

            UpdateGearBoot(knobCenterX, knobCenterY);
        }

        /// <summary>
        /// Kauçuk körük: tabanda geniş, kola doğru daralan bir koni. Kol eğildikçe koni de kolun
        /// yönüne döner ve eğildiği tarafta hafifçe büzülür - gerçek bir vites körüğünün kıvrılması.
        /// Noktalar yerinde güncellenir (her karede yeni nesne üretmez).
        /// </summary>
        private void UpdateGearBoot(double knobX, double knobY)
        {
            if (GearBootPath.Visibility != Visibility.Visible) return;
            double px = gearLayout.PivotX, py = gearLayout.PivotY;
            double dx = knobX - px, dy = knobY - py;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1) return;
            double ux = dx / len, uy = dy / len;   // kol yönü
            double nx = -uy, ny = ux;              // kola dik
            double lean = Math.Clamp(ux, -1, 1);   // sağa/sola eğilme miktarı
            double neck = Math.Min(len * 0.42, 42);
            double baseHalf = 16, neckHalf = 6;

            var pts = GearBootPath.Points;
            if (pts.Count != 4)
            {
                pts.Clear();
                for (int i = 0; i < 4; i++) pts.Add(new Point());
            }
            // Taban kenarı her zaman yatay (körük gövdeye vidalı), boyun kolu izler.
            pts[0] = new Point(px - baseHalf * (1 + 0.15 * lean), py);
            pts[1] = new Point(px + baseHalf * (1 - 0.15 * lean), py);
            double cx = px + ux * neck, cy = py + uy * neck;
            pts[2] = new Point(cx + nx * neckHalf, cy + ny * neckHalf);
            pts[3] = new Point(cx - nx * neckHalf, cy - ny * neckHalf);
        }

        /// <summary>Her oyun karesinde (GameLoop_Tick'ten) çağrılır - vites kolunu bir yay-sönümleyici
        /// ile hedef konuma doğru "sallana sallana" hareket ettirir ve hıza bağlı hafif bir burulma
        /// (pendulum sallanışı) ekler. Sadece sürüklerken çalışır.</summary>
        private void UpdateGearKnobDragPhysics(double dt = 1.0)
        {
            if (!gearKnobDragging) return;

            // Yay/sönüm kare hızından bağımsız: 60 Hz ve 144 Hz ekranda aynı his.
            double stiffness = 1.0 - Math.Pow(1.0 - 0.30, dt);
            double damping = Math.Pow(0.72, dt);

            double dx = gearKnobTargetX - gearKnobActualX;
            double dy = gearKnobTargetY - gearKnobActualY;
            gearKnobVelX = (gearKnobVelX + dx * stiffness) * damping;
            gearKnobVelY = (gearKnobVelY + dy * stiffness) * damping;
            gearKnobActualX += gearKnobVelX;
            gearKnobActualY += gearKnobVelY;

            Canvas.SetLeft(GearKnob, gearKnobActualX);
            Canvas.SetTop(GearKnob, gearKnobActualY);

            // Sallanma (sway): kol hızlı hareket ettirilince ağırlığıyla hafifçe geriden "salınır" -
            // MudRunner'daki elle tutulup sallanan kol hissi.
            double sway = MotionComfort.Damp(Math.Clamp(-gearKnobVelX * 3.5, -22, 22));
            GearKnobRotate.Angle = sway;
        }

        private void GearKnob_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!gearKnobDragging || drivenVehicle == null) return;
            gearKnobDragging = false;
            GearKnob.ReleaseMouseCapture();

            // Sürüklenen topuz zaten yeni kulvarda: bırakınca doğrudan en yakın yuvaya oturur.
            gearLastColumn = -1;
            int nearestGear = gearLayout.NearestGear(gearKnobActualX, gearKnobActualY);
            SetGear(nearestGear);
        }

        /// <summary>Kısa bir "pop" (büyü-küçül) animasyonu - vites/hız değişimlerine canlılık katar.</summary>
        private void PopAnimate(ScaleTransform target)
        {
            var scaleAnim = new DoubleAnimationUsingKeyFrames();
            scaleAnim.KeyFrames.Add(new LinearDoubleKeyFrame(1.35, KeyTime.FromPercent(0)));
            scaleAnim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromPercent(1)));
            scaleAnim.Duration = TimeSpan.FromMilliseconds(220);
            target.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
            target.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);
        }

        // Klavye
        private bool suppressUiClickSound = false;
    }
}
