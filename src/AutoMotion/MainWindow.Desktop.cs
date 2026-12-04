using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using AutoMotion.Models;

namespace AutoMotion
{
    // Masaüstü pencereleri: araçların üstünde durabildiği pencere kenarları.
    public partial class MainWindow
    {
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int maxCount);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT value, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);

        private const long WS_EX_TOOLWINDOW = 0x00000080;
        private const long WS_EX_NOACTIVATE = 0x08000000;
        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        private const int DWMWA_CLOAKED = 14;

        private static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow"
        };

        /// <summary>Pencereler saniyede ~30 kez taranır: pencere sürüklenirken üstündeki araçların
        /// akıcı taşınması için yeterli, her karede (144 Hz'de) taramaktan çok daha ucuz.</summary>
        private static readonly TimeSpan PlatformRefreshInterval = TimeSpan.FromMilliseconds(33);

        private readonly Stopwatch platformClock = Stopwatch.StartNew();
        // Boş = henüz hiç taranmadı. (Eskiden TimeSpan.MinValue ile başlıyordu; "şimdi - MinValue"
        // TimeSpan sınırını aşıp her karede OverflowException atıyordu.)
        private TimeSpan? lastPlatformRefresh;

        /// <summary>Pencere listesi yeniden taranmalı mı? İlk çağrıda her zaman evet.</summary>
        internal static bool ShouldRefreshPlatforms(TimeSpan now, TimeSpan? last, TimeSpan interval) =>
            last is not TimeSpan previous || now - previous >= interval || now < previous;
        private List<WindowPlatform> cachedPlatforms = new();
        private readonly Dictionary<long, (double Left, double Top)> previousWindowPos = new();
        private readonly int ownProcessId = Environment.ProcessId;

        /// <summary>
        /// Bu kare için pencere zeminlerini döndürür. Tarama yapılan karede parçalar pencerenin son
        /// taramadan beri kayma miktarını (Delta) taşır; aradaki karelerde delta sıfırdır - böylece
        /// taşıma her pencere hareketi için yalnızca BİR kez uygulanır.
        ///
        /// Eski yöntemin üç hatası burada giderildi:
        ///  • Yalnızca öndeki pencere zemin sayılıyordu: başka uygulamaya geçince araçlar düşüyordu.
        ///  • GetWindowRect fiziksel piksel döndürür ama WPF koordinatları DIP'tir; ekran ölçeği
        ///    %100 değilse (ör. %150) pencere üstü yanlış yükseklikte kalıyordu. Artık DPI'a bölünüyor.
        ///  • GetWindowRect Windows 10/11'in görünmez ~7 px kenarlarını da sayıyordu; DWM'nin
        ///    görünen çerçevesi (DWMWA_EXTENDED_FRAME_BOUNDS) kullanılıyor.
        /// </summary>
        private IReadOnlyList<WindowPlatform> GetWindowPlatformsForFrame()
        {
            var now = platformClock.Elapsed;
            if (!ShouldRefreshPlatforms(now, lastPlatformRefresh, PlatformRefreshInterval))
            {
                for (int i = 0; i < cachedPlatforms.Count; i++)
                    if (cachedPlatforms[i].DeltaX != 0 || cachedPlatforms[i].DeltaY != 0)
                        cachedPlatforms[i] = cachedPlatforms[i].WithoutDelta();
                return cachedPlatforms;
            }
            lastPlatformRefresh = now;

            var windows = new List<DesktopWindowRect>();
            try
            {
                var dpi = VisualTreeHelper.GetDpi(this);
                double sx = dpi.DpiScaleX, sy = dpi.DpiScaleY;
                double canvasWidth = RenderCanvas.ActualWidth;
                var className = new StringBuilder(64);

                EnumWindows((hWnd, _) =>
                {
                    if (windows.Count >= 60) return false;
                    if (!IsWindowVisible(hWnd) || IsIconic(hWnd)) return true;

                    GetWindowThreadProcessId(hWnd, out uint pid);
                    if (pid == ownProcessId) return true;

                    long exStyle = GetWindowLongPtr(hWnd, GWL_EXSTYLE).ToInt64();
                    if ((exStyle & WS_EX_TOOLWINDOW) != 0 || (exStyle & WS_EX_NOACTIVATE) != 0) return true;

                    if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                        return true; // gizli UWP pencereleri / başka sanal masaüstündekiler

                    className.Clear();
                    GetClassName(hWnd, className, className.Capacity);
                    if (ShellClasses.Contains(className.ToString())) return true;

                    if (DwmGetWindowAttribute(hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT r, Marshal.SizeOf<RECT>()) != 0
                        && !GetWindowRect(hWnd, out r))
                        return true;

                    double left = r.Left / sx - Left, right = r.Right / sx - Left;
                    double top = r.Top / sy - Top, bottom = r.Bottom / sy - Top;
                    if (right - left < 120 || bottom - top < 60) return true;

                    // Büyütülmüş/tam ekran pencere zemin olmaz (araçlar ekranın tepesine yapışmasın)
                    // ama altındaki pencereleri örtmeye devam eder.
                    bool fillsScreen = top <= 4 && right - left >= canvasWidth * 0.9;
                    windows.Add(new DesktopWindowRect(hWnd.ToInt64(), left, top, right, bottom, !fillsScreen && top > 4));
                    return true;
                }, IntPtr.Zero);
            }
            catch
            {
                // Tarama başarısızsa son bilinen zeminler korunur (araçlar havada kalmasın).
                return cachedPlatforms;
            }

            lastDesktopWindowRects = windows;
            var fresh = WindowPlatforms.Compute(windows);

            // Pencere başına kayma miktarı (yalnızca makul sürüklemeler: büyütme/geri alma gibi ani
            // sıçramalarda araç taşınmaz, düşer).
            var seen = new Dictionary<long, (double, double)>();
            foreach (var w in windows) seen[w.Id] = (w.Left, w.Top);
            for (int i = 0; i < fresh.Count; i++)
            {
                var p = fresh[i];
                if (previousWindowPos.TryGetValue(p.Id, out var prev) && seen.TryGetValue(p.Id, out var cur))
                {
                    double dx = cur.Item1 - prev.Left, dy = cur.Item2 - prev.Top;
                    if (Math.Abs(dx) < 400 && Math.Abs(dy) < 400 && (dx != 0 || dy != 0))
                        fresh[i] = p with { DeltaX = dx, DeltaY = dy };
                }
            }
            previousWindowPos.Clear();
            foreach (var kv in seen) previousWindowPos[kv.Key] = kv.Value;

            cachedPlatforms = fresh;
            return cachedPlatforms;
        }
    }
}
