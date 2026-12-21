using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using AutoMotion.Models;
using AutoMotion.Services;

namespace AutoMotion
{
    // Araca sağ tıklayınca açılan halka menü (eski açılır listenin yerini aldı).
    // Ayrı bir Popup penceresinde çizildiği için tıklama geçirgenliği (bkz. InteractiveSurfaces)
    // ona dokunmaz; boşluğa tıklayınca ya da Esc ile kapanır.
    public partial class MainWindow
    {
        private const double RadialSize = 300;
        private const double RadialRadius = 112;
        private const double RadialButtonSize = 66;

        private Popup radialPopup;

        private sealed record RadialAction(string Label, string Sub, Action Run, bool Danger = false, bool KeepOpen = false);

        private void ShowVehicleRadialMenu(Vehicle vehicle, bool trailerRing = false)
        {
            CloseRadialMenu();

            radialPopup = new Popup
            {
                AllowsTransparency = true,
                StaysOpen = false,
                Placement = PlacementMode.MousePoint,
                HorizontalOffset = -RadialSize / 2,
                VerticalOffset = -RadialSize / 2,
                PopupAnimation = PopupAnimation.Fade,
                Focusable = true,
            };
            radialPopup.Closed += (s, e) => radialPopup = null;

            var canvas = new Canvas { Width = RadialSize, Height = RadialSize, Background = Brushes.Transparent, Focusable = true };
            canvas.KeyDown += (s, e) => { if (e.Key == Key.Escape) CloseRadialMenu(); };
            radialPopup.Child = canvas;

            if (trailerRing) FillTrailerRing(canvas, vehicle);
            else FillMainRing(canvas, vehicle);
            radialPopup.IsOpen = true;
            canvas.Focus();
        }

        private void CloseRadialMenu()
        {
            if (radialPopup != null) radialPopup.IsOpen = false;
        }

        private void FillMainRing(Canvas canvas, Vehicle vehicle)
        {
            var actions = new List<RadialAction>
            {
                new(Loc.T(vehicle.IsLocked ? "radial.unlock" : "radial.lock"), "", () => ToggleVehicleLock(vehicle)),
                new(Loc.T(vehicle.IsFlying ? "radial.fly_off" : "radial.fly_on"), "", () => ToggleVehicleFly(vehicle)),
            };

            // Dorse dilimi yalnızca çekebilen araçta çıkar (tır çekicisinde yarı dorseler,
            // tarım traktöründe römorklar; bkz. TrailerHitch.AllowedTrailers).
            if (TrailerHitch.AllowedTrailers(vehicle.Type, vehicle.Brand).Count > 0)
            {
                actions.Add(new(Loc.T("radial.trailer"), "", () => FillTrailerRing(canvas, vehicle), KeepOpen: true));
            }

            var fuel = new Fuel("regular") { Cost = CurrentFuelPrice() };
            actions.Add(new(Loc.T("radial.fuel"), fuel.Cost > 0 ? "$" + fuel.Cost : "", () => BuyAndUseOn(new Fuel("regular") { Cost = CurrentFuelPrice() }, vehicle)));
            var repair = new RepairKit("standard");
            actions.Add(new(Loc.T("radial.repair"), "$" + repair.Cost, () => BuyAndUseOn(new RepairKit("standard"), vehicle)));

            actions.Add(new(Loc.T("radial.pc"), "", () => FillPcRing(canvas, vehicle), KeepOpen: true));

            // DeleteVehicle sürüş modunu kapatır ve çoklu seçimden de çıkarır.
            actions.Add(new(Loc.T("radial.delete"), "", () => DeleteVehicle(vehicle), Danger: true));

            if (gameCore.Items.Count > 0)
            {
                actions.Add(new(Loc.T("radial.item"), "", () => UseLastItemOn(vehicle)));
            }

            bool driving = drivenVehicle == vehicle;
            actions.Add(new(Loc.T(driving ? "radial.drive_stop" : "radial.drive"), "", () =>
            {
                if (drivenVehicle != null) StopDriving();
                if (!driving) StartDriving(vehicle);
            }));

            string title = string.IsNullOrWhiteSpace(vehicle.Name) ? vehicle.Type.ToUpperInvariant() : vehicle.Name;
            int fuelPct = vehicle.MaxFuel > 0 ? (int)Math.Round(100 * vehicle.Fuel / vehicle.MaxFuel) : 0;
            int hpPct = vehicle.MaxHP > 0 ? (int)Math.Round(100.0 * vehicle.HP / vehicle.MaxHP) : 0;
            DrawRing(canvas, actions, title, Loc.T("radial.fuel_pct", fuelPct) + "\n" + Loc.T("radial.hp_pct", hpPct));
        }

