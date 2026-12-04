namespace AutoMotion.Models;

/// <summary>
/// Pet'in masaüstü bağlamına tepkisi için saf kurallar (Win32'den bağımsız, test edilebilir).
/// - Tam ekran pencere algılanınca pet gizlenir (oyun/sunum sırasında rahatsız etmez).
/// - Açık IDE süreci algılanınca kısa bir tepki metni seçilir.
/// </summary>
public static class PetContextRules
{
    /// <summary>Pencere kenarları ekran kenarından bu kadar piksel içerideyse tam ekran sayılır.</summary>
    public const double FullscreenTolerancePx = 2;

    public static bool IsFullscreen(double left, double top, double right, double bottom,
                                    double screenWidth, double screenHeight)
    {
        if (screenWidth <= 0 || screenHeight <= 0) return false;
        return right - left >= screenWidth - FullscreenTolerancePx
            && bottom - top >= screenHeight - FullscreenTolerancePx;
    }

    /// <summary>Süreç adına göre Loc anahtarı döndürür; tanınmayan süreçlerde boş metin.</summary>
    public static string IdeReactionKey(string processName)
    {
        switch ((processName ?? "").ToLowerInvariant())
        {
            case "devenv": return "pet.ide.visual_studio";
            case "code": return "pet.ide.vscode";
            case "idea64": return "pet.ide.intellij";
            case "studio64": return "pet.ide.android_studio";
            default: return "";
        }
    }

    /// <summary>Boşta süresi eşiği aşınca bir kez "uyudu" duyurulur; etkinlik olunca tekrar hazır olur.</summary>
    public const double SleepAfterIdleMinutes = 5;

    public static bool ShouldAnnounceSleep(double idleMinutes, bool drivingVehicle, bool alreadyAnnounced)
    {
        return !drivingVehicle && !alreadyAnnounced && idleMinutes > SleepAfterIdleMinutes;
    }
}
