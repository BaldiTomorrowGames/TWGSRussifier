using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TWGSRussifier.API
{
    public static class UpdateChecker
    {
        private const string RepoOwner = "BaldiTomorrowGames";
        private const string RepoName = "TWGSRussifier";
        private const string UpdateUrl = "https://gamebanana.com/mods/updates/597541";

        public static bool IsUpdateAvailable { get; private set; } = false;
        public static string LatestVersionString { get; private set; } = string.Empty;
        public static string CurrentVersionString { get; private set; } = RussifierTemp.ModVersion;

        public static string GetReleasesPageUrl()
        {
            return UpdateUrl;
        }

        public static async Task CheckForUpdates()
        {
            IsUpdateAvailable = false;
            LatestVersionString = string.Empty;
            CurrentVersionString = RussifierTemp.ModVersion;

            string url = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
            try
            {
                using (HttpClient client = new HttpClient())
                {
                    client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("TWGSRussifierUpdateChecker", "1.0"));

                    HttpResponseMessage response = await client.GetAsync(url);
                    if (!response.IsSuccessStatusCode)
                    {
                        Logger.Warning($"Update check: {url} answered {(int)response.StatusCode} {response.StatusCode}.");
                        return;
                    }

                    string jsonResponse = await response.Content.ReadAsStringAsync();
                    Match match = Regex.Match(jsonResponse, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                    string latestVersionTag = match.Success ? match.Groups[1].Value : string.Empty;
                    if (string.IsNullOrEmpty(latestVersionTag))
                    {
                        Logger.Warning($"Update check: no release tag in the answer of {url}.");
                        return;
                    }

                    string sanitizedLatestVersion = latestVersionTag.StartsWith("v") ? latestVersionTag.Substring(1) : latestVersionTag;
                    if (!Version.TryParse(sanitizedLatestVersion, out Version latestVersion) ||
                        !Version.TryParse(CurrentVersionString, out Version currentVersion))
                    {
                        Logger.Warning($"Update check: versions cannot be compared (latest release tag '{latestVersionTag}', installed '{CurrentVersionString}').");
                        return;
                    }

                    if (latestVersion > currentVersion)
                    {
                        Logger.Warning($"A newer version of the mod is available: {latestVersionTag} (installed: v{CurrentVersionString}).");
                        IsUpdateAvailable = true;
                        LatestVersionString = latestVersionTag;
                    }
                    else
                    {
                        Logger.Info($"Update check: the installed version v{CurrentVersionString} is the latest.");
                    }
                }
            }
            catch (Exception ex)
            {
                // Expected when the computer is offline; the menu then shows the usual reminder. One line, no stack
                // trace: the innermost exception names the real cause (HttpRequestException only says "error").
                Logger.Warning($"Update check failed ({url}): {OneLine(ex)}");
            }
        }

        private static string OneLine(Exception ex)
        {
            Exception inner = ex;
            while (inner.InnerException != null) inner = inner.InnerException;
            string text = inner == ex
                ? $"{ex.GetType().Name}: {ex.Message}"
                : $"{ex.GetType().Name}: {ex.Message} <- {inner.GetType().Name}: {inner.Message}";
            return text.Replace("\r", " ").Replace("\n", " ");
        }
    }
}
