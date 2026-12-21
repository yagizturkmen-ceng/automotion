using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using AutoMotion.Models;
using AutoMotion.Services;
using AutoMotion.Views;

namespace AutoMotion;

/// <summary>
/// Bilgisayar merkezi > Sistem: ekran görüntüsü, kilitle, uyku, yeniden başlat, kapat.
/// Ekran görüntüsü dışındakiler her seferinde sorulur; sonra araç Başlat düğmesine sürer ve
/// iptal edilebilen 10 sn'lik bir geri sayım tabelası çıkar. Kapatma zorlamasızdır.
/// </summary>
public partial class MainWindow
{
    [DllImport("user32.dll")] private static extern bool LockWorkStation();
    [DllImport("user32.dll")] private static extern bool ExitWindowsEx(uint flags, uint reason);
    [DllImport("powrprof.dll")] private static extern bool SetSuspendState(bool hibernate, bool force, bool disableWake);
    [DllImport("advapi32.dll")] private static extern bool LookupPrivilegeValue(string system, string name, out long luid);
    [DllImport("advapi32.dll")] private static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TokenPrivileges state, int length, IntPtr previous, IntPtr returned);
    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct TokenPrivileges
    {
        public int Count;
        public long Luid;
        public int Attributes;
    }

    private const uint EwxReboot = 0x02, EwxPowerOff = 0x08;
    private const uint ShutdownReasonPlanned = 0x80000000;

    private Window systemCountdown;

    private void RequestSystemCommand(Vehicle vehicle, PcSystemCommand command)
    {
        string name = Loc.T("system." + command.ToString().ToLowerInvariant());
        if (PcSystemRules.NeedsConfirm(command))
        {
            int answer = ThemedDialog.Ask(this, Loc.T("winmenu.tab_system"), Loc.T("system.ask", name, PcSystemRules.CountdownSeconds),
                new DialogChoice(name, Danger: true),
                new DialogChoice(Loc.T("dlg.no"), Secondary: true));
            if (answer != 0) return;
        }

        if (command == PcSystemCommand.Screenshot)
        {
            var center = new Point(RenderCanvas.ActualWidth / 2, RenderCanvas.ActualHeight - 20);
            StartDriveJob(vehicle, center, () => ScreenshotBtn_Click(null, null), v => { HonkBurst(v, Colors.White); ScreenFlash(); },
                TimeSpan.FromSeconds(12), null);
            return;
        }

        // Araç Başlat düğmesine sürer; geri sayım hemen başlar, araç gelmese de süre dolunca çalışır.
        var start = new Point(RenderCanvas.ActualWidth / 2, RenderCanvas.ActualHeight - 20);
        StartDriveJob(vehicle, start, () => { }, v => HonkBurst(v, Color.FromRgb(0xFF, 0x4B, 0x4B)), TimeSpan.FromSeconds(PcSystemRules.CountdownSeconds), null);
        ShowSystemCountdown(command, name);
    }

    /// <summary>Temalı geri sayım tabelası; İptal ya da Esc ile durur, kapatılırsa da iptal olur.</summary>
    private void ShowSystemCountdown(PcSystemCommand command, string name)
    {
        systemCountdown?.Close();
        bool cancelled = false;
        var startedUtc = DateTime.UtcNow;

        var body = new StackPanel();
        var big = new TextBlock { FontSize = 28, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) };
        big.SetResourceReference(TextBlock.FontFamilyProperty, "PixelFont");
        big.SetResourceReference(TextBlock.ForegroundProperty, "BeykentYellowBrush");
        body.Children.Add(new TextBlock { Text = Loc.T("system.countdown", name), TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) });
        body.Children.Add(big);
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        body.Children.Add(buttons);

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        var window = ThemedDialog.CreateWindow(this, Loc.T("winmenu.tab_system"), body, 300, () => cancelled = true);
        var cancel = ThemedDialog.Button(Loc.T("system.cancel"), (s, e) => { cancelled = true; window.Close(); });
        buttons.Children.Add(cancel);
        window.Closed += (s, e) =>
        {
            timer.Stop();
            if (systemCountdown == window) systemCountdown = null;
            if (cancelled)
            {
                ClearDriveJob();
                ShowToast(Loc.T("system.cancelled", name));
            }
        };

        void Tick()
        {
            int left = PcSystemRules.Remaining(startedUtc, DateTime.UtcNow, PcSystemRules.CountdownSeconds);
            big.Text = left.ToString();
            if (left > 0 || cancelled) return;
            timer.Stop();
            window.Close();
            RunSystemCommand(command);
        }
        timer.Tick += (s, e) => Tick();
        Tick();
        systemCountdown = window;
        window.Loaded += (s, e) => cancel.Focus();
        window.Show();
        timer.Start();
    }

    private void RunSystemCommand(PcSystemCommand command)
    {
        bool ok = command switch
        {
            PcSystemCommand.Lock => LockWorkStation(),
            PcSystemCommand.Sleep => SetSuspendState(false, false, false),
            PcSystemCommand.Restart => ExitWindowsWithPrivilege(EwxReboot),
            PcSystemCommand.Shutdown => ExitWindowsWithPrivilege(EwxPowerOff),
            _ => true,
        };
        if (!ok) ShowToast(Loc.T("system.failed"));
    }

    /// <summary>Kapatma yetkisini (SeShutdownPrivilege) yalnız bu işlem için açar. EWX_FORCE yok.</summary>
    private static bool ExitWindowsWithPrivilege(uint flags)
    {
        if (OpenProcessToken(GetCurrentProcess(), 0x0020 | 0x0008, out IntPtr token)) // ADJUST_PRIVILEGES | QUERY
        {
            try
            {
                if (LookupPrivilegeValue(null, "SeShutdownPrivilege", out long luid))
                {
                    var tp = new TokenPrivileges { Count = 1, Luid = luid, Attributes = 0x00000002 }; // ENABLED
                    AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
                }
            }
            finally { CloseHandle(token); }
        }
        return ExitWindowsEx(flags, ShutdownReasonPlanned);
    }

    /// <summary>Ekran görüntüsünde kısa beyaz parlama.</summary>
    private void ScreenFlash()
    {
        if (lowEffectsMode) return;
        var flash = new Border { Width = RenderCanvas.ActualWidth, Height = RenderCanvas.ActualHeight, Background = Brushes.White, Opacity = 0, IsHitTestVisible = false };
        RenderCanvas.Children.Add(flash);
        var fade = new DoubleAnimationUsingKeyFrames();
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.6, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(60))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(400))));
        fade.Completed += (s, e) => RenderCanvas.Children.Remove(flash);
        flash.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private UIElement BuildSystemTab()
    {
        var body = new StackPanel();
        body.Children.Add(MenuHeader("system.commands"));
        var row = new WrapPanel();
        foreach (PcSystemCommand c in Enum.GetValues<PcSystemCommand>())
        {
            var command = c;
            var b = MenuButton("system." + c.ToString().ToLowerInvariant(), (s, e) => RequestSystemCommand(SelectedMenuVehicle(), command));
            if (PcSystemRules.NeedsConfirm(c) && c != PcSystemCommand.Lock) b.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0x4B, 0x4B));
            row.Children.Add(b);
        }
        body.Children.Add(row);
        body.Children.Add(MenuNote("system.note"));
        return body;
    }
}
