using System;
using BepInEx.Logging;

namespace TWGSRussifier.API
{
    /// <summary>
    /// The mod's log, written to the BepInEx log (LogOutput.log).
    /// Warnings and errors are always written. Debug and info messages only when "Verbose Logging" is on in the config.
    /// Messages are in English and name what they are about (file, object, key), so no caller lookup is needed.
    /// </summary>
    public static class Logger
    {
        private static ManualLogSource? _log;

        public static void Init(ManualLogSource log)
        {
            _log = log;
        }

        /// <summary>True when the verbose (debug/info) messages are written.</summary>
        public static bool VerboseEnabled => ConfigManager.VerboseLogging != null && ConfigManager.VerboseLogging.Value;

        public static void Debug(string message)
        {
            if (VerboseEnabled) Write(LogLevel.Debug, message);
        }

        public static void Info(string message)
        {
            if (VerboseEnabled) Write(LogLevel.Info, message);
        }

        /// <summary>Info message written whatever the config says (short summaries and developer tools only).</summary>
        public static void ForceInfo(string message)
        {
            Write(LogLevel.Info, message);
        }

        public static void Warning(string message)
        {
            Write(LogLevel.Warning, message);
        }

        public static void Error(string message)
        {
            Write(LogLevel.Error, message);
        }

        /// <summary>Error with the exception's type, message and stack trace.</summary>
        public static void Error(string message, Exception exception)
        {
            Write(LogLevel.Error, message + Environment.NewLine + exception);
        }

        private static void Write(LogLevel level, string message)
        {
            if (_log != null)
            {
                _log.Log(level, message);
                return;
            }

            // Before Init (should not happen): Unity's own log still records it.
            switch (level)
            {
                case LogLevel.Error: UnityEngine.Debug.LogError("[TWGSRussifier] " + message); break;
                case LogLevel.Warning: UnityEngine.Debug.LogWarning("[TWGSRussifier] " + message); break;
                default: UnityEngine.Debug.Log("[TWGSRussifier] " + message); break;
            }
        }
    }
}
