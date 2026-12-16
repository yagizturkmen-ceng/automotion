using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion
{
    // Masaüstü şakaları: araç ara sıra ekrana küçük bir not ya da seçilen klasörden bir görsel
    // taşıyıp bırakır. Yalnız kendi penceresinde çizer; kullanıcının dosyalarına yazmaz.
    public partial class MainWindow
    {
        private bool desktopPranksEnabled;
        private string desktopPranksFolder = "";
        private DateTime nextDesktopPrankUtc = DateTime.MaxValue;
        private bool desktopPrankActive;

        /// <summary>UpdatePetContext'ten (~1.5 sn'de bir) çağrılır: zamanı gelince bir şaka başlatır.</summary>
        private void UpdateDesktopPranks()
        {
            if (!desktopPranksEnabled || desktopPrankActive || RenderCanvas.ActualWidth <= 0) return;
            var now = DateTime.UtcNow;
            if (now < nextDesktopPrankUtc) return;
            ScheduleNextDesktopPrank();
            RunDesktopPrank();
        }

        private void ScheduleNextDesktopPrank()
        {
            nextDesktopPrankUtc = DateTime.UtcNow + DesktopPrankRules.NextDelay(Random.Shared.NextDouble());
        }

        private void RunDesktopPrank()
        {
            var note = BuildPrankItem();
            note.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var car = new Image { Source = GetVehicleBitmap("/Assets/Vehicles/car/car_sedan.png"), Height = 46, Stretch = Stretch.Uniform };
            var carrier = new StackPanel { IsHitTestVisible = false };
            carrier.Children.Add(note);
            carrier.Children.Add(car);
            carrier.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            double floor = monitorFloors.Count > 0 ? monitorFloors[0].FloorY : RenderCanvas.ActualHeight;
            double width = carrier.DesiredSize.Width;
            Canvas.SetTop(carrier, floor - carrier.DesiredSize.Height - 2);
            Panel.SetZIndex(carrier, 8990);
            RenderCanvas.Children.Add(carrier);
            desktopPrankActive = true;

            // Görsel sola bakıyor: araç sağdan girer, bırakma noktasında durmadan notu düşürür, soldan çıkar.
            double from = RenderCanvas.ActualWidth + 20;
            double drop = DesktopPrankRules.DropX(RenderCanvas.ActualWidth, width, Random.Shared.NextDouble());
            var toDrop = new DoubleAnimation(from, drop, TimeSpan.FromSeconds(Math.Clamp((from - drop) / 240.0, 2, 10)));
            toDrop.Completed += (_, _) =>
            {
                carrier.Children.Remove(note);
                double noteTop = floor - note.DesiredSize.Height - 2;
                Canvas.SetLeft(note, drop + (width - note.DesiredSize.Width) / 2);
                Canvas.SetTop(note, noteTop);
                note.IsHitTestVisible = false;
                Panel.SetZIndex(note, 8980);
                RenderCanvas.Children.Add(note);
                note.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(noteTop - car.ActualHeight, noteTop, TimeSpan.FromMilliseconds(350))
                {
                    EasingFunction = new BounceEase { Bounces = 2, Bounciness = 3 }
                });
                LeaveNoteForAWhile(note);

                double exitTo = -width - 20;
                var leave = new DoubleAnimation(drop, exitTo, TimeSpan.FromSeconds(Math.Clamp((drop - exitTo) / 260.0, 2, 10)));
                leave.Completed += (_, _) => { RenderCanvas.Children.Remove(carrier); desktopPrankActive = false; };
                carrier.BeginAnimation(Canvas.LeftProperty, leave);
            };
            carrier.BeginAnimation(Canvas.LeftProperty, toDrop);
        }

        private void LeaveNoteForAWhile(FrameworkElement note)
        {
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(1)) { BeginTime = DesktopPrankRules.NoteLifetime };
            fade.Completed += (_, _) => RenderCanvas.Children.Remove(note);
            note.BeginAnimation(OpacityProperty, fade);
        }

        /// <summary>Klasörde görsel varsa yarı yarıya görsel, yoksa yerleşik notlardan biri.</summary>
        private FrameworkElement BuildPrankItem()
        {
            var images = DesktopPrankRules.FindImages(desktopPranksFolder);
            if (images.Count > 0 && Random.Shared.NextDouble() < 0.5)
            {
                var bitmap = LoadPrankImage(images[Random.Shared.Next(images.Count)]);
                if (bitmap != null)
                {
                    return new Border
                    {
                        Background = Brushes.White,
                        BorderBrush = Brushes.Black,
                        BorderThickness = new Thickness(2),
                        Padding = new Thickness(4),
                        Margin = new Thickness(0, 0, 0, 2),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        RenderTransform = new RotateTransform(Random.Shared.Next(-6, 7)),
                        RenderTransformOrigin = new Point(0.5, 0.5),
                        Child = new Image { Source = bitmap, MaxWidth = 140, MaxHeight = 110, Stretch = Stretch.Uniform }
                    };
                }
            }

            int index = Random.Shared.Next(1, DesktopPrankRules.BuiltInNoteCount + 1);
            return new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(255, 236, 120)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(160, 130, 30)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 0, 2),
                Width = 150,
                HorizontalAlignment = HorizontalAlignment.Center,
                RenderTransform = new RotateTransform(Random.Shared.Next(-6, 7)),
                RenderTransformOrigin = new Point(0.5, 0.5),
                Child = new TextBlock { Text = Loc.T($"prank.note.{index}"), TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = Brushes.Black }
            };
        }

        /// <summary>Görseli yalnız okur, belleğe alır ve dosyayı hemen bırakır (OnLoad).</summary>
        private static BitmapImage LoadPrankImage(string path)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bmp.DecodePixelWidth = 180;
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void DesktopPranksCheckBox_Click(object sender, RoutedEventArgs e)
        {
            SetDesktopPranks(DesktopPranksCheckBox.IsChecked == true);
            settings.Current.DesktopPranks = desktopPranksEnabled;
            settings.Save();
            PlayUiClick();
            ShowToast(Loc.T(desktopPranksEnabled ? "msg.masaustu_sakalari_acildi" : "msg.masaustu_sakalari_kapandi"));
        }

        private void DesktopPranksFolderBtn_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("ui.saka_klasoru_sec") };
            if (!string.IsNullOrWhiteSpace(desktopPranksFolder)) dialog.InitialDirectory = desktopPranksFolder;
            if (dialog.ShowDialog(this) != true) return;
            desktopPranksFolder = dialog.FolderName;
            settings.Current.DesktopPranksFolder = desktopPranksFolder;
            settings.Save();
            PlayUiClick();
            ShowToast(Loc.T("msg.saka_klasoru", desktopPranksFolder, DesktopPrankRules.FindImages(desktopPranksFolder).Count));
        }

        private void SetDesktopPranks(bool enabled)
        {
            desktopPranksEnabled = enabled;
            if (enabled) ScheduleNextDesktopPrank();
            else nextDesktopPrankUtc = DateTime.MaxValue;
        }

        /// <summary>Kayıtlı ayarlardan masaüstü şakası tercihlerini uygular (varsayılan kapalı).</summary>
        private void ApplyDesktopPrankPreferences(AppSettings prefs)
        {
            desktopPranksFolder = prefs.DesktopPranksFolder ?? "";
            SetDesktopPranks(prefs.DesktopPranks);
            if (DesktopPranksCheckBox != null) DesktopPranksCheckBox.IsChecked = desktopPranksEnabled;
        }
    }
}
