using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace AutoMotion.Services;

/// <summary>Masaüstü görünümündeki bir öğe: görünen adı, gerçek yolu ve görünümdeki konumu (fiziksel piksel).</summary>
public readonly record struct DesktopShellItem(string DisplayName, string Path, int X, int Y);

/// <summary>
/// Windows kabuğundan salt okunur masaüstü bilgisi. Öğelerin gerçek yolu masaüstü görünümünün
/// IFolderView arayüzünden okunur (Raymond Chen, "Manipulating the positions of desktop icons",
/// The Old New Thing, 2013). Yalnızca okuma yapılır; simgeler taşınmaz. Her şey hata verirse boş döner,
/// çağıran taraf ada göre eşlemeye düşer.
/// </summary>
public static class DesktopShell
{
    private const int CsidlDesktop = 0;
    private const int SwcDesktop = 8;
    private const int SwfoNeedDispatch = 1;
    private const uint SvgioAllView = 2;
    private const uint SigdnNormalDisplay = 0;
    private const uint SigdnDesktopAbsoluteParsing = 0x80028000;

    private static readonly Guid ClsidShellWindows = new("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
    private static readonly Guid SidSTopLevelBrowser = new("4C96BE40-915C-11CF-99D3-00AA004AE837");
    private static readonly Guid IidShellBrowser = new("000214E2-0000-0000-C000-000000000046");
    private static readonly Guid IidEnumIdList = new("000214F2-0000-0000-C000-000000000046");
    private static readonly Guid IidPersistFolder2 = new("1AC3D9F0-175C-11D1-95BE-00609797EA4F");
    private static readonly Guid ClsidShellLink = new("00021401-0000-0000-C000-000000000046");

    /// <summary>Masaüstü görünümündeki tüm öğeler. Okunamazsa boş liste.</summary>
    public static List<DesktopShellItem> ReadItems()
    {
        var result = new List<DesktopShellItem>();
        object shellWindowsObj = null, dispatch = null, browserObj = null, viewObj = null, enumObj = null, folderObj = null;
        IntPtr folderPidl = IntPtr.Zero;
        try
        {
            var type = Type.GetTypeFromCLSID(ClsidShellWindows);
            if (type == null) return result;
            shellWindowsObj = Activator.CreateInstance(type);
            var shellWindows = (IShellWindows)shellWindowsObj;

            object loc = CsidlDesktop;
            object empty = null;
            dispatch = shellWindows.FindWindowSW(ref loc, ref empty, SwcDesktop, out _, SwfoNeedDispatch);
            if (dispatch == null) return result;

            var provider = (IComServiceProvider)dispatch;
            Guid sid = SidSTopLevelBrowser, iid = IidShellBrowser;
            provider.QueryService(ref sid, ref iid, out browserObj);
            var browser = (IShellBrowser)browserObj;
            browser.QueryActiveShellView(out viewObj);
            var folderView = (IFolderView)viewObj;

            Guid iidPersist = IidPersistFolder2;
            folderView.GetFolder(ref iidPersist, out folderObj);
            ((IPersistFolder2)folderObj).GetCurFolder(out folderPidl);

            Guid iidEnum = IidEnumIdList;
            folderView.Items(SvgioAllView, ref iidEnum, out enumObj);
            var items = (IEnumIDList)enumObj;

            while (items.Next(1, out IntPtr child, out uint fetched) == 0 && fetched == 1)
            {
                IntPtr absolute = IntPtr.Zero;
                try
                {
                    absolute = ILCombine(folderPidl, child);
                    string name = NameOf(absolute, SigdnNormalDisplay);
                    string path = NameOf(absolute, SigdnDesktopAbsoluteParsing);
                    folderView.GetItemPosition(child, out NativePoint pt);
                    if (!string.IsNullOrEmpty(name)) result.Add(new DesktopShellItem(name, path, pt.X, pt.Y));
                }
                catch
                {
                    // Tek bir öğe okunamazsa diğerlerine devam edilir.
                }
                finally
                {
                    if (absolute != IntPtr.Zero) ILFree(absolute);
                    Marshal.FreeCoTaskMem(child);
                }
            }
        }
        catch
        {
            result.Clear();
        }
        finally
        {
            if (folderPidl != IntPtr.Zero) Marshal.FreeCoTaskMem(folderPidl);
            Release(enumObj);
            Release(folderObj);
            Release(viewObj);
            Release(browserObj);
            Release(dispatch);
            Release(shellWindowsObj);
        }
        return result;
    }

    /// <summary>Masaüstü liste görünümünün ekrandaki sol üst köşesi (öğe konumları buna göredir).</summary>
    public static (int X, int Y) ListViewOrigin()
    {
        IntPtr list = FindDesktopListViewHandle();
        var pt = new NativePoint { X = 0, Y = 0 };
        if (list != IntPtr.Zero) ClientToScreen(list, ref pt);
        return (pt.X, pt.Y);
    }

    /// <summary>.lnk kısayolunun hedef yolu ve argümanları. Çözülemezse boş dizeler.</summary>
    public static (string Target, string Arguments) ResolveShortcut(string lnkPath)
    {
        object linkObj = null;
        try
        {
            var type = Type.GetTypeFromCLSID(ClsidShellLink);
            if (type == null) return ("", "");
            linkObj = Activator.CreateInstance(type);
            ((IPersistFile)linkObj).Load(lnkPath, 0);
            var link = (IShellLinkW)linkObj;

            var target = new StringBuilder(1024);
            link.GetPath(target, target.Capacity, IntPtr.Zero, 0);
            var args = new StringBuilder(2048);
            link.GetArguments(args, args.Capacity);
            return (target.ToString(), args.ToString());
        }
        catch
        {
            return ("", "");
        }
        finally
        {
            Release(linkObj);
        }
    }

    private static string NameOf(IntPtr absolutePidl, uint sigdn)
    {
        if (SHGetNameFromIDList(absolutePidl, sigdn, out IntPtr name) != 0 || name == IntPtr.Zero) return null;
        try { return Marshal.PtrToStringUni(name); }
        finally { Marshal.FreeCoTaskMem(name); }
    }

    private static void Release(object com)
    {
        if (com != null && Marshal.IsComObject(com)) Marshal.ReleaseComObject(com);
    }

    private static IntPtr FindDesktopListViewHandle()
    {
        IntPtr found = IntPtr.Zero;
        IntPtr progman = FindWindow("Progman", null);
        IntPtr defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (defView == IntPtr.Zero)
        {
            // Duvar kağıdı slayt gösterisi açıkken görünüm bir WorkerW penceresinin altına taşınır.
            IntPtr worker = IntPtr.Zero;
            while (defView == IntPtr.Zero)
            {
                worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null);
                if (worker == IntPtr.Zero) break;
                defView = FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null);
            }
        }
        if (defView != IntPtr.Zero) found = FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
        return found;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("shell32.dll")]
    private static extern IntPtr ILCombine(IntPtr pidl1, IntPtr pidl2);

    [DllImport("shell32.dll")]
    private static extern void ILFree(IntPtr pidl);

    [DllImport("shell32.dll")]
    private static extern int SHGetNameFromIDList(IntPtr pidl, uint sigdnName, out IntPtr ppszName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string className, string windowTitle);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(IntPtr hWnd, ref NativePoint lpPoint);

    // Aşağıdaki arayüzlerde yöntem sırası Windows SDK başlıklarıyla birebir aynıdır (vtable sırası);
    // kullanılmayan yöntemler yalnızca yer tutar ve hiç çağrılmaz.

    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IShellWindows
    {
        void GetCount();
        void Item();
        void NewEnum();
        void Register();
        void RegisterPending();
        void Revoke();
        void OnNavigate();
        void OnActivated();

        [return: MarshalAs(UnmanagedType.IDispatch)]
        object FindWindowSW([In, MarshalAs(UnmanagedType.Struct)] ref object pvarLoc,
            [In, MarshalAs(UnmanagedType.Struct)] ref object pvarLocRoot,
            int swClass, out int phwnd, int swfwOptions);
    }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IComServiceProvider
    {
        void QueryService(ref Guid guidService, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object ppvObject);
    }

    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellBrowser
    {
        void GetWindow();
        void ContextSensitiveHelp();
        void InsertMenusSB();
        void SetMenuSB();
        void RemoveMenusSB();
        void SetStatusTextSB();
        void EnableModelessSB();
        void TranslateAcceleratorSB();
        void BrowseObject();
        void GetViewStateStream();
        void GetControlWindow();
        void SendControlMsg();
        void QueryActiveShellView([MarshalAs(UnmanagedType.Interface)] out object ppshv);
    }

    [ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFolderView
    {
        void GetCurrentViewMode();
        void SetCurrentViewMode();
        void GetFolder(ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object ppv);
        void Item();
        void ItemCount();
        void Items(uint uFlags, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object ppv);
        void GetSelectionMarkedItem();
        void GetFocusedItem();
        void GetItemPosition(IntPtr pidl, out NativePoint ppt);
    }

    [ComImport, Guid("1AC3D9F0-175C-11D1-95BE-00609797EA4F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPersistFolder2
    {
        void GetClassID(out Guid pClassID);
        void Initialize(IntPtr pidl);
        void GetCurFolder(out IntPtr ppidl);
    }

    [ComImport, Guid("000214F2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumIDList
    {
        [PreserveSig]
        int Next(uint celt, out IntPtr rgelt, out uint pceltFetched);
        void Skip();
        void Reset();
        void Clone();
    }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        void GetIDList();
        void SetIDList();
        void GetDescription();
        void SetDescription();
        void GetWorkingDirectory();
        void SetWorkingDirectory();
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
    }
}
