using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using AutoMotion.Views;

namespace AutoMotion;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    public App()
    {
        // Beklenmeyen bir hata (ör. bir görselin yüklenememesi) artık tüm uygulamayı
        // kapatmasın; hatayı bir log dosyasına yazıp kullanıcı deneyimini sürdürelim.
        // Ancak "sessizce yut" değil: tekrarlayan hatalar oran sınırlanır, log döndürülür ve
        // hata bir döngüye girerse kullanıcıya görünür bir uyarı çıkar (bkz. LogError/TripCircuitBreaker).
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
    }

    // ------------------------------------------------------------------ tek örnek (single instance)

    private const string SingleInstanceMutexName = @"Local\AutoMotion.SingleInstance.Mutex";
    private const string ActivateExistingEventName = @"Local\AutoMotion.SingleInstance.Activate";

    private Mutex singleInstanceMutex;
    private EventWaitHandle activateEvent;

    /// <summary>
    /// App.xaml'deki StartupUri kaldırıldı - artık başlangıçta doğrudan MainWindow yerine önce
    /// logo + sonsuzluk sembolü dolum animasyonlu bir açılış ekranı (SplashWindow) gösterilir.
    /// Animasyon bitince asıl MainWindow oluşturulup gösterilir ve splash kapatılır - araya her
    /// zaman en az bir pencere açıkken geçildiği için (splash açıkken MainWindow henüz yok, ama
    /// MainWindow gösterildikten SONRA splash kapanıyor) varsayılan ShutdownMode.OnLastWindowClose
    /// erken bir kapanmayı tetiklemez.
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var cliCommands = Models.CliCommands.Parse(e.Args);

        if (!ClaimSingleInstance())
        {
            // Zaten çalışan bir örnek var. Komut verildiyse onu çalışan örneğe ilet (pencereyi
            // öne getirmeden, betikler odağı çalmasın); yoksa çalışan örneği öne getir. İki
            // durumda da bu örnek sessizce çıkar.
            if (cliCommands.Count == 0 || !SendCommandsToExistingInstance(e.Args))
                SignalExistingInstance();
            Shutdown();
            return;
        }

        // Dil, HERHANGİ bir pencere oluşturulmadan önce yüklenmeli: açılış ekranı da çeviri
        // bağlamaları kullanıyor ve bağlamalar ilk okundukları anda sözlüğü hazır bulmalı.
        Services.Loc.Initialize(MainWindow_LanguagePreference());

        // Steam: başarısızlık NORMAL bir durumdur (istemci kapalı, oyun Steam dışından açıldı,
        // native DLL yok). Böyle bir durumda boş köprüye düşülür ve oyun birebir aynı çalışır.
        Services.SteamService.Initialize();

        // Araç paketleri kayıt yüklenmeden önce kataloğa girmeli; yoksa kayıttaki paket araçları
        // ilk karede görselsiz açılırdı. Hata olursa sessizce atlanır (bkz. VehiclePackService).
        Services.VehiclePackService.LoadInstalled();

        var splash = new SplashWindow();
        splash.LoadingCompleted += (s, args) =>
        {
            // Ana pencere kurulurken atılan istisna genel işleyicide yutuluyordu: açılış ekranı
            // "Hazır" yazısıyla sonsuza dek açık kalıyor, tek örnek kilidi de tutulduğu için uygulama
            // süreç öldürülmeden bir daha başlatılamıyordu.
            try
            {
                var main = new MainWindow();
                MainWindow = main;
                main.Show();
                if (cliCommands.Count > 0) main.RunCliCommands(cliCommands);
            }
            catch (Exception ex)
            {
                LogError(ex);
                System.Windows.MessageBox.Show(ex.Message, "AutoMotion", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(-1);
            }
            finally
            {
                splash.Close();
            }
        };
        splash.Show();
    }

    /// <summary>Kaydedilmiş dil tercihi (yoksa null - o durumda işletim sisteminin dili kullanılır).</summary>
    private static string MainWindow_LanguagePreference() => AutoMotion.MainWindow.LoadLanguagePreference();

    /// <summary>
    /// Tek örnek kilidini almaya çalışır. Kilit alınabildiyse (ilk örnek) true döner ve ikinci bir
    /// örneğin "beni öne getir" sinyalini dinleyen arka plan iş parçacığı başlatılır.
    ///
    /// Eskiden burada Process.GetProcessesByName(...).Kill() ile diğer AutoMotion süreçleri ZORLA
    /// öldürülüyordu. Bu bir geliştirme kolaylığı hack'iydi (eski exe dosyayı kilitleyip yeni
    /// derlemenin üzerine yazılmasını engelliyordu) ve üretime kalmıştı. Üç ciddi sorunu vardı:
    /// (a) Kill() kaydetmeden öldürdüğü için çalışan örneğin ilerlemesi kayboluyordu - üstelik o an
    /// bir otomatik kayıt yazılıyorsa kayıt dosyası da yarım kalıp bozuluyordu;
    /// (b) kullanıcının makinesindeki "AutoMotion" adlı BAŞKA bir süreci de öldürebiliyordu;
    /// (c) oyunu yeniden başlatan/doğrulayan bir başlatıcıda iki süreç kısa süre örtüştüğünde
    /// yenisi eskisini infaz ediyordu. Artık kimse öldürülmüyor.
    /// </summary>
    private bool ClaimSingleInstance()
    {
        try
        {
            singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out bool createdNew);
            if (!createdNew)
            {
                singleInstanceMutex.Dispose();
                singleInstanceMutex = null;
                return false;
            }

            activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateExistingEventName);
            var listener = new Thread(ActivationListenerLoop)
            {
                IsBackground = true,
                Name = "AutoMotion.SingleInstanceListener"
            };
            listener.Start();
            new Thread(CommandListenerLoop) { IsBackground = true, Name = "AutoMotion.CommandListener" }.Start();
            return true;
        }
        catch (Exception ex)
        {
            // Tek örnek kontrolü kritik değil - başarısız olursa uygulama yine de açılmalı.
            LogError(ex);
            return true;
        }
    }

    private void ActivationListenerLoop()
    {
        while (true)
        {
            try
            {
                activateEvent.WaitOne();
                Dispatcher.BeginInvoke(new Action(ActivateMainWindow));
            }
            catch
            {
                return; // kapanış sırasında handle atıldıysa iş parçacığı sonlanır
            }
        }
    }

    private void ActivateMainWindow()
    {
        var window = MainWindow;
        if (window == null) return;

        try
        {
            if (window.WindowState == WindowState.Minimized)
                window.WindowState = WindowState.Normal;

            window.Show();
            window.Activate();
        }
        catch { /* pencere kapanıyor olabilir */ }
    }

    // ------------------------------------------------------------------ komut satırı kanalı

    /// <summary>Kanal adı oturuma özeldir; aynı makinedeki başka bir kullanıcı oturumuna komut gitmez.</summary>
    private static string CommandPipeName => $"AutoMotion.Commands.{Process.GetCurrentProcess().SessionId}";
    private const int MaxCommandBytes = 4096;

    /// <summary>İkinci örneğin argümanlarını satır satır alıp ana pencerede uygular.</summary>
    private void CommandListenerLoop()
    {
        int failures = 0;
        while (failures < 5)
        {
            try
            {
                using var server = new NamedPipeServerStream(CommandPipeName, PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly);
                server.WaitForConnection();
                var buffer = new byte[MaxCommandBytes];
                int total = 0, read;
                while (total < buffer.Length && (read = server.Read(buffer, total, buffer.Length - total)) > 0)
                    total += read;

                var args = Encoding.UTF8.GetString(buffer, 0, total).Split('\n', StringSplitOptions.RemoveEmptyEntries);
                var commands = Models.CliCommands.Parse(args);
                failures = 0;
                if (commands.Count > 0)
                    Dispatcher.BeginInvoke(new Action(() => (MainWindow as AutoMotion.MainWindow)?.RunCliCommands(commands)));
            }
            catch (Exception ex)
            {
                if (Dispatcher.HasShutdownStarted) return;
                LogError(ex);
                failures++; // kanal açılamıyorsa birkaç denemeden sonra vazgeç; uygulama yine çalışır
                Thread.Sleep(500);
            }
        }
    }

    private static bool SendCommandsToExistingInstance(string[] args)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", CommandPipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(2000);
            var bytes = Encoding.UTF8.GetBytes(string.Join("\n", args));
            client.Write(bytes, 0, Math.Min(bytes.Length, MaxCommandBytes));
            client.Flush();
            return true;
        }
        catch
        {
            return false; // çalışan örnek kapanıyor ya da eski bir sürüm: öne getirmeyle yetin
        }
    }

    private static void SignalExistingInstance()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(ActivateExistingEventName, out var handle))
            {
                using (handle) handle.Set();
            }
        }
        catch { /* mevcut örnek kapanıyor olabilir - yeni örnek yine de sessizce çıkmalı */ }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Steam kapanışta bekleyen istatistikleri sunucuya işler (bkz. SteamworksBridge.Shutdown).
        Services.SteamService.Shutdown();

        try
        {
            activateEvent?.Dispose();
            singleInstanceMutex?.ReleaseMutex();
            singleInstanceMutex?.Dispose();
        }
        catch { }

        base.OnExit(e);
    }

    // ------------------------------------------------------------------ hata yönetimi

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogError(e.Exception);
        e.Handled = true;
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex) LogError(ex);
    }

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

    private static void LogError(Exception ex)
    {
        if (ex == null) return;

        try
        {
            string signature = ex.GetType().FullName + "|" + ex.StackTrace?.Split('\n')[0]?.Trim();

            lock (logLock)
            {
                var now = DateTime.UtcNow;

                // --- devre kesici: kısa pencerede çok fazla hata = döngüye girmiş demektir
                if ((now - errorBurstWindowStart) > TimeSpan.FromSeconds(5))
                {
                    errorBurstWindowStart = now;
                    errorBurstCount = 0;
                }
                errorBurstCount++;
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

                WriteLogEntry(ex, suppressed);

                if (shouldWarnUser) WarnUser(ex);
            }
        }
        catch
        {
            // Log yazılamıyorsa dahi uygulama çökmemeli
        }
    }

    private static void WriteLogEntry(Exception ex, int suppressedCount)
    {
        string logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMotion");
        Directory.CreateDirectory(logDir);
        string logPath = Path.Combine(logDir, "error.log");

        RotateLogIfTooLarge(logPath);

        string suffix = suppressedCount > 0
            ? $" (önceki {suppressedCount} tekrar bastırıldı)" // loc:ignore - yalnızca error.log içeriği, kullanıcıya gösterilmez
            : "";
        File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]{suffix} {ex}\n\n");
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

            Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                // Loc, OnStartup'ın en başında yükleniyor; bu uyarı yalnızca TEKRARLAYAN hatada
                // çıktığından o noktada çeviriler her zaman hazır.
                MessageBox.Show(
                    Services.Loc.T("dlg.repeated_error_body",
                        ex.GetType().Name, ex.Message, Path.Combine(logDir, "error.log")),
                    Services.Loc.T("dlg.repeated_error_title"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }));
        }
        catch { }
    }
}