        /// <summary>Bilgisayar halkası: aracın yanındaki pencere, masaüstü simgeleri ve ayrıntılı merkez.</summary>
        private void FillPcRing(Canvas canvas, Vehicle vehicle)
        {
            PlayUiClick();
            var actions = new List<RadialAction>
            {
                new(Loc.T("radial.pc_windows"), "", () => FillNearWindowRing(canvas, vehicle), KeepOpen: true),
                new(Loc.T(desktopShownWindows.Count > 0 ? "radial.pc_restore_all" : "radial.pc_show_desktop"), "", () =>
                {
                    if (desktopShownWindows.Count > 0) RestoreDesktopWindows(vehicle);
                    else ShowDesktopWithVehicle(vehicle);
                }),
                new(Loc.T("radial.pc_files"), "", () => FillFilesRing(canvas, vehicle), KeepOpen: true),
                new(Loc.T("radial.pc_apps"), "", () => FillAppsRing(canvas, vehicle), KeepOpen: true),
                new(Loc.T("radial.pc_media"), "", () => FillMediaRing(canvas, vehicle), KeepOpen: true),
                new(Loc.T("radial.pc_system"), "", () => FillSystemRing(canvas, vehicle), KeepOpen: true),
                new(Loc.T("radial.pc_auto"), "", () => OpenWindowMenu(vehicle, PcTabAuto)),
                new(Loc.T("radial.pc_details"), "", () => OpenWindowMenu(vehicle)),
                new(Loc.T("radial.back"), "", () => { PlayUiClick(); FillMainRing(canvas, vehicle); }, KeepOpen: true),
            };
            DrawRing(canvas, actions, Loc.T("radial.pc"), "");
        }

        /// <summary>Dosya halkası: masaüstünden aç, taşı, kopyala, Geri Dönüşüm Kutusu'na at.</summary>
        private void FillFilesRing(Canvas canvas, Vehicle vehicle)
        {
            PlayUiClick();
            var actions = new List<RadialAction>
            {
                new(Loc.T("apps.open"), "", () => ShowDesktopOpenMenu(vehicle)),
                new(Loc.T("files.op_move"), "", () => ChooseDesktopItemFor(vehicle, PcFileOp.Move)),
                new(Loc.T("files.op_copy"), "", () => ChooseDesktopItemFor(vehicle, PcFileOp.Copy)),
                new(Loc.T("files.op_recycle"), "", () => ChooseDesktopItemFor(vehicle, PcFileOp.Recycle), Danger: true),
                new(Loc.T("radial.pc_details"), "", () => OpenWindowMenu(vehicle, PcTabFiles)),
                new(Loc.T("radial.back"), "", () => FillPcRing(canvas, vehicle), KeepOpen: true),
            };
            DrawRing(canvas, actions, Loc.T("radial.pc_files"), "");
        }

        /// <summary>Sistem halkası: ekran görüntüsü, kilitle, uyku, yeniden başlat, kapat (hepsi sorar).</summary>
        private void FillSystemRing(Canvas canvas, Vehicle vehicle)
        {
            PlayUiClick();
            var actions = new List<RadialAction>();
            foreach (PcSystemCommand c in Enum.GetValues<PcSystemCommand>())
            {
                var command = c;
                actions.Add(new(Loc.T("system." + c.ToString().ToLowerInvariant()), "", () => RequestSystemCommand(vehicle, command),
                    Danger: c is PcSystemCommand.Restart or PcSystemCommand.Shutdown));
            }
            actions.Add(new(Loc.T("radial.back"), "", () => FillPcRing(canvas, vehicle), KeepOpen: true));
            DrawRing(canvas, actions, Loc.T("radial.pc_system"), "");
        }

