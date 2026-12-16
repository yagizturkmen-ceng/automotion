using System;

namespace AutoMotion.Models;

/// <summary>Arayüz düzeni seçimi (ayarlarda saklanan anahtar).</summary>
public enum UiLayout
{
    /// <summary>Eski düzen: katlanır simge çubuğu ve sekmeli panel.</summary>
    Classic,
    /// <summary>Akıllı Dock: yazılı bölüm düğmeleri, her biri tek pencere açar.</summary>
    SmartDock,
}

/// <summary>Arayüz düzeni ve halka menü geometrisi (saf mantık, test edilebilir).</summary>
public static class UiLayoutRules
{
    public const string ClassicKey = "classic";
    public const string SmartDockKey = "dock";

    /// <summary>Bilinmeyen ya da boş anahtar varsayılan düzene (Akıllı Dock) düşer.</summary>
    public static UiLayout FromKey(string key) => (key ?? "").Trim().ToLowerInvariant() switch
    {
        ClassicKey => UiLayout.Classic,
        _ => UiLayout.SmartDock,
    };

    public static string ToKey(UiLayout layout) => layout switch
    {
        UiLayout.Classic => ClassicKey,
        _ => SmartDockKey,
    };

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
}
