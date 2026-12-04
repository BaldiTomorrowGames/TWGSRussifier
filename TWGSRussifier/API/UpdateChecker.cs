using System;
using System.Collections;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Networking;

namespace TWGSRussifier.API
{
    /// <summary>
    /// The mod's update check. Behaviour as in 1.5.5 (owner decision 3): the same source (GitHub "latest release" of
    /// the mod's repository), the same moment (the first time the main menu is shown in a game session) and the same
    /// message in the menu (TWGS_Menu_UpdateAvailable, a click opens the GameBanana updates page).
    /// The code runs as a coroutine on the plugin object with UnityWebRequest: nothing blocks the main thread, the
    /// result is handled on the main thread, the request gives up after <see cref="TimeoutSeconds"/> seconds, and a
    /// failure is one warning line.
    /// A test-harness switch (config entry or environment variable, default on) turns the network request off.
    /// </summary>
    public static class UpdateChecker
    {
        private const string RepoOwner = "BaldiTomorrowGames";
        private const string RepoName = "TWGSRussifier";
        private const string ReleasesPageUrl = "https://gamebanana.com/mods/updates/597541";
        private const string UserAgent = "TWGSRussifierUpdateChecker/1.0";
        public const int TimeoutSeconds = 10;

        private static readonly string LatestReleaseUrl = "https://api.github.com/repos/" + RepoOwner + "/" + RepoName + "/releases/latest";

        private enum State { NotStarted, Running, Finished }

        private static State _state = State.NotStarted;
        private static ConfigEntry<bool>? _checkEntry;

        public static bool IsUpdateAvailable { get; private set; }
        public static string LatestVersionString { get; private set; } = string.Empty;
        public static string CurrentVersionString => RussifierTemp.ModVersion;

        /// <summary>Raised on the main thread when a check has finished (whatever its outcome).</summary>
        public static event Action? Finished;

        public static string GetReleasesPageUrl()
        {
            return ReleasesPageUrl;
        }

        /// <summary>Called once from the plugin's Awake.</summary>
        public static void BindConfig(ConfigFile config)
        {
            _checkEntry = config.Bind("Updates", "Check For Updates", true,
                "Ask GitHub once per game session (when the main menu is first shown) whether a newer version of the mod exists. " +
                "The test harness may turn it off; the environment variable " + UpdateCheckLogic.DisableEnvironmentVariable + "=0 does the same.");
        }

        /// <summary>Starts the check the first time it is called in a game session; later calls do nothing.
        /// <paramref name="host"/> runs the coroutine: the plugin object, which survives scene loads.</summary>
        public static void StartOnce(MonoBehaviour host)
        {
            if (_state != State.NotStarted) return;

            bool configValue = _checkEntry == null || _checkEntry.Value;
            string? environmentValue = Environment.GetEnvironmentVariable(UpdateCheckLogic.DisableEnvironmentVariable);
            if (!UpdateCheckLogic.IsEnabled(configValue, environmentValue, out string reason))
            {
                _state = State.Finished;
                Logger.ForceInfo("Update check skipped: " + reason + ".");
                return;
            }

            _state = State.Running;
            host.StartCoroutine(Run());
        }

        private static IEnumerator Run()
        {
            using (UnityWebRequest request = UnityWebRequest.Get(LatestReleaseUrl))
            {
                request.timeout = TimeoutSeconds;
                request.SetRequestHeader("User-Agent", UserAgent);
                request.SetRequestHeader("Accept", "application/vnd.github+json");

                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    // Expected when the computer is offline or GitHub limits the rate: the menu then simply shows no notice.
                    long status = request.result == UnityWebRequest.Result.ProtocolError ? request.responseCode : 0;
                    Logger.Warning(UpdateCheckLogic.FailureLine(LatestReleaseUrl, status, request.error, TimeoutSeconds));
                }
                else
                {
                    UpdateCheckResult result = UpdateCheckLogic.Evaluate(request.downloadHandler.text, CurrentVersionString, LatestReleaseUrl);
                    switch (result.Outcome)
                    {
                        case UpdateCheckOutcome.UpdateAvailable:
                            IsUpdateAvailable = true;
                            LatestVersionString = result.LatestTag;
                            Logger.Warning(result.LogLine);
                            break;
                        case UpdateCheckOutcome.UpToDate:
                            Logger.Info(result.LogLine);
                            break;
                        default:
                            Logger.Warning(result.LogLine);
                            break;
                    }
                }
            }

            _state = State.Finished;
            Finished?.Invoke();
        }
    }
}
