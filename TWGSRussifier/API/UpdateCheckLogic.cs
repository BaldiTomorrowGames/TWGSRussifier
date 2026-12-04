using System;
using System.Text.RegularExpressions;

namespace TWGSRussifier.API
{
    /// <summary>What one update check found. <see cref="UpdateCheckLogic.Evaluate"/> builds it; it never throws.</summary>
    internal enum UpdateCheckOutcome
    {
        /// <summary>The latest release is newer than the installed mod.</summary>
        UpdateAvailable,
        /// <summary>The installed mod is the latest release (or newer).</summary>
        UpToDate,
        /// <summary>The answer held no release tag, or a version could not be read. Logged as one warning line.</summary>
        Unreadable,
    }

    internal readonly struct UpdateCheckResult
    {
        public UpdateCheckResult(UpdateCheckOutcome outcome, string latestTag, string logLine)
        {
            Outcome = outcome;
            LatestTag = latestTag;
            LogLine = logLine;
        }

        public UpdateCheckOutcome Outcome { get; }
        /// <summary>The release tag as GitHub returned it (for example "v1.6.0"); empty when none was found.</summary>
        public string LatestTag { get; }
        /// <summary>The one log line for this result (warning for UpdateAvailable/Unreadable, info for UpToDate).</summary>
        public string LogLine { get; }
    }

    /// <summary>
    /// The parts of the update check that do not need Unity or the network: reading the answer of GitHub's
    /// "latest release" endpoint, comparing versions and deciding whether the check runs at all. Kept free of Unity
    /// so that it is unit-tested outside the game (tests\modbutton in the work folder links this file).
    /// </summary>
    internal static class UpdateCheckLogic
    {
        /// <summary>Environment variable that turns the network request off when it is "0", "false", "off" or "no"
        /// (any case). Meant for the test harness; players use the config entry.</summary>
        public const string DisableEnvironmentVariable = "TWGS_RUSSIFIER_UPDATE_CHECK";

        private static readonly Regex TagPattern = new Regex("\"tag_name\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant);

        /// <summary>True when the check may contact the network: the config entry is on and the environment variable
        /// does not say otherwise. <paramref name="reason"/> names what turned it off.</summary>
        public static bool IsEnabled(bool configValue, string? environmentValue, out string reason)
        {
            if (!configValue)
            {
                reason = "the config entry [Updates] Check For Updates is false";
                return false;
            }

            if (environmentValue != null)
            {
                string value = environmentValue.Trim().ToLowerInvariant();
                if (value == "0" || value == "false" || value == "off" || value == "no")
                {
                    reason = "the environment variable " + DisableEnvironmentVariable + " is '" + environmentValue.Trim() + "'";
                    return false;
                }
            }

            reason = string.Empty;
            return true;
        }

        /// <summary>Reads the release tag out of the JSON answer and compares it with the installed version.
        /// Same rules as 1.5.5: a leading "v" is ignored, System.Version comparison.</summary>
        public static UpdateCheckResult Evaluate(string? json, string installedVersion, string url)
        {
            Match match = TagPattern.Match(json ?? string.Empty);
            string latestTag = match.Success ? match.Groups[1].Value : string.Empty;
            if (latestTag.Length == 0)
            {
                return new UpdateCheckResult(UpdateCheckOutcome.Unreadable, string.Empty,
                    "Update check: no release tag in the answer of " + url + ".");
            }

            string latest = latestTag.StartsWith("v", StringComparison.Ordinal) ? latestTag.Substring(1) : latestTag;
            if (!Version.TryParse(latest, out Version? latestVersion) || !Version.TryParse(installedVersion, out Version? currentVersion))
            {
                return new UpdateCheckResult(UpdateCheckOutcome.Unreadable, latestTag,
                    "Update check: versions cannot be compared (latest release tag '" + latestTag + "', installed '" + installedVersion + "').");
            }

            if (latestVersion > currentVersion)
            {
                return new UpdateCheckResult(UpdateCheckOutcome.UpdateAvailable, latestTag,
                    "A newer version of the mod is available: " + latestTag + " (installed: v" + installedVersion + ").");
            }

            return new UpdateCheckResult(UpdateCheckOutcome.UpToDate, latestTag,
                "Update check: the installed version v" + installedVersion + " is the latest.");
        }

        /// <summary>One warning line for a request that did not return a usable answer (no stack trace, no line
        /// breaks). <paramref name="httpStatus"/> is 0 when no HTTP answer arrived (offline, DNS, timeout).</summary>
        public static string FailureLine(string url, long httpStatus, string? error, int timeoutSeconds)
        {
            string detail = string.IsNullOrEmpty(error) ? "no error text" : error!;
            string line;
            if (httpStatus > 0)
                line = "Update check: " + url + " answered " + httpStatus + " (" + detail + ").";
            else if (IsTimeoutError(error))
                line = "Update check failed (" + url + "): " + detail + " (gave up after " + timeoutSeconds + " s)";
            else
                line = "Update check failed (" + url + "): " + detail;
            return line.Replace("\r", " ").Replace("\n", " ");
        }

        /// <summary>True when the error text of UnityWebRequest describes its own timeout ("Request timeout" in
        /// Unity 2020.3; "timed out" is accepted as well).</summary>
        public static bool IsTimeoutError(string? error)
        {
            if (string.IsNullOrEmpty(error)) return false;
            return error!.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0
                || error.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
