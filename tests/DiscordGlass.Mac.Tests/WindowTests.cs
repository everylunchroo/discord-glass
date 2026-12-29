using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using DiscordGlass.Core;
using DiscordGlass.UI;
using Xunit;

namespace DiscordGlass.Tests
{
    public class WindowTests
    {
        private static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(WindowTests));

        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure(() => new App(new Options())).UseSkia().UseHarfBuzz().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

        /// <summary>Set DISCORD_GLASS_SHOTS to a folder to keep the pictures.</summary>
        [Fact]
        public Task The_window_lists_every_Discord() => OnWindowThread(async pc =>
        {
            pc.Discord();
            pc.Discord("discordptb", "0.0.280");
            FakePc.AddMod(pc.Discord("discordcanary", "0.0.1681"), "vencord");
            Directory.CreateDirectory(Path.Combine(pc.Places.AppData, "discorddevelopment", "phoenix-2.0.1"));
            Draw(pc, "mac-fresh", 4);
            Engine engine = pc.Engine();
            engine.Install(engine.Scan().Where(t => t.Kind != TargetKind.Unsupported).ToList(), false);
            pc.Publish("9.1.0");
            engine.Update();
            pc.Discord("discordptb", "0.0.281");
            Draw(pc, "mac-installed", 4);
            await Task.CompletedTask;
        });

        [Fact]
        public Task A_new_choice_cancels_the_question_about_the_old_one() => OnWindowThread(async pc =>
        {
            pc.Discord();
            var window = new MainWindow(_ => pc.Engine(), Enumerable.Empty<string>());
            window.Show();
            bool removed = false;
            var question = typeof(MainWindow).GetField("_confirmed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            question.SetValue(window, (Func<Task>)(() => { removed = true; return Task.CompletedTask; }));
            window.Cards.Children.OfType<TargetCard>().Single().Select(false);
            window.Cards.Children.OfType<TargetCard>().Single().Select(true);
            Assert.Null(question.GetValue(window));
            window.Primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Finished(window);
            Assert.False(removed);
            Assert.Equal(TargetStatus.Installed, pc.Engine().Scan().Single().Status);
        });

        [Fact]
        public Task Install_and_remove_work_with_buttons_and_menu() => OnWindowThread(async pc =>
        {
            pc.Discord();
            var before = pc.Snapshot();
            var window = new MainWindow(_ => pc.Engine(), Enumerable.Empty<string>());
            window.Show();
            Assert.False(Menu(window, "Remove Theme").IsEnabled);
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None); // Return presses the main button
            await Finished(window);
            Assert.StartsWith("Theme installed", window.Message.Text);
            Assert.Equal(TargetStatus.Installed, pc.Engine().Scan().Single().Status);

            window.Cards.Children.OfType<TargetCard>().Single().Select(true);
            Assert.True(Menu(window, "Repair Theme").IsEnabled);
            window.Remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Finished(window);
            Assert.StartsWith("Theme removed", window.Message.Text);
            Assert.Equal(before, pc.Snapshot());
            window.Close();
        });

        [Fact]
        public Task Every_shortcut_uses_the_command_key_once() => OnWindowThread(pc =>
        {
            var window = new MainWindow(_ => pc.Engine(), Enumerable.Empty<string>());
            KeyGesture[] keys = Items(window).Select(i => i.Gesture).OfType<KeyGesture>().ToArray();
            Assert.Equal(6, keys.Length);
            Assert.All(keys, k => Assert.Equal(KeyModifiers.Meta, k.KeyModifiers));
            Assert.Equal(keys.Length, keys.Select(k => k.Key).Distinct().Count());
            return Task.CompletedTask;
        });

        private static NativeMenuItem[] Items(MainWindow window) => NativeMenu.GetMenu(window)!.Items.OfType<NativeMenuItem>().SelectMany(m => m.Menu!.Items.OfType<NativeMenuItem>()).ToArray();
        private static NativeMenuItem Menu(MainWindow window, string header) => Items(window).Single(i => i.Header == header);

        private static async Task Finished(MainWindow window)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(20);
            while (window.Busy.IsVisible && DateTime.UtcNow < end) await Task.Delay(20);
            Assert.False(window.Busy.IsVisible);
        }

        private static async Task OnWindowThread(Func<FakePc, Task> work)
        {
            using var pc = new FakePc();
            await Session.Dispatch(async () => { await work(pc); return true; }, CancellationToken.None);
        }

        private static void Draw(FakePc pc, string name, int cards)
        {
            var window = new MainWindow(_ => pc.Engine(), Enumerable.Empty<string>());
            window.Show();
            Assert.Equal(cards, window.Cards.Children.OfType<TargetCard>().Count());
            Dispatcher.UIThread.RunJobs();
            var frame = window.CaptureRenderedFrame();
            if (Environment.GetEnvironmentVariable("DISCORD_GLASS_SHOTS") is { Length: > 0 } folder) frame!.Save(Path.Combine(folder, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
            window.Close();
        }
    }
}
