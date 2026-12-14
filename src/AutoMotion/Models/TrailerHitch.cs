using System;
using System.Collections.Generic;

namespace AutoMotion.Models;

/// <summary>
/// Dorse ve römork bağlama kuralları ve hizalama geometrisi (saf mantık, test edilebilir).
///
/// Kural: yarı dorseler (açık kasa, tanker) yalnızca tır çekicilerine (beşinci teker), römorklar
/// (tarım römorkları) yalnızca tarım traktörüne (çeki kancası) bağlanır. Otomobil, otobüs,
/// motosiklet, itfaiye, mobil vinç ve kepçe hiçbir şey çekemez.
///
/// Bağlama noktaları görsellerden piksel piksel ölçüldü ve görsel boyutuna ORANLI tutulur, böylece
/// araç ölçeği değişse de nokta aynı yerde kalır. Çekiciler kaynak görselde sola bakar (arka sağda);
/// dorse noktaları çeki tarafı solda olacak şekilde verilir (çeki oku sağda çizilmiş görselde x aynalanır).
/// </summary>
public static class TrailerHitch
{
    /// <summary>Görsel içindeki oransal nokta (0-1): X soldan, Y üstten.</summary>
    public readonly record struct Point01(double X, double Y);

    /// <summary>Yarı dorseler: beşinci tekere oturan şahin (kingpin) ile bağlanır.</summary>
    private static readonly HashSet<string> SemiTrailers = new() { "flatbed", "tanker" };

    /// <summary>Römorklar: çeki okunun gözü traktörün çeki kancasına takılır.</summary>
    private static readonly HashSet<string> DrawbarTrailers = new() { "equipment", "wagon" };

    /// <summary>
    /// Çekicinin bağlama noktası. Tır: beşinci teker tablasının üst yüzeyi, kilit merkezi (arka aksın
    /// biraz önü). Traktör: arka çeki kancasının pimi.
    /// </summary>
    private static readonly Dictionary<string, Point01> TowPoints = new()
    {
        { "truck:hauler",  new Point01(540.0 / 730.0, 324.0 / 496.0) },
        { "truck:rig",     new Point01(515.0 / 694.0, 337.0 / 492.0) },
        { "truck:freight", new Point01(505.0 / 686.0, 344.0 / 500.0) },
        { "tractor:farm",  new Point01(678.0 / 696.0, 355.0 / 436.0) },
    };

    /// <summary>
    /// Dorsenin bağlama noktası (çeki tarafı solda). Yarı dorse: şahin pimi hizasında ön şasinin alt
    /// yüzeyi. Römork: çeki okunun gözü.
    /// </summary>
    private static readonly Dictionary<string, Point01> TrailerPoints = new()
    {
        { "flatbed",   new Point01(145.0 / 1158.0, 214.0 / 360.0) },
        { "tanker",    new Point01(145.0 / 1166.0, 281.0 / 406.0) },
        { "equipment", new Point01(12.0 / 994.0, 252.0 / 348.0) },
        // Görselde çeki oku sağda (x = 948 / 958); çeki tarafı solda olacak şekilde aynalandı.
        { "wagon",     new Point01(1.0 - 948.0 / 958.0, 343.0 / 456.0) },
    };

    /// <summary>Dorse, bağlama noktası etrafında en çok bu kadar eğilir (derece).</summary>
    public const double MaxPitchDegrees = 6.0;

    public static bool IsSemiTrailer(string trailerType) => trailerType != null && SemiTrailers.Contains(trailerType);
    public static bool IsDrawbarTrailer(string trailerType) => trailerType != null && DrawbarTrailers.Contains(trailerType);

    private static string Key(string type, string brand) => $"{type}:{VehicleVisuals.MigrateBrandKey(type, brand ?? "")}";

    /// <summary>Tır çekicisi mi (beşinci tekerli)?</summary>
    public static bool IsSemiTractor(string type, string brand) => type == "truck" && TowPoints.ContainsKey(Key(type, brand));

    /// <summary>Tarım traktörü mü (çeki kancalı)?</summary>
    public static bool IsFarmTractor(string type, string brand) => type == "tractor" && TowPoints.ContainsKey(Key(type, brand));

    /// <summary>Bu araç bu dorseyi/römorku çekebilir mi?</summary>
    public static bool CanTow(string type, string brand, string trailerType)
    {
        if (IsSemiTrailer(trailerType)) return IsSemiTractor(type, brand);
        if (IsDrawbarTrailer(trailerType)) return IsFarmTractor(type, brand);
        return false;
    }

