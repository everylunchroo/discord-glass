using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace DiscordGlass.UI
{
    /// <summary>
    /// The menu bar. Shortcuts are menu items and not key handlers on purpose: macOS then finds the right key on every
    /// keyboard layout, and people can change them in System Settings. macOS adds Hide, Quit and their shortcuts itself.
    /// </summary>
    internal sealed partial class MainWindow
    {
        private readonly NativeMenuItem _menuPrimary = Item("Install Theme", Key.I), _menuRemove = Item("Remove Theme", Key.Back);
        private readonly NativeMenuItem _menuCheckNow = Item("Check for a New Version", Key.U), _menuGoBack = Item("Go Back a Version");

        private NativeMenu CreateMenu()
        {
            NativeMenuItem folder = Item("Choose Discord\u2019s Folder\u2026", Key.O), minimize = Item("Minimize", Key.M), close = Item("Close", Key.W), help = Item("Discord Glass Help");
            _menuPrimary.Click += (_, _) => Press(Primary, OnPrimary);
            _menuRemove.Click += (_, _) => Press(Remove, OnRemove);
            _menuCheckNow.Click += (_, _) => Press(CheckNow, OnCheckNow);
            _menuGoBack.Click += (_, _) => Press(GoBack, OnGoBack);
            folder.Click += (_, _) => Press(AddFolder, OnAddFolder);
            help.Click += (_, _) => Press(HelpLink, OnHelp);
            minimize.Click += (_, _) => WindowState = WindowState.Minimized;
            close.Click += (_, _) => Close();
            return new NativeMenu
            {
                Menu("Theme", _menuPrimary, _menuRemove, new NativeMenuItemSeparator(), _menuCheckNow, _menuGoBack, new NativeMenuItemSeparator(), folder),
                Menu("Window", minimize, close),
                Menu("Help", help),
            };
        }

        /// <summary>The menu bar offers what the buttons offer. While a question is open, only its two buttons answer it.</summary>
        private void ShowMenu()
        {
            _menuPrimary.Header = Primary.Content as string == "Repair theme" ? "Repair Theme" : "Install Theme";
            _menuPrimary.IsEnabled = Primary.IsEnabled && _confirmed == null;
            _menuRemove.IsEnabled = Remove.IsEnabled && _confirmed == null;
            _menuCheckNow.IsEnabled = CheckNow.IsEnabled;
            _menuGoBack.IsEnabled = _engine.CanGoBack;
        }

        /// <summary>A shortcut does nothing while its button is off or hidden, or while something is being changed.</summary>
        private static void Press(Button button, Action<object?, RoutedEventArgs> action)
        {
            if (button.IsEffectivelyEnabled && button.IsVisible) action(button, new RoutedEventArgs());
        }

        private static NativeMenuItem Item(string header, Key key = Key.None) => new NativeMenuItem(header) { Gesture = key == Key.None ? null : new KeyGesture(key, KeyModifiers.Meta) };

        private static NativeMenuItem Menu(string header, params NativeMenuItemBase[] items)
        {
            var menu = new NativeMenu();
            foreach (NativeMenuItemBase item in items) menu.Add(item);
            return new NativeMenuItem(header) { Menu = menu };
        }
    }
}
