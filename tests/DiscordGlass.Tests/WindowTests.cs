using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DiscordGlass.Core;
using DiscordGlass.UI;
using Xunit;

namespace DiscordGlass.Tests
{
    public class WindowTests
    {
        /// <summary>Builds the real window without showing it. Set DISCORD_GLASS_SHOTS to a folder to keep the pictures.</summary>
        [Fact]
        public void The_window_lists_every_Discord()
        {
            using var pc = new FakePc();
            pc.Discord();
            pc.Discord("DiscordPTB", "1.0.1241");
            FakePc.AddMod(pc.Discord("DiscordCanary", "1.0.1445"), "vencord");
            Directory.CreateDirectory(Path.Combine(pc.Places.LocalAppData, "DiscordDevelopment", "phoenix-2.0.1"));
            OnWindowThread(() =>
            {
                Draw(pc, "fresh", 4);
                Engine engine = pc.Engine();
                engine.Install(engine.Scan().Where(t => t.Kind != TargetKind.Unsupported).ToList(), false);
                pc.Publish("9.1.0");
                engine.Update();
                pc.Discord("DiscordPTB", "1.0.1242");
                Draw(pc, "installed", 4);
            });
        }

        [Fact]
        public void Install_and_remove_buttons_work()
        {
            using var pc = new FakePc();
            pc.Discord();
            var before = pc.Snapshot();
            OnWindowThread(() =>
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                var window = new MainWindow(_ => pc.Engine(), Enumerable.Empty<string>());
                Press(window, window.Primary);
                Assert.StartsWith("Theme installed", window.Message.Text);
                Assert.Equal(TargetStatus.Installed, pc.Engine().Scan().Single().Status);

                window.Cards.Children.OfType<TargetCard>().Single().Select(true);
                Press(window, window.Remove);
                Assert.StartsWith("Theme removed", window.Message.Text);
            });
            Assert.Equal(before, pc.Snapshot());
        }

        [Fact]
        public void Remove_also_works_when_no_card_shows_the_theme_any_more()
        {
            using var pc = new FakePc();
            string old = pc.Discord();
            Engine engine = pc.Engine();
            engine.Install(engine.Scan(), false);
            pc.Discord(version: "1.0.9200", fuses: FakePc.FusesIntegrity);
            OnWindowThread(() =>
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                var window = new MainWindow(_ => pc.Engine(), Enumerable.Empty<string>());
                Assert.True(window.Remove.IsEnabled);
                Press(window, window.Remove);
                Assert.StartsWith("Theme removed", window.Message.Text);
                Assert.False(window.Remove.IsEnabled);
            });
            Assert.True(File.Exists(Path.Combine(old, "app.asar")));
        }

        private static void Press(MainWindow window, Button button)
        {
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            DateTime end = DateTime.UtcNow.AddSeconds(20);
            while (window.Busy.Visibility == Visibility.Visible && DateTime.UtcNow < end) window.Dispatcher.Invoke(() => { }, DispatcherPriority.Background);
        }

        private static void OnWindowThread(Action work)
        {
            Exception? failure = null;
            var thread = new Thread(() => { try { work(); } catch (Exception e) { failure = e; } });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(failure);
        }

        private static void Draw(FakePc pc, string name, int cards)
        {
            var window = new MainWindow(_ => pc.Engine(), Enumerable.Empty<string>());
            var content = (FrameworkElement)window.Content;
            window.Content = null;
            content.Resources = window.Resources;
            System.Windows.Documents.TextElement.SetForeground(content, window.Foreground);
            System.Windows.Documents.TextElement.SetFontFamily(content, window.FontFamily);
            var frame = new Border { Background = window.Background, Child = content };
            frame.Measure(new Size(920, 620));
            frame.Arrange(new Rect(0, 0, 920, 620));
            frame.UpdateLayout();
            Assert.Equal(cards, window.Cards.Children.OfType<TargetCard>().Count());

            if (Environment.GetEnvironmentVariable("DISCORD_GLASS_SHOTS") is not { Length: > 0 } folder) return;
            var bitmap = new RenderTargetBitmap(1840, 1240, 192, 192, PixelFormats.Pbgra32);
            bitmap.Render(frame);
            var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } };
            using FileStream file = File.Create(Path.Combine(folder, name + ".png"));
            png.Save(file);
        }
    }
}
