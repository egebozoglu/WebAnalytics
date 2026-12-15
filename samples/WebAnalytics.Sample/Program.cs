using WebAnalytics;

var builder = WebApplication.CreateBuilder(args);

// This local playground exposes recent events to every local visitor.
builder.WebHost.UseUrls("http://127.0.0.1:5180");
builder.Services.AddSingleton<RecentEvents>();
builder.Services.AddWebAnalytics(options =>
{
    options.AutoStart = false;
    options.TrackClicks = true;
    options.TrackScrollDepth = true;
    options.TrackTimeOnPage = true;
    options.TrackScreenResolution = true;

    // Replace this callback with a scoped database service, queue or HTTP client.
    options.OnTrackAsync = (data, services) =>
    {
        services.GetRequiredService<RecentEvents>().Add(data);
        return Task.CompletedTask;
    };
});

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapWebAnalytics();

app.MapGet("/demo/events", (HttpContext context, RecentEvents events) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return events.Snapshot();
});
app.MapGet("/pricing", () => Results.File(
    Path.Combine(app.Environment.WebRootPath, "index.html"), "text/html"));
app.Run();

// A bounded store lets the sample display exactly what reached OnTrackAsync.
sealed class RecentEvents
{
    private readonly Queue<AnalyticsEvent> _items = new();
    private readonly Lock _gate = new();

    public void Add(AnalyticsEvent data)
    {
        lock (_gate)
        {
            if (_items.Count >= 30) _items.Dequeue();
            _items.Enqueue(data);
        }
    }

    public AnalyticsEvent[] Snapshot()
    {
        lock (_gate) return _items.Reverse().ToArray();
    }
}