    /// <summary>Aracın takabileceği dorseler (katalog sırasıyla); çekemeyen araçta boş.</summary>
    public static List<string> AllowedTrailers(string type, string brand)
    {
        var list = new List<string>();
        foreach (var trailer in Vehicle.TrailerCatalog.Keys)
            if (CanTow(type, brand, trailer)) list.Add(trailer);
        return list;
    }

    public static bool TryGetTowPoint(string type, string brand, out Point01 point) => TowPoints.TryGetValue(Key(type, brand), out point);
    public static bool TryGetTrailerPoint(string trailerType, out Point01 point) => TrailerPoints.TryGetValue(trailerType ?? "", out point);

    /// <summary>Dorsenin çizim yerleşimi: merkezi (çekici görselinin merkezine göre, ekran pikseli)
    /// ve dönüş açısı (derece).</summary>
    public readonly record struct Placement(double CenterX, double CenterY, double AngleDegrees, double PitchDegrees);

    /// <summary>
    /// Dorseyi çekicinin bağlama noktasına tam oturtur.
    ///
    /// Önce kaynak yönde (çekici sola bakıyor) hesaplanır: dorsenin bağlama noktası çekicininkiyle
    /// çakışır, dorse bu nokta etrafında tekerlekleri zemine değecek kadar eğilir (en çok
    /// <see cref="MaxPitchDegrees"/>). Sonra bütün düzen aynalama (mirror, -1..1) ve çekicinin gövde
    /// açısıyla (eğim, kenara tırmanma) birlikte döndürülür; böylece dönüşte ve eğimde bağlantı kopmaz.
    /// </summary>
    /// <param name="towWidth">Çekici görselinin çizim genişliği.</param>
    /// <param name="towHeight">Çekici görselinin çizim yüksekliği.</param>
    /// <param name="towPoint">Çekicinin bağlama noktası (kaynak yön).</param>
    /// <param name="groundBelowCenter">Zeminin, çekici görsel merkezinin ne kadar altında kaldığı.</param>
    /// <param name="trailerWidth">Dorsenin çizim genişliği.</param>
    /// <param name="trailerHeight">Dorsenin çizim yüksekliği.</param>
    /// <param name="trailerPoint">Dorsenin bağlama noktası (çeki tarafı solda).</param>
    /// <param name="axleX">Dorse akslarının ortalama yatay konumu (0-1, çeki tarafı solda).</param>
    /// <param name="mirror">Çekicinin aynalaması: +1 sola bakıyor (kaynak), -1 sağa bakıyor.</param>
    /// <param name="bodyAngleDegrees">Çekicinin gövde açısı (derece, saat yönü pozitif).</param>
    public static Placement Place(double towWidth, double towHeight, Point01 towPoint, double groundBelowCenter,
                                  double trailerWidth, double trailerHeight, Point01 trailerPoint, double axleX,
                                  double mirror, double bodyAngleDegrees)
    {
        // Kaynak yönde, çekici merkezine göre bağlama noktası.
        double px = (towPoint.X - 0.5) * towWidth;
        double py = (towPoint.Y - 0.5) * towHeight;

        // Eğimsiz dorse merkezi: bağlama noktaları çakışacak şekilde.
        double cx = px - (trailerPoint.X - 0.5) * trailerWidth;
        double cy = py - (trailerPoint.Y - 0.5) * trailerHeight;

        // Tekerleklerin zemine değmesi için gereken eğim (bağlama noktası etrafında).
        double lever = (axleX - trailerPoint.X) * trailerWidth;
        double wheelBottom = py + (1.0 - trailerPoint.Y) * trailerHeight;
        double pitch = 0;
        if (lever > 1e-6)
        {
            pitch = Math.Atan2(groundBelowCenter - wheelBottom, lever) * 180.0 / Math.PI;
            pitch = Math.Clamp(pitch, -MaxPitchDegrees, MaxPitchDegrees);
        }

        (cx, cy) = Rotate(cx - px, cy - py, pitch);
        cx += px;
        cy += py;

        // Aynalama bütün düzeni çekicinin merkezinden yansıtır; eğim yönü de aynayla döner.
        cx *= mirror;
        double signedPitch = mirror < 0 ? -pitch : pitch;

        // Çekicinin gövde açısı: dorse de aynı merkez etrafında döner.
        (cx, cy) = Rotate(cx, cy, bodyAngleDegrees);
        return new Placement(cx, cy, bodyAngleDegrees + signedPitch, signedPitch);
    }

    /// <summary>Ekran koordinatında (y aşağı) saat yönünde döndürme, WPF RotateTransform ile aynı.</summary>
    public static (double X, double Y) Rotate(double x, double y, double degrees)
    {
        double r = degrees * Math.PI / 180.0;
        double c = Math.Cos(r), s = Math.Sin(r);
        return (x * c - y * s, x * s + y * c);
    }
}
