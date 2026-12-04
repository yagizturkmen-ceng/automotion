using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AutoMotion.Services;

namespace AutoMotion
{
    // İlk açılış rehberi ve hata özeti penceresi.
    public partial class MainWindow
    {
        private static readonly string[] OnboardingKeys =
        {
            "onboard.step1", "onboard.step2", "onboard.step3", "onboard.step4"
        };

        private void ShowOnboardingIfNeeded()
        {
            if (settings.Current.OnboardingDone) return;
            ShowOnboarding();
        }

        private void ShowOnboarding()
        {
            int step = 0;
            var text = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 12) };
            var counter = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(255, 214, 64)), FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
            var next = new Button { Padding = new Thickness(14, 4, 14, 4), Margin = new Thickness(8, 0, 0, 0) };
            var skip = new Button { Content = Loc.T("onboard.skip"), Padding = new Thickness(10, 4, 10, 4) };
            var buttons = new DockPanel { LastChildFill = false };
            DockPanel.SetDock(counter, Dock.Left);
            DockPanel.SetDock(next, Dock.Right);
            DockPanel.SetDock(skip, Dock.Right);
            buttons.Children.Add(counter);
            buttons.Children.Add(next);
            buttons.Children.Add(skip);
            var card = new Border
            {
                Width = 380,
                Background = new SolidColorBrush(Color.FromRgb(20, 28, 40)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(255, 214, 64)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(18),
                Child = new StackPanel { Children = { new TextBlock { Text = Loc.T("onboard.title"), FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8) }, text, buttons } }
            };
            Canvas.SetLeft(card, (RenderCanvas.ActualWidth - 380) / 2);
            Canvas.SetTop(card, RenderCanvas.ActualHeight * 0.3);
            Panel.SetZIndex(card, 9500);
            RenderCanvas.Children.Add(card);

            void Show()
            {
                text.Text = Loc.T(OnboardingKeys[step]);
                counter.Text = $"{step + 1} / {OnboardingKeys.Length}";
                next.Content = Loc.T(step == OnboardingKeys.Length - 1 ? "onboard.finish" : "onboard.next");
            }
            void Close()
            {
                RenderCanvas.Children.Remove(card);
                settings.Current.OnboardingDone = true;
                settings.Save();
            }
            next.Click += (_, _) => { if (++step >= OnboardingKeys.Length) Close(); else Show(); PlayUiClick(); };
            skip.Click += (_, _) => { Close(); PlayUiClick(); };
            Show();
        }

        private void ShowOnboardingBtn_Click(object sender, RoutedEventArgs e) => ShowOnboarding();

        /// <summary>error.log'daki hataları türüne göre gruplayıp sayılarıyla gösterir.</summary>
        internal static string SummarizeErrorLog(string[] lines, int top = 8)
        {
            var groups = lines
                .Select(l => Regex.Match(l, @"([A-Za-z]+Exception)[:\s-]+([^\r\n]{0,90})"))
                .Where(m => m.Success)
                .GroupBy(m => m.Groups[1].Value + ": " + m.Groups[2].Value.Trim())
                .OrderByDescending(g => g.Count())
                .Take(top)
                .Select(g => $"{g.Count(),5} x  {g.Key}")
                .ToList();
            return groups.Count == 0 ? "" : string.Join(Environment.NewLine, groups);
        }

        private void ErrorSummaryBtn_Click(object sender, RoutedEventArgs e)
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMotion", "error.log");
            string summary = "";
            try { if (File.Exists(path)) summary = SummarizeErrorLog(File.ReadAllLines(path)); } catch { }
            MessageBox.Show(string.IsNullOrEmpty(summary) ? Loc.T("msg.hata_kaydi_temiz") : summary + Environment.NewLine + Environment.NewLine + path,
                Loc.T("ui.hata_ozeti"), MessageBoxButton.OK, string.IsNullOrEmpty(summary) ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
    }
}
