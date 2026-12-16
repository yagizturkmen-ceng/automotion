using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using AutoMotion.Models;
using AutoMotion.Services;
using Microsoft.Win32;

namespace AutoMotion.Views
{
    /// <summary>
    /// Araç paketi düzenleyicisi: gövde, ön parça ve tekerlek görseli seçilir, tekerlekler önizlemede
    /// tıklanarak yerleştirilir; sonuç .zip olarak kaydedilir ya da doğrudan oyuna kurulur.
    /// Biçim ve doğrulama <see cref="VehiclePackBuilder"/> / <see cref="VehiclePack"/> içinde.
    /// </summary>
    public partial class VehiclePackEditorWindow : Window
    {
        private readonly VehiclePackDraft draft = new();
        private double aspect = 2.5;

        /// <summary>Paket oyuna kurulunca çağrılır (araç ekrana çıkarılsın diye).</summary>
        public event Action<VehiclePack> PackInstalled;

        public VehiclePackEditorWindow()
        {
            InitializeComponent();
            UpdateWheels();
        }

        private void NameBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (IdBox.Text.Trim().Length == 0 && NameBox.Text.Trim().Length > 0)
                IdBox.Text = VehiclePackBuilder.SuggestId(NameBox.Text);
        }

        private string PickPng()
        {
            var dialog = new OpenFileDialog { Filter = Loc.T("dlg.image_files_filter") + "|*.png" };
            if (dialog.ShowDialog(this) != true) return null;
            if (!VehiclePack.TryReadPngSize(dialog.FileName, out int w, out int h) || w <= 0 || h <= 0
                || w > VehiclePack.MaxImageSide || h > VehiclePack.MaxImageSide
                || new FileInfo(dialog.FileName).Length > VehiclePack.MaxImageBytes)
            {
                StatusTxt.Text = Loc.T("pack.err.image");
                return null;
            }
            return dialog.FileName;
        }

        private static BitmapImage Load(string path)
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        private void PickBody_Click(object sender, RoutedEventArgs e)
        {
            string path = PickPng();
            if (path == null) return;
            VehiclePack.TryReadPngSize(path, out int w, out int h);
            aspect = (double)w / h;
            draft.BodyImagePath = path;
            BodyTxt.Text = System.IO.Path.GetFileName(path);
            BodyImage.Source = Load(path);
            LayoutPreview();
        }

        private void PickForeground_Click(object sender, RoutedEventArgs e)
        {
            string path = PickPng();
            if (path == null) return;
            draft.ForegroundPath = path;
            ForegroundTxt.Text = System.IO.Path.GetFileName(path);
            ForegroundImage.Source = Load(path);
        }

        private void ClearForeground_Click(object sender, RoutedEventArgs e)
        {
            draft.ForegroundPath = "";
            ForegroundTxt.Text = "-";
            ForegroundImage.Source = null;
        }

        private void PickWheel_Click(object sender, RoutedEventArgs e)
        {
            string path = PickPng();
            if (path == null) return;
            draft.WheelImagePath = path;
            WheelTxt.Text = System.IO.Path.GetFileName(path);
            UpdateWheels();
        }

        private void ClearWheel_Click(object sender, RoutedEventArgs e)
        {
            draft.WheelImagePath = "";
            WheelTxt.Text = "-";
            UpdateWheels();
        }

        private void PreviewHost_SizeChanged(object sender, SizeChangedEventArgs e) => LayoutPreview();

        /// <summary>Önizlemeyi görselin en-boy oranıyla alana sığdırır.</summary>
        private void LayoutPreview()
        {
            double maxW = Math.Max(50, PreviewHost.ActualWidth - 20), maxH = Math.Max(50, PreviewHost.ActualHeight - 20);
            double w = maxW, h = w / aspect;
            if (h > maxH) { h = maxH; w = h * aspect; }
            PreviewGrid.Width = w;
            PreviewGrid.Height = h;
            UpdateWheels();
        }

