using Microsoft.Playwright;

namespace JrpgWatchtower.UnitTests.Publishing;

// Runs with Playwright's own Chromium or, on Windows, the installed Edge.
public sealed class BrowserFactAttribute : FactAttribute
{
    private static readonly bool HasEdge = OperatingSystem.IsWindows() &&
        File.Exists(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            @"Microsoft\Edge\Application\msedge.exe"));

    private static readonly Lazy<bool> HasChromium = new(() =>
    {
        try
        {
            using var playwright = Playwright.CreateAsync().GetAwaiter().GetResult();
            return File.Exists(playwright.Chromium.ExecutablePath);
        }
        catch (PlaywrightException)
        {
            return false;
        }
    });

    public static string? Channel => HasEdge ? "msedge" : null;

    public BrowserFactAttribute()
    {
        if (!HasEdge && !HasChromium.Value)
        {
            Skip = "No Chromium-based browser is installed.";
        }
    }
}
