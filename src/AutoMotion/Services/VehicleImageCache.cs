using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media.Imaging;

namespace AutoMotion.Services
{
    /// <summary>Araç görsellerini bir kez yükleyip saklar; yüklenemeyen yolu bir daha denemez.
    /// Eskiden MainWindow içindeydi; ayrı sınıf olunca test edilebilir ve başka pencerelerden kullanılabilir.</summary>
    public sealed class VehicleImageCache
    {
        private readonly Dictionary<string, BitmapImage> cache = new();
        private readonly HashSet<string> failed = new();

        /// <summary>
        /// Görseli yükler; başarısız olursa (eksik dosya, bozuk kaynak vb.) uygulamayı
        /// çökertmek yerine null döner ve aynı yolu bir daha denemez (fallback çizime düşülür).
        /// </summary>
        public BitmapImage Get(string imagePath)
        {
            if (cache.TryGetValue(imagePath, out var cached))
                return cached;
            if (failed.Contains(imagePath))
                return null;

            try
            {
                // Mutlak dosya yolu (kullanıcının kendi eklediği araç görseli, ör. "C:\...") olduğu
                // gibi kullanılır; proje içi göreli yol ("/Assets/Vehicles/...") ise artık gömülü
                // WPF Resource DEĞİL - exe'nin yanına kopyalanan gerçek bir Content dosyası (bkz.
                // AutoMotion.csproj). Bu sayede kullanıcı PNG'yi Photoshop'ta güncelleyip uygulamayı
                // yeniden başlattığında, tam bir yeniden derleme gerekmeden en güncel görsel yüklenir.
                string fullPath = System.IO.Path.IsPathFullyQualified(imagePath)
                    ? imagePath
                    : System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, imagePath.TrimStart('/', '\\').Replace('/', System.IO.Path.DirectorySeparatorChar));

                if (!System.IO.File.Exists(fullPath))
                    throw new System.IO.FileNotFoundException("Araç görseli bulunamadı: " + fullPath);

                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(fullPath, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();

                bmp.Freeze();
                cache[imagePath] = bmp;
                return bmp;
            }
            catch (Exception ex)
            {
                failed.Add(imagePath);
                try
                {
                    string logDir = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMotion");
                    System.IO.Directory.CreateDirectory(logDir);
                    System.IO.File.AppendAllText(System.IO.Path.Combine(logDir, "error.log"),
                        $"[{DateTime.Now}] Görsel yüklenemedi: {imagePath}\n{ex}\n\n");
                }
                catch { }
                return null;
            }
        }

        /// <summary>Bir klasörün altındaki görselleri unutur (ör. araç paketinin yeni sürümü kurulunca).</summary>
        public void InvalidateFolder(string folder)
        {
            foreach (var key in cache.Keys.Where(k => k.StartsWith(folder, StringComparison.OrdinalIgnoreCase)).ToList())
                cache.Remove(key);
            failed.RemoveWhere(k => k.StartsWith(folder, StringComparison.OrdinalIgnoreCase));
        }
    }
}