        /// <summary>Yarıçap ve basıklık aynı araçtaki bütün tekerleklere ortaktır.</summary>
        private void WheelShape_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsLoaded) return;
            for (int i = 0; i < draft.Wheels.Count; i++)
                draft.Wheels[i] = draft.Wheels[i] with { R = RadiusSlider.Value, ScaleX = SquashSlider.Value };
            UpdateWheels();
        }

        private void WheelCanvas_LeftDown(object sender, MouseButtonEventArgs e)
        {
            if (draft.BodyImagePath.Length == 0 || draft.Wheels.Count >= 6 || WheelCanvas.ActualWidth <= 0) return;
            var p = e.GetPosition(WheelCanvas);
            draft.Wheels.Add(new WheelDraft(p.X / WheelCanvas.ActualWidth, p.Y / WheelCanvas.ActualHeight, RadiusSlider.Value, SquashSlider.Value));
            draft.Wheels.Sort((a, b) => a.X.CompareTo(b.X));
            UpdateWheels();
        }

        private void WheelCanvas_RightDown(object sender, MouseButtonEventArgs e)
        {
            if (draft.Wheels.Count == 0 || WheelCanvas.ActualWidth <= 0) return;
            var p = e.GetPosition(WheelCanvas);
            double x = p.X / WheelCanvas.ActualWidth, y = p.Y / WheelCanvas.ActualHeight;
            var nearest = draft.Wheels.OrderBy(w => Math.Pow(w.X - x, 2) + Math.Pow(w.Y - y, 2)).First();
            draft.Wheels.Remove(nearest);
            UpdateWheels();
        }

        /// <summary>Tekerlekleri önizlemeye çizer: yarıçap görsel yüksekliğine göre, basıklık yatayda.</summary>
        private void UpdateWheels()
        {
            WheelCanvas.Children.Clear();
            double cw = PreviewGrid.Width, ch = PreviewGrid.Height;
            ImageSource wheelImg = draft.WheelImagePath.Length > 0 ? Load(draft.WheelImagePath) : null;
            if (!double.IsNaN(cw) && !double.IsNaN(ch))
            {
                foreach (var w in draft.Wheels)
                {
                    double ry = w.R * ch, rx = ry * w.ScaleX;
                    FrameworkElement mark = wheelImg != null
                        ? new Image { Source = wheelImg, Stretch = Stretch.Fill, Opacity = 0.85 }
                        : new Ellipse { Stroke = Brushes.Gold, StrokeThickness = 2, Fill = new SolidColorBrush(Color.FromArgb(60, 255, 215, 0)) };
                    mark.Width = rx * 2;
                    mark.Height = ry * 2;
                    mark.IsHitTestVisible = false;
                    Canvas.SetLeft(mark, w.X * cw - rx);
                    Canvas.SetTop(mark, w.Y * ch - ry);
                    WheelCanvas.Children.Add(mark);
                }
            }
            WheelCountTxt.Text = Loc.T("packed.wheel_count", draft.Wheels.Count);
        }

        private bool Collect()
        {
            draft.Name = NameBox.Text;
            if (IdBox.Text.Trim().Length == 0 && NameBox.Text.Trim().Length > 0) IdBox.Text = VehiclePackBuilder.SuggestId(NameBox.Text);
            draft.Id = IdBox.Text.Trim();
            draft.Author = AuthorBox.Text;
            draft.Version = VersionBox.Text;
            draft.Type = (TypeBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "car";
            draft.LengthMetres = ParseMetres(LengthBox.Text);
            draft.HeightMetres = ParseMetres(HeightBox.Text);
            if (double.IsNaN(draft.LengthMetres) != double.IsNaN(draft.HeightMetres))
            {
                StatusTxt.Text = Loc.T("pack.err.size");
                return false;
            }
            return true;
        }

        private static double ParseMetres(string text)
        {
            text = (text ?? "").Trim().Replace(',', '.');
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : double.NaN;
        }

        private void SaveZip_Click(object sender, RoutedEventArgs e)
        {
            if (!Collect()) return;
            var dialog = new SaveFileDialog
            {
                Filter = Loc.T("dlg.vehicle_pack_filter") + "|*.zip",
                FileName = (draft.Id.Length > 0 ? draft.Id : "pack") + ".zip"
            };
            if (dialog.ShowDialog(this) != true) return;
            StatusTxt.Text = VehiclePackBuilder.TryWriteZip(draft, dialog.FileName, out string error)
                ? Loc.T("packed.saved", dialog.FileName)
                : Loc.T("msg.vehicle_pack_failed", Loc.T(error));
        }

        private void Install_Click(object sender, RoutedEventArgs e)
        {
            if (!Collect()) return;
            string temp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "am-pack-" + Guid.NewGuid().ToString("N"));
            try
            {
                string folder = System.IO.Path.Combine(temp, draft.Id.Length > 0 ? draft.Id : "pack");
                if (!VehiclePackBuilder.TryWriteFolder(draft, folder, out _, out string error)
                    || !VehiclePackService.TryInstall(System.IO.Path.Combine(folder, VehiclePack.ManifestFileName), out var pack, out error))
                {
                    StatusTxt.Text = Loc.T("msg.vehicle_pack_failed", Loc.T(error));
                    return;
                }
                StatusTxt.Text = Loc.T("msg.vehicle_pack_added", pack.Name);
                PackInstalled?.Invoke(pack);
            }
            finally
            {
                try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }
}
