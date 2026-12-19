using AutoMotion.Utilities;
using System;
using System.Collections.Generic;
using Steamworks;

namespace AutoMotion.Services
{
    /// <summary>
    /// <see cref="ISteamBridge"/>'in gerçek Steamworks uygulaması. Steamworks.NET'e dokunan TEK
    /// dosya burasıdır - oyunun geri kalanı yalnızca arayüzü görür.
    ///
    /// Tüm çağrılar try/catch ile korunur: Steam istemcisi oyun çalışırken kapatılabilir ve o andan
    /// sonra API çağrıları hata verebilir. Böyle bir durumda oyun çökmez, yalnızca Steam
    /// özellikleri sessizce devre dışı kalır.
    /// </summary>
    public sealed class SteamworksBridge : ISteamBridge, IWorkshopPublisher
    {
        private bool _initialized;

        private SteamworksBridge() { }

        /// <summary>
        /// Steam'i başlatmayı dener; başarısızsa null döner (çağıran taraf boş köprüye düşer).
        ///
        /// SteamAPI.Init() şu durumlarda false döner ve bu DURUMLARIN HEPSİ NORMALDİR:
        ///  • Steam istemcisi çalışmıyor
        ///  • Kullanıcı bu oyuna sahip değil
        ///  • steam_appid.txt yok ve oyun Steam üzerinden başlatılmadı
        /// </summary>
        public static ISteamBridge TryCreate()
        {
            try
            {
                // App ID alınmadıysa Steam'e hiç bağlanılmaz.
                if (!SteamService.HasRealAppId) return null;
                if (!SteamAPI.Init()) return null;

                var bridge = new SteamworksBridge { _initialized = true };

                // Sunucudan bu oyuncunun mevcut başarım/istatistik durumunu iste - başarım
                // açmadan önce yerel önbelleğin dolu olması gerekir.
                try { SteamUserStats.RequestCurrentStats(); } catch (Exception caught) { ErrorLog.Write(caught, "SteamworksBridge"); }

                return bridge;
            }
            catch (DllNotFoundException)
            {
                // steam_api64.dll çıktı klasöründe yok - geliştirme ortamında beklenen durum.
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Steam başlatılamadı: " + ex.Message);
                return null;
            }
        }

        public bool IsAvailable => _initialized;

        public string PlayerName
        {
            get
            {
                try { return _initialized ? SteamFriends.GetPersonaName() : ""; }
                catch { return ""; }
            }
        }

        /// <summary>Başarımı açar ve HEMEN sunucuya işler (StoreStats). Zaten açık bir başarımı
        /// tekrar açmak zararsızdır - Steam bunu yok sayar.</summary>
        public void UnlockAchievement(string achievementId)
        {
            if (!_initialized) return;

            try
            {
                string name = SteamService.ToSteamAchievementName(achievementId);
                if (string.IsNullOrEmpty(name)) return;

                SteamUserStats.SetAchievement(name);
                SteamUserStats.StoreStats();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Başarım gönderilemedi: " + ex.Message);
            }
        }

        /// <summary>İstatistik değerini günceller. StoreStats burada ÇAĞRILMAZ: istatistikler sık
        /// güncelleniyor ve her seferinde sunucuya yazmak gereksiz ağ trafiği olurdu; başarım
        /// açıldığında ya da oyun kapanırken (Shutdown) topluca işlenir.</summary>
        public void SetStat(string statName, int value)
        {
            if (!_initialized) return;
            try { SteamUserStats.SetStat(statName, value); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("İstatistik yazılamadı: " + ex.Message); }
        }

        public void SetRichPresence(string key, string value)
        {
            if (!_initialized) return;
            try { SteamFriends.SetRichPresence(key, value); }
            catch (Exception caught) { ErrorLog.Write(caught, "SteamworksBridge"); /* Rich Presence kritik değil */ }
        }

        public void RunCallbacks()
        {
            if (!_initialized) return;
            try { SteamAPI.RunCallbacks(); }
            catch (Exception caught) { ErrorLog.Write(caught, "SteamworksBridge"); /* istemci kapanmış olabilir */ }
        }

