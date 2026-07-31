using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ZERO.Services;

public enum UpdateStatus
{
    Checking,
    UpToDate,
    UpdateAvailable,
    CheckFailed,
}

public class UpdateCheckResult
{
    public UpdateStatus Status { get; init; } = UpdateStatus.Checking;
    public string? LatestVersion { get; init; }
    public string? ReleaseUrl { get; init; }

    /// <summary>Direct download URL for the release's single self-contained
    /// .exe asset, if one was found. Null means auto-apply isn't possible
    /// (e.g. the release has no .exe asset attached) - the app just keeps
    /// running on the current version in that case, silently, since there's
    /// no manual update UI to surface an error through.</summary>
    public string? DownloadUrl { get; init; }
}

/// <summary>
/// GitHub-Releases-based auto-update check, run exactly once at launch - same
/// pattern as the rest of the family. IMPORTANT (per Dirk, this session):
/// ZERO has NO manual re-check anywhere in the UI - not in the Controller
/// panel, not in the right-click menu. This is the only place an update
/// check ever happens. The Controller panel's version line just displays
/// whatever UpdateService.LastResult ends up being.
///
/// Per Dirk's follow-up request: when an update IS found, the app applies it
/// automatically and silently - no prompt, no manual "install" button. The
/// only visible sign is the Controller panel graying out with an "UPDATING"
/// overlay (ControllerWindow.ShowUpdatingOverlay/HideUpdatingOverlay) while
/// ApplyUpdateAsync downloads the new build; the app then closes and the
/// swapped-in build relaunches itself. Wired together in App.xaml.cs.
///
/// Deliberately hits GET /releases (the full list, newest first) rather than
/// GET /releases/latest - GitHub's "latest" endpoint explicitly SKIPS any
/// release marked "pre-release", and during early testing (a buddy testing
/// builds for Dirk) that's exactly the kind of release that needs to reach
/// testers. Using the list and taking the first entry picks up prereleases
/// the moment they're published, same as a real "latest" release would.
/// </summary>
public static class UpdateService
{
    private const string RepoOwner = "Kurzer503";
    private const string RepoName = "ZERO";

    public static UpdateCheckResult LastResult { get; private set; } = new() { Status = UpdateStatus.Checking };

    public static event Action<UpdateCheckResult>? Completed;

