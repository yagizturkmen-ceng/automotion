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
        // Beklenmeyen (await edilmeyen) görevlerin hataları da kayda düşsün; aksi halde sessizce kaybolur.
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Utilities.ErrorLog.Write(args.Exception, "Task");
            args.SetObserved();
        };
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
        catch (Exception caught) { Utilities.ErrorLog.Write(caught, "App"); }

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

    // Hata kaydı (oran sınırlama, boyut tavanı, devre kesici) Utilities/ErrorLog.cs içinde;
    // uygulamanın her yerindeki yakalanan hatalar da aynı yoldan yazılır.
    private static void LogError(Exception ex) => Utilities.ErrorLog.Write(ex);
}
