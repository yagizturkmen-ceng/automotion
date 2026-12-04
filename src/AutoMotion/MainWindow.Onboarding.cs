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
        private static readonly (string Icon, string Title, string Body)[] OnboardingSteps =
        {
            ("🚗", "onboard.t1", "onboard.step1"),
            ("➕", "onboard.t2", "onboard.step2"),
            ("🪟", "onboard.t3", "onboard.step3"),
            ("🔧", "onboard.t4", "onboard.step4"),
            ("🚑", "onboard.t5", "onboard.step5"),
            ("⚙️", "onboard.t6", "onboard.step6"),
        };

        private Border onboardingCard;

        private void ShowOnboardingIfNeeded()
        {
            if (settings.Current.OnboardingDone) return;
            ShowOnboarding();
        }

        private void ShowOnboarding()
        {
            if (onboardingCard != null) return;
            int step = 0;
            var accent = new SolidColorBrush(Color.FromRgb(255, 214, 64));
            var icon = new TextBlock { FontSize = 40, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 6) };
            var title = new TextBlock { FontSize = 17, FontWeight = FontWeights.Bold, Foreground = accent, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
            var body = new TextBlock { FontSize = 13, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, LineHeight = 19, Margin = new Thickness(0, 8, 0, 14), MinHeight = 76 };
            var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) };
            for (int i = 0; i < OnboardingSteps.Length; i++)
                dots.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(3, 0, 3, 0) });

            Button MakeButton(bool primary) => new Button
            {
                Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(4, 0, 4, 0), MinWidth = 86, FontWeight = FontWeights.Bold,
                Background = primary ? accent : new SolidColorBrush(Color.FromRgb(40, 52, 70)),
                Foreground = primary ? Brushes.Black : Brushes.White, BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand
            };
            var back = MakeButton(false); back.Content = Loc.T("onboard.back");
            var next = MakeButton(true);
            var skip = new Button { Content = Loc.T("onboard.skip"), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = new SolidColorBrush(Color.FromRgb(150, 165, 185)), HorizontalAlignment = HorizontalAlignment.Right, Cursor = System.Windows.Input.Cursors.Hand };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            buttons.Children.Add(back); buttons.Children.Add(next);

            var stack = new StackPanel();
            stack.Children.Add(skip); stack.Children.Add(icon); stack.Children.Add(title); stack.Children.Add(body); stack.Children.Add(dots); stack.Children.Add(buttons);
            onboardingCard = new Border
            {
                Width = 420,
                Background = new SolidColorBrush(Color.FromArgb(245, 18, 26, 38)),
                BorderBrush = accent, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(10),
                Padding = new Thickness(22, 10, 22, 20), Child = stack,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 0, Opacity = 0.6 }
            };
            Canvas.SetLeft(onboardingCard, Math.Max(10, (RenderCanvas.ActualWidth - 420) / 2));
            Canvas.SetTop(onboardingCard, Math.Max(10, RenderCanvas.ActualHeight * 0.28));
            Panel.SetZIndex(onboardingCard, 9500);
            RenderCanvas.Children.Add(onboardingCard);

            void Show()
            {
                var st = OnboardingSteps[step];
                icon.Text = st.Icon; title.Text = Loc.T(st.Title); body.Text = Loc.T(st.Body);
                for (int i = 0; i < dots.Children.Count; i++)
                    ((Border)dots.Children[i]).Background = i == step ? accent : new SolidColorBrush(Color.FromRgb(70, 82, 100));
                back.Visibility = step == 0 ? Visibility.Collapsed : Visibility.Visible;
                next.Content = Loc.T(step == OnboardingSteps.Length - 1 ? "onboard.finish" : "onboard.next");
            }
            void Close()
            {
                RenderCanvas.Children.Remove(onboardingCard);
                onboardingCard = null;
                settings.Current.OnboardingDone = true;
                settings.Save();
            }
            next.Click += (_, _) => { if (++step >= OnboardingSteps.Length) Close(); else Show(); PlayUiClick(); };
            back.Click += (_, _) => { if (step > 0) step--; Show(); PlayUiClick(); };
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
