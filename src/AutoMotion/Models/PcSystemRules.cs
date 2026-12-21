using System;

namespace AutoMotion.Models;

/// <summary>Araçla verilebilen sistem komutları.</summary>
public enum PcSystemCommand { Screenshot, Lock, Sleep, Restart, Shutdown }

/// <summary>
/// Sistem komutlarının saf kuralları: hangisi önce sorulur, hangisi geri sayımla gelir.
/// Ekran görüntüsü dışındaki her komut her seferinde sorulur ve iptal edilebilen 10 sn'lik
/// geri sayımdan sonra çalışır. Kapatma/yeniden başlatma zorlamasızdır: kaydedilmemiş işi olan
/// uygulama Windows'un sorusunu gösterir ve durdurabilir.
/// </summary>
public static class PcSystemRules
{
    public const int CountdownSeconds = 10;

    public static bool NeedsConfirm(PcSystemCommand c) => c != PcSystemCommand.Screenshot;

    public static int Countdown(PcSystemCommand c) => NeedsConfirm(c) ? CountdownSeconds : 0;

    /// <summary>Geri sayımda kalan saniye (0'ın altına inmez).</summary>
    public static int Remaining(DateTime startUtc, DateTime nowUtc, int seconds) =>
        Math.Max(0, seconds - (int)Math.Floor((nowUtc - startUtc).TotalSeconds));
}
