using System.Collections.Generic;

namespace AutoMotion.Models
{
    public enum HotkeyAction { ToggleWindow, CallVehicle, Horn, TogglePause }

    /// <summary>Sistem genelinde çalışan tek bir kısayol: kimlik, değiştirici tuşlar, sanal tuş kodu ve eylem.</summary>
    public readonly record struct HotkeyBinding(int Id, uint Modifiers, uint VirtualKey, HotkeyAction Action);

    /// <summary>
    /// Uygulama arka plandayken de çalışan kısayollar (saf mantık, testli). Hepsi Ctrl+Alt ile başlar;
    /// böylece başka uygulamaların tek tuşlu kısayollarıyla çakışma olasılığı düşük kalır.
    /// </summary>
    public static class GlobalHotkeys
    {
        public const uint ModAlt = 0x0001;
        public const uint ModControl = 0x0002;
        public const uint ModNoRepeat = 0x4000;
        public const int BaseId = 0xA100;

        private const uint CtrlAlt = ModControl | ModAlt | ModNoRepeat;

        public static readonly IReadOnlyList<HotkeyBinding> Defaults = new[]
        {
            new HotkeyBinding(BaseId, CtrlAlt, 0x47, HotkeyAction.ToggleWindow), // G
            new HotkeyBinding(BaseId + 1, CtrlAlt, 0x51, HotkeyAction.CallVehicle), // Q
            new HotkeyBinding(BaseId + 2, CtrlAlt, 0x48, HotkeyAction.Horn), // H
            new HotkeyBinding(BaseId + 3, CtrlAlt, 0x50, HotkeyAction.TogglePause), // P
        };

        /// <summary>WM_HOTKEY ile gelen kimliğin eylemini döndürür; bizim kısayolumuz değilse null.</summary>
        public static HotkeyAction? Find(int id)
        {
            foreach (var binding in Defaults)
                if (binding.Id == id) return binding.Action;
            return null;
        }
    }
}
