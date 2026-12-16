using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AutoMotion.Models;

namespace AutoMotion.Services
{
    /// <summary>Atölyeye gönderilecek bir öğenin bilgileri.</summary>
    public sealed class WorkshopUpload
    {
        /// <summary>Daha önce yüklenmiş öğeyi güncellemek için kimliği; yeni öğe için 0.</summary>
        public ulong ExistingItemId { get; init; }
        public string ContentFolder { get; init; } = "";
        public string PreviewFile { get; init; } = "";
        public string Title { get; init; } = "";
        public string Description { get; init; } = "";
        public string ChangeNote { get; init; } = "";
        public bool MakePublic { get; init; }
    }

    /// <summary>Atölye yüklemesinin sonucu. Error bir çeviri anahtarıdır ("workshop.err.*").</summary>
    public sealed class WorkshopResult
    {
        public bool Success { get; init; }
        public ulong ItemId { get; init; }
        /// <summary>Steam, oyuncunun Atölye yasal sözleşmesini kabul etmesini istiyor: öğe kabul
        /// edilene kadar yalnızca oyuncuya görünür. Sözleşmeyi oyuncu kendisi kabul eder.</summary>
        public bool NeedsLegalAgreement { get; init; }
        public string Error { get; init; } = "";

        public static WorkshopResult Fail(string error, bool needsLegalAgreement = false) =>
            new() { Success = false, Error = error, NeedsLegalAgreement = needsLegalAgreement };
    }

    /// <summary>Atölyeye yükleme yapabilen Steam köprüsü (gerçeği <see cref="SteamworksBridge"/>).</summary>
    public interface IWorkshopPublisher
    {
        void Publish(WorkshopUpload upload, Action<WorkshopResult> done);
    }

    /// <summary>
    /// Steam Atölyesi: abone olunan araç paketlerini bulur ve oyuncunun paketini yükler.
    ///
    /// ŞU AN KAPALI: <see cref="SteamService.AppId"/> hâlâ test uygulaması (480). Gerçek App ID
    /// girilip iş ortağı panelinde Atölye açıldığında ek kod gerekmeden çalışır:
    ///  • Okuma Steam API'si yerine Steam'in sabit klasör düzeniyle yapılır
    ///    (steamapps/common/AutoMotion → steamapps/workshop/content/&lt;AppId&gt;/&lt;öğe&gt;).
    ///    Her öğe klasörü bir araç paketidir; API sürüm farklarından etkilenmez.
    ///  • Yükleme ISteamUGC ile yapılır (CreateItem → SubmitItemUpdate). Sonuç Steam geri çağrısıyla
    ///    gelir; geri çağrılar oyun döngüsündeki RunCallbacks ile işlenir.
    /// </summary>
    public static class WorkshopService
    {
        /// <summary>Steam'in önizleme görseli üst sınırı.</summary>
        public const long MaxPreviewBytes = 1024 * 1024;

        public static bool IsEnabled => SteamService.HasRealAppId;

        /// <summary>Oyun Steam kütüphanesinden çalışıyorsa Atölye içerik klasörü; değilse boş.</summary>
        internal static string ContentRoot(string gameBaseDirectory, uint appId)
        {
            var common = Directory.GetParent(Path.TrimEndingDirectorySeparator(Path.GetFullPath(gameBaseDirectory)));
            if (common == null || !common.Name.Equals("common", StringComparison.OrdinalIgnoreCase) || common.Parent == null) return "";
            return Path.Combine(common.Parent.FullName, "workshop", "content", appId.ToString());
        }

        /// <summary>Abone olunup indirilmiş Atölye öğelerinin klasörleri.</summary>
        public static IEnumerable<string> InstalledItemFolders()
        {
            if (!IsEnabled) return Array.Empty<string>();
            try
            {
                string root = ContentRoot(AppDomain.CurrentDomain.BaseDirectory, SteamService.AppId);
                if (root.Length == 0 || !Directory.Exists(root)) return Array.Empty<string>();
                return Directory.GetDirectories(root).OrderBy(d => d, StringComparer.Ordinal).ToArray();
            }
            catch (Exception)
            {
                return Array.Empty<string>();
            }
        }

        /// <summary>
        /// Kurulu bir paketi Atölyeye yükler (yeni öğe ya da güncelleme). App ID gerçek değilse ya da
        /// Steam yoksa hiçbir şey göndermeden hata döner.
        /// </summary>
        public static void Publish(VehiclePack pack, ulong existingItemId, bool makePublic, string changeNote, Action<WorkshopResult> done)
        {
            done ??= _ => { };
            if (!IsEnabled) { done(WorkshopResult.Fail("workshop.err.no_app_id")); return; }
            if (pack == null) { done(WorkshopResult.Fail("workshop.err.failed")); return; }
            if (SteamService.Bridge is not IWorkshopPublisher publisher || !SteamService.IsAvailable)
            {
                done(WorkshopResult.Fail("workshop.err.no_steam"));
                return;
            }

            string preview = Path.Combine(pack.Folder, pack.ImageFile);
            if (!File.Exists(preview) || new FileInfo(preview).Length > MaxPreviewBytes) preview = "";

            publisher.Publish(new WorkshopUpload
            {
                ExistingItemId = existingItemId,
                ContentFolder = pack.Folder,
                PreviewFile = preview,
                Title = pack.Name,
                Description = pack.Author.Length > 0 ? pack.Name + " - " + pack.Author : pack.Name,
                ChangeNote = changeNote ?? "",
                MakePublic = makePublic
            }, done);
        }
    }
}
