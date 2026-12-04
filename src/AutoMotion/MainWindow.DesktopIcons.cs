using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using AutoMotion.Models;

namespace AutoMotion;

public partial class MainWindow
{
    private DateTime desktopIconsNextScanUtc = DateTime.MinValue;
    private List<DesktopIcon> lastDesktopIcons = new();

    /// <summary>
    /// Masaüstü ikonlarını UI Automation ile okur (salt okunur; başka süreçlerin belleğine yazılmaz).
    /// 5 saniyede bir tazelenir; sonuçlar pencere-yerel koordinatlara çevrilip araçlara verilir.
    /// </summary>
    private void RefreshDesktopIconAvoidance()
    {
        var now = DateTime.UtcNow;
        if (now < desktopIconsNextScanUtc) return;
        desktopIconsNextScanUtc = now.AddSeconds(5);

        try
        {
            var icons = ScanDesktopIcons();
            var local = new List<Rect>(icons.Count);
            foreach (var icon in icons)
            {
                var r = icon.Bounds;
                local.Add(new Rect(r.Left - Left, r.Top - Top, r.Width, r.Height));
            }
            lastDesktopIcons = icons;
            Vehicle.SharedRoamAvoid = local;
        }
        catch
        {
            // UI Automation her zaman yanıt vermeyebilir; ikon yoksa araçlar serbestçe gezer.
            lastDesktopIcons = new List<DesktopIcon>();
            Vehicle.SharedRoamAvoid = Array.Empty<Rect>();
        }
    }

    private static List<DesktopIcon> ScanDesktopIcons()
    {
        var icons = new List<DesktopIcon>();
        var listView = FindDesktopListView();
        if (listView == null) return icons;

        var items = listView.FindAll(TreeScope.Children,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem));
        foreach (AutomationElement item in items)
        {
            var b = item.Current.BoundingRectangle;
            if (b.IsEmpty || double.IsInfinity(b.Width) || b.Width <= 0) continue;
            icons.Add(new DesktopIcon(item.Current.Name ?? "", new Rect(b.Left, b.Top, b.Width, b.Height)));
        }
        return icons;
    }

    /// <summary>Progman veya WorkerW altındaki SHELLDLL_DefView -> SysListView32 zinciri.</summary>
    private static AutomationElement FindDesktopListView()
    {
        var root = AutomationElement.RootElement;
        foreach (string hostClass in new[] { "Progman", "WorkerW" })
        {
            var host = root.FindFirst(TreeScope.Children,
                new PropertyCondition(AutomationElement.ClassNameProperty, hostClass));
            if (host == null) continue;

            var defView = host.FindFirst(TreeScope.Children,
                new PropertyCondition(AutomationElement.ClassNameProperty, "SHELLDLL_DefView"));
            if (defView == null) continue;

            var listView = defView.FindFirst(TreeScope.Children,
                new PropertyCondition(AutomationElement.ClassNameProperty, "SysListView32"));
            if (listView != null) return listView;
        }
        return null;
    }
}