        // Geri çağrı nesneleri alan olarak tutulur: yerel değişken olsalar çöp toplayıcı sonuç
        // gelmeden onları silebilir ve yükleme sonucu hiç bildirilmezdi.
        private CallResult<CreateItemResult_t> _createItemCall;
        private CallResult<SubmitItemUpdateResult_t> _submitItemCall;

        /// <summary>Atölye yüklemesi (bkz. WorkshopService). Yeni öğede önce CreateItem, ardından
        /// içerik/başlık/önizleme ayarlanıp SubmitItemUpdate gönderilir.</summary>
        public void Publish(WorkshopUpload upload, Action<WorkshopResult> done)
        {
            if (!_initialized) { done(WorkshopResult.Fail("workshop.err.no_steam")); return; }
            try
            {
                var appId = new AppId_t(SteamService.AppId);
                if (upload.ExistingItemId != 0)
                {
                    SubmitItem(appId, new PublishedFileId_t(upload.ExistingItemId), upload, false, done);
                    return;
                }

                _createItemCall = CallResult<CreateItemResult_t>.Create((result, ioFailure) =>
                {
                    if (ioFailure || result.m_eResult != EResult.k_EResultOK)
                    {
                        done(WorkshopResult.Fail("workshop.err.failed", result.m_bUserNeedsToAcceptWorkshopLegalAgreement));
                        return;
                    }
                    SubmitItem(appId, result.m_nPublishedFileId, upload, result.m_bUserNeedsToAcceptWorkshopLegalAgreement, done);
                });
                _createItemCall.Set(SteamUGC.CreateItem(appId, EWorkshopFileType.k_EWorkshopFileTypeCommunity));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Atölye öğesi oluşturulamadı: " + ex.Message);
                done(WorkshopResult.Fail("workshop.err.failed"));
            }
        }

        private void SubmitItem(AppId_t appId, PublishedFileId_t itemId, WorkshopUpload upload, bool needsAgreement, Action<WorkshopResult> done)
        {
            try
            {
                var handle = SteamUGC.StartItemUpdate(appId, itemId);
                SteamUGC.SetItemTitle(handle, upload.Title);
                SteamUGC.SetItemDescription(handle, upload.Description);
                SteamUGC.SetItemContent(handle, upload.ContentFolder);
                if (!string.IsNullOrEmpty(upload.PreviewFile)) SteamUGC.SetItemPreview(handle, upload.PreviewFile);
                SteamUGC.SetItemVisibility(handle, upload.MakePublic
                    ? ERemoteStoragePublishedFileVisibility.k_ERemoteStoragePublishedFileVisibilityPublic
                    : ERemoteStoragePublishedFileVisibility.k_ERemoteStoragePublishedFileVisibilityPrivate);

                _submitItemCall = CallResult<SubmitItemUpdateResult_t>.Create((result, ioFailure) =>
                {
                    bool agreement = needsAgreement || result.m_bUserNeedsToAcceptWorkshopLegalAgreement;
                    if (ioFailure || result.m_eResult != EResult.k_EResultOK)
                        done(WorkshopResult.Fail("workshop.err.failed", agreement));
                    else
                        done(new WorkshopResult { Success = true, ItemId = itemId.m_PublishedFileId, NeedsLegalAgreement = agreement });
                });
                _submitItemCall.Set(SteamUGC.SubmitItemUpdate(handle, upload.ChangeNote));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Atölye güncellemesi gönderilemedi: " + ex.Message);
                done(WorkshopResult.Fail("workshop.err.failed", needsAgreement));
            }
        }

        public void Shutdown()
        {
            if (!_initialized) return;
            _initialized = false;

            try { SteamUserStats.StoreStats(); } catch (Exception caught) { ErrorLog.Write(caught, "SteamworksBridge"); }
            try { SteamAPI.Shutdown(); } catch (Exception caught) { ErrorLog.Write(caught, "SteamworksBridge"); }
        }
    }
}
