using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using DiscordGlass.Core;

namespace DiscordGlass.UI
{
    /// <summary>One Discord or client mod in the list.</summary>
    internal sealed class TargetCard : Border
    {
        private readonly CheckBox _check;
        private readonly Action _changed;

        public TargetCard(Target target, bool selected, Func<string, object> look, Action changed, Action<Target> open)
        {
            Target = target;
            _changed = changed;
            bool usable = target.Status != TargetStatus.Unsupported;
            IBrush Paint(string key) => (IBrush)look(key);
            CornerRadius = new CornerRadius(12);
            Background = Paint("Glass");
            BorderBrush = Paint("Line");
            BorderThickness = new Thickness(1);
            Padding = new Thickness(16, 13, 12, 13);
            Margin = new Thickness(0, 0, 0, 8);

            _check = new CheckBox { Theme = (ControlTheme)look("CardCheck"), IsChecked = usable && selected, IsEnabled = usable, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 14, 0) };
            AutomationProperties.SetName(_check, target.Title);
            _check.Click += (_, _) => changed();

            var words = new StackPanel();
            words.Children.Add(new TextBlock { Text = target.Title, FontSize = 14.5, FontWeight = FontWeight.SemiBold, Foreground = Paint("Ink"), TextTrimming = TextTrimming.CharacterEllipsis });
            if (target.Detail != "") words.Children.Add(new TextBlock { Text = target.Detail, FontSize = 12.5, Foreground = Paint("InkSoft"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) });
            if (target.Note != "") words.Children.Add(new TextBlock { Text = target.Note, FontSize = 12.5, Foreground = Paint("InkFaint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) });

            var row = new DockPanel();
            Dock(row, _check, Avalonia.Controls.Dock.Left);
            if (usable)
            {
                var start = new Button { Content = "Open", Theme = (ControlTheme)look("ButtonBase"), Padding = new Thickness(13, 6), Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
                AutomationProperties.SetName(start, "Open " + target.Title);
                start.Click += (_, _) => open(target);
                Dock(row, start, Avalonia.Controls.Dock.Right);
            }
            Dock(row, StatusLabel(target.Status, Paint), Avalonia.Controls.Dock.Right);
            row.Children.Add(words);
            Child = row;
            if (usable) PointerReleased += (_, e) => { if (!e.Handled) Select(!IsSelected); };
        }

        public Target Target { get; }
        public bool IsSelected => _check.IsChecked == true;
        public void Select(bool on)
        {
            _check.IsChecked = on;
            _changed();
        }

        private static void Dock(DockPanel row, Control child, Dock side)
        {
            DockPanel.SetDock(child, side);
            row.Children.Add(child);
        }

        private static Control StatusLabel(TargetStatus status, Func<string, IBrush> paint)
        {
            string text = status switch
            {
                TargetStatus.Installed => "Theme on",
                TargetStatus.NeedsRepair => "Needs repair",
                TargetStatus.Unsupported => "Not supported",
                _ => "Not installed",
            };
            IBrush color = paint(status switch { TargetStatus.Installed => "Good", TargetStatus.NeedsRepair => "Warn", _ => "InkFaint" });
            var label = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(12, 6, 0, 0) };
            label.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = color, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) });
            label.Children.Add(new TextBlock { Text = text, FontSize = 12.5, Foreground = paint(status == TargetStatus.NotInstalled || status == TargetStatus.Unsupported ? "InkSoft" : "Ink") });
            return label;
        }
    }
}
