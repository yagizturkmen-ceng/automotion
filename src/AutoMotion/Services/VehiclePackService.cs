using AutoMotion.Utilities;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using AutoMotion.Models;

namespace AutoMotion.Services
{
    /// <summary>
    /// Araç paketlerinin diskteki yeri, açılışta yüklenmesi ve oyuncunun seçtiği paketin kurulması.
    ///
    /// Paketler iki yerden gelir: <c>%AppData%\AutoMotion\VehiclePacks\&lt;id&gt;</c> (oyuncunun elle
    /// eklediği) ve gerçek App ID girildikten sonra Steam Atölyesi abonelikleri (bkz.
    /// <see cref="WorkshopService.InstalledItemFolders"/>). Aynı kimlik iki yerde varsa yerel olan
    /// kazanır: oyuncu kendi düzenlediği sürümü görmeli.
    ///
    /// Paket araçları kayıt dosyasında "pack_&lt;id&gt;" markasıyla saklanır; paket silinirse araç
    /// görselini kaybedip türünün yerleşik çizimine düşer, oyun bozulmaz.
    /// </summary>
    public static class VehiclePackService
    {
        private static readonly List<VehiclePack> _loaded = new();
        private static readonly List<string> _errors = new();

        public static string UserPacksFolder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMotion", "VehiclePacks");

        public static IReadOnlyList<VehiclePack> Loaded => _loaded;

        /// <summary>Son yüklemede açılamayan klasörler ("klasör: hata anahtarı"), tanılama için.</summary>
        public static IReadOnlyList<string> LoadErrors => _errors;

        /// <summary>Kurulu tüm paketleri okuyup kataloğa ekler. Kayıt yüklenmeden ÖNCE çağrılmalı.</summary>
        public static void LoadInstalled()
        {
            try
            {
                var folders = new List<string>();
                if (Directory.Exists(UserPacksFolder))
                    folders.AddRange(Directory.GetDirectories(UserPacksFolder).Where(d => !Path.GetFileName(d).StartsWith('.')).OrderBy(d => d, StringComparer.OrdinalIgnoreCase));
                folders.AddRange(WorkshopService.InstalledItemFolders());
                LoadFolders(folders);
            }
            catch (Exception ex)
            {
                // Paketler isteğe bağlı içerik: okunamamaları oyunun açılmasını asla engellememeli.
                _errors.Add(ex.Message);
            }
        }

        /// <summary>Verilen paket klasörlerini sırayla yükler; aynı kimliğin ilki kalır.</summary>
        internal static IReadOnlyList<VehiclePack> LoadFolders(IEnumerable<string> folders)
        {
            _loaded.Clear();
            _errors.Clear();
            var seen = new HashSet<string>();
            foreach (var folder in folders)
            {
                if (!VehiclePack.TryLoad(folder, out var pack, out string error))
                {
                    _errors.Add(folder + ": " + error);
                    continue;
                }
                if (!seen.Add(pack.Id)) continue;
                VehicleVisuals.RegisterPack(pack);
                _loaded.Add(pack);
            }
            return _loaded;
        }

        /// <summary>
        /// Oyuncunun seçtiği paketi (pack.json dosyası, paket klasörü ya da .zip) doğrular ve yerel
        /// paket klasörüne kopyalar. Aynı kimlikte paket varsa güncellenir. Yalnızca bildirimin
        /// adını verdiği dosyalar kopyalanır; klasördeki diğer her şey geride kalır.
        /// </summary>
        public static bool TryInstall(string source, out VehiclePack pack, out string error) =>
            TryInstall(source, UserPacksFolder, out pack, out error);

        internal static bool TryInstall(string source, string packsRoot, out VehiclePack pack, out string error)
        {
            pack = null;
            error = "pack.err.manifest";
            string tempDir = null;
            try
            {
                string folder;
                if (Directory.Exists(source)) folder = source;
                else if (source.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    tempDir = Path.Combine(Path.GetTempPath(), "AutoMotion-pack-" + Guid.NewGuid().ToString("N"));
                    if (!TryExtractZip(source, tempDir, out error)) return false;
                    folder = tempDir;
                }
                else folder = Path.GetDirectoryName(Path.GetFullPath(source));

                if (!VehiclePack.TryLoad(folder, out var candidate, out error)) return false;

                Directory.CreateDirectory(packsRoot);
                string dest = Path.Combine(Path.GetFullPath(packsRoot), candidate.Id);
                if (!string.Equals(Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar), dest, StringComparison.OrdinalIgnoreCase))
                {
                    string staging = Path.Combine(packsRoot, "." + candidate.Id + ".tmp");
                    if (Directory.Exists(staging)) Directory.Delete(staging, true);
                    Directory.CreateDirectory(staging);
                    foreach (var file in candidate.Files().Distinct(StringComparer.OrdinalIgnoreCase))
                        File.Copy(Path.Combine(candidate.Folder, file), Path.Combine(staging, file));
                    if (Directory.Exists(dest)) Directory.Delete(dest, true);
                    Directory.Move(staging, dest);
                }

                error = "pack.err.manifest";
                if (!VehiclePack.TryLoad(dest, out var installed, out error)) return false;
                VehicleVisuals.RegisterPack(installed);
                _loaded.RemoveAll(p => p.Id == installed.Id);
                _loaded.Add(installed);
                pack = installed;
                return true;
            }
            catch (Exception)
            {
                pack = null;
                if (string.IsNullOrEmpty(error)) error = "pack.err.manifest";
                return false;
            }
            finally
            {
                if (tempDir != null)
                {
                    try { Directory.Delete(tempDir, true); } catch (Exception caught) { ErrorLog.Write(caught, "VehiclePackService"); /* geçici klasör; kalırsa zararsız */ }
                }
            }
        }

        /// <summary>
        /// Zip'ten yalnızca pack.json'un bulunduğu klasördeki düz .png/.json dosyalarını çıkarır.
        /// Alt klasör ve yol içeren girişler hiç yazılmaz: "../" ile klasör dışına yazma olamaz.
        /// </summary>
        internal static bool TryExtractZip(string zipPath, string targetDir, out string error)
        {
            error = "pack.err.zip";
            using var zip = ZipFile.OpenRead(zipPath);
            if (zip.Entries.Count > 200) return false;

            var manifest = zip.Entries
                .Where(e => e.Name.Equals(VehiclePack.ManifestFileName, StringComparison.OrdinalIgnoreCase))
                .OrderBy(e => e.FullName.Length)
                .FirstOrDefault();
            if (manifest == null) { error = "pack.err.manifest"; return false; }

            string prefix = manifest.FullName.Substring(0, manifest.FullName.Length - manifest.Name.Length);
            Directory.CreateDirectory(targetDir);
            foreach (var entry in zip.Entries)
            {
                if (!entry.FullName.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string name = entry.FullName.Substring(prefix.Length);
                if (name.Length == 0 || name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || name.StartsWith('.')) continue;
                bool wanted = name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                              || name.Equals(VehiclePack.ManifestFileName, StringComparison.OrdinalIgnoreCase);
                if (!wanted) continue;
                if (entry.Length > VehiclePack.MaxImageBytes) return false;
                entry.ExtractToFile(Path.Combine(targetDir, name), true);
            }
            error = "";
            return true;
        }
    }
}
