using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace Stormvote
{
    public delegate void NewReplayCallback(string path);

    internal class NewReplaysWatcher : IDisposable
    {
        private const int MaxReplayReadAttempts = 10;

        private NewReplayCallback OnNewReplay;
        private string ReplaysFolder;

        private FileSystemWatcher? FolderWatcher;
        private readonly DispatcherTimer SettleTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3),
        };

        /// <summary>
        /// Queue is used for replays for implementation simplicity — on practice there should not be more than 1 new replay.
        /// </summary>
        private readonly Queue<PendingReplay> PendingReplays = new Queue<PendingReplay>();

        public NewReplaysWatcher(string replaysFolder, NewReplayCallback onNewReplay)
        {
            ReplaysFolder = replaysFolder;
            OnNewReplay = onNewReplay;
            SettleTimer.Tick += (_, __) => TryReadingNextReplay();
        }

        public void StartWatching()
        {
            if (FolderWatcher != null)
            {
                return;
            }

            try
            {
                var watcher = new FileSystemWatcher(ReplaysFolder, "*.StormReplay")
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size,
                };
                watcher.Created += (object sender, FileSystemEventArgs e) => ProcessFileCreation(e.FullPath);
                // For the case when HotS creates replay as a temporary file and then renames it when finishes writing.
                watcher.Renamed += (object sender, RenamedEventArgs e) => ProcessFileCreation(e.FullPath);
                watcher.Error += ProcessWatcherError;
                watcher.EnableRaisingEvents = true;

                FolderWatcher = watcher;
                Log.Write($"Watching \"{ReplaysFolder}\" for new replays");
            }
            catch (Exception exception)
            {
                MessageBox.Show($"Could not watch \"{ReplaysFolder}\", details in the log. Stormvote is not working.", "Replays folder problem", MessageBoxButton.OK, MessageBoxImage.Error);
                Log.Write($"Could not watch \"{ReplaysFolder}\": {exception.Message}.");
            }
        }

        private void ProcessFileCreation(string path)
        {
            if (!path.EndsWith(".StormReplay", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Log.Write($"New replay file: {path}");


            if (PendingReplays.Any(p => string.Equals(p.path, path, StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            PendingReplays.Enqueue(new PendingReplay(path));

            // For the case when HotS creates replay as a temporary file and then renames it when finishes writing.
            // Let's wait for some time and attempt to read it multiple times, expecting it to be finalized soon.
            RestartSettleTimer();
        }

        private void ProcessWatcherError(object sender, ErrorEventArgs e)
        {
            Log.Write($"Replay watcher stopped: {e.GetException().Message}");

            DisposeFolderWatcher();
            StartWatching();
        }

        public void Dispose()
        {
            DisposeFolderWatcher();
        }

        private void DisposeFolderWatcher()
        {
            if (FolderWatcher == null)
            {
                return;
            }

            FolderWatcher.EnableRaisingEvents = false;
            FolderWatcher.Dispose();
            FolderWatcher = null;
            SettleTimer.Stop();
        }

        private void TryReadingNextReplay()
        {
            if (PendingReplays.Count == 0)
            {
                SettleTimer.Stop();
                return;
            }

            PendingReplay pending = PendingReplays.Dequeue();
            if (IsFileReadable(pending.path))
            {
                OnNewReplay(pending.path);
            }
            else if (++pending.readAttempts < MaxReplayReadAttempts && File.Exists(pending.path))
            {
                Log.Write($"{Path.GetFileName(pending.path)} is not ready yet (attempt {pending.readAttempts})");
                PendingReplays.Enqueue(pending);
            }
            else
            {
                Log.Write($"Gave up on {Path.GetFileName(pending.path)}");
            }

            if (PendingReplays.Count > 0)
            {
                RestartSettleTimer();
            }
            else
            {
                SettleTimer.Stop();
            }
        }

        public bool IsFileReadable(string path)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
                return fs.CanRead;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void RestartSettleTimer()
        {
            SettleTimer.Stop();
            SettleTimer.Start();
        }
    }
}
