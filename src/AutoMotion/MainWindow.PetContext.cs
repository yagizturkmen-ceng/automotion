using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

public partial class MainWindow
{
    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    private const int SmCxScreen = 0;
    private const int SmCyScreen = 1;

    private DateTime petContextNextCheckUtc = DateTime.MinValue;
    private bool petHiddenForFullscreen;
    private string petLastIdeKey = "";
    private bool petSleepAnnounced;

    /// <summary>Foreground penceresini ~1.5 sn'de bir kontrol eder: tam ekran gizleme + IDE tepkisi.</summary>
    private void UpdatePetContext()
    {
        var now = DateTime.UtcNow;
        if (now < petContextNextCheckUtc) return;
        petContextNextCheckUtc = now.AddMilliseconds(1500);

        UpdatePetEncounters();
        RefreshDesktopIconAvoidance();
        UpdateWindowButtonFlow();
        UpdateLaunchFlow();
        UpdateOpenFileFlow();
        UpdateDesktopPranks();

        try
        {
            IntPtr fg = GetForegroundWindow();
            IntPtr me = new WindowInteropHelper(this).Handle;
            if (fg == IntPtr.Zero || fg == me)
            {
                SetPetHiddenForFullscreen(false);
                return;
            }

            bool fullscreen = false;
            // Masaüstü (Progman/WorkerW) ve görev çubuğu da ekran boyutunda; masaüstüne tıklamak
            // "tam ekran uygulama" sayılıp evcil hayvanı gizliyordu.
            var fgClass = new System.Text.StringBuilder(64);
            GetClassName(fg, fgClass, fgClass.Capacity);
            bool isShell = ShellClasses.Contains(fgClass.ToString());
            if (!isShell && GetWindowRect(fg, out RECT rect))
            {
                fullscreen = PetContextRules.IsFullscreen(rect.Left, rect.Top, rect.Right, rect.Bottom,
                                                          GetSystemMetrics(SmCxScreen), GetSystemMetrics(SmCyScreen));
            }
            SetPetHiddenForFullscreen(fullscreen);

            double idleMinutes = (DateTime.Now - lastUserActivity).TotalMinutes;
            if (idleMinutes <= PetContextRules.SleepAfterIdleMinutes) petSleepAnnounced = false;
            else if (PetContextRules.ShouldAnnounceSleep(idleMinutes, drivenVehicle != null, petSleepAnnounced))
            {
                petSleepAnnounced = true;
                ShowToast(Loc.T("pet.sleep"));
            }

            GetWindowThreadProcessId(fg, out uint pid);
            string processName;
            using (var process = System.Diagnostics.Process.GetProcessById((int)pid))
                processName = process.ProcessName;
            string key = PetContextRules.IdeReactionKey(processName);
            if (key != petLastIdeKey)
            {
                petLastIdeKey = key;
                if (key.Length > 0 && !fullscreen) ShowToast(Loc.T(key));
            }
        }
        catch
        {
            // Erişilemeyen süreçler (yönetici modu vb.) sessizce yok sayılır.
        }
    }

    /// <summary>Yalnızca biz gizlediysek geri açarız; kullanıcının tepsiden gizlediği pet'e dokunmayız.</summary>
    private void SetPetHiddenForFullscreen(bool hide)
    {
        if (hide && IsVisible && !petHiddenForFullscreen)
        {
            petHiddenForFullscreen = true;
            Hide();
        }
        else if (!hide && petHiddenForFullscreen)
        {
            petHiddenForFullscreen = false;
            Show();
        }
    }
}