        /// <summary>Medya halkası: çal/duraklat, şarkı değiştir, ses.</summary>
        private void FillMediaRing(Canvas canvas, Vehicle vehicle)
        {
            PlayUiClick();
            var actions = new List<RadialAction>();
            foreach (PcMediaCommand c in Enum.GetValues<PcMediaCommand>())
            {
                var command = c;
                actions.Add(new(Loc.T("media." + c.ToString().ToLowerInvariant()), "", () => StartMediaJob(vehicle, command)));
            }
            actions.Add(new(Loc.T("radial.back"), "", () => FillPcRing(canvas, vehicle), KeepOpen: true));
            DrawRing(canvas, actions, Loc.T("radial.pc_media"), "");
        }

        /// <summary>Uygulama halkası: ilk altı hızlı eylem ve tüm uygulamalar.</summary>
        private void FillAppsRing(Canvas canvas, Vehicle vehicle)
        {
            PlayUiClick();
            var actions = new List<RadialAction>();
            foreach (var quick in quickActions.Take(6))
            {
                var q = quick;
                string label = q.Name.Length > 12 ? q.Name[..11] + "." : q.Name;
                actions.Add(new(label, "", () => StartLaunchJob(vehicle, q)));
            }
            actions.Add(new(Loc.T("radial.pc_all_apps"), "", () => OpenWindowMenu(vehicle, PcTabApps)));
            actions.Add(new(Loc.T("radial.back"), "", () => FillPcRing(canvas, vehicle), KeepOpen: true));
            DrawRing(canvas, actions, Loc.T("radial.pc_apps"), quickActions.Count == 0 ? Loc.T("radial.pc_no_quick") : "");
        }

        /// <summary>Aracın en yakınındaki pencere için hızlı eylemler; araç oraya gidip düğmeye basar.</summary>
        private void FillNearWindowRing(Canvas canvas, Vehicle vehicle)
        {
            PlayUiClick();
            if (!TryFindNearestWindow(vehicle, out IntPtr hwnd, out string windowTitle))
            {
                CloseRadialMenu();
                ShowToast(Loc.T("msg.win_none_near"));
                return;
            }

            RadialAction Act(string key, WindowAction a, bool danger = false) =>
                new(Loc.T(key), "", () => StartWindowJob(vehicle, hwnd, a, manual: true), Danger: danger);

            var actions = new List<RadialAction>
            {
                Act("winaction.minimize", WindowAction.Minimize),
                Act("winaction.maximize", WindowAction.Maximize),
                Act("winaction.snapleft", WindowAction.SnapLeft),
                Act("winaction.snapright", WindowAction.SnapRight),
                Act("winaction.nudge", WindowAction.Nudge),
                Act("winaction.drag", WindowAction.Drag),
                Act("winaction.shake", WindowAction.Shake),
                Act("winaction.bringfront", WindowAction.BringFront),
                Act("winaction.close", WindowAction.Close, danger: true),
                new(Loc.T("radial.back"), "", () => FillPcRing(canvas, vehicle), KeepOpen: true),
            };
            DrawRing(canvas, actions, Loc.T("radial.pc_windows"), windowTitle.Length > 18 ? windowTitle[..17] + "." : windowTitle);
        }

        private void ToggleVehicleLock(Vehicle vehicle)
        {
            vehicle.IsLocked = !vehicle.IsLocked;
            // Kilit aracı olduğu yerde dondurur (garaj ızgarasına ışınlamaz, bkz. ToggleLockBtn_Click).
            vehicle.DockX = -1;
            vehicle.DockY = -1;
            PlayUiClick();
        }

        private void ToggleVehicleFly(Vehicle vehicle)
        {
            vehicle.IsFlying = !vehicle.IsFlying;
            if (vehicle.IsFlying) vehicle.IsLocked = false;
            PlayUiClick();
        }

