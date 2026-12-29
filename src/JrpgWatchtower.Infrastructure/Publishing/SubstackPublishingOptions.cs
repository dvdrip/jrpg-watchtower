namespace JrpgWatchtower.Infrastructure.Publishing;

public sealed class SubstackPublishingOptions
{
    public const string SectionName = "Substack";

    public string? NewPostUrl { get; set; }
    public string ProfileDirectory { get; set; } =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "JrpgWatchtower",
            "substack-chromium");
    public bool Headless { get; set; }
    public int TimeoutSeconds { get; set; } = 60;

    public bool IsConfigured =>
        Uri.TryCreate(NewPostUrl, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}
