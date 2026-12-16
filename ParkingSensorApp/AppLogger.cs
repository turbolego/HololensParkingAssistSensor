using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Windows.Storage;

namespace ParkingSensorApp
{
    internal static class AppLogger
    {
        private const long MaxLogBytes = 5 * 1024 * 1024;
        private const int RetentionDays = 7;

        private static readonly object Sync = new object();
        private static string _logDirectory;
        private static string _currentLogPath;
        private static bool _initialized;

        public static void Initialize()
        {
            lock (Sync)
            {
                if (_initialized)
                {
                    return;
                }

                try
                {
                    _logDirectory = Path.Combine(ApplicationData.Current.LocalCacheFolder.Path, "Logs");
                    Directory.CreateDirectory(_logDirectory);
                    _currentLogPath = GetLogPath(DateTime.UtcNow);
                    _initialized = true;

                    CleanupOldLogs();
                    WriteLocked("INFO", "Startup", $"Logging initialized. Directory={_logDirectory}; Version={GetAppVersion()}");
                }
                catch (Exception ex)
                {
                    _initialized = false;
                    Debug.WriteLine($"Logger initialization failed: {ex}");
                }
            }
        }

        public static void Info(string category, string message)
        {
            Write("INFO", category, message, null);
        }

        public static void Warning(string category, string message)
        {
            Write("WARN", category, message, null);
        }

        public static void Error(string category, string message, Exception exception = null)
        {
            Write("ERROR", category, message, exception);
        }

        public static void Critical(string category, string message, Exception exception = null)
        {
            Write("CRITICAL", category, message, exception);
        }

        private static void Write(string level, string category, string message, Exception exception)
        {
            lock (Sync)
            {
                try
                {
                    if (!_initialized)
                    {
                        Initialize();
                    }

                    if (!_initialized)
                    {
                        Debug.WriteLine($"{level} [{category}] {message}{Environment.NewLine}{exception}");
                        return;
                    }

                    WriteLocked(level, category, message, exception);
                }
                catch (Exception loggingException)
                {
                    Debug.WriteLine($"Logging failed: {loggingException}");
                }
            }
        }

        private static void WriteLocked(string level, string category, string message, Exception exception = null)
        {
            var now = DateTime.UtcNow;
            var expectedPath = GetLogPath(now);
            if (!string.Equals(expectedPath, _currentLogPath, StringComparison.Ordinal))
            {
                _currentLogPath = expectedPath;
            }

            var line = now.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)
                + $" [{level}] [{category}] {message}";
            if (exception != null)
            {
                line += Environment.NewLine + exception;
            }

            Debug.WriteLine(line);
            var existing = new FileInfo(_currentLogPath);
            if (existing.Exists && existing.Length >= MaxLogBytes)
            {
                var archivePath = Path.Combine(
                    _logDirectory,
                    "ParkingSensorApp-" + now.ToString("yyyy-MM-dd-HHmmssfff", CultureInfo.InvariantCulture) + ".previous.log");
                File.Move(_currentLogPath, archivePath);
            }

            using (var stream = new FileStream(_currentLogPath, FileMode.Append, FileAccess.Write, FileShare.Read))
            using (var writer = new StreamWriter(stream, Encoding.UTF8))
            {
                writer.WriteLine(line);
                writer.Flush();
            }
        }

        private static void CleanupOldLogs()
        {
            try
            {
                var cutoff = DateTime.UtcNow.AddDays(-RetentionDays);
                foreach (var path in Directory.GetFiles(_logDirectory, "ParkingSensorApp-*.log"))
                {
                    try
                    {
                        if (File.GetLastWriteTimeUtc(path) < cutoff)
                        {
                            File.Delete(path);
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Log cleanup failed for {path}: {ex}");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Log cleanup failed: {ex}");
            }
        }

        private static string GetLogPath(DateTime utcNow)
        {
            return Path.Combine(
                _logDirectory,
                "ParkingSensorApp-" + utcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".log");
        }

        private static string GetAppVersion()
        {
            try
            {
                var version = Windows.ApplicationModel.Package.Current.Id.Version;
                return $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Unable to read app version for logging: {ex}");
                return "unknown";
            }
        }
    }
}