        private void UseLastItemOn(Vehicle vehicle)
        {
            if (gameCore.Items.Count > 0 && gameCore.UseItem(gameCore.Items.Count - 1, vehicle))
            {
                soundEngine.PlaySuccess();
                RefreshItemsList();
            }
        }

        private void FillTrailerRing(Canvas canvas, Vehicle vehicle)
        {
            PlayUiClick();
            var actions = new List<RadialAction>();
            foreach (var trailerKey in TrailerHitch.AllowedTrailers(vehicle.Type, vehicle.Brand))
            {
                string key = trailerKey;
                actions.Add(new(Vehicle.TrailerLabel(key), "", () => { if (vehicle.TryAttachTrailer(key)) PlayUiClick(); }));
            }
            if (!string.IsNullOrEmpty(vehicle.TrailerType))
            {
                actions.Add(new(Loc.T("ui.dorseyi_cikar"), "", () => { vehicle.TrailerType = ""; PlayUiClick(); }, Danger: true));
            }
            actions.Add(new(Loc.T("radial.back"), "", () => { PlayUiClick(); FillMainRing(canvas, vehicle); }, KeepOpen: true));
            DrawRing(canvas, actions, Loc.T("radial.trailer"), "");
        }

        /// <summary>Mağazadan alıp hemen bu araçta kullanır (para yetmezse hiçbir şey olmaz).</summary>
        private void BuyAndUseOn(Item item, Vehicle vehicle)
        {
            if (!TryPurchase(item)) return;
            gameCore.UseItem(gameCore.Items.Count - 1, vehicle);
            RefreshItemsList();
        }

        private void DrawRing(Canvas canvas, IList<RadialAction> actions, string title, string subtitle)
        {
            canvas.Children.Clear();
            double c = RadialSize / 2;

            var guide = new Ellipse
            {
                Width = RadialRadius * 2,
                Height = RadialRadius * 2,
                Stroke = new SolidColorBrush(Color.FromArgb(0xB0, 0xFF, 0xFF, 0xCC)),
                StrokeThickness = 3,
                StrokeDashArray = new DoubleCollection { 3, 2 },
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(guide, c - RadialRadius);
            Canvas.SetTop(guide, c - RadialRadius);
            canvas.Children.Add(guide);

            var hub = new Border
            {
                Width = 104,
                Height = 104,
                CornerRadius = new CornerRadius(52),
                Background = (Brush)FindResource("DarkBgBrush"),
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(3),
                IsHitTestVisible = false,
                Child = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = title, Foreground = (Brush)FindResource("LightBgBrush"), FontWeight = FontWeights.Bold, FontSize = 12, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(8, 0, 8, 2) },
                        new TextBlock { Text = subtitle, Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0xD6, 0xE8)), FontSize = 10, TextAlignment = TextAlignment.Center, Margin = new Thickness(6, 0, 6, 0) },
                    },
                },
            };
            Canvas.SetLeft(hub, c - 52);
            Canvas.SetTop(hub, c - 52);
            canvas.Children.Add(hub);

            for (int i = 0; i < actions.Count; i++)
            {
                var action = actions[i];
                var (dx, dy) = UiLayoutRules.RadialSlotOffset(i, actions.Count, RadialRadius);

                var content = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                content.Children.Add(new TextBlock { Text = action.Label, FontWeight = FontWeights.Bold, FontSize = 11, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = RadialButtonSize - 10 });
                if (!string.IsNullOrEmpty(action.Sub))
                    content.Children.Add(new TextBlock { Text = action.Sub, FontSize = 9, TextAlignment = TextAlignment.Center });

                var button = new Button
                {
                    Style = (Style)FindResource("RadialButton"),
                    Width = RadialButtonSize,
                    Height = RadialButtonSize,
                    Content = content,
                };
                if (action.Danger) button.Tag = "danger";
                System.Windows.Automation.AutomationProperties.SetName(button, action.Label);
                button.Click += (s, e) =>
                {
                    if (!action.KeepOpen) CloseRadialMenu();
                    action.Run();
                };

                Canvas.SetLeft(button, c + dx - RadialButtonSize / 2);
                Canvas.SetTop(button, c + dy - RadialButtonSize / 2);
                canvas.Children.Add(button);
            }
        }
    }
}
