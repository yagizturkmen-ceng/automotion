using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AutoMotion.Models
{
    /// <summary>
    /// Oyuncuların paylaştığı araç paketi: tek klasörde bir <c>pack.json</c> bildirimi ve onun
    /// adını verdiği PNG görseller. Aynı klasör hem yerel paket klasörüne kopyalanır hem de Steam
    /// Atölyesi'ne öğe içeriği olarak yüklenir (bkz. docs/arac-paketi.md).
    ///
    /// Bu sınıf yalnızca okur ve doğrular; hiçbir şey kaydetmez. Paket dışarıdan geldiği için her
    /// alan sıkı denetlenir: dosya adları klasörün dışına çıkamaz, sayılar makul aralıkta olmalı.
    /// Hata metni bir çeviri anahtarıdır ("pack.err.*"), arayüz onu Loc.T ile gösterir.
    /// </summary>
    public sealed class VehiclePack
    {
        public const string ManifestFileName = "pack.json";
        public const int CurrentFormat = 1;
        public const string BrandPrefix = "pack_";
        public const long MaxImageBytes = 4 * 1024 * 1024;
        public const int MaxImageSide = 4096;

        /// <summary>Paketle gelebilecek araç türleri: yerleşik görsel çizim yolu olanlar.</summary>
        public static readonly string[] SupportedTypes = { "car", "truck", "bus", "motorcycle", "tractor" };

        private static readonly Regex IdPattern = new("^[a-z0-9][a-z0-9-]{1,39}$");

        public string Folder { get; private init; } = "";
        public string Id { get; private init; } = "";
        public string Name { get; private init; } = "";
        public string Author { get; private init; } = "";
        public string Version { get; private init; } = "";
        public string Type { get; private init; } = "";
        public string ImageFile { get; private init; } = "";
        public string ForegroundFile { get; private init; } = "";
        public WheelSpec[] Wheels { get; private init; } = Array.Empty<WheelSpec>();
        public string[] WheelFiles { get; private init; } = Array.Empty<string>();
        public double AspectRatio { get; private init; }
        /// <summary>Gerçek uzunluk/yükseklik (metre); verilmediyse NaN ve araç tür boyutunda çizilir.</summary>
        public double LengthMetres { get; private init; } = double.NaN;
        public double HeightMetres { get; private init; } = double.NaN;

        /// <summary>Kayıt dosyalarında saklanan marka anahtarı.</summary>
        public string BrandKey => BrandPrefix + Id;

        /// <summary>Paketin kendi klasöründeki tüm dosyalar (bildirim dahil), kopyalama için.</summary>
        public IEnumerable<string> Files()
        {
            yield return ManifestFileName;
            yield return ImageFile;
            if (ForegroundFile.Length > 0) yield return ForegroundFile;
            foreach (var w in WheelFiles) yield return w;
        }

        public VehicleVisual ToVisual() => new()
        {
            Type = Type,
            Brand = BrandKey,
            Label = Name,
            ImagePath = Path.Combine(Folder, ImageFile),
            AspectRatio = AspectRatio,
            Wheels = Wheels,
            WheelImages = WheelFiles.Select(f => Path.Combine(Folder, f)).ToArray(),
            ForegroundImage = ForegroundFile.Length > 0 ? Path.Combine(Folder, ForegroundFile) : ""
        };

        /// <summary>Klasördeki paketi okur. Başarısızsa <paramref name="error"/> bir çeviri anahtarıdır.</summary>
        public static bool TryLoad(string folder, out VehiclePack pack, out string error)
        {
            pack = null;
            error = "pack.err.manifest";
            try
            {
                folder = Path.GetFullPath(folder);
                string manifest = Path.Combine(folder, ManifestFileName);
                if (!File.Exists(manifest) || new FileInfo(manifest).Length > 64 * 1024) return false;

                using var doc = JsonDocument.Parse(File.ReadAllText(manifest));
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) return false;

                error = "pack.err.format";
                if (!root.TryGetProperty("format", out var fmt) || !fmt.TryGetInt32(out int format) || format < 1 || format > CurrentFormat)
                    return false;

                error = "pack.err.id";
                string id = Str(root, "id");
                if (!IdPattern.IsMatch(id)) return false;

                error = "pack.err.name";
                string name = Str(root, "name").Trim();
                if (name.Length == 0 || name.Length > 40) return false;

                error = "pack.err.type";
                string type = Str(root, "type");
                if (!SupportedTypes.Contains(type)) return false;

                error = "pack.err.image";
                string image = Str(root, "image");
                if (!IsSafePng(folder, image, out int width, out int height)) return false;
                string fg = Str(root, "foreground");
                if (fg.Length > 0 && !IsSafePng(folder, fg, out _, out _)) return false;

                error = "pack.err.wheels";
                if (!root.TryGetProperty("wheels", out var wheelsEl) || wheelsEl.ValueKind != JsonValueKind.Array) return false;
                var wheels = new List<WheelSpec>();
                var wheelFiles = new List<string>();
                foreach (var w in wheelsEl.EnumerateArray())
                {
                    if (w.ValueKind != JsonValueKind.Object) return false;
                    double x = Num(w, "x"), y = Num(w, "y"), r = Num(w, "r"), sx = Num(w, "scaleX", 1.0);
                    if (!(x >= 0 && x <= 1 && y >= 0 && y <= 1 && r > 0 && r <= 0.5 && sx >= 0.3 && sx <= 1.5)) return false;
                    wheels.Add(new WheelSpec(x, y, r, sx));
                    string wf = Str(w, "image");
                    if (wf.Length > 0)
                    {
                        if (!IsSafePng(folder, wf, out _, out _)) return false;
                        wheelFiles.Add(wf);
                    }
                }
                // Tekerlek görselleri ya hepsinde ya hiçbirinde: sıra Wheels ile birebir eşleşmeli.
                if (wheels.Count < 1 || wheels.Count > 6 || (wheelFiles.Count != 0 && wheelFiles.Count != wheels.Count)) return false;

                error = "pack.err.size";
                double length = Num(root, "lengthMetres", double.NaN), heightM = Num(root, "heightMetres", double.NaN);
                if (double.IsNaN(length) != double.IsNaN(heightM)) return false;
                if (!double.IsNaN(length) && !(length >= 0.5 && length <= 30 && heightM >= 0.3 && heightM <= 6)) return false;

                pack = new VehiclePack
                {
                    Folder = folder,
                    Id = id,
                    Name = name,
                    Author = Str(root, "author").Trim(),
                    Version = Str(root, "version").Trim(),
                    Type = type,
                    ImageFile = image,
                    ForegroundFile = fg,
                    Wheels = wheels.ToArray(),
                    WheelFiles = wheelFiles.ToArray(),
                    AspectRatio = (double)width / height,
                    LengthMetres = length,
                    HeightMetres = heightM
                };
                error = "";
                return true;
            }
            catch (Exception)
            {
                // Bozuk JSON, okunamayan dosya vb.: son ayarlanan hata anahtarı kalır.
                pack = null;
                return false;
            }
        }

        /// <summary>Dosya adı klasörün içinde, düz bir PNG adı ve görsel boyutu sınırlar içinde mi?</summary>
        internal static bool IsSafePng(string folder, string fileName, out int width, out int height)
        {
            width = height = 0;
            if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 64) return false;
            if (fileName != Path.GetFileName(fileName) || fileName.StartsWith('.')) return false;
            if (!fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return false;
            if (fileName.Equals(ManifestFileName, StringComparison.OrdinalIgnoreCase)) return false;

            string path = Path.Combine(folder, fileName);
            if (!File.Exists(path)) return false;
            var info = new FileInfo(path);
            if (info.Length > MaxImageBytes) return false;
            if (!TryReadPngSize(path, out width, out height)) return false;
            return width > 0 && height > 0 && width <= MaxImageSide && height <= MaxImageSide;
        }

        /// <summary>PNG başlığındaki (IHDR) genişlik ve yüksekliği WPF'ye gerek kalmadan okur.</summary>
        internal static bool TryReadPngSize(string path, out int width, out int height)
        {
            width = height = 0;
            byte[] head = new byte[24];
            using (var fs = File.OpenRead(path))
            {
                if (fs.Read(head, 0, head.Length) != head.Length) return false;
            }
            byte[] signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            if (!head.Take(8).SequenceEqual(signature)) return false;
            if (head[12] != (byte)'I' || head[13] != (byte)'H' || head[14] != (byte)'D' || head[15] != (byte)'R') return false;
            width = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
            height = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
            return true;
        }

        private static string Str(JsonElement el, string name) =>
            el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

        private static double Num(JsonElement el, string name, double fallback = double.NaN) =>
            el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out double d) ? d : fallback;
    }
}
