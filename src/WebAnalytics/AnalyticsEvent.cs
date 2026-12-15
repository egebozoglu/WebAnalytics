using System.Text.Json;

namespace WebAnalytics;

/// <summary>A normalized event. Client-supplied values are untrusted, including event names and session IDs.</summary>
public sealed record AnalyticsEvent
{
    public required string EventType { get; init; }
    public string? EventName { get; init; }
    public required string PageUrl { get; init; }
    public required DateTimeOffset Timestamp { get; init; }
    public string? SessionId { get; init; }
    public string? Referrer { get; init; }
    public string? Browser { get; init; }
    public string? OperatingSystem { get; init; }
    public string? Device { get; init; }
    public string? ScreenResolution { get; init; }
    public int? ScrollDepth { get; init; }
    public long? DurationMs { get; init; }
    public IReadOnlyDictionary<string, string>? UtmParameters { get; init; }
    public IReadOnlyDictionary<string, JsonElement>? Properties { get; init; }
}
