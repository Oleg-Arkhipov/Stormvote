using System;
using System.IO;
using System.Threading;

namespace Stormvote
{
    internal static class Log
    {
        /// <summary>The log is started fresh once it grows past this size.</summary>
        private const long MaxBytes = 1024 * 1024;

        private static readonly Lock Sync = new();

        public static string FilePath { get; } = ResolveLogPath();

        public static void Write(string message)
        {
            try
            {
                lock (Sync)
                {
                    var logFile = new FileInfo(FilePath);
                    if (logFile.Exists && logFile.Length > MaxBytes)
                    {
                        File.WriteAllText(FilePath, string.Empty);
                    }

                    File.AppendAllText(
                        FilePath,
                        $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}{Environment.NewLine}");
                }
            }
            catch (Exception)
            {
                // A log that cannot be written to must not affect the overlay.
            }
        }

        private static string ResolveLogPath()
        {
            foreach (string folder in PossibleLogFolders())
            {
                try
                {
                    Directory.CreateDirectory(folder);
                    string path = Path.Combine(folder, "main.log");

                    // Test if the folder is writable.
                    File.AppendAllText(path, string.Empty);
                    return path;
                }
                catch (Exception)
                {
                    // If the folder is not writable, just try the next one.
                }
            }

            // If no proper folder is writable, use a temporarty file.
            return Path.GetTempFileName();
        }

        private static string[] PossibleLogFolders()
        {
            string? executableFolder = Path.GetDirectoryName(Environment.ProcessPath);
            string localAppData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Stormvote"
            );

            return string.IsNullOrEmpty(executableFolder)
                ? [localAppData]
                : [executableFolder, localAppData];
        }
    }
}
