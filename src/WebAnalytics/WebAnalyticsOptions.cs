namespace WebAnalytics;

/// <summary>Configure once at startup. Paths are relative to the application's path base.</summary>
public sealed record WebAnalyticsOptions
{
    public string Endpoint { get; set; } = "/analytics/collect";
    public string ScriptPath { get; set; } = "/analytics/tracker.js";

    // Turn off automatic initialization when the site waits for consent.
    public bool AutoStart { get; set; } = true;
    public bool TrackPageViews { get; set; } = true;
    public bool TrackSessions { get; set; } = true;
    public bool TrackClicks { get; set; }
    public bool TrackScrollDepth { get; set; }
    public bool TrackTimeOnPage { get; set; }
    public bool TrackReferrer { get; set; } = true;
    public bool TrackBrowser { get; set; } = true;
    public bool TrackOperatingSystem { get; set; } = true;
    public bool TrackDevice { get; set; } = true;
    public bool TrackScreenResolution { get; set; }
    public bool TrackUtmParameters { get; set; } = true;
    public bool TrackCustomEvents { get; set; } = true;
    public bool TrackSpaNavigation { get; set; } = true;

    /// <summary>Called once per accepted POST with the current HTTP request's scoped provider.</summary>
    public Func<AnalyticsEvent, IServiceProvider, Task>? OnTrackAsync { get; set; }

    internal void Validate()
    {
        if (OnTrackAsync is null)
            throw new InvalidOperationException("Set WebAnalyticsOptions.OnTrackAsync to handle incoming events.");

        if (!ValidPath(Endpoint) || !ValidPath(ScriptPath) ||
            string.Equals(Endpoint, ScriptPath, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose two distinct local paths, for example /analytics/collect and /analytics/tracker.js.");
    }

    // Only literal route segments are allowed. Never embed arbitrary remote URLs in the tracker.
    private static bool ValidPath(string? path) =>
        path is { Length: > 1 and <= 256 } && path[0] == '/' &&
        path[1..].Split('/').All(segment => segment is not ("" or "." or "..") &&
            segment.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'));
}
