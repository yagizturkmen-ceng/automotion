using System;

namespace AutoMotion.Models
{
    /// <summary>Bir XInput kumandasının anlık durumu (bağlı değilse Connected=false).</summary>
    public readonly record struct GamepadState(bool Connected, ushort Buttons, byte LeftTrigger, byte RightTrigger, short ThumbLX, short ThumbLY);

    /// <summary>Kumanda girdisini sürüş eksenlerine ve düğme basışlarına çevirir (saf mantık, testli).</summary>
    public static class GamepadMapping
    {
        public const ushort DpadUp = 0x0001, DpadDown = 0x0002, DpadLeft = 0x0004, DpadRight = 0x0008;
        public const ushort Start = 0x0010, Back = 0x0020;
        public const ushort LeftShoulder = 0x0100, RightShoulder = 0x0200;
        public const ushort A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;

        /// <summary>XInput'un önerdiği sol çubuk ölü bölgesi ve tetik eşiği.</summary>
        public const int StickDeadZone = 7849;
        public const int TriggerThreshold = 30;

        /// <summary>Çubuk eksenini ölü bölge dışında -1..1 aralığına ölçekler.</summary>
        public static double Axis(short value)
        {
            int magnitude = Math.Abs((int)value);
            if (magnitude <= StickDeadZone) return 0;
            double scaled = (magnitude - StickDeadZone) / (32767.0 - StickDeadZone);
            return Math.Sign(value) * Math.Min(1.0, scaled);
        }

        /// <summary>Tetiği eşik üstünde 0..1 aralığına ölçekler.</summary>
        public static double Trigger(byte value)
        {
            if (value <= TriggerThreshold) return 0;
            return (value - TriggerThreshold) / (255.0 - TriggerThreshold);
        }

        /// <summary>Sağ tetik gaz, sol tetik fren/geri; tetik basılı değilse sol çubuğun dikeyi (uçan araçlar için).
        /// Yön sol çubuğun yatayı, o da boşsa yön tuşları.</summary>
        public static (double Vertical, double Horizontal) DriveAxes(GamepadState state)
        {
            if (!state.Connected) return (0, 0);
            double vertical = Trigger(state.RightTrigger) - Trigger(state.LeftTrigger);
            if (vertical == 0) vertical = Axis(state.ThumbLY);
            if (vertical == 0)
                vertical = ((state.Buttons & DpadUp) != 0 ? 1 : 0) - ((state.Buttons & DpadDown) != 0 ? 1 : 0);

            double horizontal = Axis(state.ThumbLX);
            if (horizontal == 0)
                horizontal = ((state.Buttons & DpadRight) != 0 ? 1 : 0) - ((state.Buttons & DpadLeft) != 0 ? 1 : 0);
            return (vertical, horizontal);
        }

        /// <summary>Bu karede yeni basılan düğmeler (önceki karede basılı olmayanlar).</summary>
        public static ushort Pressed(ushort now, ushort previous) => (ushort)(now & ~previous);
    }
}
