using System;

namespace AutoMotion.Models;

/// <summary>Arayüz düzeni seçimi (ayarlarda saklanan anahtar).</summary>
public enum UiLayout
{
    /// <summary>Eski düzen: katlanır simge çubuğu ve sekmeli panel.</summary>
    Classic,
    /// <summary>Akıllı Dock: yazılı bölüm düğmeleri, her biri tek pencere açar.</summary>
    SmartDock,
    /// <summary>Kontrol Merkezi: tek düğme, ekranın ortasında geniş tek pencere.</summary>
    ControlCenter,
    /// <summary>Kenar çekmecesi: sağ kenardaki tutamaçtan açılan panel.</summary>
    EdgeDrawer,
}

/// <summary>Arayüz düzeni ve halka menü geometrisi (saf mantık, test edilebilir).</summary>
public static class UiLayoutRules
{
    public const string ClassicKey = "classic";
    public const string SmartDockKey = "dock";
    public const string ControlCenterKey = "center";
    public const string EdgeDrawerKey = "drawer";

    /// <summary>Kontrol Merkezi düzeninde panelin genişliği.</summary>
    public const double ControlCenterWidth = 620;
    /// <summary>Diğer düzenlerde panelin genişliği (XAML'daki varsayılan).</summary>
    public const double DefaultPanelWidth = 340;
    /// <summary>Kenar çekmecesinin tutamacına bırakılan pay.</summary>
    public const double DrawerHandleWidth = 40;
    /// <summary>Üst dock'un altında bırakılan pay.</summary>
    public const double TopMargin = 70;

    /// <summary>Bilinmeyen ya da boş anahtar varsayılan düzene (Akıllı Dock) düşer.</summary>
    public static UiLayout FromKey(string key) => (key ?? "").Trim().ToLowerInvariant() switch
    {
        ClassicKey => UiLayout.Classic,
        ControlCenterKey => UiLayout.ControlCenter,
        EdgeDrawerKey => UiLayout.EdgeDrawer,
        _ => UiLayout.SmartDock,
    };

    public static string ToKey(UiLayout layout) => layout switch
    {
        UiLayout.Classic => ClassicKey,
        UiLayout.ControlCenter => ControlCenterKey,
        UiLayout.EdgeDrawer => EdgeDrawerKey,
        _ => SmartDockKey,
    };

    /// <summary>Panelin yerini kullanıcı mı seçer (sürükleyip bıraktığı yerde mi kalır)?</summary>
    public static bool IsFreePlacement(UiLayout layout) => layout is UiLayout.Classic or UiLayout.SmartDock;

    /// <summary>
    /// Kontrol Merkezi ve kenar çekmecesinde panelin açılırken konacağı yer. Serbest düzenlerde
    /// null döner (panel kullanıcının bıraktığı yerde kalır).
    /// </summary>
    public static (double left, double top)? PanelPlacement(UiLayout layout, double screenWidth, double panelWidth)
    {
        switch (layout)
        {
            case UiLayout.ControlCenter:
                return (Math.Max(0, (screenWidth - panelWidth) / 2), TopMargin + 20);
            case UiLayout.EdgeDrawer:
                return (Math.Max(0, screenWidth - panelWidth - DrawerHandleWidth), TopMargin);
            default:
                return null;
        }
    }

    /// <summary>
    /// Halka menüde <paramref name="index"/>. dilimin merkeze göre konumu. İlk dilim tepede,
    /// sonrakiler saat yönünde eşit aralıkla dizilir.
    /// </summary>
    public static (double dx, double dy) RadialSlotOffset(int index, int count, double radius)
    {
        if (count <= 0) return (0, 0);
        double angle = -Math.PI / 2 + 2 * Math.PI * index / count;
        return (radius * Math.Cos(angle), radius * Math.Sin(angle));
    }

    /// <summary>HUD çubuğunun doluluk oranı (0-1). En büyük değer sıfır ya da eksiyse boş çubuk.</summary>
    public static double BarFraction(double value, double max)
    {
        if (max <= 0 || double.IsNaN(value)) return 0;
        return Math.Clamp(value / max, 0, 1);
    }

    /// <summary>Vites etiketi: -1 = R, 0 = N, ileri vitesler numarasıyla.</summary>
    public static string GearLabel(int gear) => gear switch
    {
        -1 => "R",
        0 => "N",
        _ => gear.ToString(System.Globalization.CultureInfo.InvariantCulture)
    };

    /// <summary>1-8 rakam tuşunun seçili araçta yaptığı hızlı işlem (halka menüdeki sırayla).</summary>
    /// <summary>Oyun HUD şeridinin üst kenarı: üst çubuk görünürse onun altına iner, böylece ikisi üst üste binmez.</summary>
    public static double HudTopBelowDock(double dockTop, double dockHeight, bool dockVisible) =>
        dockVisible && dockHeight > 0 ? dockTop + dockHeight + 6 : dockTop;

    public static QuickAction QuickActionForDigit(int digit) =>
        digit is >= 1 and <= 8 ? (QuickAction)digit : QuickAction.None;
}

/// <summary>Seçili araç için 1-8 tuşlarıyla yapılan hızlı işlemler.</summary>
public enum QuickAction
{
    None = 0,
    Lock = 1,
    Fly = 2,
    Trailer = 3,
    Fuel = 4,
    Repair = 5,
    Item = 6,
    Drive = 7,
    Delete = 8
}
