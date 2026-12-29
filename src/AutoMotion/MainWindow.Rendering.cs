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
    // Sahne çizim katmanı: ızgara/gece katmanları, ana RenderGame() kare döngüsü, araç gövde/tekerlek
    // render önbelleği (bkz. CachedVehicleBody/CachedWheel) ve DrawVehicle/DrawVehicleImage/
    // DrawTrailerImage. MainWindow.xaml.cs'in geri kalanından (girdi/UI olay işleyicileri, oyun
    // döngüsü/kayıt/eklenti mantığı) ayrı tutulur - tek başına ~1150 satırdı, dosyayı bölmenin
    // ilk adımı olarak ayrı bir partial class dosyasına taşındı.
    public partial class MainWindow : Window
    {
        /// <summary>Sahne görsel ağacını kareler arasında koruyan katman yöneticisi
        /// (bkz. Utilities/RetainedScene.cs). Window_Loaded'da kurulur.</summary>
        private RetainedScene scene;

        private Brush lastGridBrush;
        private bool lastGridHidden;

        /// <summary>
        /// Arka plan ızgarasını tek bir döşemeli (tiled) fırçayla çizer. Izgara sabit olduğundan
        /// yalnızca tema veya "tüm arayüzü gizle" durumu değiştiğinde yeniden kurulur - eskiden her
        /// karede ekran boyutuna göre ~60 ayrı Line nesnesi oluşturuluyordu ve 144 FPS'te bu tek
        /// başına belirgin bir CPU yüküydü.
        /// </summary>
        private void UpdateGridLayer()
        {
            var gridBrush = themeEngine.GetGridColorCached();
            if (ReferenceEquals(gridBrush, lastGridBrush) && allUIHidden == lastGridHidden) return;

            lastGridBrush = gridBrush;
            lastGridHidden = allUIHidden;

            if (allUIHidden)
            {
                GridLayer.Fill = null;
                return;
            }

            const double gridSize = 50;
            var geometry = new GeometryGroup();
            geometry.Children.Add(new LineGeometry(new Point(0, 0), new Point(gridSize, 0)));
            geometry.Children.Add(new LineGeometry(new Point(0, 0), new Point(0, gridSize)));

            var drawing = new GeometryDrawing(null, new Pen(gridBrush, 0.5), geometry);
            var tile = new DrawingBrush(drawing)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, gridSize, gridSize),
                ViewportUnits = BrushMappingMode.Absolute,
                Stretch = Stretch.None
            };
            tile.Freeze();
            GridLayer.Fill = tile;
        }

        /// <summary>Tema geçişinin hızı: 60 FPS'te kare başına bu kadar solar, yani ~0.5 saniyede
        /// tamamlanır. Hava durumundan (2 sn) belirgin daha hızlı - tema değişimi kullanıcının
        /// AZ ÖNCE yaptığı bir eylem, geri bildirimi gecikmemeli.</summary>
        private const double ThemeFadePerFrame = 1.0 / 30.0;

        private Brush lastThemeBrush;
        private double themeFadeOpacity;

        /// <summary>
        /// Tema değiştiğinde eski arka planı yeni arka planın üstünde bırakıp opaklığını sıfıra
        /// rampalar - renk anında sıçramak yerine çapraz solar (kalan işler 3.4 / B-3).
        /// </summary>
        private void UpdateThemeTransition(double fxDt)
        {
            var brush = themeEngine.GetBackgroundBrushCached();

            if (!ReferenceEquals(brush, lastThemeBrush))
            {
                // Yeni tema alta, ESKİ tema üste (tam opak) - üstteki solarak yeniyi açığa çıkarır.
                if (lastThemeBrush != null)
                {
                    ThemeFadeLayer.Fill = lastThemeBrush;
                    themeFadeOpacity = 1.0;
                }
                ThemeLayer.Fill = brush;
                lastThemeBrush = brush;
            }

            if (themeFadeOpacity > 0)
            {
                themeFadeOpacity = Ramp.Approach(themeFadeOpacity, 0, ThemeFadePerFrame, fxDt);
                ThemeFadeLayer.Opacity = themeFadeOpacity;

                // Solma bitince fırçayı bırak: ekranı kaplayan bir katmanı boşuna çizdirmeyelim.
                if (themeFadeOpacity <= 0) ThemeFadeLayer.Fill = null;
            }
        }

        private double lastNightFactor = -1;

        private void UpdateNightLayer()
        {
            double nightFactor = lowEffectsMode ? 0 : GetNightFactor();
            vehicleNightTint = nightFactor * 0.45;

            // Fırtınalı (8) ve Sentetik Gece (10) temaları zaten kendi koyu/moody renk paletleriyle
            // geliyor - üzerine tam kuvvette gece katmanı bindirmek onları donuk/çamurlu bir griye
            // dönüştürüyordu. Bu iki temada gece katmanının etkisi yumuşatılır; diğer temalarda
            // (özellikle şeffaf masaüstü modu ve Kış'ın parlak buz mavisi) tam kuvvette kalır.
            if (currentTheme == 8 || currentTheme == 10) nightFactor *= 0.35;

            if (Math.Abs(nightFactor - lastNightFactor) < 0.004) return; // ~1/255 alfa adımı
            lastNightFactor = nightFactor;

            if (nightFactor <= 0.001)
            {
                NightLayer.Fill = null;
                return;
            }
            var brush = new SolidColorBrush(Color.FromArgb((byte)(nightFactor * 90), 5, 8, 20));
            brush.Freeze();
            NightLayer.Fill = brush;
        }

        /// <summary>Sahnede çizilecek dinamik bir şey var mı? (araç, engel, parçacık, hava durumu,
        /// imleç modu, seçim kutusu...) Hiçbiri yoksa render tamamen atlanabilir.</summary>
        private bool HasAnythingToRender()
        {
            return gameCore.AutoMotions.Count > 0
                || gameCore.Obstacles.Count > 0 || throwToys.Count > 0
                || particles.Count > 0 || skidMarks.Count > 0 || exhaustPuffs.Count > 0 || damageSmoke.Count > 0
                || speedLines.Count > 0 || greetingPops.Count > 0 || physicsRamps.Count > 0
                || rainDrops.Count > 0 || rainSplashes.Count > 0 || snowFlakes.Count > 0
                || isRaining || isSnowing
                || fuelCanActive || stopSignActive || selectionBox != null;
        }

        private int lastChaseHornBucket = -1;

        private void RenderGame()
        {
            // Sahne görsel ağacı kareler arasında KORUNUR: elemanlar aynı sırayla yeniden
            // yerleştirilir, sıra değişmediyse WPF ağacına hiç dokunulmaz (bkz. RetainedScene).
            scene.BeginFrame();
            PruneVehicleRenderCaches();

            // Hareket bulanıklığı bütçesi bu karede en hızlı araçlara ayrılır (bkz.
            // MaxBlurredWheelsPerFrame): filodaki en yüksek hızın belirgin altında kalanlarda
            // bulanıklık zaten fark edilmiyor, ama her biri ayrı bir render geçişine mal oluyordu.
            blurredWheelsThisFrame = 0;
            frameMaxTravelSpeed = 0;
            foreach (var v in gameCore.AutoMotions)
            {
                double s = Math.Sqrt(v.VelocityX * v.VelocityX + v.VelocityY * v.VelocityY);
                if (s > frameMaxTravelSpeed) frameMaxTravelSpeed = s;
            }
            TrimAllEffectLists();
            UpdateGridLayer();

            // Görsel efektlerin (yağmur/kar/duman/iz/hız çizgisi) hızı da tıpkı araç fiziği gibi
            // "60 FPS'te kare başına" ayarlanmıştı; 144 FPS'te 2.4 kat hızlı akıyorlardı. Aynı
            // delta ölçeğiyle gerçek zamana sabitleniyorlar.
            double fxDt = gameCore.DeltaFrames;

            // Arka plan artık RenderCanvas.Background'da değil, kendi katmanında - tema değişiminde
            // çapraz solma yapılabilsin diye (bkz. UpdateThemeTransition).
            UpdateThemeTransition(fxDt);

            // Izgara ve gündüz/gece koyulaşması artık her karede yeniden üretilmiyor: ikisi de kendi
            // sabit katmanlarında (GridLayer/NightLayer), yalnızca gerçekten değiştiklerinde güncelleniyor.
            UpdateNightLayer();

            // Çizilecek hiçbir dinamik içerik yoksa görsel ağaca HİÇ dokunma. WPF yalnızca ağaç
            // kirlendiğinde yeniden kompozisyon yapar; saydam tam ekran bir pencerede bu kompozisyon
            // 144 Hz'de tek başına belirgin CPU yakıyordu - boş masaüstünde artık neredeyse sıfır.
            if (!HasAnythingToRender())
            {
                // Sahnede hiçbir şey yoksa da kırpma yapılmalı: son karede çizilmiş elemanlar
                // (ör. silinen son araç) ekranda asılı kalmasın.
                scene.EndFrame();
                return;
            }

            DrawTaskbarRoad();
            DrawIconBumps();

            // Fiziksel Rampa Çizimi: aktif rampa çizgilerini çiz (ömrü dolanlar UpdatePhysicsRamps'ta silinir)
            foreach (var (a, b, life) in physicsRamps)
            {
                var rampLine = scene.Rent<Line>(ScenePool.PhysicsRamp);
                rampLine.X1 = a.X; rampLine.Y1 = a.Y; rampLine.X2 = b.X; rampLine.Y2 = b.Y;
                rampLine.StrokeThickness = 4;
                rampLine.StrokeStartLineCap = PenLineCap.Round;
                rampLine.StrokeEndLineCap = PenLineCap.Round;
                SetStroke(rampLine, Color.FromArgb((byte)Math.Min(255, life / 2), 0xFB, 0xCA, 0x1F));
            }

            // Manuel Doldurma: bidon imleci takip eder
            if (fuelCanActive)
            {
                var canIcon = SceneIcons.Apply(scene.Rent<Canvas>(ScenePool.FuelCanCursor), SceneIcon.FuelCan, 22);
                Canvas.SetLeft(canIcon, lastMousePos.X - 11);
                Canvas.SetTop(canIcon, lastMousePos.Y - 11);
            }

            // İmleç Trafik Değneği aktifken imlecin etrafında "Dur" halkası göster
            if (stopSignActive)
            {
                var stopRing = scene.Rent<Ellipse>(ScenePool.StopSignRing);
                stopRing.Width = 240; stopRing.Height = 240;
                stopRing.StrokeThickness = 2;
                stopRing.Fill = Brushes.Transparent;
                SetStroke(stopRing, Color.FromArgb(70, 255, 60, 60));
                Canvas.SetLeft(stopRing, lastMousePos.X - 120);
                Canvas.SetTop(stopRing, lastMousePos.Y - 120);
            }


            // Lastik İzleri (Skid Marks) - yavaşça solar, zeminin üstünde/araçların altında çizilir
            for (int i = skidMarks.Count - 1; i >= 0; i--)
            {
                var mark = skidMarks[i];
                mark.Opacity *= Math.Pow(0.988, fxDt);
                if (mark.Opacity < 0.03) { skidMarks.RemoveAt(i); continue; }

                var skidLine = scene.Rent<Line>(ScenePool.SkidMark);
                skidLine.X1 = mark.X - Math.Cos(mark.Angle) * mark.Width / 2;
                skidLine.Y1 = mark.Y - Math.Sin(mark.Angle) * mark.Width / 2;
                skidLine.X2 = mark.X + Math.Cos(mark.Angle) * mark.Width / 2;
                skidLine.Y2 = mark.Y + Math.Sin(mark.Angle) * mark.Width / 2;
                skidLine.StrokeThickness = 3;
                skidLine.StrokeStartLineCap = PenLineCap.Round;
                skidLine.StrokeEndLineCap = PenLineCap.Round;
                SetStroke(skidLine, Color.FromArgb((byte)(mark.Opacity * 255), 20, 20, 20));
            }

            // Egzoz Dumanı: hızlı giden araçların arkasında yükselip dağılan hafif duman parçacıkları
            for (int i = exhaustPuffs.Count - 1; i >= 0; i--)
            {
                var puff = exhaustPuffs[i];
                puff.X += puff.VelX * fxDt;
                puff.Y += puff.VelY * fxDt;
                puff.VelY -= 0.015 * fxDt; // hafifçe yükselir
                puff.VelX *= Math.Pow(0.97, fxDt);
                puff.Size += 0.32 * fxDt;
                puff.Opacity *= Math.Pow(0.955, fxDt);
                if (puff.Opacity < 0.02) { exhaustPuffs.RemoveAt(i); continue; }

                // Yumuşak kenarlı, büyüdükçe dağılan duman bulutu (düz daire yerine).
                var puffDot = scene.Rent<Ellipse>(ScenePool.ExhaustPuff);
                puffDot.Width = puff.Size * 1.25;
                puffDot.Height = puff.Size;
                puffDot.Fill = ExhaustPuffBrush;
                puffDot.Opacity = Math.Min(1.0, puff.Opacity * 2.2);
                Canvas.SetLeft(puffDot, puff.X - puff.Size / 2);
                Canvas.SetTop(puffDot, puff.Y - puff.Size / 2);
            }

            // Hasar Dumanı: ağır hasarlı araçların motorundan çıkan koyu, egzozdan daha yavaş
            // yükselen ve daha geniş yayılan duman.
            for (int i = damageSmoke.Count - 1; i >= 0; i--)
            {
                var smoke = damageSmoke[i];
                smoke.X += smoke.VelX * fxDt;
                smoke.Y += smoke.VelY * fxDt;
                smoke.VelY -= 0.006 * fxDt;
                smoke.VelX *= Math.Pow(0.99, fxDt);
                smoke.Size += 0.42 * fxDt; // egzozdan daha hızlı yayılır (yoğun/yağlı duman hissi)
                smoke.Opacity *= Math.Pow(0.965, fxDt);
                if (smoke.Opacity < 0.03) { damageSmoke.RemoveAt(i); continue; }

                var smokeDot = scene.Rent<Ellipse>(ScenePool.DamageSmoke);
                smokeDot.Width = smoke.Size;
                smokeDot.Height = smoke.Size;
                smokeDot.Fill = DamageSmokeBrush;
                smokeDot.Opacity = smoke.Opacity;
                Canvas.SetLeft(smokeDot, smoke.X - smoke.Size / 2);
                Canvas.SetTop(smokeDot, smoke.Y - smoke.Size / 2);
            }

            // Selamlaşma Balonları (👋): yükselip solarak kaybolur - gerçek zamana göre (kare
            // hızından bağımsız) sabit ~1.1 saniye sürer
            for (int i = greetingPops.Count - 1; i >= 0; i--)
            {
                var pop = greetingPops[i];
                double elapsed = (DateTime.Now - pop.CreatedAt).TotalSeconds;
                if (elapsed >= GreetingPop.DurationSeconds) { greetingPops.RemoveAt(i); continue; }

                double frac = 1 - elapsed / GreetingPop.DurationSeconds;
                var popTxt = SceneIcons.Apply(scene.Rent<Canvas>(ScenePool.GreetingPop), SceneIcon.Speech, 16);
                popTxt.Opacity = Math.Clamp(frac, 0, 1);
                Canvas.SetLeft(popTxt, pop.X - 8);
                Canvas.SetTop(popTxt, pop.Y - 8 - (1 - frac) * 16);
            }

            // Hız Çizgileri: sürüşte yüksek hızda beliren, hızla geriye doğru kayıp solan çizgiler
            for (int i = speedLines.Count - 1; i >= 0; i--)
            {
                var sl = speedLines[i];
                sl.X += sl.VelX * fxDt;
                sl.Y += sl.VelY * fxDt;
                sl.Opacity *= Math.Pow(0.90, fxDt);
                if (sl.Opacity < 0.03) { speedLines.RemoveAt(i); continue; }

                double dirLen = Math.Sqrt(sl.VelX * sl.VelX + sl.VelY * sl.VelY);
                double ux = dirLen > 0.001 ? sl.VelX / dirLen : 1;
                double uy = dirLen > 0.001 ? sl.VelY / dirLen : 0;
                var streak = scene.Rent<Line>(ScenePool.SpeedLine);
                streak.X1 = sl.X;
                streak.Y1 = sl.Y;
                streak.X2 = sl.X - ux * sl.Length;
                streak.Y2 = sl.Y - uy * sl.Length;
                streak.StrokeThickness = 1.6;
                streak.StrokeStartLineCap = PenLineCap.Round;
                streak.StrokeEndLineCap = PenLineCap.Round;
                SetStroke(streak, Color.FromArgb((byte)(sl.Opacity * 255), 255, 255, 255));
            }

            // Hava durumu artık AÇIK/KAPALI değil, YOĞUNLUĞU rampayla değişiyor (bkz. 3.4 / B-2):
            // yağmur bastırarak başlıyor, dinerek bitiyor. Eskiden bayrak değişir değişmez tam
            // şiddetle başlıyor, kapanınca da yeni damla üretimi bir anda kesiliyordu.
            rainIntensity = Ramp.Approach(rainIntensity, isRaining ? 1.0 : 0.0, WeatherRampPerFrame, fxDt);
            snowIntensity = Ramp.Approach(snowIntensity, isSnowing ? 1.0 : 0.0, WeatherRampPerFrame, fxDt);

            // Yağmur Damlalarını Çiz (Weather System)
            if (rainIntensity > 0.001 || rainDrops.Count > 0 || rainSplashes.Count > 0)
            {
                if (RenderCanvas.ActualWidth > 0)
                {
                    // Doğuş sayısı hem kare hızından bağımsız hem de yoğunlukla orantılı: 60 FPS'te
                    // tam şiddette kare başına 3 damla (kesirli artık bir sonraki kareye devredilir).
                    rainSpawnAccumulator += 3 * rainIntensity * fxDt;
                    int spawn = (int)rainSpawnAccumulator;
                    rainSpawnAccumulator -= spawn;
                    for (int r = 0; r < spawn; r++)
                    {
                        rainDrops.Add(new RainDrop
                        {
                            X = Random.Shared.NextDouble() * RenderCanvas.ActualWidth,
                            Y = -10,
                            Speed = Random.Shared.Next(9, 16),
                            Length = Random.Shared.Next(15, 26)
                        });
                    }
                }

                for (int i = rainDrops.Count - 1; i >= 0; i--)
                {
                    var drop = rainDrops[i];
                    drop.Y += drop.Speed * fxDt;
                    drop.X -= 0.8 * fxDt; // Hafif rüzgar eğimi
                    if (drop.Y > RenderCanvas.ActualHeight)
                    {
                        if (!lowEffectsMode) rainSplashes.Add(new RainSplash { X = drop.X, Y = RenderCanvas.ActualHeight });
                        rainDrops.RemoveAt(i);
                        continue;
                    }

                    var line = scene.Rent<Line>(ScenePool.RainDrop);
                    line.X1 = drop.X;
                    line.Y1 = drop.Y;
                    line.X2 = drop.X - 1.2;
                    line.Y2 = drop.Y + drop.Length;
                    line.Stroke = RainDropBrush;
                    line.StrokeThickness = 1.0;
                }

                for (int i = rainSplashes.Count - 1; i >= 0; i--)
                {
                    var splash = rainSplashes[i];
                    splash.Age += 0.09 * fxDt;
                    if (splash.Age >= 1)
                    {
                        rainSplashes.RemoveAt(i);
                        continue;
                    }

                    double size = 3 + splash.Age * 12;
                    var ring = scene.Rent<Ellipse>(ScenePool.RainSplash);
                    ring.Width = size;
                    ring.Height = size * 0.4; // zemine yatık bir elips - yandan bakılan bir sıçrama hissi
                    ring.Stroke = RainDropBrush;
                    ring.StrokeThickness = 1.0;
                    ring.Fill = Brushes.Transparent;
                    ring.Opacity = 1 - splash.Age;
                    Canvas.SetLeft(ring, splash.X - size / 2);
                    Canvas.SetTop(ring, splash.Y - size * 0.2);
                }
            }

            // Kar Tanelerini Çiz (Kış Teması) - yağmurla aynı anda AKTİF OLMAZ ama sisteme
            // simetrik: daha yavaş düşer, yanlamasına salınarak (rüzgarda uçuşma hissi) süzülür.
            if (snowIntensity > 0.001 || snowFlakes.Count > 0)
            {
                if (RenderCanvas.ActualWidth > 0)
                {
                    snowSpawnAccumulator += 2 * snowIntensity * fxDt;
                    int spawn = (int)snowSpawnAccumulator;
                    snowSpawnAccumulator -= spawn;
                    for (int s = 0; s < spawn; s++)
                    {
                        snowFlakes.Add(new SnowFlake
                        {
                            X = Random.Shared.NextDouble() * RenderCanvas.ActualWidth,
                            Y = -10,
                            Speed = 0.6 + Random.Shared.NextDouble() * 1.4,
                            Size = 2 + Random.Shared.NextDouble() * 3,
                            Drift = 0.4 + Random.Shared.NextDouble() * 0.8,
                            DriftPhase = Random.Shared.NextDouble() * Math.PI * 2
                        });
                    }
                }

                for (int i = snowFlakes.Count - 1; i >= 0; i--)
                {
                    var flake = snowFlakes[i];
                    flake.Y += flake.Speed * fxDt;
                    flake.DriftPhase += 0.03 * fxDt;
                    flake.X += Math.Sin(flake.DriftPhase) * flake.Drift * fxDt;
                    if (flake.Y > RenderCanvas.ActualHeight)
                    {
                        snowFlakes.RemoveAt(i);
                        continue;
                    }

                    var dot = scene.Rent<Ellipse>(ScenePool.SnowFlake);
                    dot.Width = flake.Size;
                    dot.Height = flake.Size;
                    dot.Fill = SnowFlakeBrush;
                    Canvas.SetLeft(dot, flake.X - flake.Size / 2);
                    Canvas.SetTop(dot, flake.Y - flake.Size / 2);
                }
            }

            // Engelleri (Obstacles) Çiz (Trafik Işıkları, Kargo Paketi ve Hedefler)
            foreach (var obs in gameCore.Obstacles)
            {
                var obsBorder = scene.Rent<Border>(ScenePool.ObstacleBox);
                obsBorder.Width = obs.Width;
                obsBorder.Height = obs.Height;
                obsBorder.Background = Brushes.Transparent;

                // Emoji ve parıltı efekti kutuyla birlikte yaşar - eskiden her karede yeni bir
                // TextBlock ve yeni bir DropShadowEffect üretiliyordu (efekt nesnesi WPF'te ucuz
                // değildir: her biri ayrı bir kompozisyon geçişi kurar).
                if (obsBorder.Child is not TextBlock obsTxt)
                {
                    obsTxt = new TextBlock { TextAlignment = TextAlignment.Center };
                    obsBorder.Child = obsTxt;
                }
                obsTxt.Text = obs.Emoji;
                obsTxt.FontSize = obs.Type == "traffic_light" ? 22 : 24;

                if (obsBorder.Effect is not DropShadowEffect obsGlow)
                {
                    obsGlow = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 1, Opacity = 0.6 };
                    obsBorder.Effect = obsGlow;
                }
                obsGlow.Color = obs.Type == "traffic_light"
                    ? (obs.State == "red" ? Colors.Red : (obs.State == "yellow" ? Colors.Yellow : Colors.Green))
                    : obs.Type == "station" ? Colors.LimeGreen
                    : obs.Type == "cone" ? Colors.OrangeRed
                    : obs.Type == "police" ? Colors.DeepSkyBlue
                    : Colors.Orange;

                Canvas.SetLeft(obsBorder, obs.X - obs.Width / 2);
                Canvas.SetTop(obsBorder, obs.Y - obs.Height / 2);
            }

            DrawThrowToys();

            // Parçacıkları Güncelle ve Çiz (Neon Trail)
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i];
                // Türüne göre fizik: kıvılcım yay çizip düşer, toz yayılıp yavaşlar, duman yükselip
                // genişler, su damlası geri iner (bkz. ParticleMotion).
                if (!ParticleMotion.Step(p, fxDt))
                {
                    particles.RemoveAt(i);
                    continue;
                }

                Color drawColor = p.Color;
                if (p.Kind == ParticleKind.Spark)
                {
                    // Kıvılcım soğudukça beyaz-sarıdan turuncuya, sonra kızıla döner. Üç kademe:
                    // parıltı fırçası renk başına önbelleklendiği için sınırsız renk üretilmez.
                    double heat = ParticleMotion.Heat(p);
                    drawColor = heat > 0.66 ? SparkHotColor : heat > 0.33 ? p.Color : SparkCoolColor;

                    // Hız yönünde kısa bir iz: hızlı uçan kıvılcım nokta değil çizgi gibi görünür.
                    double streak = 2.2;
                    var trail = scene.Rent<Line>(ScenePool.SparkStreak);
                    trail.X1 = p.X - p.VelocityX * streak;
                    trail.Y1 = p.Y - p.VelocityY * streak;
                    trail.X2 = p.X;
                    trail.Y2 = p.Y;
                    SetStroke(trail, drawColor);
                    trail.StrokeThickness = Math.Max(0.8, p.Size * 0.45);
                    trail.StrokeStartLineCap = PenLineCap.Round;
                    trail.StrokeEndLineCap = PenLineCap.Round;
                    trail.Opacity = p.Opacity * 0.85;
                    trail.IsHitTestVisible = false;
                }

                // Parıltı, eleman başına GPU bulanıklık geçişi (DropShadowEffect) yerine
                // önbelleklenmiş radyal gradyanla çiziliyor - bkz. GetParticleGlowBrush. Gradyanın
                // sönümlenme payını içerecek şekilde çap iki katına çıkarılıp aynı merkeze
                // hizalanıyor, böylece görsel boyut/parlaklık eskisiyle eşleşiyor.
                double glowSize = p.Size * 2;
                var shape = scene.Rent<Ellipse>(ScenePool.Particle);
                shape.Width = glowSize;
                shape.Height = glowSize;
                shape.Fill = GetParticleGlowBrush(drawColor);
                shape.Opacity = p.Opacity;
                Canvas.SetLeft(shape, p.X - glowSize / 2);
                Canvas.SetTop(shape, p.Y - glowSize / 2);
            }

            // Araçları çiz ve yeni parçacık üret
            // Kovalama kornası 200 oyun karesinde bir çalar. GameTime tam kare adımıyla ilerlediği için
            // "% 200 == 0" yüksek tazelemede aynı değerde birkaç kez (art arda korna), duraklatılınca
            // her karede doğru çıkıyordu; artık yalnızca yeni 200'lük dilime geçişte çalar.
            int chaseHornBucket = gameCore.GameTime / 200;
            bool chaseHornDue = chaseHornBucket != lastChaseHornBucket;
            lastChaseHornBucket = chaseHornBucket;

            foreach (var vehicle in gameCore.AutoMotions)
            {
                // Yağmurlu havaya göre ıslaklık/kayganlık durumunu araca bildir
                vehicle.IsWet = isRaining || isSnowing;

                DrawVehicle(vehicle);

                // Motor sesi artık BURADA araç başına tetiklenmiyor: sürekli tek bir ton olarak
                // oyun döngüsünde yönetiliyor (bkz. MainWindow.UpdateEngineAudio). Eskiden her araç
                // için 60 karede bir kısa "bip" çalınıyordu ve tek kanallı çalıcı yüzünden 10 araçlık
                // bir filoda bunların çoğu duyulmadan kesiliyordu.
                if (vehicle.State == "chasing" && chaseHornDue)
                    soundEngine.PlayHorn(vehicle.Type);

                // Parçacık üretimi - sadece gerçek marka görseli olmayan (eski çizim/emoji ile
                // gösterilen) araçlarda; gerçek görselli araçların arkasından duman/iz çıkmasın.
                double speed = Math.Sqrt(vehicle.VelocityX * vehicle.VelocityX + vehicle.VelocityY * vehicle.VelocityY);
                bool hasRealVisual = GetVisualForVehicle(vehicle) != null;
                if (!lowEffectsMode && !hasRealVisual && (vehicle.IsDragged || speed > 0.5 || vehicle.Type == "helicopter"))
                {
                    var vehicleColor = (Color)ColorConverter.ConvertFromString(vehicle.Color);
                    Color pColor = vehicleColor;
                    if (vehicle.Type == "helicopter")
                    {
                        pColor = Color.FromRgb(220, 245, 255);
                    }
                    else if (vehicle.Type == "train")
                    {
                        pColor = Color.FromRgb(150, 150, 150);
                    }

                    double angleRad = vehicle.Angle + Math.PI; // arkaya doğru
                    double offsetX = Math.Cos(angleRad) * (vehicle.Width / 2);
                    double offsetY = Math.Sin(angleRad) * (vehicle.Height / 2);

                    particles.Add(new VehicleParticle
                    {
                        X = vehicle.X + offsetX + (Random.Shared.NextDouble() - 0.5) * 6,
                        Y = vehicle.Y + offsetY + (Random.Shared.NextDouble() - 0.5) * 6,
                        VelocityX = Math.Cos(angleRad) * (speed * 0.15 + 0.3) + (Random.Shared.NextDouble() - 0.5) * 0.8,
                        VelocityY = Math.Sin(angleRad) * (speed * 0.15 + 0.3) + (Random.Shared.NextDouble() - 0.5) * 0.8,
                        Size = Random.Shared.Next(4, 9),
                        Opacity = 1.0,
                        Color = pColor
                    });
                }

                SpawnSurfaceEffects(vehicle, speed);

                // Egzoz Dumanı: yüksek hızda giden HER araç tipinde (gerçek marka görselli olsa
                // bile) egzozdan hafif, seyrek duman çıkar - gerçek araçların hızlı giderken
                // arkasından çıkan ince duman izine benzer. Motosiklet/bisiklette egzoz yok.
                // Rölantide seyrek, hızlanırken/giderken daha sık; gaz verince bir öbek.
                bool hasExhaust = vehicle.Type != "bike" && vehicle.Type != "helicopter" && vehicle.Fuel > 0;
                if (!lowEffectsMode && hasExhaust && vehicle.EdgeSide == 0 && !vehicle.IsDragged)
                {
                    double chance = speed < 0.3 ? 0.012 : 0.035 + 0.03 * Math.Min(speed, 3.0);
                    if (vehicle.PendingRevPuff)
                    {
                        vehicle.PendingRevPuff = false;
                        for (int k = 0; k < 4; k++) EmitExhaust(vehicle, speed, 1.6);
                    }
                    else if (Random.Shared.NextDouble() < chance)
                    {
                        EmitExhaust(vehicle, speed, 1.0);
                    }
                }
                else
                {
                    vehicle.PendingRevPuff = false;
                }

                // Lastik tozu: zeminde hızlı giderken arka tekerlek temasından ince toz.
                if (!lowEffectsMode && !vehicle.IsWet && vehicle.EdgeSide == 0 && !vehicle.IsDragged
                    && vehicle.Type != "helicopter" && !vehicle.IsFlying && speed > 2.2 && Random.Shared.NextDouble() < 0.18)
                {
                    double back = vehicle.FacingLeft ? 1 : -1;
                    particles.Add(new VehicleParticle
                    {
                        X = vehicle.X + back * vehicle.Width * (0.45 + Random.Shared.NextDouble() * 0.2),
                        Y = vehicle.Y + vehicle.Height / 2 - 2,
                        VelocityX = back * (0.3 + speed * 0.12),
                        VelocityY = -(0.15 + Random.Shared.NextDouble() * 0.35),
                        Size = Random.Shared.Next(2, 5),
                        Opacity = 0.45,
                        Color = DustColor,
                        Kind = ParticleKind.Dust
                    });
                }

                // Hasar Dumanı: ağır hasarlı araç (HP < %35) motor bölmesinden sürekli koyu duman
                // çıkarır. HP barı yalnızca fare üzerine gelince göründüğünden, hasarın uzaktan da
                // fark edilmesini sağlayan tek görsel ipucu budur - oyuncuya "bu aracı onar" sinyali.
                if (!lowEffectsMode && vehicle.IsSmoking && Random.Shared.NextDouble() < 0.16)
                {
                    // Hasar arttıkça duman yoğunlaşır (HP %35'te ince, %0'a yakınken belirgin).
                    double severity = 1.0 - Math.Clamp(vehicle.HP / (vehicle.MaxHP * 0.35), 0, 1);
                    double frontSign = vehicle.FacingLeft ? -1 : 1; // duman motor (ön) bölmesinden çıkar

                    damageSmoke.Add(new ExhaustPuff
                    {
                        X = vehicle.X + frontSign * vehicle.Width * 0.35 + (Random.Shared.NextDouble() - 0.5) * 4,
                        Y = vehicle.Y - vehicle.Height * 0.35,
                        VelX = (Random.Shared.NextDouble() - 0.5) * 0.35,
                        VelY = -0.45 - Random.Shared.NextDouble() * 0.35,
                        Size = 4 + Random.Shared.NextDouble() * 4 * (0.5 + severity),
                        Opacity = 0.30 + severity * 0.35
                    });
                }
            }

            // Gece Modu Overlay Filtresi (Saat 20:00 - 06:00 arası, veya elle zorlanmışsa)
            bool isNight = IsNightActive();
            if (isNight)
            {
                var nightOverlay = scene.Rent<Rectangle>(ScenePool.NightOverlay);
                nightOverlay.Width = RenderCanvas.ActualWidth;
                nightOverlay.Height = RenderCanvas.ActualHeight;
                nightOverlay.IsHitTestVisible = false;
                // Filtrenin yoğunluğu da sabit değil, karanlıkla birlikte artar (alacakaranlıkta
                // hafif, gece tam) - eskiden eşiği geçer geçmez tam kuvvette beliriyordu.
                byte nightAlpha = (byte)Math.Round(40 * Math.Clamp(GetNightFactor(), 0, 1));
                SetFill(nightOverlay, Color.FromArgb(nightAlpha, 8, 15, 38)); // Yumuşak gece filtresi
            }

            // UI
            DrawUIOverlay();

            // Bu karede yerleştirilmeyen (artık sahnede olmayan) elemanları kırp.
            scene.EndFrame();
        }

        private static Brush softShadowBrush;

        /// <summary>Araç gölgesi için bir kez hazırlanan yumuşak radyal gradyan (bitmap olarak
        /// önbellekli; her karede gradyan hesaplanmaz, bkz. BakeBrushToBitmap).</summary>
        private static Brush SoftShadowBrush => softShadowBrush ??= BakeBrushToBitmap(new RadialGradientBrush
        {
            GradientStops = new GradientStopCollection
            {
                new GradientStop(Color.FromArgb(255, 0, 0, 0), 0),
                new GradientStop(Color.FromArgb(170, 0, 0, 0), 0.45),
                new GradientStop(Color.FromArgb(60, 0, 0, 0), 0.75),
                new GradientStop(Color.FromArgb(0, 0, 0, 0), 1)
            }
        }, 64);

        /// <summary>
        /// Havuzdan gelen bir şeklin kontur rengini, YENİ fırça üretmeden günceller: aynı şekil her
        /// karede aynı fırça nesnesini taşır, yalnızca rengi değişir. Eskiden kare başına eleman
        /// başına bir SolidColorBrush ayrılıyordu (144 FPS'te yüzlerce kısa ömürlü nesne).
        /// </summary>
        private static void SetStroke(Shape shape, Color color)
        {
            if (shape.Stroke is SolidColorBrush brush && !brush.IsFrozen) brush.Color = color;
            else shape.Stroke = new SolidColorBrush(color);
        }

        /// <summary>Dolgu rengi için <see cref="SetStroke"/> ile aynı mantık.</summary>
        private static void SetFill(Shape shape, Color color)
        {
            if (shape.Fill is SolidColorBrush brush && !brush.IsFrozen) brush.Color = color;
            else shape.Fill = new SolidColorBrush(color);
        }

        /// <summary>Bir alt kanvastaki (ör. lamba kökü) index'inci elemanı verir, yoksa üretir -
        /// iç içe öğeler de kareler arasında korunsun diye.</summary>
        /// <summary>Aracın ekranda görünen üst kenarı: gerçek görsel, fizik kutusundan daha uzun
        /// çizildiği için rozet/ikonlar bu çizginin üstüne konur (gövdeye binmesinler).</summary>
        private double VehicleTopY(Vehicle v)
        {
            var vis = GetVisualForVehicle(v);
            if (vis == null || vis.AspectRatio <= 0) return v.Y - v.Height / 2;
            double displayHeight = v.Width * 1.8 / vis.AspectRatio;
            return v.Y + v.Height / 2 - displayHeight + v.SuspensionOffset;
        }

        /// <summary>Egzozdan bir duman öbeği çıkarır: aracın arkasında, zemine yakın.</summary>
        private void EmitExhaust(Vehicle vehicle, double speed, double strength)
        {
            double back = vehicle.FacingLeft ? 1 : -1;
            bool heavy = vehicle.Type is "truck" or "bus" or "tractor" or "train";
            double halfW = GetVisualForVehicle(vehicle) != null ? vehicle.Width * 0.86 : vehicle.Width * 0.48;
            exhaustPuffs.Add(new ExhaustPuff
            {
                X = vehicle.X + back * halfW,
                Y = vehicle.Y + vehicle.Height / 2 - (heavy ? vehicle.Height * 0.35 : 4) + vehicle.SuspensionOffset,
                VelX = back * (0.25 + speed * 0.2 + Random.Shared.NextDouble() * 0.3) * strength,
                VelY = -0.1 - Random.Shared.NextDouble() * 0.25,
                Size = (heavy ? 5 : 3.5) + Random.Shared.NextDouble() * 2.5,
                Opacity = (heavy ? 0.34 : 0.24) * Math.Min(1.3, strength)
            });
        }

        /// <summary>Arka lamba ve far yüksekliği, görselin altından itibaren boyunun oranı olarak.</summary>
        private static (double tail, double head) LampHeights(string type) => type switch
        {
            "bus" => (0.22, 0.24),
            "truck" => (0.24, 0.28),
            "tractor" => (0.42, 0.45),
            "motorcycle" => (0.55, 0.62),
            "train" => (0.25, 0.3),
            _ => (0.52, 0.45)
        };

        private static Ellipse LampAt(Canvas root, int index)
        {
            while (root.Children.Count <= index) root.Children.Add(new Ellipse());
            return (Ellipse)root.Children[index];
        }

        /// <summary>Bu karede kullanılmayan alt öğeleri kırpar.</summary>
        private static void TrimChildren(Panel panel, int used)
        {
            while (panel.Children.Count > used) panel.Children.RemoveAt(panel.Children.Count - 1);
        }

        // === Render Diffing (araç gövde/tekerlek görselleri) ===
        // Önceden her kare (144 kez/sn) her araç için sıfırdan yeni Image/Canvas/EllipseGeometry/
        // RotateTransform/BlurEffect nesneleri inşa ediliyordu - bu, projenin en belirgin bilinen
        // mimari performans kısıtıydı (bkz. AutoMotion_Proje_Raporu.md §7). Aynı Vehicle için aynı
        // Canvas/Image/Transform nesneleri araç yaşadığı sürece saklanıp (vehicleBodyCache/
        // trailerBodyCache) sadece mutasyona uğratılıyor (pozisyon/açı/opaklık/blur).
        //
        // İKİNCİ AŞAMA: nesneleri önbelleklemek tek başına yetmiyordu, çünkü eski kod her karede
        // Children.Clear() yapıp hepsini geri ekliyordu - yani nesneler korunsa bile görsel ağaçtan
        // koparılıp yeniden bağlanıyorlardı. Artık sahne katmanı da kareler arasında korunuyor
        // (bkz. Utilities/RetainedScene.cs): kare başına düzen maliyeti ölçümde 1.4-1.8 kat düştü
        // (ayrıntılı sayılar RetainedScene sınıf açıklamasında). Z-sırası ve çizim mantığı birebir aynı.

        private sealed class CachedWheel
        {
            public Canvas Root;
            public RotateTransform Rotate;
            public BlurEffect Blur;
            public double Wr;
            public double BaseTop;
            public bool OwnArt;
        }

        private sealed class CachedVehicleBody
        {
            public Canvas Container;
            public ScaleTransform Squash;
            public ScaleTransform Mirror;
            public RotateTransform Rotate;
            public readonly List<CachedWheel> Wheels = new();
            public string ImagePath;
            public double DisplayWidth, DisplayHeight;
            public Rectangle NightTint;
        }

        /// <summary>Gece karartma katmanı (NightLayer) sahnenin ALTINDA durduğu için araçlar gece de
        /// gündüz renginde parlıyordu. Her araç gövdesinin üstünde, kendi şekliyle maskelenmiş koyu
        /// mavi bir katman var; opaklığı gecenin koyuluğuyla birlikte artar.</summary>
        private double vehicleNightTint;
        private static readonly Brush NightTintFill = CreateFrozenBrush(Color.FromRgb(8, 14, 40));

        private static void ApplyNightTint(CachedVehicleBody cache, double amount)
        {
            if (cache.NightTint == null) return;
            if (amount <= 0.01)
            {
                if (cache.NightTint.Visibility != Visibility.Collapsed) cache.NightTint.Visibility = Visibility.Collapsed;
                return;
            }
            cache.NightTint.Visibility = Visibility.Visible;
            cache.NightTint.Opacity = amount;
        }

        // Ayrı bir isimle: dosya başında zaten "vehicle görsel dosya yolu -> BitmapImage" önbelleği
        // olan bir vehicleImageCache var (bkz. GetVehicleBitmap) - bunlar "araç örneği -> hazır
        // Canvas görsel ağacı" önbellekleri, farklı bir kavram.
        private readonly Dictionary<Vehicle, CachedVehicleBody> vehicleBodyCache = new();
        private readonly Dictionary<Vehicle, CachedVehicleBody> trailerBodyCache = new();

        /// <summary>Artık gameCore.AutoMotions içinde olmayan (silinen/yok edilen) araçların render
        /// önbelleğini temizler - aksi halde Canvas/Image nesneleri belleğe sızardı.</summary>
        private void PruneVehicleRenderCaches()
        {
            if (vehicleBodyCache.Count <= gameCore.AutoMotions.Count && trailerBodyCache.Count <= gameCore.AutoMotions.Count) return;

            var alive = new HashSet<Vehicle>(gameCore.AutoMotions);
            foreach (var key in vehicleBodyCache.Keys.Where(v => !alive.Contains(v)).ToList())
                vehicleBodyCache.Remove(key);
            foreach (var key in trailerBodyCache.Keys.Where(v => !alive.Contains(v)).ToList())
                trailerBodyCache.Remove(key);
        }

        /// <summary>
        /// Aracın/dorsenin KENDİ görselindeki tekerleği, tam bir daire içinde kesip yerinde döndüren
        /// kalıcı görsel ağacı (Container/Squash/Mirror/Rotate/Wheels) bir kez inşa eder.
        ///
        /// Neden böyle (kırpma yerine tam görsel + dairesel klip): daha önce iki yaklaşım da
        /// bozuktu. (a) Kaynak görselden kare bir bölge kırpıp (CroppedBitmap) daireye klipleme:
        /// kırpma boyutu lastik çapının 1.12 katıyken görüntü tam çap boyunda çizildiğinden lastik
        /// %11 küçülüyor, klip dairesiyle lastik arasında dönen bir "kaporta halkası" kalıyordu.
        /// (b) Sentetik 5 kollu jant: çizilmiş araç görselinin üstüne bindiğinden, WheelSpec yarıçapı
        /// birkaç piksel şaşınca tekerlek belirgin şekilde büyük/küçük görünüyordu. Bu yöntemde hiç
        /// kırpma yok: TAM görsel, tekerlek merkezi dairenin merkezine gelecek şekilde kaydırılıp
        /// aynı merkez etrafında döndürülüyor ve yarıçapı wr olan bir daireyle kırpılıyor.
        /// </summary>
        private CachedVehicleBody BuildVehicleBodyCache(BitmapSource bitmap, WheelSpec[] wheels, string imagePath, double displayWidth, double displayHeight, string[] wheelImages = null, string foregroundImage = null, int foregroundHue = -1)
        {
            var cache = new CachedVehicleBody { ImagePath = imagePath, DisplayWidth = displayWidth, DisplayHeight = displayHeight };

            var container = new Canvas { Width = displayWidth, Height = displayHeight, RenderTransformOrigin = new Point(0.5, 0.5) };
            var transformGroup = new TransformGroup();
            cache.Squash = new ScaleTransform(1, 1);
            cache.Mirror = new ScaleTransform(-1, 1);
            cache.Rotate = new RotateTransform(0);
            transformGroup.Children.Add(cache.Squash);
            transformGroup.Children.Add(cache.Mirror);
            transformGroup.Children.Add(cache.Rotate);
            container.RenderTransform = transformGroup;

            var image = new Image { Source = bitmap, Width = displayWidth, Height = displayHeight, Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(image, pixelArtVehicles ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
            container.Children.Add(image);

            for (int wi = 0; wi < wheels.Length; wi++)
            {
                var wheel = wheels[wi];
                double wx = wheel.CxFrac * displayWidth;
                double wy = wheel.CyFrac * displayHeight;
                double wr = Math.Max(3, wheel.RFrac * displayHeight);

                // Ayrı dışa aktarılmış tekerlek görseli varsa doğrudan o döndürülür: gövdeden daire
                // kesmeye gerek kalmaz, kesik/kayık tekerlek ya da tekerlekle dönen gövde parçası olmaz.
                var wheelArt = wheelImages != null && wi < wheelImages.Length
                    ? GetVehicleArt(wheelImages[wi], -1, wr * 2)
                    : null;
                if (wheelArt != null)
                {
                    var ownRotate = new RotateTransform(0, wr, wr);
                    // Eliptik görünen tekerlekler (ör. traktör) yatayda ölçeklenir.
                    Transform ownTransform = ownRotate;
                    if (Math.Abs(wheel.ScaleX - 1) > 0.001)
                        ownTransform = new TransformGroup { Children = { ownRotate, new ScaleTransform(wheel.ScaleX, 1, wr, wr) } };
                    var ownImage = new Image { Source = wheelArt, Width = wr * 2, Height = wr * 2, Stretch = Stretch.Fill, RenderTransform = ownTransform };
                    RenderOptions.SetBitmapScalingMode(ownImage, pixelArtVehicles ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
                    var ownRoot = new Canvas { Width = wr * 2, Height = wr * 2 };
                    ownRoot.Children.Add(ownImage);
                    Canvas.SetLeft(ownRoot, wx - wr);
                    Canvas.SetTop(ownRoot, wy - wr);
                    container.Children.Add(ownRoot);
                    cache.Wheels.Add(new CachedWheel { Root = ownRoot, Rotate = ownRotate, Wr = wr, BaseTop = wy - wr, OwnArt = true });
                    continue;
                }

                var rotate = new RotateTransform(0, wx, wy);
                var wheelImage = new Image
                {
                    Source = bitmap,
                    Width = displayWidth,
                    Height = displayHeight,
                    Stretch = Stretch.Fill,
                    // Görseli, tekerlek merkezi (wr, wr) noktasına denk gelecek şekilde kaydır
                    RenderTransformOrigin = new Point(0, 0),
                    RenderTransform = rotate
                };
                RenderOptions.SetBitmapScalingMode(wheelImage, pixelArtVehicles ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
                Canvas.SetLeft(wheelImage, wr - wx);
                Canvas.SetTop(wheelImage, wr - wy);

                var wheelRoot = new Canvas
                {
                    Width = wr * 2,
                    Height = wr * 2,
                    // Dairesel klip: yalnızca tekerleğin kendisi görünür, gövdenin geri kalanı kesilir
                    Clip = new EllipseGeometry(new Point(wr, wr), wr, wr)
                };
                wheelRoot.Children.Add(wheelImage);
                Canvas.SetLeft(wheelRoot, wx - wr);
                Canvas.SetTop(wheelRoot, wy - wr);
                container.Children.Add(wheelRoot);

                cache.Wheels.Add(new CachedWheel { Root = wheelRoot, Rotate = rotate, Wr = wr });
            }

            // Tekerleklerin önünde sabit kalması gereken parçalar (egzoz, çatal, çamurluk) ayrı ön katman.
            if (!string.IsNullOrEmpty(foregroundImage))
            {
                var fgArt = GetVehicleArt(foregroundImage, foregroundHue, displayWidth);
                if (fgArt != null)
                {
                    var fg = new Image { Source = fgArt, Width = displayWidth, Height = displayHeight, Stretch = Stretch.Fill, IsHitTestVisible = false };
                    RenderOptions.SetBitmapScalingMode(fg, pixelArtVehicles ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
                    container.Children.Add(fg);
                }
            }

            var mask = new ImageBrush(bitmap) { Stretch = Stretch.Fill };
            mask.Freeze();
            cache.NightTint = new Rectangle
            {
                Width = displayWidth,
                Height = displayHeight,
                Fill = NightTintFill,
                OpacityMask = mask,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            container.Children.Add(cache.NightTint);

            cache.Container = container;
            return cache;
        }

        /// <summary>Bir karede en fazla kaç tekerleğe hareket bulanıklığı uygulanabileceği.
        ///
        /// NEDEN SINIR VAR (ölçüldü): WPF'te her <c>Effect</c> o elemana ayrı bir render geçişi
        /// kurar. 5 araç × 4 tekerlek = kare başına 20 ayrı geçiş demekti ve profil, süreç CPU'sunun
        /// büyük kısmının burada yandığını gösterdi: aynı sahnede efektler kapatılınca CPU
        /// çekirdeğin %97.2'sinden %35.7'sine iniyordu. Bulanıklık görsel olarak yalnızca EN HIZLI
        /// birkaç araçta fark ediliyor; geri kalanında bedeli ödeyip karşılığını alamıyorduk.</summary>
        private const int MaxBlurredWheelsPerFrame = 6;

        /// <summary>Bu yarıçapın altındaki bulanıklık ekranda ayırt edilemiyor ama tam bir render
        /// geçişine mal oluyor - o yüzden hiç uygulanmıyor.</summary>
        private const double MinVisibleBlurRadius = 1.4;

        private int blurredWheelsThisFrame;
        private double frameMaxTravelSpeed;

        /// <summary>Hava durumunun açılıp kapanma hızı: 60 FPS'te kare başına bu kadar değişir,
        /// yani tam şiddete ~2 saniyede ulaşır. Ani başlayıp bitmesin ama beklemeye de dönüşmesin.</summary>
        private const double WeatherRampPerFrame = 1.0 / 120.0;

        /// <summary>Yağmur/kar yoğunluğu (0 = yok, 1 = tam şiddet). `isRaining`/`isSnowing`
        /// bayrakları hedefi belirler, bu değerler oraya rampayla yaklaşır.</summary>
        private double rainIntensity;
        private double snowIntensity;

        private void UpdateCachedWheel(CachedWheel cw, double wheelTravelDistance, double travelSpeed)
        {
            cw.Rotate.Angle = (wheelTravelDistance / Math.Max(1.0, cw.Wr)) * (180.0 / Math.PI);

            // Hızlanınca hafif hareket bulanıklığı - dönüşün gerçekten hızlandığını hissettirir
            double blurAmount = Math.Clamp((travelSpeed - 1.0) / 3.5, 0, 1.0);
            double radius = Math.Max(0.6, cw.Wr * 0.22) * blurAmount;

            bool amongFastest = frameMaxTravelSpeed <= 0.001 || travelSpeed >= frameMaxTravelSpeed * 0.6;

            bool wantBlur = !lowEffectsMode
                            && blurAmount > 0.01
                            && radius >= MinVisibleBlurRadius
                            && amongFastest
                            && blurredWheelsThisFrame < MaxBlurredWheelsPerFrame;

            if (wantBlur)
            {
                if (cw.Blur == null)
                {
                    cw.Blur = new BlurEffect { KernelType = KernelType.Box };
                    cw.Root.Effect = cw.Blur;
                }
                else if (cw.Root.Effect == null)
                {
                    cw.Root.Effect = cw.Blur;
                }

                cw.Blur.Radius = radius;
                blurredWheelsThisFrame++;
            }
            else if (cw.Root.Effect != null)
            {
                cw.Root.Effect = null;
            }
        }

        /// <summary>
        /// Gerçek marka görselini (Araç Listesi entegrasyonu) hareket yönüne göre aynalayarak,
        /// tekerlek merkezlerinde hıza bağlı dönen bir jant/tekerlek animasyonuyla birlikte çizer.
        /// Görsel ağacı araç yaşadığı sürece yeniden kullanılır (bkz. vehicleBodyCache üstü not).
        /// </summary>
        private void DrawVehicleImage(Vehicle vehicle, VehicleVisual visual, RotateTransform rotateTransform,
                                      double bodyOffsetY, double spawnScale, double spawnOpacity)
        {
            double displayWidth = vehicle.Width * Vehicle.ArtScale;
            double displayHeight = displayWidth / visual.AspectRatio;
            int paintHue = vehicle.PaintHue;
            var bitmap = GetVehicleArt(visual.ImagePath, paintHue, displayWidth);
            string artKey = VehicleArtKey(visual.ImagePath, paintHue, displayWidth);

            if (!vehicleBodyCache.TryGetValue(vehicle, out var cache)
                || cache.ImagePath != artKey
                || Math.Abs(cache.DisplayWidth - displayWidth) > 0.01
                || Math.Abs(cache.DisplayHeight - displayHeight) > 0.01
                || cache.Wheels.Count != visual.Wheels.Length)
            {
                cache = BuildVehicleBodyCache(bitmap, visual.Wheels, artKey, displayWidth, displayHeight, visual.WheelImages, visual.ForegroundImage, paintHue);
                vehicleBodyCache[vehicle] = cache;
            }

            // Negatif SquashAmount = ESNEME (ince-uzun): yaylanarak toparlanırken araç hedefi aşıp
            // kısa bir an gerilir. Formül işaretten bağımsız çalıştığı için ek bir dal gerekmiyor,
            // yalnızca eşik mutlak değere bakar. Genişleme katsayısı boyuna basılmadan büyük:
            // yumuşak bir top yere çarpınca enine belirgin yayılır, boyuna daha az kısalır.
            if (Math.Abs(vehicle.SquashAmount) > 0.005)
            {
                bool vert = vehicle.SquashAxisIsVertical > 0.5;
                cache.Squash.ScaleX = vert ? 1 + vehicle.SquashAmount * 0.9 : 1 - vehicle.SquashAmount * 0.6;
                cache.Squash.ScaleY = vert ? 1 - vehicle.SquashAmount * 0.6 : 1 + vehicle.SquashAmount * 0.9;
            }
            else
            {
                cache.Squash.ScaleX = 1;
                cache.Squash.ScaleY = 1;
            }

            // Doğuş animasyonu squash ölçeğiyle çarpılır (ikisi de aynı ScaleTransform üzerinden
            // uygulanır - ayrı bir transform eklemek görsel ağacı gereksiz büyütürdü).
            cache.Squash.ScaleX *= spawnScale;
            cache.Squash.ScaleY *= spawnScale;
            cache.Container.Opacity = spawnOpacity;
            ApplyNightTint(cache, vehicleNightTint);
            // Gerçek marka görselleri (Araç Listesi) kaynak olarak SOLA bakar şekilde kırpılmış.
            // FacingLeft=true zaten sola gittiğini (görsel değişmeden doğru) belirtiyor; asıl
            // aynalama SAĞA giderken (FacingLeft=false) gerekiyor. MirrorScaleX (-1..1) anlık bir
            // sıçrama yerine her karede hedefe akıcı şekilde kayar (bkz. Vehicle.Update) - yön
            // değişince araç aniden "ışınlanıp" ters dönmek yerine kısa/akıcı bir geçişle çevrilir.
            cache.Mirror.ScaleX = vehicle.MirrorScaleX;
            cache.Rotate.Angle = rotateTransform.Angle;

            double travelSpeed = Math.Sqrt(vehicle.VelocityX * vehicle.VelocityX + vehicle.VelocityY * vehicle.VelocityY);
            // Ayrı tekerlek katmanı olan araçlarda gövde süspansiyonda oynarken tekerlekler yerde
            // kalır, havaya kaldırılınca aşağı sarkar.
            double wheelShift = vehicle.WheelShiftY(displayHeight * 0.07);
            foreach (var cw in cache.Wheels)
            {
                UpdateCachedWheel(cw, vehicle.WheelTravelDistance, travelSpeed);
                if (cw.OwnArt) Canvas.SetTop(cw.Root, cw.BaseTop + wheelShift);
            }

            // Alt kenar, araç fizik kutusunun alt kenarına (yerle/görev çubuğuyla temas noktası)
            // hizalanır - görsel oran kayıtlı küçük Height alanından farklı olsa bile araç
            // zeminin altına batmaz.
            Canvas.SetLeft(cache.Container, vehicle.X - displayWidth / 2);
            Canvas.SetTop(cache.Container, vehicle.Y + vehicle.Height / 2 - displayHeight + bodyOffsetY);
            scene.Place(cache.Container);
            vehicle.SetDrawnBody(vehicle.X, vehicle.Y + vehicle.Height / 2 - displayHeight / 2 + bodyOffsetY,
                displayWidth / 2 * spawnScale, displayHeight / 2 * spawnScale, rotateTransform.Angle);
        }

        /// <summary>
        /// Araca takılı gerçek dorse/römork görselini (Ekipmanlar entegrasyonu) çizer; tekerlekleri
        /// çekici araçla aynı hızda dönen bulanık jant animasyonuna sahiptir. Görsel ağacı araç
        /// yaşadığı sürece yeniden kullanılır (bkz. vehicleBodyCache üstündeki not).
        /// </summary>
        private void DrawTrailerImage(Vehicle vehicle, VehicleVisual visual, double centerX, double centerY, double mirrorScaleX, double angleDegrees, double displayWidth, double displayHeight)
        {
            var bitmap = GetVehicleArt(visual.ImagePath, -1, displayWidth);
            string artKey = VehicleArtKey(visual.ImagePath, -1, displayWidth);

            if (!trailerBodyCache.TryGetValue(vehicle, out var cache)
                || cache.ImagePath != artKey
                || Math.Abs(cache.DisplayWidth - displayWidth) > 0.01
                || Math.Abs(cache.DisplayHeight - displayHeight) > 0.01
                || cache.Wheels.Count != visual.Wheels.Length)
            {
                cache = BuildVehicleBodyCache(bitmap, visual.Wheels, artKey, displayWidth, displayHeight, visual.WheelImages, visual.ForegroundImage);
                trailerBodyCache[vehicle] = cache;
            }

            cache.Squash.ScaleX = 1;
            cache.Squash.ScaleY = 1; // dorsede sekme/çarpışma "squash" efekti yok
            ApplyNightTint(cache, vehicleNightTint);
            cache.Mirror.ScaleX = mirrorScaleX;
            cache.Rotate.Angle = angleDegrees;

            double travelSpeed = Math.Sqrt(vehicle.VelocityX * vehicle.VelocityX + vehicle.VelocityY * vehicle.VelocityY);
            foreach (var cw in cache.Wheels)
                UpdateCachedWheel(cw, vehicle.WheelTravelDistance, travelSpeed);

            // Konum bağlama geometrisinden gelir (bkz. TrailerHitch.Place): merkez, çekicinin bağlama
            // noktasına oturacak şekilde hesaplanmış durumda.
            Canvas.SetLeft(cache.Container, centerX - displayWidth / 2);
            Canvas.SetTop(cache.Container, centerY - displayHeight / 2);
            scene.Place(cache.Container);
            vehicle.SetDrawnTrailer(centerX, centerY, displayWidth / 2, displayHeight / 2, angleDegrees);
        }

        private void DrawVehicle(Vehicle vehicle)
        {
            vehicle.ClearDrawnTrailer(); // dorse bu karede çizilirse yeniden yazılır
            // Bozulan Araç Çekicisi: HP sıfırlanan araç anında silinmiyor, kısa bir "çekiliyor"
            // süresi boyunca solarak ve yanında bir çekici ikonuyla ekranda kalıyor.
            if (vehicle.TowCountdown >= 0)
            {
                double towOpacity = Math.Clamp(vehicle.TowCountdown / (double)Vehicle.TowDurationFrames, 0, 1);
                // Çekiliyor: yerde solan bir iz ve üstünde yanıp sönen uyarı üçgeni.
                var wreckMark = scene.Rent<Ellipse>(ScenePool.WreckEmoji);
                wreckMark.Width = vehicle.Width * 1.4;
                wreckMark.Height = vehicle.Height * 0.35;
                wreckMark.Fill = DamageSmokeBrush;
                wreckMark.Opacity = towOpacity * 0.8;
                Canvas.SetLeft(wreckMark, vehicle.X - wreckMark.Width / 2);
                Canvas.SetTop(wreckMark, vehicle.Y + vehicle.Height / 2 - wreckMark.Height / 2);

                var towWarn = SceneIcons.Apply(scene.Rent<Canvas>(ScenePool.TowTruck), SceneIcon.Warning, 20);
                bool blink = (Environment.TickCount64 / 300) % 2 == 0;
                towWarn.Opacity = towOpacity * (blink ? 1.0 : 0.45);
                Canvas.SetLeft(towWarn, vehicle.X - 10);
                Canvas.SetTop(towWarn, VehicleTopY(vehicle) - 24);
                return;
            }

            // Elde sallanınca başı döndü: sessiz, yalnızca gövde sallantısı (bkz. VisualTilt).
            if (vehicle.PendingDizzy) vehicle.PendingDizzy = false;

            // Dönüş (Rotation) transformasyonu (sürükleme ve tıklama tepkileri için).
            // Araç bir ekran kenarına tırmanmışsa (EdgeSide), o kenar "zeminmiş" gibi
            // görünmesi için gövde ±90° ek olarak döndürülür.
            // Kenar açısı (0/90/-90/180) artık ANINDA sıçramıyor - Vehicle.Update() içinde her karede
            // hedefe doğru yumuşakça kayan WallAngleSmoothed kullanılıyor (köşe dönüşleri akıcı).
            var rotateTransform = new RotateTransform(vehicle.Rotation + MotionComfort.Damp(vehicle.VisualTilt) + vehicle.WallAngleSmoothed);

            // Görsel canlılık ofseti: rölanti titreşimi (motor çalışırken duran aracın küçük
            // titremesi) + süspansiyon çökmesi (inişte yaylanma). İkisi de yalnızca GÖVDEYİ ve ona
            // bağlı ışıkları kaydırır; fizik konumu (vehicle.X/Y) hiç değişmez - gölge, plaka ve
            // rozet gibi "zemine/dünyaya ait" öğeler yerinde kalır, böylece hareket gerçekten
            // aracın kendi süspansiyonundan geliyormuş gibi okunur.
            // Yol titreşimi ve basılı tutma çökmesi de yalnızca gövdeyi oynatır; tekerlekler
            // DrawVehicleImage içinde ters yönde kaydırılarak yerde tutulur.
            double bodyOffsetY = MotionComfort.Damp(vehicle.IdleShakeOffset + vehicle.SuspensionOffset
                                 + vehicle.RoadRumbleOffset) + vehicle.PressDepth;

            // Doğuş (spawn) animasyonu: araç aniden belirmek yerine hafifçe hedefi aşan bir
            // yaylanmayla (OutBack) ölçeklenip görünür hale gelir.
            // Boyut doğuşta gerçek ölçüde olmalı (metre tablosuyla birebir); sadece görünürlük yumuşak gelir.
            double spawnScale = 1.0;
            double spawnOpacity = Easing.Clamp01(vehicle.SpawnProgress * 2.2);

            // 1. Neon Alt Işık / Gölge (Glow) - kullanıcı isteği: artık varsayılan olarak KAPALI,
            // sadece "lights" dekorasyonu (💡 Mağaza) satın alınınca görünür oluyor.
            bool hasLightsDecoration = vehicle.Decorations.Contains("lights");
            if (hasLightsDecoration)
            {
                var glowSize = vehicle.Width * 1.4;
                var underGlow = scene.Rent<Ellipse>(ScenePool.UnderGlow);
                underGlow.Width = glowSize;
                underGlow.Height = 14;
                underGlow.Fill = GetNeonGlowBrush(vehicle.NeonColor, hasLightsDecoration);
                underGlow.Opacity = vehicle.IsDragged ? 0.95 : 0.85;
                underGlow.RenderTransformOrigin = new Point(0.5, 0.5);
                underGlow.RenderTransform = rotateTransform;
                Canvas.SetLeft(underGlow, vehicle.X - glowSize / 2);
                Canvas.SetTop(underGlow, vehicle.Y + vehicle.Height / 2 - 5);
            }

            // 1.5 Lambalar: farlar, fren, geri vites ve sinyal. Konumlar gerçek görselin
            // kenarlarına göre hesaplanır (görsel fizik kutusundan geniş/uzun çizilir) ve kök, gövde
            // kapsayıcısıyla aynı merkez etrafında döner; böylece ışıklar kaportaya oturur, araçla
            // birlikte eğilir ve süspansiyonla oynar.
            bool isNight = IsNightActive();
            double frontSign = vehicle.FacingLeft ? -1.0 : 1.0;
            double rearSign = -frontSign;
            var lampVisual = GetVisualForVehicle(vehicle);
            double lampArtH, headDx, headDy, tailDx, tailDy;
            if (lampVisual != null && lampVisual.AspectRatio > 0)
            {
                // Lamba yerleri her görsel için ayrı ölçüldü (bkz. VehicleLamps); gövde aynalanırken
                // (MirrorScaleX) lambalar da onunla birlikte kayar.
                double lampArtW = vehicle.Width * 1.8;
                lampArtH = lampArtW / lampVisual.AspectRatio;
                var spec = VehicleLamps.For(vehicle.Type, vehicle.Brand);
                (headDx, headDy) = VehicleLamps.Offset(spec.HeadX, spec.HeadY, lampArtW, lampArtH, vehicle.MirrorScaleX);
                (tailDx, tailDy) = VehicleLamps.Offset(spec.TailX, spec.TailY, lampArtW, lampArtH, vehicle.MirrorScaleX);
            }
            else
            {
                lampArtH = vehicle.Height;
                var (tailFrac, headFrac) = LampHeights(vehicle.Type);
                headDx = frontSign * vehicle.Width / 2 * 0.94;
                tailDx = rearSign * vehicle.Width / 2 * 0.95;
                headDy = lampArtH * (0.5 - headFrac);
                tailDy = lampArtH * (0.5 - tailFrac);
            }
            double lampCenterY = vehicle.Y + vehicle.Height / 2 - lampArtH / 2 + bodyOffsetY;
            // Lamba boyu aracın genişliğine göre: uzun kamyon görseli lambayı şişirmesin.
            double lampScale = Math.Clamp(vehicle.Width * 1.8 / 75.0, 0.7, 1.8);

            double nightK = isNight ? Math.Clamp(GetNightFactor(), 0, 1) : 0;
            // Far seviyesi araçta yumuşakça yanıp söner (bkz. LightRules): gece, far kırpma ya da
            // "Farlar hep açık" ayarı.
            double headK = vehicle.HeadlightIntensity;
            // Köşe rampasında burun yerden kalktıkça yerdeki ışık lekeleri solar.
            double levelK = Math.Clamp(1 - Math.Abs(Math.IEEERemainder(vehicle.WallAngleSmoothed, 360)) / 30.0, 0, 1);
            bool groundLit = vehicle.EdgeSide == 0 && levelK > 0 && !lowEffectsMode;
            double beamLen = 150 * lampScale * LightRules.BeamLength(nightK);
            bool showHead = vehicle.Type != "bike" && headK > 0.02;
            if (showHead)
            {
                // Yere düşen ışık havuzu: farın önünde, aracın bastığı zeminde yumuşak bir leke.
                double poolOpacity = LightRules.GroundPoolOpacity(headK, nightK) * levelK;
                if (groundLit && poolOpacity > 0.02)
                {
                    var pool = scene.Rent<Ellipse>(ScenePool.HeadlightPool);
                    pool.IsHitTestVisible = false;
                    pool.Width = beamLen * 0.95;
                    pool.Height = Math.Max(6, 12 * lampScale);
                    pool.Fill = HeadlightPoolBrush;
                    pool.Opacity = poolOpacity;
                    double poolCenterX = vehicle.X + headDx + frontSign * beamLen * 0.42;
                    Canvas.SetLeft(pool, poolCenterX - pool.Width / 2);
                    Canvas.SetTop(pool, vehicle.Y + vehicle.Height / 2 - pool.Height * 0.55);
                }

                // Işık konisi gövdenin ALTINDA kalır (kaportanın içinden değil farın camından çıkar);
                // farın kendi parıltısı gövdeden sonra, üstte çizilir (bkz. 2.2).
                var headRoot = scene.Rent<Canvas>(ScenePool.HeadlightCone);
                if (headRoot.Children.Count == 0)
                    headRoot.Children.Add(new Polygon { Fill = HeadlightBeamBrushRight, IsHitTestVisible = false });
                var beam = (Polygon)headRoot.Children[0];
                double spread = 34 * lampScale;
                beam.Points = new PointCollection
                {
                    new Point(headDx, headDy - 3 * lampScale),
                    new Point(headDx + frontSign * beamLen, headDy - spread * 0.55),
                    new Point(headDx + frontSign * beamLen, headDy + spread),
                    new Point(headDx, headDy + 3 * lampScale)
                };
                beam.Fill = frontSign > 0 ? HeadlightBeamBrushRight : HeadlightBeamBrushLeft;
                beam.Opacity = Math.Min(1.0, (0.55 + 0.45 * nightK) * headK);
                headRoot.RenderTransformOrigin = new Point(0, 0);
                headRoot.RenderTransform = rotateTransform;
                Canvas.SetLeft(headRoot, vehicle.X);
                Canvas.SetTop(headRoot, lampCenterY);
            }

            // Fren ışığının yere vuran kırmızı yansıması: özellikle karanlıkta frenlediği belli olur.
            double brakeK = Math.Clamp((vehicle.BrakeLevel - 0.4) / 0.6, 0, 1);
            if (groundLit && brakeK > 0.05 && vehicle.Type != "bike")
            {
                var redPool = scene.Rent<Ellipse>(ScenePool.BrakeGlowPool);
                redPool.IsHitTestVisible = false;
                redPool.Width = 70 * lampScale;
                redPool.Height = Math.Max(5, 10 * lampScale);
                redPool.Fill = BrakeGlowPoolBrush;
                redPool.Opacity = brakeK * (0.25 + 0.55 * nightK) * levelK;
                double redCenterX = vehicle.X + tailDx + rearSign * redPool.Width * 0.3;
                Canvas.SetLeft(redPool, redCenterX - redPool.Width / 2);
                Canvas.SetTop(redPool, vehicle.Y + vehicle.Height / 2 - redPool.Height * 0.55);
            }

            // 1.6 Neon Yansımalar (Raycast Glow): LED dekorasyonlu araç geceleyin bir duvara
            // tırmanırken, yakınındaki duvara/zemine hafif renkli bir ışık hüzmesi yansıtır.
            if (!lowEffectsMode && isNight && vehicle.EdgeSide != 0 && vehicle.Decorations.Contains("lights"))
            {
                var reflectColor = (Color)ColorConverter.ConvertFromString(vehicle.NeonColor);
                var reflection = scene.Rent<Ellipse>(ScenePool.Reflection);
                reflection.Width = 60;
                reflection.Height = 18;
                reflection.Fill = new RadialGradientBrush
                {
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(90, reflectColor.R, reflectColor.G, reflectColor.B), 0),
                        new GradientStop(Color.FromArgb(0, reflectColor.R, reflectColor.G, reflectColor.B), 1)
                    }
                };
                reflection.RenderTransform = new RotateTransform(vehicle.EdgeSide == -1 ? 90 : -90);
                double wallX = vehicle.EdgeSide == -1 ? 0 : RenderCanvas.ActualWidth;
                Canvas.SetLeft(reflection, wallX - 30 + (vehicle.EdgeSide == -1 ? 12 : -12));
                Canvas.SetTop(reflection, vehicle.Y - 9);
            }

            // 1.7 Silecekler (Wipers): yağmur yağarken ön camda ileri-geri sallanan basit bir çizgi
            if (!lowEffectsMode && isRaining)
            {
                double wiperAngle = Math.Sin(gameCore.GameTime * 0.25) * 35;
                var wiper = scene.Rent<Line>(ScenePool.Wiper);
                wiper.X1 = 0; wiper.Y1 = 0;
                wiper.X2 = 0; wiper.Y2 = -Math.Min(14, vehicle.Height * 0.4);
                wiper.Stroke = Brushes.Black;
                wiper.StrokeThickness = 1.4;
                wiper.RenderTransformOrigin = new Point(0.5, 1);

                // Açı her karede değiştiği için transform nesnesi de yeniden kullanılır.
                if (wiper.RenderTransform is RotateTransform wiperRotate) wiperRotate.Angle = wiperAngle;
                else wiper.RenderTransform = new RotateTransform(wiperAngle);

                Canvas.SetLeft(wiper, vehicle.X);
                Canvas.SetTop(wiper, vehicle.Y - vehicle.Height * 0.15);
            }

            // 1.8 Zemin Teması Gölgesi (Contact Shadow): araç zeminden ne kadar yükseklerse (zıplama/
            // uçuş modu), gölge o kadar küçülüp saydamlaşır - ekstra bir fizik hesabı olmadan sadece
            // görsel olarak "havada olma" hissini güçlendirir. Yalnızca normal zemin modunda (EdgeSide
            // == 0) çizilir - duvar/tavan tırmanmasında "zemin" kavramı farklı bir eksende olduğundan
            // basit bir alt-gölge o durumlarda anlamsız/yanlış konumlanırdı.
            if (!lowEffectsMode && vehicle.EdgeSide == 0)
            {
                double floorY = multiMonitorMode && monitorFloors.Count > 1 ? FloorYForX(vehicle.X) : RenderCanvas.ActualHeight;
                double heightAboveGround = Math.Max(0, floorY - (vehicle.Y + vehicle.Height / 2.0));
                double shadowScale = Math.Clamp(1.0 - heightAboveGround / 220.0, 0.2, 1.0);
                // Yumuşak kenarlı gölge: ortası koyu, kenara doğru eriyen hazır (önbellekli)
                // gradyan. Süspansiyon çöktükçe gövde yere yaklaşır, gölge de hafifçe koyulaşır.
                double squeeze = Math.Clamp(vehicle.SuspensionOffset / Math.Max(1, vehicle.Height * 0.2), -0.5, 1.0);
                double shadowOpacity = Math.Clamp(0.5 * shadowScale * (1 + 0.2 * squeeze), 0, 0.7);

                var shadow = scene.Rent<Ellipse>(ScenePool.Shadow);
                shadow.Width = Math.Max(8, vehicle.Width * 1.02 * shadowScale);
                shadow.Height = Math.Max(5, vehicle.Height * 0.3 * shadowScale);
                shadow.Fill = SoftShadowBrush;
                shadow.Opacity = shadowOpacity;
                shadow.IsHitTestVisible = false;
                Canvas.SetLeft(shadow, vehicle.X - shadow.Width / 2);
                Canvas.SetTop(shadow, floorY - shadow.Height / 2 - 2);
            }

            // 2. Araç Gövdesi: Gerçek marka görseli varsa onu, yoksa eski gradyan dikdörtgen+emoji çizimini kullan
            // Not: "paint" dekorasyonunun eskiden çizdiği parlak sarı kontur, kullanıcı isteğiyle
            // kaldırıldı - araç etrafında artık hiçbir dekorasyon sarı bir dikdörtgen çizmiyor.
            bool hasPaintDecoration = vehicle.Decorations.Contains("paint");
            var visual = GetVisualForVehicle(vehicle);

            bool drawsArt = visual != null && GetVehicleBitmap(visual.ImagePath) != null;
            // Fizik, ekran kenarlarını çizilen görselin gerçek boyuna göre hesaplasın (bkz. VehicleBounds).
            vehicle.ArtAspectRatio = drawsArt && visual.AspectRatio > 0 ? visual.AspectRatio : 0;
            if (drawsArt)
            {
                DrawVehicleImage(vehicle, visual, rotateTransform, bodyOffsetY, spawnScale, spawnOpacity);
            }
            else
            {
                vehicle.ClearDrawnBody();
                var baseColor = (Color)ColorConverter.ConvertFromString(vehicle.Color);
                var bodyBrush = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(baseColor, 0),
                        new GradientStop(Color.FromRgb((byte)(baseColor.R * 0.55), (byte)(baseColor.G * 0.55), (byte)(baseColor.B * 0.55)), 1)
                    }
                };

                // Doğuş animasyonu bu çizim yolunda gövde ve emoji için ortak bir dönüşüm grubuyla
                // uygulanır (döndürme + doğuş ölçeği aynı merkezden).
                var bodyTransform = new TransformGroup();
                bodyTransform.Children.Add(new ScaleTransform(spawnScale, spawnScale));
                bodyTransform.Children.Add(rotateTransform);

                var rect = scene.Rent<Rectangle>(ScenePool.VehicleRect);
                rect.Width = vehicle.Width;
                rect.Height = vehicle.Height;
                rect.Fill = bodyBrush;
                SetStroke(rect, Colors.Black);
                rect.StrokeThickness = 1.8;
                rect.RadiusX = 4;
                rect.RadiusY = 4;
                rect.Opacity = spawnOpacity;
                rect.RenderTransformOrigin = new Point(0.5, 0.5);
                rect.RenderTransform = bodyTransform;

                Canvas.SetLeft(rect, vehicle.X - vehicle.Width / 2);
                Canvas.SetTop(rect, vehicle.Y - vehicle.Height / 2 + bodyOffsetY);

                // 3. Emoji
                var emoji = scene.Rent<TextBlock>(ScenePool.VehicleEmoji);
                emoji.Text = vehicle.Emoji;
                emoji.FontSize = 18;
                emoji.Foreground = Brushes.Black;
                emoji.TextAlignment = TextAlignment.Center;
                emoji.Width = vehicle.Width;
                emoji.Height = vehicle.Height;
                emoji.VerticalAlignment = VerticalAlignment.Center;
                emoji.HorizontalAlignment = HorizontalAlignment.Center;
                emoji.Opacity = spawnOpacity;
                emoji.RenderTransformOrigin = new Point(0.5, 0.5);
                emoji.RenderTransform = bodyTransform;

                Canvas.SetLeft(emoji, vehicle.X - vehicle.Width / 2);
                Canvas.SetTop(emoji, vehicle.Y - vehicle.Height / 2 + bodyOffsetY);
            }

            // 2.2 Lamba parıltıları: gövdenin ÜSTÜNDE çizilir ki far camı ve stop lambası gerçekten
            // yanıyor görünsün (eskiden gövdenin altında kalıp kaportanın arkasında kayboluyordu).
            bool showBrake = vehicle.BrakeLevel > 0.02 && (brakeK > 0 || vehicle.Type != "bike");
            bool showReverse = vehicle.IsReversing;
            bool showSignal = vehicle.SignalLampOn && vehicle.SignalDirection != 0;
            if (showHead || showBrake || showReverse || showSignal)
            {
                // Lamba kökü ve içindeki ışıklar kareler arasında korunur; hangi lambanın yandığı
                // değiştiğinde yalnızca fazlalık kırpılır (bkz. LampAt/TrimChildren).
                var lampRoot = scene.Rent<Canvas>(ScenePool.SignalLamp);
                lampRoot.IsHitTestVisible = false;
                lampRoot.RenderTransformOrigin = new Point(0, 0);
                lampRoot.RenderTransform = rotateTransform;
                int lampCount = 0;

                // Far: geniş yumuşak hale, sıcak beyaz parıltı, göz alan beyaz çekirdek ve lens yıldızı.
                if (showHead)
                {
                    double bloom = LightRules.LampBloom(headK, nightK);
                    var halo = LampAt(lampRoot, lampCount++);
                    double hs = 30 * lampScale * (0.7 + 0.5 * bloom);
                    halo.Width = hs; halo.Height = hs * 0.75;
                    halo.Fill = HeadlightGlowBrush; halo.Opacity = Math.Min(1.0, 0.25 + 0.6 * bloom);
                    Canvas.SetLeft(halo, headDx - hs / 2);
                    Canvas.SetTop(halo, headDy - hs * 0.375);

                    var core = LampAt(lampRoot, lampCount++);
                    double cs = 8 * lampScale;
                    core.Width = cs; core.Height = cs * 0.75;
                    core.Fill = LampCoreWhiteBrush; core.Opacity = Math.Min(1.0, 0.5 + headK);
                    Canvas.SetLeft(core, headDx - cs / 2);
                    Canvas.SetTop(core, headDy - cs * 0.375);

                    double flare = lowEffectsMode || MotionComfort.Reduced ? 0 : LightRules.FlareScale(headK, LightClockSeconds, vehicle.GetHashCode() & 0xFF);
                    if (flare > 0.02)
                    {
                        var flareH = LampAt(lampRoot, lampCount++);
                        var flareV = LampAt(lampRoot, lampCount++);
                        double fl = 40 * lampScale * flare * (0.7 + 0.3 * bloom);
                        double ft = Math.Max(1.4, 2.4 * lampScale);
                        flareH.Fill = flareV.Fill = LampFlareBrush;
                        flareH.Width = fl; flareH.Height = ft;
                        flareV.Width = ft; flareV.Height = fl * 0.5;
                        flareH.Opacity = flareV.Opacity = 0.9 * flare;
                        Canvas.SetLeft(flareH, headDx - fl / 2);
                        Canvas.SetTop(flareH, headDy - ft / 2);
                        Canvas.SetLeft(flareV, headDx - ft / 2);
                        Canvas.SetTop(flareV, headDy - fl * 0.25);
                    }
                }

                // Fren ya da gece park lambası: yumuşak hale + parlak çekirdek.
                if (showBrake)
                {
                    double k = vehicle.BrakeLevel;
                    var halo = LampAt(lampRoot, lampCount++);
                    double hw = (16 + 16 * brakeK) * lampScale;
                    halo.Width = hw; halo.Height = hw * 0.65;
                    halo.Fill = BrakeLightBrush; halo.Opacity = 0.85 * k;
                    Canvas.SetLeft(halo, tailDx - hw / 2);
                    Canvas.SetTop(halo, tailDy - hw * 0.325);

                    var core = LampAt(lampRoot, lampCount++);
                    double cw = 5 * lampScale;
                    core.Width = cw; core.Height = cw * 1.3;
                    core.Fill = LampCoreRedBrush; core.Opacity = Math.Min(1.0, 0.4 + k);
                    Canvas.SetLeft(core, tailDx - cw / 2);
                    Canvas.SetTop(core, tailDy - cw * 0.65);
                }

                // Geri vites lambası: gerçek araçlardaki gibi beyaz ve arkada.
                if (showReverse)
                {
                    var reverseLight = LampAt(lampRoot, lampCount++);
                    double w = 14 * lampScale;
                    reverseLight.Width = w; reverseLight.Height = w * 0.7;
                    reverseLight.Fill = ReverseLightBrush; reverseLight.Opacity = 0.95;
                    Canvas.SetLeft(reverseLight, tailDx - w / 2);
                    Canvas.SetTop(reverseLight, tailDy + 3 * lampScale - w * 0.35);
                }

                // Dönüş sinyali: yandan bakışta hem ön hem arka flaşör görünür - ikisi birlikte
                // yanıp sönünce manevra niyeti net okunur.
                if (showSignal)
                {
                    for (int end = 0; end < 2; end++)
                    {
                        var signalLamp = LampAt(lampRoot, lampCount++);
                        double w = 16 * lampScale;
                        signalLamp.Width = w; signalLamp.Height = w * 0.7;
                        signalLamp.Fill = SignalLightBrush; signalLamp.Opacity = 0.95;
                        double sx = end == 0 ? tailDx : headDx;
                        double sy = end == 0 ? tailDy : headDy;
                        Canvas.SetLeft(signalLamp, sx - w / 2);
                        Canvas.SetTop(signalLamp, sy - 2.5 * lampScale - w * 0.35);
                    }
                }

                TrimChildren(lampRoot, lampCount);
                Canvas.SetLeft(lampRoot, vehicle.X);
                Canvas.SetTop(lampRoot, lampCenterY);
            }

            // 2.5 "spoiler" dekorasyon rozeti ("sticker" parıltı ikonu kullanıcı isteğiyle kaldırıldı)
            if (vehicle.Decorations.Contains("spoiler"))
            {
                var spoiler = scene.Rent<Rectangle>(ScenePool.Spoiler);
                spoiler.Width = vehicle.Width * 0.5;
                spoiler.Height = 4;
                spoiler.Fill = Brushes.Black;
                spoiler.RenderTransformOrigin = new Point(0.5, 0.5);
                spoiler.RenderTransform = rotateTransform;
                Canvas.SetLeft(spoiler, vehicle.X - vehicle.Width * 0.25);
                Canvas.SetTop(spoiler, vehicle.Y - vehicle.Height / 2 - 6);
            }

            // 3.5 Dorse / Ekipman (Trailer/Equipment Attachment) - gerçek görsel varsa onu kullan
            if (!string.IsNullOrEmpty(vehicle.TrailerType) && Vehicle.TrailerCatalog.TryGetValue(vehicle.TrailerType, out var trailerInfo))
            {
                // Aracın arkasında kalacak yön: gövdeyle AYNI aynalama değerinden (MirrorScaleX, +1 sola
                // bakıyor) türetilir; heading açısından türetmek dönüş anında dorseyi ters tarafa atıyordu.
                double dirSign = vehicle.MirrorScaleX >= 0 ? 1 : -1;
                var trailerVisual = TrailerVisuals.Get(vehicle.TrailerType);
                var towingVisual = GetVisualForVehicle(vehicle);

                if (trailerVisual != null && towingVisual != null && GetVehicleBitmap(trailerVisual.ImagePath) != null
                    && TrailerHitch.TryGetTowPoint(vehicle.Type, vehicle.Brand, out var towPoint)
                    && TrailerHitch.TryGetTrailerPoint(vehicle.TrailerType, out var trailerPoint))
                {
                    // Çekici, DrawVehicleImage'daki gibi Width'in 1.8 katıyla çiziliyor; dorse de aynı
                    // ekran-metre ölçeğinde, kendi gerçek uzunluğuyla (görsel esnetilmeden) çizilir.
                    double towDisplayWidth = vehicle.Width * 1.8;
                    double towDisplayHeight = towDisplayWidth / towingVisual.AspectRatio;
                    double onScreenPxPerMetre = Vehicle.PixelsPerMetre * vehicle.Scale * 1.8;
                    double trailerMetres = Vehicle.TrailerDrawLengthMetres(vehicle.TrailerType, trailerVisual.AspectRatio);
                    double trailerDisplayWidth = !double.IsNaN(trailerMetres)
                        ? trailerMetres * onScreenPxPerMetre
                        : towDisplayHeight * 0.95 * trailerVisual.AspectRatio;
                    double trailerDisplayHeight = trailerDisplayWidth / trailerVisual.AspectRatio;

                    // Aks konumu (çeki tarafı solda): tekerleklerin zemine değdiği yer.
                    double axleX = 0;
                    foreach (var trailerWheel in trailerVisual.Wheels) axleX += trailerWheel.CxFrac;
                    axleX = trailerVisual.Wheels.Length > 0 ? axleX / trailerVisual.Wheels.Length : 0.7;
                    if (trailerVisual.HitchOnRight) axleX = 1 - axleX;

                    // Çekici görselinin merkezi (gövde süspansiyonla oynar, bağlantı da onunla oynar).
                    double towCenterX = vehicle.X;
                    double towCenterY = vehicle.Y + vehicle.Height / 2 - towDisplayHeight / 2 + bodyOffsetY;
                    double groundBelowCenter = towDisplayHeight / 2 - bodyOffsetY;

                    // Beşinci teker / çeki kancası ile şahin / çeki gözü birebir çakışır; dorse bu nokta
                    // etrafında tekerlekleri yere değecek kadar eğilir; bütün düzen gövde açısıyla döner.
                    var place = TrailerHitch.Place(towDisplayWidth, towDisplayHeight, towPoint, groundBelowCenter,
                        trailerDisplayWidth, trailerDisplayHeight, trailerPoint, axleX,
                        vehicle.MirrorScaleX, rotateTransform.Angle);

                    double trailerMirror = vehicle.MirrorScaleX * (trailerVisual.HitchOnRight ? -1 : 1);
                    DrawTrailerImage(vehicle, trailerVisual, towCenterX + place.CenterX, towCenterY + place.CenterY,
                        trailerMirror, place.AngleDegrees, trailerDisplayWidth, trailerDisplayHeight);
                }
                else
                {
                    double trailerWidth = vehicle.Width * 0.9;
                    double trailerHeight = vehicle.Height * 0.75;
                    // Yedek çizim (görsel yüklenemezse): basit kutu, aracın arkasında.
                    double offsetX = dirSign * (vehicle.Width / 2 + trailerWidth / 2 + 3);
                    var trailerRect = scene.Rent<Rectangle>(ScenePool.TrailerRect);
                    trailerRect.Width = trailerWidth;
                    trailerRect.Height = trailerHeight;
                    SetFill(trailerRect, Color.FromRgb(0xfb, 0xca, 0x1f));
                    trailerRect.Stroke = Brushes.Black;
                    trailerRect.StrokeThickness = 2;
                    trailerRect.RadiusX = 2;
                    trailerRect.RadiusY = 2;
                    trailerRect.RenderTransformOrigin = new Point(0.5, 0.5);
                    trailerRect.RenderTransform = rotateTransform;
                    Canvas.SetLeft(trailerRect, vehicle.X + offsetX - trailerWidth / 2);
                    Canvas.SetTop(trailerRect, vehicle.Y - trailerHeight / 2);

                    var trailerEmoji = scene.Rent<TextBlock>(ScenePool.TrailerEmoji);
                    trailerEmoji.Text = trailerInfo.emoji;
                    trailerEmoji.FontSize = 14;
                    trailerEmoji.Width = trailerWidth;
                    trailerEmoji.Height = trailerHeight;
                    trailerEmoji.TextAlignment = TextAlignment.Center;
                    trailerEmoji.VerticalAlignment = VerticalAlignment.Center;
                    trailerEmoji.HorizontalAlignment = HorizontalAlignment.Center;
                    trailerEmoji.RenderTransformOrigin = new Point(0.5, 0.5);
                    trailerEmoji.RenderTransform = rotateTransform;
                    Canvas.SetLeft(trailerEmoji, vehicle.X + offsetX - trailerWidth / 2);
                    Canvas.SetTop(trailerEmoji, vehicle.Y - trailerHeight / 2);
                }
            }

            // 3.6 Detaylı Yıkama: kirlilik arttıkça araç üzerinde belirginleşen çamur lekeleri
            if (dirtEffectEnabled && vehicle.Dirtiness > 0.15)
            {
                double dirtOpacity = Math.Min(0.55, vehicle.Dirtiness * 0.55);
                var mudColor = Color.FromArgb((byte)(dirtOpacity * 255), 90, 65, 40);
                (double ox, double oy, double size)[] spots = { (-0.28, 0.22, 0.22), (0.15, -0.18, 0.16), (0.32, 0.25, 0.18), (-0.1, -0.05, 0.13) };
                foreach (var (ox, oy, size) in spots)
                {
                    var mud = scene.Rent<Ellipse>(ScenePool.MudSplatter);
                    mud.Width = vehicle.Width * size;
                    mud.Height = vehicle.Height * size;
                    SetFill(mud, mudColor);
                    Canvas.SetLeft(mud, vehicle.X + vehicle.Width * ox - mud.Width / 2);
                    Canvas.SetTop(mud, vehicle.Y + vehicle.Height * oy - mud.Height / 2);
                }
            }

            // 3.7 Kaporta Hasar İzleri: can azaldıkça gövdede koyu çizikler belirir. Konumlar araç
            // ömrü boyunca SABİT (kimliğinden türetiliyor) - her karede rastgele seçilseydi izler
            // titrer, hasar yerine parazit gibi görünürdü. Gövdeyle birlikte döner.
            int damageMarks = VehicleDamage.MarkCount(vehicle.MaxHP > 0 ? vehicle.HP / (double)vehicle.MaxHP : 1.0);
            if (!lowEffectsMode && damageMarks > 0)
            {
                int seed = vehicle.GetHashCode();
                for (int i = 0; i < damageMarks; i++)
                {
                    // Deterministik dağılım: aynı araçta aynı iz hep aynı yerde.
                    double fx = ((seed >> (i * 3)) & 7) / 7.0 - 0.5;   // -0.5 .. 0.5
                    double fy = ((seed >> (i * 3 + 9)) & 7) / 7.0 - 0.5;
                    double len = vehicle.Width * (0.16 + (i % 3) * 0.05);
                    double angle = (((seed >> (i * 5)) & 3) - 1.5) * 0.7; // hafif eğik

                    var scratch = scene.Rent<Line>(ScenePool.DamageMark);
                    double cx = vehicle.X + vehicle.Width * fx * 0.6;
                    double cy = vehicle.Y + vehicle.Height * fy * 0.5;
                    scratch.X1 = cx - Math.Cos(angle) * len / 2;
                    scratch.Y1 = cy - Math.Sin(angle) * len / 2;
                    scratch.X2 = cx + Math.Cos(angle) * len / 2;
                    scratch.Y2 = cy + Math.Sin(angle) * len / 2;
                    scratch.StrokeThickness = 1.6;
                    scratch.StrokeStartLineCap = PenLineCap.Round;
                    scratch.StrokeEndLineCap = PenLineCap.Round;
                    scratch.RenderTransformOrigin = new Point(0.5, 0.5);
                    scratch.RenderTransform = rotateTransform;
                    SetStroke(scratch, Color.FromArgb(150, 25, 20, 18));
                }
            }

            // 4. HP Barı - varsayılan olarak gizli, sadece fare aracın üzerine gelince görünür
            // (kullanıcı isteği: sürekli görünen can barı gereksiz görsel gürültü yaratıyordu).
            bool isHoveredForHp = vehicle.HP < vehicle.MaxHP && vehicle.IsPointInside(lastMousePos.X, lastMousePos.Y);
            if (isHoveredForHp)
            {
                var hpBarWidth = vehicle.Width * (double)vehicle.HP / vehicle.MaxHP;
                var hpBar = scene.Rent<Rectangle>(ScenePool.HpBar);
                hpBar.Width = hpBarWidth;
                hpBar.Height = 3.5;
                SetFill(hpBar, vehicle.HP > vehicle.MaxHP * 0.5 ? Colors.LimeGreen : Colors.Red);

                Canvas.SetLeft(hpBar, vehicle.X - vehicle.Width / 2);
                Canvas.SetTop(hpBar, VehicleTopY(vehicle) - 8);
            }

            // Uçuş / Kilit / Sürüş rozetleri (seçim çerçevesi kaldırıldığı için artık her zaman gösterilir)
            if (vehicle.IsFlying || vehicle.IsLocked || vehicle.IsDriven)
            {
                var badge = scene.Rent<TextBlock>(ScenePool.Badge);
                badge.Text = vehicle.IsDriven ? "🎮" : (vehicle.IsFlying ? "🛫" : "🔒");
                badge.FontSize = 14;
                Canvas.SetLeft(badge, vehicle.X + vehicle.Width / 2 + 3);
                Canvas.SetTop(badge, VehicleTopY(vehicle) - 12);
            }

            // Rota çizgilerini çiz
            if (vehicle == selectedVehicle && vehicle.RoutePinVisible && vehicle.CustomPath.Count > 0)
            {
                var routeLine = scene.Rent<Polyline>(ScenePool.RouteLine);
                SetStroke(routeLine, Color.FromArgb(160, 255, 0, 127));
                routeLine.StrokeThickness = 2.0;
                routeLine.StrokeDashArray ??= new DoubleCollection { 5, 4 };

                routeLine.Points.Clear();
                routeLine.Points.Add(new Point(vehicle.X, vehicle.Y));
                foreach (var pt in vehicle.CustomPath)
                {
                    routeLine.Points.Add(pt);
                }

                var targetPt = vehicle.CustomPath.Last();
                var flag = SceneIcons.Apply(scene.Rent<Canvas>(ScenePool.RouteFlag), SceneIcon.Pin, 20);
                flag.Margin = new Thickness(-10, -19, 0, 0);
                Canvas.SetLeft(flag, targetPt.X);
                Canvas.SetTop(flag, targetPt.Y);
            }

            // 5.15 Duygu Durumu Görsel Geri Bildirimi (Emotion Feedback) - her araçta sürekli
            // görünmesi dağınık/rahatsız edici olduğu için artık sadece fare aracın üzerindeyken gösteriliyor.
            {
                double hoverDx = lastMousePos.X - vehicle.X;
                double hoverDy = lastMousePos.Y - vehicle.Y;
                bool isMouseOverVehicle = Math.Sqrt(hoverDx * hoverDx + hoverDy * hoverDy) < Math.Max(vehicle.Width, vehicle.Height) * 0.9;

                // Rozet iki durumda görünür: (a) fare aracın üzerindeyken (eskiden tek yol buydu),
                // (b) durum YENİ DEĞİŞTİYSE kısa bir süre - böylece araç yakıtsız kaldığı ya da
                // ağır hasar aldığı AN fark edilir, ama rozet kalıcı gürültüye dönüşmez (3.4 / A-6).
                var moodIcon = SceneIcons.ForMood(vehicle.CurrentMood);
                bool showFromPulse = vehicle.MoodPulse > 0.01;

                if (moodIcon != null && (isMouseOverVehicle || showFromPulse))
                {
                    var moodTag = SceneIcons.Apply(scene.Rent<Canvas>(ScenePool.MoodTag), moodIcon.Value, 15);
                    // Fareyle bakılırken tam görünür; kendiliğinden çıkan rozet solarak kaybolur.
                    moodTag.Opacity = isMouseOverVehicle ? 1.0 : Math.Clamp(vehicle.MoodPulse * 1.5, 0, 1);
                    Canvas.SetLeft(moodTag, vehicle.X + vehicle.Width / 2 - 4);
                    Canvas.SetTop(moodTag, VehicleTopY(vehicle) - 14);
                }
            }

            // 5.2 Kişiselleştirilmiş Plaka - yalnızca kullanıcı özel bir isim verdiyse gösterilir
            // (varsayılan "CAR"/"TRUCK" gibi tip etiketleri araçların altında görünmesin).
            // Düz metin yerine gerçek bir araç plakası gibi (beyaz zemin, siyah çerçeve, kısa metin) çizilir.
            if (!string.IsNullOrEmpty(vehicle.Name))
            {
                string plateText = vehicle.Name.Length > 10 ? vehicle.Name.Substring(0, 10).ToUpper(Loc.Instance.Culture) : vehicle.Name.ToUpper(Loc.Instance.Culture);
                var plate = scene.Rent<Border>(ScenePool.Plate);
                plate.Background = Brushes.White;
                plate.BorderBrush = Brushes.Black;
                plate.BorderThickness = new Thickness(1.5);
                plate.CornerRadius = new CornerRadius(2);
                plate.Padding = new Thickness(4, 1, 4, 1);

                if (plate.Child is not TextBlock plateTxt)
                {
                    plateTxt = new TextBlock
                    {
                        FontSize = 9,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.Black,
                        FontFamily = new FontFamily("Consolas, Oswald")
                    };
                    plate.Child = plateTxt;
                }
                plateTxt.Text = plateText;

                plate.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(plate, vehicle.X - plate.DesiredSize.Width / 2);
                Canvas.SetTop(plate, vehicle.Y + vehicle.Height / 2 + 4);
            }

            // 5.3 Taşıdığı Kargo Görseli
            if (vehicle.HasCargo)
            {
                var cargoBox = SceneIcons.Apply(scene.Rent<Canvas>(ScenePool.CargoBox), SceneIcon.Cargo, 15);
                Canvas.SetLeft(cargoBox, vehicle.X - 7.5);
                Canvas.SetTop(cargoBox, VehicleTopY(vehicle) - 21);
            }
        }

        private void DrawUIOverlay()
        {
            // İstatistikler (Sol Üst) - ZIndex high
            // Button handler'larda güncelleniyor
        }
    }
}
