using System.IO;

namespace ZERO.Services;

/// <summary>
/// Regenerates README.txt next to the exe on every launch from a C# string
/// constant, rather than shipping a static file that can drift out of date -
/// same ReadmeService pattern TCW uses (a stale static README.txt sitting
/// next to a newer build is worse than not having one).
/// </summary>
public static class ReadmeService
{
    private static string ReadmePath => Path.Combine(AppContext.BaseDirectory, "README.txt");

    public static void WriteReadme(string appVersion)
    {
        try
        {
            File.WriteAllText(ReadmePath, BuildReadmeText(appVersion));
        }
        catch (Exception ex)
        {
            LogService.Error("Failed to write README.txt", ex);
        }
    }

    private static string BuildReadmeText(string appVersion) => $"""
        ZERO v{appVersion}
        ====================================================================
        A lightweight, customizable gaming reticle/crosshair overlay.

        GETTING STARTED
          - ZERO runs quietly in the background with a tray icon. Right-click
            the tray icon for the menu.
          - "Show Controller" (default keybind: Tab) opens the Controller
            panel, docked to the edge of your screen, where you can pick a
            reticle and adjust its size, colors, and more. It follows
            whichever monitor your active game window is on.
          - "Show/Hide Reticle" (default keybind: Ctrl+R) toggles the reticle
            overlay itself on and off. The reticle is always drawn on top of
            everything else - that's intentional and can't be changed.
          - Both keybinds can be changed from the right-click menu.

        CUSTOM RETICLES
          - Inside the Controller's reticle editor, adjust Size / Inner /
            Outer and colors, then give it a name under Presets and hit Save.
          - Saved presets are stored as individual .json files in the
            "Reticles" folder next to this exe - back that folder up if you
            want to keep your custom reticles across a reinstall.

        UPDATES
          - ZERO checks for updates automatically once each time it starts.
            There's no manual "check now" button - if an update is found,
            you'll be notified.

        This file is regenerated every time ZERO starts, so don't bother
        editing it - your changes won't survive the next launch.
        """;
}
