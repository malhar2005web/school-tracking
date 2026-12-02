namespace SchoolTrack.Shared.Configuration;

/// <summary>
/// Holds the active SchoolTrack API base URL across services (configurable at runtime for mobile/desktop).
/// </summary>
public sealed class BackendEndpointState
{
    public string BaseUrl { get; private set; }

    public BackendEndpointState(string? defaultUrl = null)
    {
        BaseUrl = Normalize(defaultUrl ?? "http://173.249.59.181/");
    }

    public Uri BaseUri => new(BaseUrl, UriKind.Absolute);

    public Uri BuildUri(string relativePath)
    {
        var trimmed = relativePath.TrimStart('/');
        return new Uri(BaseUri, trimmed);
    }

    public string HubUrl => BuildUri("hubs/tracking").ToString();

    public void SetBaseUrl(string url)
    {
        if (!string.IsNullOrWhiteSpace(url))
        {
            BaseUrl = Normalize(url);
        }
    }

    private static string Normalize(string url)
    {
        var trimmed = url.Trim();
        if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = "https://" + trimmed;
        }
        return trimmed.EndsWith('/') ? trimmed : trimmed + "/";
    }
}
