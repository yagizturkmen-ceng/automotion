using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace AutoMotion.Models
{
    /// <summary>Düzenleyicide seçilen tekerlek: görsele göre oransal merkez, yarıçap ve yatay basıklık.</summary>
    public sealed record WheelDraft(double X, double Y, double R, double ScaleX = 1.0);

    /// <summary>Araç paketi düzenleyicisinin topladığı bilgiler (bkz. docs/arac-paketi.md).</summary>
    public sealed class VehiclePackDraft
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Author { get; set; } = "";
        public string Version { get; set; } = "1.0";
        public string Type { get; set; } = "car";
        public string BodyImagePath { get; set; } = "";
        public string ForegroundPath { get; set; } = "";
        /// <summary>Boş değilse her tekerleğe aynı görsel kopyalanır (body_w0, body_w1...).</summary>
        public string WheelImagePath { get; set; } = "";
        public List<WheelDraft> Wheels { get; } = new();
        public double LengthMetres { get; set; } = double.NaN;
        public double HeightMetres { get; set; } = double.NaN;
    }

    /// <summary>
    /// Taslağı pack.json + PNG dosyalarından oluşan bir paket klasörüne ya da .zip'e yazar.
    /// Sonuç her zaman <see cref="VehiclePack.TryLoad"/> ile doğrulanır; geçersizse hiçbir şey bırakılmaz.
    /// </summary>
    public static class VehiclePackBuilder
    {
        public const string BodyFile = "body.png";
        public const string ForegroundFile = "body_fg.png";

        /// <summary>Addan paket kimliği önerir: küçük harf, Türkçe harfler sadeleşir, diğerleri tire olur.</summary>
        public static string SuggestId(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in (name ?? "").Trim().ToLower(new CultureInfo("tr-TR")))
            {
                char m = c switch { 'ç' => 'c', 'ğ' => 'g', 'ı' => 'i', 'ö' => 'o', 'ş' => 's', 'ü' => 'u', 'â' => 'a', 'î' => 'i', 'û' => 'u', _ => c };
                if (m is >= 'a' and <= 'z' or >= '0' and <= '9') sb.Append(m);
                else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
            }
            string id = sb.ToString().Trim('-');
            if (id.Length > 40) id = id[..40].TrimEnd('-');
            return id.Length >= 2 ? id : "arac-" + id;
        }

        /// <summary>Taslağı boş ya da var olmayan <paramref name="folder"/> içine yazar.</summary>
        public static bool TryWriteFolder(VehiclePackDraft draft, string folder, out VehiclePack pack, out string error)
        {
            pack = null;
            error = "pack.err.image";
            bool created = !Directory.Exists(folder);
            try
            {
                if (!created && Directory.EnumerateFileSystemEntries(folder).Any()) { error = "pack.err.manifest"; return false; }
                if (!IsPng(draft.BodyImagePath)
                    || (draft.ForegroundPath.Length > 0 && !IsPng(draft.ForegroundPath))
                    || (draft.WheelImagePath.Length > 0 && !IsPng(draft.WheelImagePath)))
                    return false;

                Directory.CreateDirectory(folder);
                File.Copy(draft.BodyImagePath, Path.Combine(folder, BodyFile));
                if (draft.ForegroundPath.Length > 0) File.Copy(draft.ForegroundPath, Path.Combine(folder, ForegroundFile));
                string[] wheelFiles = draft.WheelImagePath.Length > 0
                    ? VehicleVisual.WheelImagesFor(BodyFile, draft.Wheels.Count)
                    : Array.Empty<string>();
                foreach (var wf in wheelFiles) File.Copy(draft.WheelImagePath, Path.Combine(folder, wf));

                File.WriteAllText(Path.Combine(folder, VehiclePack.ManifestFileName), ManifestJson(draft, wheelFiles), new UTF8Encoding(false));

                if (VehiclePack.TryLoad(folder, out pack, out error)) return true;
            }
            catch (Exception)
            {
                pack = null;
            }
            Cleanup(folder, created);
            return false;
        }

        /// <summary>Taslağı paylaşılabilir bir .zip olarak yazar (içinde kimlik adlı tek klasör).</summary>
        public static bool TryWriteZip(VehiclePackDraft draft, string zipPath, out string error)
        {
            string temp = Path.Combine(Path.GetTempPath(), "am-pack-" + Guid.NewGuid().ToString("N"));
            try
            {
                string folder = Path.Combine(temp, string.IsNullOrWhiteSpace(draft.Id) ? "pack" : draft.Id);
                if (!TryWriteFolder(draft, folder, out _, out error)) return false;
                if (File.Exists(zipPath)) File.Delete(zipPath);
                ZipFile.CreateFromDirectory(folder, zipPath, CompressionLevel.Optimal, includeBaseDirectory: true);
                return true;
            }
            catch (Exception)
            {
                error = "pack.err.zip";
                return false;
            }
            finally
            {
                Cleanup(temp, true);
            }
        }

        /// <summary>Biçime uygun, girintili pack.json metni.</summary>
        public static string ManifestJson(VehiclePackDraft draft, IReadOnlyList<string> wheelFiles)
        {
            using var ms = new MemoryStream();
            using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            {
                w.WriteStartObject();
                w.WriteNumber("format", VehiclePack.CurrentFormat);
                w.WriteString("id", draft.Id.Trim());
                w.WriteString("name", draft.Name.Trim());
                if (draft.Author.Trim().Length > 0) w.WriteString("author", draft.Author.Trim());
                if (draft.Version.Trim().Length > 0) w.WriteString("version", draft.Version.Trim());
                w.WriteString("type", draft.Type);
                w.WriteString("image", BodyFile);
                if (draft.ForegroundPath.Length > 0) w.WriteString("foreground", ForegroundFile);
                w.WriteStartArray("wheels");
                for (int i = 0; i < draft.Wheels.Count; i++)
                {
                    var wh = draft.Wheels[i];
                    w.WriteStartObject();
                    w.WriteNumber("x", Math.Round(wh.X, 4));
                    w.WriteNumber("y", Math.Round(wh.Y, 4));
                    w.WriteNumber("r", Math.Round(wh.R, 4));
                    w.WriteNumber("scaleX", Math.Round(wh.ScaleX, 3));
                    if (i < wheelFiles.Count) w.WriteString("image", wheelFiles[i]);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                if (!double.IsNaN(draft.LengthMetres) && !double.IsNaN(draft.HeightMetres))
                {
                    w.WriteNumber("lengthMetres", Math.Round(draft.LengthMetres, 2));
                    w.WriteNumber("heightMetres", Math.Round(draft.HeightMetres, 2));
                }
                w.WriteEndObject();
            }
            return Encoding.UTF8.GetString(ms.ToArray());
        }

        private static bool IsPng(string path) =>
            !string.IsNullOrEmpty(path) && File.Exists(path)
            && new FileInfo(path).Length <= VehiclePack.MaxImageBytes
            && VehiclePack.TryReadPngSize(path, out int w, out int h)
            && w > 0 && h > 0 && w <= VehiclePack.MaxImageSide && h <= VehiclePack.MaxImageSide;

        private static void Cleanup(string folder, bool delete)
        {
            if (!delete) return;
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
