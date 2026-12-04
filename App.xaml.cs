using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Forms;

namespace Stormvote
{
    public partial class App : System.Windows.Application
    {
        private Mutex? _singleInstanceMutex;

        private NotifyIcon? _tray;

        private System.Drawing.Icon? _trayIcon;

        protected override void OnStartup(StartupEventArgs e)
        {
            _singleInstanceMutex = new Mutex(initiallyOwned: true, @"Local\Stormvote.SingleInstance", out bool createdNew);
            if (!createdNew)
            {
                Log.Write("Another Stormvote instance is already running — no need to start a new one.");
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
                Shutdown();
                return;
            }

            base.OnStartup(e);

            CreateTrayMenu();

            Log.Write("Overlay started");
        }

        private void CreateTrayMenu()
        {
            var exitItem = new ToolStripMenuItem("Exit");
            exitItem.Click += (_, _) => Shutdown();

            var logItem = new ToolStripMenuItem("Open log");
            logItem.Click += (_, _) => OpenLog();

            var menu = new ContextMenuStrip();
            menu.Items.Add(logItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _trayIcon = LoadTrayIcon();

            _tray = new NotifyIcon
            {
                Icon = _trayIcon,
                Text = "Stormvote",
                ContextMenuStrip = menu,
                Visible = true,
            };
        }

        private static System.Drawing.Icon LoadTrayIcon()
        {
            using var stream = typeof(App).Assembly.GetManifestResourceStream("Stormvote.icon.ico")
                ?? throw new InvalidOperationException("icon.ico resource is missing.");
            using var icon = new System.Drawing.Icon(stream);
            return (System.Drawing.Icon)icon.Clone();
        }

        private static void OpenLog()
        {
            try
            {
                Process.Start(new ProcessStartInfo(Log.FilePath) { UseShellExecute = true });
            }
            catch (Exception)
            {
                // Could not open the log.
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_tray is not null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }

            if (_trayIcon is not null)
            {
                _trayIcon.Dispose();
                _trayIcon = null;
            }

            if (_singleInstanceMutex is not null)
            {
                try
                {
                    _singleInstanceMutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                    // This instance does not own the mutex; nothing to release.
                }

                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
            }

            base.OnExit(e);
        }
    }
}
