using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion;

/// <summary>
/// Bilgisayar merkezi > Medya: çal/duraklat, sonraki, önceki ve ses. Araç ekranın sağ alt köşesine
/// (saat ve ses simgesinin yanına) sürer, üstünden notalar yükselir, sonra tuşa basar.
/// Yalnızca medya ve ses tuşları gönderilir; başka hiçbir sistem ayarı değişmez.
/// </summary>
public partial class MainWindow
{
    [DllImport("user32.dll")]
    private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extraInfo);

    private const uint KeyEventKeyUp = 0x0002;

    private void StartMediaJob(Vehicle vehicle, PcMediaCommand command)
    {
        var corner = new Point(Math.Max(0, RenderCanvas.ActualWidth - 90), RenderCanvas.ActualHeight - 20);
        StartDriveJob(vehicle, corner, () => SendMediaKey(command), v => MediaShow(v, command),
            TimeSpan.FromSeconds(12), null);
    }

    private static void SendMediaKey(PcMediaCommand command)
    {
        byte vk = PcMediaRules.VirtualKey(command);
        for (int i = 0; i < PcMediaRules.Presses(command); i++)
        {
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, KeyEventKeyUp, UIntPtr.Zero);
        }
    }

    /// <summary>Araç zıplar gibi korna çalar, üstünden komutun işareti ve notalar yükselir.</summary>
    private void MediaShow(Vehicle v, PcMediaCommand command)
    {
        soundEngine?.PlayHorn(v.Type);
        int count = lowEffectsMode ? 1 : 3;
        for (int i = 0; i < count; i++)
        {
            string glyph = i == 0 ? PcMediaRules.Glyph(command) : "\u266B";
            FloatGlyph(glyph, v.X - 8 + i * 14, VehicleTopY(v) - 18, i * 180);
        }
    }

    /// <summary>Tuvalde yükselip sönen tek bir işaret (piksel yazı, siyah gölge).</summary>
    private void FloatGlyph(string text, double x, double y, int delayMs)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            IsHitTestVisible = false,
            Opacity = 0,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 0, ShadowDepth = 2, Direction = 315, Opacity = 1 },
        };
        label.SetResourceReference(TextBlock.ForegroundProperty, "BeykentYellowBrush");
        label.FontFamily = new FontFamily("Segoe UI Symbol");
        Canvas.SetLeft(label, x);
        Canvas.SetTop(label, y);
        RenderCanvas.Children.Add(label);

        var begin = TimeSpan.FromMilliseconds(delayMs);
        var rise = new DoubleAnimation { From = 0, To = -34, BeginTime = begin, Duration = TimeSpan.FromMilliseconds(900) };
        var fade = new DoubleAnimationUsingKeyFrames { BeginTime = begin };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(600))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(900))));
        fade.Completed += (s, e) => RenderCanvas.Children.Remove(label);
        var move = new TranslateTransform();
        label.RenderTransform = move;
        move.BeginAnimation(TranslateTransform.YProperty, rise);
        label.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private UIElement BuildMediaTab()
    {
        var body = new StackPanel();
        body.Children.Add(MenuHeader("media.controls"));
        var row = new WrapPanel();
        foreach (PcMediaCommand c in Enum.GetValues<PcMediaCommand>())
        {
            var command = c;
            row.Children.Add(MenuButton("media." + c.ToString().ToLowerInvariant(), (s, e) => StartMediaJob(SelectedMenuVehicle(), command)));
        }
        body.Children.Add(row);
        body.Children.Add(MenuNote("media.note"));
        return body;
    }
}
