using System.IO;
using System.Text;
using YukkuriMovieMaker.Commons;

namespace CustomThemePresetAddon
{
    internal static class AddonLogger
    {
        private static readonly string LogDirectory = Path.Combine(
            AppDirectories.PluginDirectory,
            "CustomThemePresetAddon",
            "Log");

        private static readonly object Sync = new();
        private static bool directoryReady;

        public static void Info(string message) => Write("INFO", message, null);

        public static void Warn(string message, Exception? exception = null) => Write("WARN", message, exception);

        public static void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

        private static void Write(string level, string message, Exception? exception)
        {
            try
            {
                lock (Sync)
                {
                    if (!directoryReady)
                    {
                        Directory.CreateDirectory(LogDirectory);
                        directoryReady = true;
                    }

                    var now = DateTime.Now;
                    var path = Path.Combine(LogDirectory, $"{now:yyyy-MM-dd}.log");

                    var sb = new StringBuilder();
                    sb.Append('[').Append(now.ToString("yyyy-MM-dd HH:mm:ss.fff")).Append("] ");
                    sb.Append('[').Append(level).Append("] ");
                    sb.Append(message);

                    if (exception is not null)
                    {
                        sb.AppendLine();
                        sb.Append(exception.GetType().FullName).Append(": ").Append(exception.Message);
                        if (exception.StackTrace is not null)
                        {
                            sb.AppendLine();
                            sb.Append(exception.StackTrace);
                        }
                    }

                    sb.AppendLine();
                    File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
                }
            }
            catch
            {
            }
        }
    }
}
