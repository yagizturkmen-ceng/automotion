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
                var window = lastDesktopWindowRects[Random.Shared.Next(lastDesktopWindowRects.Count)];
                vehicle.CustomPath.Clear();
                vehicle.CustomPath.Add(WindowCloseRules.CloseButtonPoint(window));
                vehicle.FreeRoamPath = true;
                closeRequestVehicle = vehicle;
                closeRequestWindow = window;
            }
        }

        if (closeRequestVehicle == null) return;

        if (!gameCore.AutoMotions.Contains(closeRequestVehicle)
            || closeRequestVehicle.IsDestroyed || closeRequestVehicle.IsDragged || closeRequestVehicle.IsDriven)
        {
            ClearCloseRequest();
            return;
        }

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
