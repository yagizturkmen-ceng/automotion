namespace AutoMotion.Models;

/// <summary>Araçla verilebilen medya komutları.</summary>
public enum PcMediaCommand { PlayPause, Next, Previous, VolumeUp, VolumeDown, Mute }

/// <summary>Medya komutlarının saf kuralları: hangi sanal tuş, kaç kez ve araç üstünde hangi işaret.</summary>
public static class PcMediaRules
{
    /// <summary>Windows sanal tuş kodu (VK_MEDIA_*, VK_VOLUME_*).</summary>
    public static byte VirtualKey(PcMediaCommand c) => c switch
    {
        PcMediaCommand.PlayPause => 0xB3,
        PcMediaCommand.Next => 0xB0,
        PcMediaCommand.Previous => 0xB1,
        PcMediaCommand.VolumeUp => 0xAF,
        PcMediaCommand.VolumeDown => 0xAE,
        _ => 0xAD // Mute
    };

    /// <summary>Ses tuşu bir basışta %2 değiştirir; araç bir seferde yaklaşık %10 açar/kısar.</summary>
    public static int Presses(PcMediaCommand c) =>
        c is PcMediaCommand.VolumeUp or PcMediaCommand.VolumeDown ? 5 : 1;

    /// <summary>Aracın üstünde yükselen işaret.</summary>
    public static string Glyph(PcMediaCommand c) => c switch
    {
        PcMediaCommand.PlayPause => "\u266A",
        PcMediaCommand.Next => ">>",
        PcMediaCommand.Previous => "<<",
        PcMediaCommand.VolumeUp => "+",
        PcMediaCommand.VolumeDown => "-",
        _ => "x"
    };
}
