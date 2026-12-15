using System.Text.Json;

namespace WebAnalytics.Tracking;

// The wire format deliberately omits IP, raw User-Agent and client timestamps.
internal sealed class TrackingPayload
{
    public string? EventType { get; init; }
    public string? EventName { get; init; }
    public string? PageUrl { get; init; }
    public string? Referrer { get; init; }
    public string? SessionId { get; init; }
    public string? ScreenResolution { get; init; }
    public int? ScrollDepth { get; init; }
    public long? DurationMs { get; init; }
    public Dictionary<string, string?>? UtmParameters { get; init; }
    public Dictionary<string, JsonElement>? Properties { get; init; }

    public AnalyticsEvent? Normalize(WebAnalyticsOptions options, ClientInfo client)
    {
        // Enforce feature flags again here. A caller can bypass the JavaScript entirely.
        var accepted = EventType switch
        {
            "page_view" => options.TrackPageViews,
            "click" => options.TrackClicks && ValidName(EventName),
            "scroll_depth" => options.TrackScrollDepth && ScrollDepth is 25 or 50 or 75 or 100,
            "time_on_page" => options.TrackTimeOnPage && DurationMs is >= 0 and <= 604800000,
            "custom" => options.TrackCustomEvents && ValidName(EventName) && ValidProperties(),
            _ => false
        };
        if (!accepted || PageUrl is not { Length: > 0 and <= 2048 } || PageUrl[0] != '/' ||
            PageUrl.StartsWith("//", StringComparison.Ordinal) || PageUrl.Contains('\\') ||
            PageUrl.Any(char.IsControl))
            return null;

        return new AnalyticsEvent
        {
            EventType = EventType!,
            EventName = EventType is "click" or "custom" ? EventName : null,
            PageUrl = PageUrl.Split(['?', '#'], 2)[0],
            Timestamp = DateTimeOffset.UtcNow,
            SessionId = options.TrackSessions && Guid.TryParseExact(SessionId, "D", out var id)
                ? id.ToString("D") : null,
            Referrer = options.TrackReferrer ? ReferrerOrigin() : null,
            Browser = options.TrackBrowser ? client.Browser : null,
            OperatingSystem = options.TrackOperatingSystem ? client.OperatingSystem : null,
            Device = options.TrackDevice ? client.Device : null,
            ScreenResolution = options.TrackScreenResolution && ValidResolution() ? ScreenResolution : null,
            ScrollDepth = EventType == "scroll_depth" ? ScrollDepth : null,
            DurationMs = EventType == "time_on_page" ? DurationMs : null,
            UtmParameters = options.TrackUtmParameters ? Campaign() : null,
            Properties = EventType == "custom" ? Properties : null
        };
    }

    private static bool ValidName(string? name) => name is { Length: > 0 and <= 64 } &&
        char.IsAsciiLetter(name[0]) &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.');

    private bool ValidProperties() => Properties is null || (Properties.Count <= 20 &&
        Properties.All(p => ValidName(p.Key) && (p.Value.ValueKind switch
        {
            JsonValueKind.Number => p.Value.TryGetDouble(out var n) && double.IsFinite(n),
            JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null => true,
            JsonValueKind.String => p.Value.GetString() is { Length: <= 256 },
            _ => false
        })));

    private bool ValidResolution() => ScreenResolution?.Split('x') is [var width, var height] &&
        ValidSize(width) && ValidSize(height);

    private static bool ValidSize(string value) => value.Length is > 0 and <= 5 &&
        value.All(char.IsAsciiDigit) && int.Parse(value) > 0;

    private string? ReferrerOrigin() =>
        Referrer is { Length: <= 512 } && Uri.TryCreate(Referrer, UriKind.Absolute, out var uri) &&
        uri.Scheme is "https" or "http" ? $"{uri.Scheme}://{uri.Authority}" : null;

    private Dictionary<string, string>? Campaign()
    {
        if (UtmParameters is null) return null;
        var result = new Dictionary<string, string>();
        foreach (var (key, value) in UtmParameters)
        {
            if (key is "utm_source" or "utm_medium" or "utm_campaign" or "utm_term" or "utm_content" &&
                value is { Length: > 0 and <= 128 } && !value.Any(char.IsControl))
                result[key] = value;
        }
        return result.Count == 0 ? null : result;
    }
}
