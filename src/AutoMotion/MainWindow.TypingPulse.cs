using AutoMotion.Utilities;
using System;
using System.Runtime.InteropServices;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

public partial class MainWindow
{
    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;

    private readonly TypingPulse typingPulse = new();
    private LowLevelKeyboardProc typingHookProc;
    private IntPtr typingHookHandle = IntPtr.Zero;

    /// <summary>Global klavye kancası: yalnızca tuş ZAMANI sayılır, tuş içeriği tutulmaz.</summary>
    private void StartTypingPulse()
    {
        if (typingHookHandle != IntPtr.Zero) return;
        try
        {
            typingHookProc = TypingHookCallback;
            typingHookHandle = SetWindowsHookEx(WhKeyboardLl, typingHookProc, GetModuleHandle(null), 0);
        }
        catch
        {
            typingHookHandle = IntPtr.Zero;
        }
    }

    private void StopTypingPulse()
    {
        if (typingHookHandle == IntPtr.Zero) return;
        try { UnhookWindowsHookEx(typingHookHandle); } catch (Exception caught) { ErrorLog.Write(caught, "MainWindow.TypingPulse"); }
        typingHookHandle = IntPtr.Zero;
    }

    private IntPtr TypingHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            if (msg == WmKeyDown || msg == WmSysKeyDown)
            {
                var now = DateTime.UtcNow;
                typingPulse.RegisterKeystroke(now);
                if (typingPulse.TryAnnounce(now))
                    Dispatcher.BeginInvoke(new Action(() => ShowToast(Loc.T("pet.typing_fast"))));
            }
        }
        return CallNextHookEx(typingHookHandle, nCode, wParam, lParam);
    }
}
