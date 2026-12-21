using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace AutoMotion.Models;

/// <summary>Aracın bir pencerede yapabileceği iş.</summary>
public enum WindowAction
{
    Close, Minimize, Maximize, SnapLeft, SnapRight, SnapTopLeft, SnapTopRight, SnapBottomLeft, SnapBottomRight, Nudge, BringBack, Shake, BringFront, Drag
}

/// <summary>Araçların kendi kendine pencerelerle oynama sıklığı.</summary>
public enum WindowPlayMode { Off, Rare, Often }

/// <summary>
/// Pencere düğmeleriyle etkileşimin saf kuralları: düğmenin yeri, yaslama alanı, sıklık ve
/// korunan uygulamalar. Kapatma her zaman kullanıcıya sorulur (bkz. MainWindow.WindowButtons).
/// </summary>
public static class WindowButtonRules
{
    /// <summary>Windows 10/11 başlık düğmesinin %100 ölçekteki yaklaşık genişliği ve başlık yüksekliği.</summary>
    public const double ButtonWidth = 46;
    public const double CaptionHeight = 30;
    public const double ArrivalPx = 40;
    public const double NudgePx = 60;
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(25);

    /// <summary>Kendi kendine modda öntanımlı izinli eylemler (kapatma bilerek yok).</summary>
    public static readonly WindowAction[] DefaultAutoActions =
        { WindowAction.Minimize, WindowAction.SnapLeft, WindowAction.SnapRight, WindowAction.Nudge };

    /// <summary>Her zaman dokunulmayan uygulamalar (süreç adı, küçük harf).</summary>
    public static readonly string[] BuiltInProtected =
        { "explorer", "taskmgr", "automotion", "lockapp", "searchhost", "startmenuexperiencehost", "shellexperiencehost", "applicationframehost" };

    public static bool IsSnap(WindowAction a) => a is WindowAction.SnapLeft or WindowAction.SnapRight
        or WindowAction.SnapTopLeft or WindowAction.SnapTopRight or WindowAction.SnapBottomLeft or WindowAction.SnapBottomRight;

    /// <summary>
    /// Aracın gideceği nokta. <paramref name="buttons"/> Windows'un bildirdiği başlık düğmeleri alanıdır
    /// (küçült, büyüt, kapat soldan sağa eşit parçalar); boşsa düğmeler sağ üstten tahmin edilir.
    /// </summary>
    public static Point TargetPoint(DesktopWindowRect window, WindowAction action, Rect buttons, double screenBottom)
    {
        if (action == WindowAction.BringBack)
            return new Point((window.Left + window.Right) / 2, screenBottom);
        if (action is WindowAction.Nudge or WindowAction.Shake or WindowAction.BringFront)
            return new Point(window.Left + (window.Right - window.Left) * 0.3, window.Top + CaptionHeight / 2);
        if (action == WindowAction.Drag) // araç yerde durur, başlık çubuğuna halat atar
            return new Point((window.Left + window.Right) / 2, screenBottom);

        bool known = !buttons.IsEmpty && buttons.Width >= 30 && buttons.Height > 0;
        double w = known ? buttons.Width / 3 : ButtonWidth;
        double right = known ? buttons.Right : window.Right;
        double y = known ? buttons.Top + buttons.Height / 2 : window.Top + CaptionHeight / 2;
        int slot = action switch
        {
            WindowAction.Close => 0,
            WindowAction.Minimize => 2,
            _ => 1 // büyütme ve yaslama: Windows 11'de yaslama düzeni büyüt düğmesinde açılır
        };
        return new Point(right - w * slot - w / 2, y);
    }

    /// <summary>Yaslama eyleminin pencereye vereceği alan (çalışma alanının yarısı ya da çeyreği).</summary>
    public static Rect SnapRect(WindowAction action, Rect work)
    {
        double hw = work.Width / 2, hh = work.Height / 2;
        return action switch
        {
            WindowAction.SnapLeft => new Rect(work.Left, work.Top, hw, work.Height),
            WindowAction.SnapRight => new Rect(work.Left + hw, work.Top, work.Width - hw, work.Height),
            WindowAction.SnapTopLeft => new Rect(work.Left, work.Top, hw, hh),
            WindowAction.SnapTopRight => new Rect(work.Left + hw, work.Top, work.Width - hw, hh),
            WindowAction.SnapBottomLeft => new Rect(work.Left, work.Top + hh, hw, work.Height - hh),
            WindowAction.SnapBottomRight => new Rect(work.Left + hw, work.Top + hh, work.Width - hw, work.Height - hh),
            _ => work
        };
    }

    public static bool Arrived(double x, double y, Point target) =>
        Math.Abs(x - target.X) <= ArrivalPx && Math.Abs(y - target.Y) <= ArrivalPx;

    /// <summary>Her 1.5 sn'lik denetimde yeni bir iş seçme olasılığı.</summary>
    public static double PickChance(WindowPlayMode mode) => mode switch
    {
        WindowPlayMode.Rare => 0.02,
        WindowPlayMode.Often => 0.06,
        _ => 0
    };

    /// <summary>Çekilen pencerenin varılacak yeri: ekranın ortasına doğru en fazla <paramref name="distance"/> px.</summary>
    public static double DragDestinationX(double windowCenterX, double screenWidth, double distance = 300)
    {
        double dir = windowCenterX < screenWidth / 2 ? 1 : -1;
        return Math.Clamp(windowCenterX + dir * distance, 40, Math.Max(40, screenWidth - 40));
    }

    public static TimeSpan Cooldown(WindowPlayMode mode) =>
        mode == WindowPlayMode.Often ? TimeSpan.FromMinutes(3) : TimeSpan.FromMinutes(10);

    /// <summary>Kendi kendine iş seçilebilir mi? İlk iş için son zaman boştur.</summary>
    public static bool CanAutoPick(WindowPlayMode mode, DateTime? lastUtc, DateTime nowUtc) =>
        mode != WindowPlayMode.Off && (lastUtc is not DateTime last || nowUtc - last >= Cooldown(mode) || nowUtc < last);

    /// <summary>Kendi kendine yapılabilecek eylemler: geri getirme hiçbir zaman, kapatma yalnız izin verilirse.</summary>
    public static List<WindowAction> AutoActions(IEnumerable<string> allowed)
    {
        var result = new List<WindowAction>();
        foreach (var name in allowed ?? Enumerable.Empty<string>())
            if (Enum.TryParse(name, true, out WindowAction a) && a != WindowAction.BringBack && !result.Contains(a))
                result.Add(a);
        return result;
    }

    public static WindowPlayMode ParseMode(string value) =>
        Enum.TryParse(value, true, out WindowPlayMode m) ? m : WindowPlayMode.Rare;

    /// <summary>Uygulama korunuyor mu? Yerleşik liste ve kullanıcının eklediği süreç adları (".exe" olsa da olur).</summary>
    public static bool IsProtected(string processName, IEnumerable<string> userList)
    {
        string p = Normalize(processName);
        if (p.Length == 0) return true;
        if (BuiltInProtected.Contains(p)) return true;
        return (userList ?? Enumerable.Empty<string>()).Any(u => Normalize(u) == p);
    }

    public static string Normalize(string name)
    {
        string n = (name ?? "").Trim().ToLowerInvariant();
        return n.EndsWith(".exe", StringComparison.Ordinal) ? n[..^4] : n;
    }
}
