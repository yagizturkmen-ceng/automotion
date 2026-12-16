using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using AutoMotion.Models;

namespace AutoMotion.Services
{
    /// <summary>
    /// Eklenti klasöründeki DLL'lerden dış eklentileri yükler. Eklenti arayüzü <see cref="Expansion"/>
    /// sınıfıdır: DLL içindeki, parametresiz public kurucusu olan ve Expansion'dan türeyen her
    /// public sınıf bir eklenti sayılır. Bozuk DLL ya da hata fırlatan kurucu yüklemeyi durdurmaz,
    /// yalnızca <see cref="PluginLoadResult.Errors"/> listesine yazılır.
    /// </summary>
    public static class PluginLoader
    {
        /// <summary>%AppData%\AutoMotion\Plugins</summary>
        public static string DefaultFolder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMotion", "Plugins");

        public static IReadOnlyList<string> FindDlls(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return Array.Empty<string>();
            return Directory.GetFiles(folder, "*.dll", SearchOption.TopDirectoryOnly)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>Kullanıcı onayı bu parmak izine bağlanır: dosya değişirse yeniden sorulur.</summary>
        public static string Fingerprint(string path)
        {
            using var stream = File.OpenRead(path);
            string hash = Convert.ToHexString(SHA256.HashData(stream));
            return Path.GetFileName(path) + "|" + hash;
        }

        /// <summary>Henüz onaylanmamış (yeni ya da değişmiş) DLL'ler. Okunamayan dosya da onaysız sayılır.</summary>
        public static List<string> Unapproved(IEnumerable<string> dlls, ICollection<string> approved)
        {
            var result = new List<string>();
            foreach (var path in dlls)
            {
                string fp;
                try { fp = Fingerprint(path); } catch { fp = null; }
                if (fp == null || approved == null || !approved.Contains(fp)) result.Add(path);
            }
            return result;
        }

        public static PluginLoadResult Load(IEnumerable<string> dlls)
        {
            var result = new PluginLoadResult();
            foreach (var path in dlls)
            {
                string file = Path.GetFileName(path);
                Type[] types;
                try
                {
                    var assembly = Assembly.LoadFrom(path);
                    try { types = assembly.GetExportedTypes(); }
                    catch (ReflectionTypeLoadException rtle) { types = rtle.Types.Where(t => t != null).ToArray(); }
                }
                catch (Exception ex)
                {
                    result.Errors.Add($"{file}: {ex.Message}");
                    continue;
                }

                foreach (var type in types)
                {
                    if (type.IsAbstract || !typeof(Expansion).IsAssignableFrom(type)) continue;
                    if (type.GetConstructor(Type.EmptyTypes) == null) continue;
                    try
                    {
                        if (Activator.CreateInstance(type) is Expansion expansion)
                            result.Loaded.Add(expansion);
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add($"{file}: {type.Name}: {(ex.InnerException ?? ex).Message}");
                    }
                }
            }
            return result;
        }
    }

    public sealed class PluginLoadResult
    {
        public List<Expansion> Loaded { get; } = new();
        public List<string> Errors { get; } = new();
    }
}