    public static async Task CheckOnceAsync(string currentVersion)
    {
        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ZERO-App", currentVersion));
            client.Timeout = TimeSpan.FromSeconds(8);

            // full list (newest first), not /releases/latest - see class doc
            // comment: /latest silently skips pre-release builds, which is
            // exactly what testers need to pick up during early testing.
            var url = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases?per_page=1";
            var response = await client.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);

            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() == 0)
            {
                LogService.Info("Update check: repo has no releases yet.");
                LastResult = new UpdateCheckResult { Status = UpdateStatus.UpToDate };
                Completed?.Invoke(LastResult);
                return;
            }

            var release = doc.RootElement[0];
            var tagName = release.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
            var htmlUrl = release.TryGetProperty("html_url", out var urlProp) ? urlProp.GetString() : null;

            string? downloadUrl = null;
            if (release.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsProp.EnumerateArray())
                {
                    var name = asset.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
                    if (name != null && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        downloadUrl = asset.TryGetProperty("browser_download_url", out var urlProp2) ? urlProp2.GetString() : null;
                        break;
                    }
                }
            }

            var latestVersion = (tagName ?? "").TrimStart('v', 'V');
            bool isNewer = IsNewerVersion(latestVersion, currentVersion);

            LastResult = new UpdateCheckResult
            {
                Status = isNewer ? UpdateStatus.UpdateAvailable : UpdateStatus.UpToDate,
                LatestVersion = latestVersion,
                ReleaseUrl = htmlUrl,
                DownloadUrl = downloadUrl,
            };
            LogService.Info($"Update check complete: {LastResult.Status} (latest={latestVersion}, current={currentVersion})");
        }
        catch (Exception ex)
        {
            LogService.Warn($"Update check failed (non-fatal, app continues normally): {ex.Message}");
            LastResult = new UpdateCheckResult { Status = UpdateStatus.CheckFailed };
        }

        Completed?.Invoke(LastResult);
    }

    /// <summary>
    /// Downloads the new build's .exe to a temp file, then writes and launches
    /// a tiny helper .bat that: waits for this process (by PID) to exit, moves
    /// the new exe over the old one, relaunches it, and deletes itself. A
    /// running .exe can't overwrite its own file on Windows, hence the
    /// external helper - this is the standard pattern for self-contained
    /// single-file apps that update themselves.
    ///
    /// Returns true if the download succeeded and the swap-and-relaunch was
    /// kicked off (meaning the caller should now shut the app down so the
    /// helper script's "wait for PID to exit" step can proceed). Returns
    /// false on any failure, in which case the caller should just hide the
    /// updating overlay and keep running the current build - there's no
    /// manual retry UI, so it'll simply try again next launch.
    /// </summary>
    public static async Task<bool> ApplyUpdateAsync()
    {
        var result = LastResult;
        if (result.Status != UpdateStatus.UpdateAvailable || string.IsNullOrEmpty(result.DownloadUrl))
        {
            LogService.Warn("ApplyUpdateAsync called with no update available or no download URL - skipping.");
            return false;
        }

        try
        {
            var currentExe = Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(currentExe))
                throw new InvalidOperationException("Could not determine the running exe's path.");

            var tempDir = Path.GetTempPath();
            var newExePath = Path.Combine(tempDir, $"ZERO_update_{Guid.NewGuid():N}.exe");

            using (var client = new HttpClient())
            {
                client.Timeout = TimeSpan.FromMinutes(3);
                using var response = await client.GetAsync(result.DownloadUrl, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                await using var fs = File.Create(newExePath);
                await response.Content.CopyToAsync(fs);
            }

            var pid = Environment.ProcessId;
            var scriptPath = Path.Combine(tempDir, $"ZERO_update_{Guid.NewGuid():N}.bat");
            var script =
                "@echo off\r\n" +
                ":wait\r\n" +
                $"tasklist /fi \"PID eq {pid}\" | find \"{pid}\" >nul\r\n" +
                "if not errorlevel 1 (\r\n" +
                "  timeout /t 1 /nobreak >nul\r\n" +
                "  goto wait\r\n" +
                ")\r\n" +
                $"move /y \"{newExePath}\" \"{currentExe}\"\r\n" +
                $"start \"\" \"{currentExe}\"\r\n" +
                "del \"%~f0\"\r\n";
            File.WriteAllText(scriptPath, script);

            LogService.Info($"Update downloaded to '{newExePath}'. Launching swap-and-relaunch helper, then app will close.");

            Process.Start(new ProcessStartInfo
            {
                FileName = scriptPath,
                WorkingDirectory = Path.GetDirectoryName(currentExe),
                WindowStyle = ProcessWindowStyle.Hidden,
                CreateNoWindow = true,
                UseShellExecute = true,
            });

            return true;
        }
        catch (Exception ex)
        {
            LogService.Error("Failed to download/apply update (non-fatal - app keeps running on the current version)", ex);
            return false;
        }
    }

    private static bool IsNewerVersion(string latest, string current)
    {
        if (!Version.TryParse(NormalizeForVersion(latest), out var latestVer)) return false;
        if (!Version.TryParse(NormalizeForVersion(current), out var currentVer)) return false;
        return latestVer > currentVer;
    }

    private static string NormalizeForVersion(string v)
    {
        // Strip semver pre-release/build-metadata suffixes ("-beta", "-rc.1",
        // "+build5") before handing off to System.Version, which only
        // understands the plain Major.Minor.Build.Revision numeric core - a
        // tag like "v0.6.2-beta.1" (exactly what a pre-release tester build
        // would be tagged) would otherwise fail to parse and silently be
        // treated as "not newer."
        var core = v.Split('-', '+')[0];
        var parts = core.Split('.');
        return parts.Length == 1 ? $"{core}.0" : core;
    }
}
