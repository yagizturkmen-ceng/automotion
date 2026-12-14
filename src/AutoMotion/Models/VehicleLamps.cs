using System.Collections.Generic;

namespace AutoMotion.Models;

/// <summary>Bir aracın far ve stop lambasının görsel üzerindeki yeri: görsel SOLA bakar, değerler
/// sol üst köşeden genişliğin/yüksekliğin kesri olarak.</summary>
public readonly record struct LampSpec(double HeadX, double HeadY, double TailX, double TailY);

/// <summary>
/// Her araç görselinin lamba konumları. Değerler görsellerin pikselleri tek tek incelenerek
/// ölçüldü (far camı ve stop lambasının ortası). Görsel boyutuna oranlı oldukları için araç
/// boyutu ya da ölçeği değişse de lambalar yerinde kalır.
/// </summary>
public static class VehicleLamps
{
    private static readonly Dictionary<string, LampSpec> ByVariant = new()
    {
        { "car:sedan", new(0.035, 0.505, 0.940, 0.420) },
        { "car:sport", new(0.035, 0.545, 0.935, 0.420) },
        { "car:luxury", new(0.030, 0.500, 0.920, 0.390) },
        { "car:pickup", new(0.025, 0.435, 0.975, 0.410) },
        { "car:ambulance", new(0.040, 0.590, 0.970, 0.555) },
        { "bus:camper", new(0.035, 0.635, 0.982, 0.610) },
        { "bus:coach", new(0.055, 0.770, 0.978, 0.670) },
        { "bus:intercity", new(0.025, 0.720, 0.965, 0.665) },
        { "bus:midi", new(0.042, 0.760, 0.980, 0.660) },
        { "motorcycle:race", new(0.105, 0.465, 0.862, 0.410) },
        { "motorcycle:sport", new(0.120, 0.500, 0.860, 0.400) },
        { "tractor:farm", new(0.115, 0.460, 0.899, 0.390) },
        // Kepçenin farları kabin tavanının önünde; arkada tamponda kırmızı lamba.
        { "tractor:dozer", new(0.515, 0.055, 0.990, 0.640) },
        { "truck:crane", new(0.062, 0.730, 0.969, 0.852) },
        { "truck:firetruck", new(0.023, 0.640, 0.978, 0.655) },
        { "truck:freight", new(0.032, 0.850, 0.968, 0.813) },
        { "truck:hauler", new(0.030, 0.740, 0.963, 0.805) },
        { "truck:rig", new(0.040, 0.810, 0.981, 0.812) },
    };

    /// <summary>Kullanıcının içe aktardığı görseller gibi ölçülmemiş varyantlar için tip başına tahmin.</summary>
    public static LampSpec TypeDefault(string type) => type switch
    {
        "car" => new(0.030, 0.500, 0.950, 0.420),
        "truck" => new(0.030, 0.780, 0.970, 0.810),
        "bus" => new(0.035, 0.740, 0.975, 0.660),
        "motorcycle" => new(0.110, 0.480, 0.862, 0.410),
        "tractor" => new(0.110, 0.450, 0.900, 0.400),
        _ => new(0.030, 0.500, 0.970, 0.500)
    };

    public static IEnumerable<string> MeasuredKeys => ByVariant.Keys;

    public static LampSpec For(string type, string brand)
    {
        string key = $"{type}:{VehicleVisuals.MigrateBrandKey(type, brand)}";
        return ByVariant.TryGetValue(key, out var spec) ? spec : TypeDefault(type);
    }

    /// <summary>Görsel üzerindeki bir noktanın, görselin ortasına göre ekrandaki kayması.
    /// mirrorScaleX: 1 = görsel olduğu gibi (sola bakıyor), -1 = aynalı (sağa bakıyor); arası,
    /// dönüş anındaki geçiş.</summary>
    public static (double dx, double dy) Offset(double xFrac, double yFrac, double artWidth, double artHeight, double mirrorScaleX)
        => (mirrorScaleX * (xFrac - 0.5) * artWidth, (yFrac - 0.5) * artHeight);
}
