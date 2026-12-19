using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;

namespace AutoMotion.Utilities;

/// <summary>Tek hata kaydı noktası: %AppData%\AutoMotion\error.log. Asla istisna fırlatmaz;
/// eskiden sessizce yutulan hatalar da buraya yazılır, böylece kullanıcıdan gelen log tam olur.</summary>
public static class ErrorLog
{
    // Oyun döngüsü CompositionTarget.Rendering'e bağlı olduğundan saniyede 60-144 kez çalışır.
    // Render yolunda KALICI bir hata oluşursa (ör. bozuk bir özel araç PNG'si) eskiden her karede
    // tam bir yığın izi log dosyasına ekleniyordu: dakikalar içinde yüzlerce MB, saatler içinde
    // dolu bir disk - üstelik kullanıcıya hiçbir uyarı gitmeden. Aşağıdaki üç mekanizma bunu keser:
    // 1) aynı hata imzası için oran sınırlama, 2) log dosyası boyut tavanı + döndürme,
    // 3) hata gerçekten döngüye girerse tek seferlik görünür uyarı (devre kesici).
    private const long MaxLogBytes = 5 * 1024 * 1024;
    private static readonly TimeSpan SameErrorCooldown = TimeSpan.FromSeconds(10);
    private static readonly Dictionary<string, (DateTime lastLogged, int suppressed)> errorRates = new();
    private static readonly object logLock = new();
    private static int errorBurstCount;
    private static DateTime errorBurstWindowStart = DateTime.UtcNow;
    private static bool circuitBreakerTripped;

    public static void Write(Exception ex, string context = null)
    {
        if (ex == null) return;

        try
        {
            string signature = context + "|" + ex.GetType().FullName + "|" + ex.StackTrace?.Split('\n')[0]?.Trim();

            lock (logLock)
            {
                var now = DateTime.UtcNow;

                // --- devre kesici: kısa pencerede çok fazla hata = döngüye girmiş demektir
                if ((now - errorBurstWindowStart) > TimeSpan.FromSeconds(5))
                {
                    errorBurstWindowStart = now;
                    errorBurstCount = 0;
                }
                // Bağlamlı kayıtlar (yakalanıp yutulan hatalar) uygulamayı etkilemediği için devre
                // kesiciyi tetiklemez; yalnızca yakalanmayan hatalar sayılır.
                if (context == null) errorBurstCount++;
                bool shouldWarnUser = errorBurstCount > 40 && !circuitBreakerTripped;
                if (shouldWarnUser) circuitBreakerTripped = true;

                // --- oran sınırlama: aynı hata 10 saniyede bir kez yazılır, arası sayılır
                if (errorRates.TryGetValue(signature, out var state)
                    && (now - state.lastLogged) < SameErrorCooldown)
                {
                    errorRates[signature] = (state.lastLogged, state.suppressed + 1);
                    if (shouldWarnUser) WarnUser(ex);
                    return;
                }

                int suppressed = errorRates.TryGetValue(signature, out var prev) ? prev.suppressed : 0;
                errorRates[signature] = (now, 0);

                WriteLogEntry(ex, suppressed, context);

                if (shouldWarnUser) WarnUser(ex);
            }
        }
        catch
        {
            // Log yazılamıyorsa dahi uygulama çökmemeli
        }
    }

    private static void WriteLogEntry(Exception ex, int suppressedCount, string context)
    {
        string logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMotion");
        Directory.CreateDirectory(logDir);
        string logPath = Path.Combine(logDir, "error.log");

        RotateLogIfTooLarge(logPath);

        string suffix = suppressedCount > 0
            ? $" (önceki {suppressedCount} tekrar bastırıldı)" // loc:ignore - yalnızca error.log içeriği, kullanıcıya gösterilmez
            : "";
        File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]{suffix}{(context == null ? "" : " [" + context + "]")} {ex}\n\n");
    }

    private static void RotateLogIfTooLarge(string logPath)
    {
        try
        {
            var info = new FileInfo(logPath);
            if (!info.Exists || info.Length < MaxLogBytes) return;

            string archived = logPath + ".1";
            if (File.Exists(archived)) File.Delete(archived);
            File.Move(logPath, archived);
        }
        catch { /* döndürme başarısız olsa da yazmayı denemeye devam et */ }
    }

    /// <summary>Hata döngüye girdiğinde kullanıcıya TEK sefer görünür uyarı verir - sessizce donmuş
    /// gibi görünen bir uygulama yerine ne olduğunu ve loga nereden bakacağını söyler.</summary>
    private static void WarnUser(Exception ex)
    {
        try
        {
            string logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMotion");

            Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                // Loc, OnStartup'ın en başında yükleniyor; bu uyarı yalnızca TEKRARLAYAN hatada
                // çıktığından o noktada çeviriler her zaman hazır.
                MessageBox.Show(
                    AutoMotion.Services.Loc.T("dlg.repeated_error_body",
                        ex.GetType().Name, ex.Message, Path.Combine(logDir, "error.log")),
                    AutoMotion.Services.Loc.T("dlg.repeated_error_title"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }));
        }
        catch { }
    }
}
