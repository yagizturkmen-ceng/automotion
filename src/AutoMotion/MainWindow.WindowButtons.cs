using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

/// <summary>
/// Araçların pencere düğmeleriyle etkileşimi: araç kapat, küçült, büyüt düğmesine ya da başlık
/// çubuğuna gider, korna çalar ya da patinaj çeker, sonra işi yapar. Kapatma her zaman sorulur ve
/// yalnızca normal kapatma isteği (WM_CLOSE) gönderilir; uygulamanın kendi kaydetme sorusu yine çıkar.
/// </summary>
public partial class MainWindow
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO info);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll")] private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll")] private static extern bool GetTokenInformation(IntPtr token, int infoClass, out int info, int length, out int returned);

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    private const uint WmClose = 0x0010;
    private const int SwMaximize = 3, SwMinimize = 6, SwRestore = 9;
    private const uint SwpNoSize = 0x0001, SwpNoZOrder = 0x0004, SwpNoActivate = 0x0010, SwpAsync = 0x4000;
    private const int DwmwaCaptionButtonBounds = 5;

    private sealed class WindowJob
    {
        public Vehicle Vehicle;
        public IntPtr Hwnd;
        public WindowAction Action;
        public bool Manual;
        public DateTime StartUtc;
        public bool Performing;
    }

    private List<DesktopWindowRect> lastDesktopWindowRects = new();
    private WindowJob windowJob;
    private DateTime? lastWindowAutoPickUtc;
    private bool closeDialogOpen;
    private WindowPlayMode windowPlayMode = WindowPlayMode.Rare;
    private List<string> windowPlayAutoActions = WindowButtonRules.DefaultAutoActions.Select(a => a.ToString()).ToList();
    private List<string> windowPlayProtected = new();
    private bool? selfElevated;

    /// <summary>~1.5 sn'de bir çağrılır (bkz. UpdatePetContext).</summary>
    private void UpdateWindowButtonFlow()
    {
        if (closeDialogOpen) return;
        var now = DateTime.UtcNow;

        if (windowJob == null)
        {
            TryAutoPickWindowJob(now);
            return;
        }
        if (windowJob.Performing) return;

        var job = windowJob;
        var v = job.Vehicle;
        if (!gameCore.AutoMotions.Contains(v) || v.IsDestroyed || v.IsDragged || v.IsDriven || !IsWindow(job.Hwnd))
        {
            ClearWindowJob();
            return;
        }
        if (now - job.StartUtc > WindowButtonRules.Timeout)
        {
            if (job.Manual) ShowToast(Loc.T("msg.win_failed"));
            ClearWindowJob();
            return;
        }

        if (!TryGetWindowTarget(job.Hwnd, job.Action, out var target))
        {
            ClearWindowJob();
            return;
        }

        if (WindowButtonRules.Arrived(v.X, v.Y, target))
        {
            ArriveAtWindowButton(job);
            return;
        }

        // Pencere kaymış olabilir: hedefi tazele; araç takıldıysa yeniden yola çıkar.
        v.CustomPath.Clear();
        v.CustomPath.Add(target);
        v.FreeRoamPath = true;
    }

    private void TryAutoPickWindowJob(DateTime now)
    {
        if (lastDesktopWindowRects.Count == 0) return;
        if (!WindowButtonRules.CanAutoPick(windowPlayMode, lastWindowAutoPickUtc, now)) return;
        if (Random.Shared.NextDouble() >= WindowButtonRules.PickChance(windowPlayMode)) return;

        var actions = WindowButtonRules.AutoActions(windowPlayAutoActions);
        if (actions.Count == 0) return;

        var vehicle = gameCore.AutoMotions.FirstOrDefault(v =>
            !v.IsDragged && !v.IsFlying && !v.IsDriven && !v.IsLocked && !v.IsDestroyed && v.EdgeSide == 0 && v.CustomPath.Count == 0);
        if (vehicle == null) return;

        // Kendi kendine modda kullanıcının o an çalıştığı (öndeki) pencereye dokunulmaz.
        IntPtr fg = GetForegroundWindow();
        var candidates = lastDesktopWindowRects
            .Where(w => w.Id != fg.ToInt64() && CanTouchWindow(new IntPtr(w.Id), out _))
            .ToList();
        if (candidates.Count == 0) return;

        lastWindowAutoPickUtc = now;
        var window = candidates[Random.Shared.Next(candidates.Count)];
        StartWindowJob(vehicle, new IntPtr(window.Id), actions[Random.Shared.Next(actions.Count)], manual: false);
    }

    /// <summary>Menüden ya da kendi kendine bir iş başlatır. Araç verilmezse hedefe en yakın uygun araç seçilir.</summary>
    private bool StartWindowJob(Vehicle vehicle, IntPtr hwnd, WindowAction action, bool manual)
    {
        if (!CanTouchWindow(hwnd, out string appName))
        {
            if (manual) ShowToast(Loc.T("msg.win_protected", appName));
            return false;
        }
        if (!TryGetWindowTarget(hwnd, action, out var target)) return false;

        vehicle ??= gameCore.AutoMotions
            .Where(v => !v.IsDragged && !v.IsDriven && !v.IsLocked && !v.IsDestroyed)
            .OrderBy(v => (v.X - target.X) * (v.X - target.X) + (v.Y - target.Y) * (v.Y - target.Y))
            .FirstOrDefault();
        if (vehicle == null || vehicle.IsDestroyed || vehicle.IsDriven)
        {
            if (manual) ShowToast(Loc.T("msg.win_no_vehicle"));
            return false;
        }

        ClearWindowJob();
        if (manual) vehicle.IsLocked = false;
        vehicle.CustomPath.Clear();
        vehicle.CustomPath.Add(target);
        vehicle.FreeRoamPath = true;
        windowJob = new WindowJob { Vehicle = vehicle, Hwnd = hwnd, Action = action, Manual = manual, StartUtc = DateTime.UtcNow };
        return true;
    }

    private void ArriveAtWindowButton(WindowJob job)
    {
        job.Performing = true;
        var v = job.Vehicle;
        v.CustomPath.Clear();

        if (Random.Shared.NextDouble() < 0.5)
        {
            soundEngine?.PlayHorn(v.Type);
        }
        else
        {
            soundEngine?.PlayDrift();
            SpawnSkidMark(v);
            if (!lowEffectsMode)
            {
                double dir = v.FacingLeft ? 1 : -1;
                for (int i = 0; i < 10; i++)
                {
                    particles.Add(new VehicleParticle
                    {
                        X = v.X + dir * v.Width * 0.3,
                        Y = v.Y + v.Height / 2 - 2,
                        VelocityX = dir * (1 + Random.Shared.NextDouble() * 2),
                        VelocityY = -Random.Shared.NextDouble() * 1.5,
                        Size = Random.Shared.Next(5, 11),
                        Opacity = 0.8,
                        Color = Color.FromRgb(170, 165, 155)
                    });
                }
            }
        }

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        timer.Tick += (s, e) =>
        {
            timer.Stop();
            try { PerformWindowAction(job); }
            finally { if (windowJob == job) ClearWindowJob(); }
        };
        timer.Start();
    }

    private void PerformWindowAction(WindowJob job)
    {
        IntPtr hwnd = job.Hwnd;
        if (!IsWindow(hwnd) || !CanTouchWindow(hwnd, out _)) return;

        switch (job.Action)
        {
            case WindowAction.Close:
                AskAndCloseWindow(hwnd);
                break;
            case WindowAction.Minimize:
                ShowWindowAsync(hwnd, SwMinimize);
                break;
            case WindowAction.Maximize:
                ShowWindowAsync(hwnd, IsZoomed(hwnd) ? SwRestore : SwMaximize);
                break;
            case WindowAction.BringBack:
                ShowWindowAsync(hwnd, SwRestore);
                break;
            case WindowAction.Nudge:
                NudgeWindow(hwnd, job.Vehicle.FacingLeft ? -1 : 1);
                break;
            case WindowAction.Shake:
                ShakeWindow(hwnd);
                break;
            case WindowAction.BringFront:
                BringWindowToFront(hwnd);
                break;
            case WindowAction.Drag:
                StartTow(hwnd, job.Vehicle);
                break;
            default:
                if (WindowButtonRules.IsSnap(job.Action)) SnapWindow(hwnd, job.Action);
                break;
        }
    }

    private void AskAndCloseWindow(IntPtr hwnd)
    {
        closeDialogOpen = true;
        try
        {
            int answer = AutoMotion.Views.ThemedDialog.Ask(this, Loc.T("winmenu.title"), Loc.T("pet.close_ask", WindowTitle(hwnd)),
                new AutoMotion.Views.DialogChoice(Loc.T("dlg.close_yes"), Danger: true),
                new AutoMotion.Views.DialogChoice(Loc.T("dlg.no"), Secondary: true));
            if (answer == 0 && IsWindow(hwnd))
                PostMessage(hwnd, WmClose, IntPtr.Zero, IntPtr.Zero);
        }
        finally
        {
            closeDialogOpen = false;
        }
    }

    /// <summary>Pencereyi bulunduğu ekranın yarısına/çeyreğine yaslar; görünmez kenarlıklar hesaba katılır.</summary>
    private void SnapWindow(IntPtr hwnd, WindowAction action)
    {
        if (!TryGetWorkArea(hwnd, out var work)) return;
        if (IsZoomed(hwnd)) ShowWindowAsync(hwnd, SwRestore);
        if (!GetWindowRect(hwnd, out var wr)) return;
        RECT f = wr;
        if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT dwm, Marshal.SizeOf<RECT>()) == 0) f = dwm;

        var t = WindowButtonRules.SnapRect(action, work);
        int x = (int)t.Left - (f.Left - wr.Left);
        int y = (int)t.Top - (f.Top - wr.Top);
        int w = (int)t.Width + (f.Left - wr.Left) + (wr.Right - f.Right);
        int h = (int)t.Height + (f.Top - wr.Top) + (wr.Bottom - f.Bottom);
        SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h, SwpNoZOrder | SwpNoActivate | SwpAsync);
    }

    private void NudgeWindow(IntPtr hwnd, int direction)
    {
        if (IsZoomed(hwnd) || !GetWindowRect(hwnd, out var wr) || !TryGetWorkArea(hwnd, out var work)) return;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int dx = (int)(direction * WindowButtonRules.NudgePx * scale);
        int width = wr.Right - wr.Left;
        int x = (int)Math.Clamp(wr.Left + dx, work.Left - width / 2.0, work.Right - width / 2.0);
        SetWindowPos(hwnd, IntPtr.Zero, x, wr.Top, 0, 0, SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpAsync);
    }

    private static bool TryGetWorkArea(IntPtr hwnd, out Rect work)
    {
        work = Rect.Empty;
        var mon = MonitorFromWindow(hwnd, 2);
        if (mon == IntPtr.Zero) return false;
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(mon, ref info)) return false;
        work = new Rect(info.rcWork.Left, info.rcWork.Top, info.rcWork.Right - info.rcWork.Left, info.rcWork.Bottom - info.rcWork.Top);
        return work.Width > 0 && work.Height > 0;
    }

    /// <summary>Aracın gideceği noktayı tuval koordinatında (DIP) bulur.</summary>
    private bool TryGetWindowTarget(IntPtr hwnd, WindowAction action, out Point target)
    {
        target = default;
        double canvasW = RenderCanvas.ActualWidth, canvasH = RenderCanvas.ActualHeight;
        if (action == WindowAction.BringBack)
        {
            target = WindowButtonRules.TargetPoint(new DesktopWindowRect(hwnd.ToInt64(), 0, 0, canvasW, canvasH, false),
                action, Rect.Empty, canvasH - 20);
            return true;
        }
        if (IsIconic(hwnd)) return false;

        var dpi = VisualTreeHelper.GetDpi(this);
        double sx = dpi.DpiScaleX, sy = dpi.DpiScaleY;
        if (!GetWindowRect(hwnd, out var wr)) return false;
        RECT f = wr;
        if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT dwm, Marshal.SizeOf<RECT>()) == 0) f = dwm;
        var window = new DesktopWindowRect(hwnd.ToInt64(), f.Left / sx - Left, f.Top / sy - Top, f.Right / sx - Left, f.Bottom / sy - Top, false);

        // Windows'un bildirdiği başlık düğmeleri alanı (pencereye göreli, fiziksel piksel).
        // Kendi başlığını çizen uygulamalarda boş ya da pencere dışında olabilir; o zaman tahmine dönülür.
        Rect buttons = Rect.Empty;
        if (DwmGetWindowAttribute(hwnd, DwmwaCaptionButtonBounds, out RECT b, Marshal.SizeOf<RECT>()) == 0 && b.Right > b.Left && b.Bottom > b.Top)
        {
            var r = new Rect((wr.Left + b.Left) / sx - Left, (wr.Top + b.Top) / sy - Top, (b.Right - b.Left) / sx, (b.Bottom - b.Top) / sy);
            if (r.Left >= window.Left - 2 && r.Right <= window.Right + 2 && r.Top >= window.Top - 2 && r.Bottom <= window.Bottom)
                buttons = r;
        }

        target = WindowButtonRules.TargetPoint(window, action, buttons, canvasH - 20);
        target.X = Math.Clamp(target.X, 0, canvasW);
        target.Y = Math.Clamp(target.Y, 0, canvasH);
        return true;
    }

    /// <summary>
    /// Bu pencereye dokunulabilir mi? Kendi pencerelerimiz, kabuk pencereleri, korunan uygulamalar ve
    /// yönetici olarak çalışan (sorgulanamayan) süreçler her zaman dışarıda kalır.
    /// </summary>
    private bool CanTouchWindow(IntPtr hwnd, out string appName)
    {
        appName = "";
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0 || pid == ownProcessId) return false;

        var className = new StringBuilder(64);
        GetClassName(hwnd, className, className.Capacity);
        if (ShellClasses.Contains(className.ToString())) return false;

        try { appName = Process.GetProcessById((int)pid).ProcessName; }
        catch { return false; }
        if (WindowButtonRules.IsProtected(appName, windowPlayProtected)) return false;

        selfElevated ??= IsProcessElevated((uint)ownProcessId) ?? false;
        bool? elevated = IsProcessElevated(pid);
        return elevated == false || (elevated == true && selfElevated == true);
    }

    /// <summary>Süreç yönetici olarak mı çalışıyor? Sorgulanamazsa null (güvenli tarafta kalınır).</summary>
    private static bool? IsProcessElevated(uint pid)
    {
        IntPtr process = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
        if (process == IntPtr.Zero) return null;
        try
        {
            if (!OpenProcessToken(process, 0x0008, out IntPtr token)) return null; // TOKEN_QUERY
            try
            {
                return GetTokenInformation(token, 20, out int elevation, sizeof(int), out _) ? elevation != 0 : null; // TokenElevation
            }
            finally { CloseHandle(token); }
        }
        finally { CloseHandle(process); }
    }

    /// <summary>
    /// Araca en yakın, dokunulabilir pencere: aracın üstünde durduğu ya da içinde kaldığı pencere
    /// önce gelir (öndeki önce), yoksa kenarına en yakın olan.
    /// </summary>
    private bool TryFindNearestWindow(Vehicle vehicle, out IntPtr hwnd, out string title)
    {
        hwnd = IntPtr.Zero;
        title = "";
        double best = double.MaxValue;
        foreach (var w in lastDesktopWindowRects)
        {
            var h = new IntPtr(w.Id);
            if (IsIconic(h) || !CanTouchWindow(h, out _)) continue;
            double dx = Math.Max(0, Math.Max(w.Left - vehicle.X, vehicle.X - w.Right));
            double dy = Math.Max(0, Math.Max(w.Top - 40 - vehicle.Y, vehicle.Y - w.Bottom));
            double d = dx * dx + dy * dy;
            if (d < best)
            {
                best = d;
                hwnd = h;
            }
        }
        if (hwnd == IntPtr.Zero) return false;
        title = WindowTitle(hwnd);
        return true;
    }

    private static string WindowTitle(IntPtr hwnd)
    {
        var title = new StringBuilder(256);
        GetWindowText(hwnd, title, title.Capacity);
        return title.Length > 0 ? title.ToString() : "?";
    }

    private void ClearWindowJob()
    {
        if (windowJob?.Vehicle is Vehicle v)
        {
            v.FreeRoamPath = false;
            if (v.CustomPath.Count > 0) v.CustomPath.Clear();
        }
        windowJob = null;
    }

    private void ApplyWindowPlayPreferences(AppSettings prefs)
    {
        windowPlayMode = WindowButtonRules.ParseMode(prefs.WindowPlayMode);
        windowPlayAutoActions = prefs.WindowPlayAutoActions?.ToList()
            ?? WindowButtonRules.DefaultAutoActions.Select(a => a.ToString()).ToList();
        windowPlayProtected = prefs.WindowPlayProtectedApps?.ToList() ?? new List<string>();
    }

    private void SaveWindowPlayPreferences()
    {
        settings.Current.WindowPlayMode = windowPlayMode.ToString();
        settings.Current.WindowPlayAutoActions = windowPlayAutoActions.ToList();
        settings.Current.WindowPlayProtectedApps = windowPlayProtected.ToList();
        settings.Save();
    }
}
