using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using AutoMotion.Models;
using AutoMotion.Services;
using AutoMotion.Utilities;

namespace AutoMotion;

// Genel kısayollar: pencere odakta değilken de Ctrl+Alt+G/Q/H/P ile araçları yönetmek.
public partial class MainWindow
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private const int WmHotkey = 0x0312;

    private readonly List<int> registeredHotkeys = new();
    private HwndSource hotkeySource;

    private void GlobalHotkeysCheckBox_Click(object sender, RoutedEventArgs e)
    {
        bool enabled = GlobalHotkeysCheckBox.IsChecked == true;
        SetGlobalHotkeysEnabled(enabled);
        settings.Current.GlobalHotkeys = enabled;
        settings.Save();
        PlayUiClick();
    }

    private void SetGlobalHotkeysEnabled(bool enabled)
    {
        if (GlobalHotkeysCheckBox != null) GlobalHotkeysCheckBox.IsChecked = enabled;
        if (enabled) RegisterGlobalHotkeys();
        else UnregisterGlobalHotkeys();
    }

    private void RegisterGlobalHotkeys()
    {
        if (registeredHotkeys.Count > 0) return;
        try
        {
            IntPtr hwnd = mainHwnd != IntPtr.Zero ? mainHwnd : new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            if (hotkeySource == null)
            {
                hotkeySource = HwndSource.FromHwnd(hwnd);
                hotkeySource?.AddHook(HotkeyHook);
            }

            int failed = 0;
            foreach (var binding in GlobalHotkeys.Defaults)
            {
                if (RegisterHotKey(hwnd, binding.Id, binding.Modifiers, binding.VirtualKey))
                    registeredHotkeys.Add(binding.Id);
                else
                    failed++;
            }
            // Başka bir uygulama aynı tuşu tuttuysa o kısayol sessizce eksik kalmasın.
            if (failed > 0) ShowToast(Loc.T("msg.kisayol_cakisti", failed));
        }
        catch (Exception caught) { ErrorLog.Write(caught, "GlobalHotkeys"); }
    }

    private void UnregisterGlobalHotkeys()
    {
        try
        {
            IntPtr hwnd = mainHwnd != IntPtr.Zero ? mainHwnd : new WindowInteropHelper(this).Handle;
            foreach (int id in registeredHotkeys) UnregisterHotKey(hwnd, id);
        }
        catch (Exception caught) { ErrorLog.Write(caught, "GlobalHotkeys"); }
        registeredHotkeys.Clear();
    }

    private IntPtr HotkeyHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && GlobalHotkeys.Find(wParam.ToInt32()) is HotkeyAction action)
        {
            handled = true;
            RunHotkey(action);
        }
        return IntPtr.Zero;
    }

    private void RunHotkey(HotkeyAction action)
    {
        try
        {
            switch (action)
            {
                case HotkeyAction.ToggleWindow:
                    ToggleWindowVisibility();
                    break;
                case HotkeyAction.CallVehicle:
                    if (!IsVisible) ShowWindowFromTray();
                    // Fare pencerenin üstünde gezmediyse son konum eskidir: imlecin şu anki yerini al.
                    if (GetCursorPos(out var cursor))
                        lastMousePos = RenderCanvas.PointFromScreen(new Point(cursor.X, cursor.Y));
                    CallVehicleBtn_Click(null, null);
                    break;
                case HotkeyAction.Horn:
                    RunCliCommands(new[] { new CliCommand(CliAction.Horn) });
                    break;
                case HotkeyAction.TogglePause:
                    RunCliCommands(new[] { new CliCommand(gameCore.IsPaused ? CliAction.Resume : CliAction.Stop) });
                    break;
            }
        }
        catch (Exception caught) { ErrorLog.Write(caught, "GlobalHotkeys"); }
    }
}
