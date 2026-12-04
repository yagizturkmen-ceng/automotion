using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

public partial class MainWindow
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private const uint WmClose = 0x0010;

    private List<DesktopWindowRect> lastDesktopWindowRects = new();
    private Vehicle closeRequestVehicle;
    private DesktopWindowRect closeRequestWindow;
    private DateTime lastCloseAskUtc = DateTime.MinValue;
    private bool closeDialogOpen;
    private long lastCloseTargetId;

    /// <summary>
    /// Nadiren bir araç pencerenin kapatma düğmesine gider. Varış olunca kullanıcıya sorulur;
    /// yalnızca "Evet" denirse WM_CLOSE gönderilir. Uygulamanın kendi kaydetme sorusu yine çıkar.
    /// </summary>
    private void UpdateWindowCloseFlow()
    {
        if (closeDialogOpen) return;

        if (closeRequestVehicle == null
            && lastDesktopWindowRects.Count > 0
            && Random.Shared.NextDouble() < WindowCloseRules.PickChancePerTick
            && WindowCloseRules.CanAsk(lastCloseAskUtc, DateTime.UtcNow))
        {
            var vehicle = gameCore.AutoMotions.FirstOrDefault(v =>
                !v.IsDragged && !v.IsFlying && !v.IsDriven && v.EdgeSide == 0 && v.CustomPath.Count == 0);
            if (vehicle != null)
            {
                // Aynı pencereyi üst üste seçmemek için son hedef dışarıda tutulur (tek pencere varsa mecbur).
                var candidates = lastDesktopWindowRects.Where(w => w.Id != lastCloseTargetId).ToList();
                if (candidates.Count == 0) candidates = lastDesktopWindowRects;
                var window = candidates[Random.Shared.Next(candidates.Count)];
                lastCloseTargetId = window.Id;
                vehicle.CustomPath.Clear();
                vehicle.CustomPath.Add(WindowCloseRules.CloseButtonPoint(window));
                vehicle.FreeRoamPath = true;
                closeRequestVehicle = vehicle;
                closeRequestWindow = window;
            }
        }

        if (closeRequestVehicle == null) return;

        if (closeRequestVehicle.IsDestroyed || closeRequestVehicle.IsDragged || closeRequestVehicle.IsDriven)
        {
            ClearCloseRequest();
            return;
        }

        // Pencere kapandıysa ya da listeden çıktıysa istek iptal edilir.
        var current = lastDesktopWindowRects.FirstOrDefault(w => w.Id == closeRequestWindow.Id);
        if (current.Id == 0)
        {
            ClearCloseRequest();
            return;
        }

        // Pencere taşındıysa hedef güncel düğme konumuna göre yenilenir.
        closeRequestWindow = current;
        if (closeRequestVehicle.CustomPath.Count > 0)
            closeRequestVehicle.CustomPath[0] = WindowCloseRules.CloseButtonPoint(current);

        if (closeRequestVehicle.CustomPath.Count == 0)
        {
            var target = WindowCloseRules.CloseButtonPoint(closeRequestWindow);
            if (WindowCloseRules.Arrived(closeRequestVehicle.X, closeRequestVehicle.Y, target))
                AskAndCloseWindow();
            else
                ClearCloseRequest();
        }
    }

    private void AskAndCloseWindow()
    {
        closeDialogOpen = true;
        lastCloseAskUtc = DateTime.UtcNow;
        var hwnd = new IntPtr(closeRequestWindow.Id);
        try
        {
            var title = new StringBuilder(256);
            GetWindowText(hwnd, title, title.Capacity);
            string name = title.Length > 0 ? title.ToString() : "?";

            var answer = MessageBox.Show(this, Loc.T("pet.close_ask", name), "AutoMotion",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (answer == MessageBoxResult.Yes)
                PostMessage(hwnd, WmClose, IntPtr.Zero, IntPtr.Zero);
        }
        finally
        {
            closeDialogOpen = false;
            ClearCloseRequest();
        }
    }

    private void ClearCloseRequest()
    {
        if (closeRequestVehicle != null)
        {
            closeRequestVehicle.FreeRoamPath = false;
            if (closeRequestVehicle.CustomPath.Count > 0) closeRequestVehicle.CustomPath.Clear();
        }
        closeRequestVehicle = null;
    }
}
