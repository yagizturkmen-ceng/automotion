using System;
using System.Runtime.InteropServices;
using System.Windows;
using AutoMotion.Models;
using AutoMotion.Utilities;

namespace AutoMotion;

// Oyun kumandasıyla (XInput, ör. Xbox kumandası) sürüş: tetikler gaz/fren, sol çubuk yön,
// omuz düğmeleri vites, A korna, Y geri vites, X vites aralığı, B sürüşü bırakır, Start sürüşe başlar.
// Sürülen araç hasar alınca kumanda kısa süre titrer.
public partial class MainWindow
{
    [StructLayout(LayoutKind.Sequential)]
    private struct XInputGamepad
    {
        public ushort Buttons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short ThumbLX, ThumbLY, ThumbRX, ThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint PacketNumber;
        public XInputGamepad Gamepad;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputVibration
    {
        public ushort LeftMotor;
        public ushort RightMotor;
    }

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static extern int XInputGetState(int userIndex, out XInputState state);

    [DllImport("xinput1_4.dll", EntryPoint = "XInputSetState")]
    private static extern int XInputSetState(int userIndex, ref XInputVibration vibration);

    private bool gamepadEnabled = true;
    private bool gamepadUnavailable;
    private GamepadState gamepadState;
    private ushort gamepadPreviousButtons;
    private DateTime gamepadNextProbe = DateTime.MinValue.AddDays(1);
    private DateTime gamepadRumbleUntil = DateTime.MinValue.AddDays(1);
    private double gamepadLastHp = double.NaN;

    private void GamepadCheckBox_Click(object sender, RoutedEventArgs e)
    {
        SetGamepadEnabled(GamepadCheckBox.IsChecked == true);
        settings.Current.GamepadEnabled = gamepadEnabled;
        settings.Save();
        PlayUiClick();
    }

    private void SetGamepadEnabled(bool enabled)
    {
        gamepadEnabled = enabled;
        if (GamepadCheckBox != null) GamepadCheckBox.IsChecked = enabled;
        if (!enabled) StopGamepadRumble();
    }

    /// <summary>Oyun döngüsünden her karede çağrılır. Kumanda bağlı değilse 2 saniyede bir yoklar,
    /// çünkü bağlı olmayan kumandayı her karede sorgulamak pahalıdır.</summary>
    private void PollGamepad()
    {
        if (!gamepadEnabled || gamepadUnavailable) return;
        var now = DateTime.Now;
        if (!gamepadState.Connected && now < gamepadNextProbe) return;

        try
        {
            if (XInputGetState(0, out var raw) != 0)
            {
                if (gamepadState.Connected) gamepadPreviousButtons = 0;
                gamepadState = default;
                gamepadNextProbe = now.AddSeconds(2);
                return;
            }
            var pad = raw.Gamepad;
            gamepadState = new GamepadState(true, pad.Buttons, pad.LeftTrigger, pad.RightTrigger, pad.ThumbLX, pad.ThumbLY);
        }
        catch (Exception caught)
        {
            // xinput1_4.dll yoksa (çok eski Windows) özelliği bu oturum için kapat.
            gamepadUnavailable = true;
            ErrorLog.Write(caught, "Gamepad");
            return;
        }

        ushort pressed = GamepadMapping.Pressed(gamepadState.Buttons, gamepadPreviousButtons);
        gamepadPreviousButtons = gamepadState.Buttons;
        HandleGamepadButtons(pressed);
        UpdateGamepadRumble(now);
    }

    private void HandleGamepadButtons(ushort pressed)
    {
        if (pressed == 0) return;
        bool Has(ushort button) => (pressed & button) != 0;

        if (drivenVehicle == null)
        {
            if (Has(GamepadMapping.Start)) ToggleDriveBtn_Click(null, null);
            return;
        }

        if (Has(GamepadMapping.B) || Has(GamepadMapping.Start)) { StopDriving(); return; }
        if (Has(GamepadMapping.Back)) SwitchDrivenVehicle();
        if (drivenVehicle == null) return;
        if (Has(GamepadMapping.A)) soundEngine.PlayHorn(drivenVehicle.Type);
        if (Has(GamepadMapping.X)) RangeSwitchBtn_Click(null, null);
        if (Has(GamepadMapping.Y) && gearLayout.Slots.ContainsKey(-1))
            SetGear(drivenVehicle.Gear == -1 ? 0 : -1);
        if (Has(GamepadMapping.RightShoulder) || Has(GamepadMapping.LeftShoulder))
        {
            int next = gearLayout.Step(drivenVehicle.Gear, Has(GamepadMapping.RightShoulder) ? 1 : -1);
            if (next != drivenVehicle.Gear) SetGear(next);
        }
    }

    /// <summary>Klavye girdisi yoksa kumandanın eksenlerini kullanır.</summary>
    private void ApplyGamepadAxes(ref double vertical, ref double horizontal)
    {
        if (!gamepadEnabled || !gamepadState.Connected) return;
        var (padVertical, padHorizontal) = GamepadMapping.DriveAxes(gamepadState);
        if (vertical == 0) vertical = padVertical;
        if (horizontal == 0) horizontal = padHorizontal;
    }

    private void UpdateGamepadRumble(DateTime now)
    {
        double hp = drivenVehicle?.HP ?? double.NaN;
        if (!double.IsNaN(hp) && !double.IsNaN(gamepadLastHp) && hp < gamepadLastHp - 0.5)
        {
            double strength = Math.Clamp((gamepadLastHp - hp) / 20.0, 0.25, 1.0);
            var vibration = new XInputVibration { LeftMotor = (ushort)(65535 * strength), RightMotor = (ushort)(40000 * strength) };
            try { XInputSetState(0, ref vibration); } catch (Exception caught) { ErrorLog.Write(caught, "Gamepad"); }
            gamepadRumbleUntil = now.AddMilliseconds(250);
        }
        else if (now >= gamepadRumbleUntil && gamepadRumbleUntil > DateTime.MinValue.AddDays(1))
        {
            StopGamepadRumble();
        }
        gamepadLastHp = hp;
    }

    private void StopGamepadRumble()
    {
        gamepadRumbleUntil = DateTime.MinValue.AddDays(1);
        if (!gamepadState.Connected) return;
        var stop = new XInputVibration();
        try { XInputSetState(0, ref stop); } catch (Exception caught) { ErrorLog.Write(caught, "Gamepad"); }
    }
}
