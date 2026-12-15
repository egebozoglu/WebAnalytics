# WebAnalytics

Collect first-party web analytics in ASP.NET Core and choose where each event goes. A small JavaScript tracker ships inside the .NET assembly. The host supplies one async callback for storage, forwarding or aggregation.

**.NET 10** · **MIT** · **Preview** · Uses the ASP.NET Core shared framework. No database, external script host or JavaScript build step is required.

## Install

Run this command in your ASP.NET Core project.

```sh
dotnet add package EgeBozoglu.WebAnalytics --version 0.1.0-preview.1
```

[NuGet package](https://www.nuget.org/packages/EgeBozoglu.WebAnalytics/0.1.0-preview.1) · [Source code](https://github.com/egebozoglu/WebAnalytics) · [Architecture](https://github.com/egebozoglu/WebAnalytics/blob/main/docs/Architecture.md)

## Try the sample

From the repository root, with the .NET 10 SDK installed, run the following command.

```sh
dotnet run --project samples/WebAnalytics.Sample
```

Open `http://127.0.0.1:5180/?utm_source=demo` in a browser. Select **Start tracking**, then **Send a sample purchase**. Expand the `custom / purchase` row to inspect the callback payload. Try changing routes, scrolling and switching tabs.

The sample keeps the latest 30 events in memory and polls a local endpoint to display them. All local visitors share that list. Restarting clears it. Keep the sample on loopback and use synthetic data.

## Register and map

In an ASP.NET Core application, register the callback before building the app. Map the two routes before running it.

```csharp
using WebAnalytics;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddWebAnalytics(options =>
{
    options.AutoStart = false;
    options.TrackClicks = true;
    options.OnTrackAsync = (data, services) =>
    {
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("Analytics");
        logger.LogInformation("Received {Type} at {Time}", data.EventType, data.Timestamp);
        return Task.CompletedTask;
    };
});

var app = builder.Build();
app.MapWebAnalytics();
// Map your pages and application endpoints here.
app.Run();
```

Load the tracker once in your layout. Under an application path base such as `/store`, prefix the script URL with that base. The server includes the base in the collection URL automatically.

```html
<script src="/analytics/tracker.js" referrerpolicy="no-referrer" defer></script>
<button data-analytics-event="pricing_clicked">View pricing</button>
```

After the deferred script has loaded, call `start()` when the visitor opts in. Your site manages the consent decision and restores it on each document load. The sample and quick start explicitly disable automatic startup. The library default is `AutoStart = true`.

```js
webAnalytics.start();
webAnalytics.track("newsletter_signup");
webAnalytics.track("purchase", {
    productId: "PRD-001", amount: 149.99, currency: "USD"
});
```

Call `webAnalytics.stop()` on withdrawal. It stops new events, discards the open timing interval and removes this tracker's session key. It cannot retract delivered or in-flight events. Use `webAnalytics.isEnabled()` to read the current state.

## Choose a destination

`Endpoint` is the local POST path used by the browser. **OnTrackAsync** decides where accepted events go next. The callback receives the request's scoped service provider, so it can resolve a scoped database context. The library awaits the callback before returning HTTP 204.

For an existing EF Core application, replace the logging callback with a projection into your own entity. This example assumes your app has registered `AppDbContext` and defined a `PageHit` entity.

```csharp
options.OnTrackAsync = async (data, services) =>
{
    if (data.EventType != "page_view") return;

    var db = services.GetRequiredService<AppDbContext>();
    db.Set<PageHit>().Add(new PageHit
    {
        Path = data.PageUrl,
        SessionId = data.SessionId,
        RecordedAt = data.Timestamp
    });
    await db.SaveChangesAsync();
};
```

For an external API, register a named HTTP client in the host, then assign the following callback inside `AddWebAnalytics`. Replace the example base address with your own destination. Keep credentials on the server.

```csharp
builder.Services.AddHttpClient("events", client =>
    client.BaseAddress = new Uri("https://events.example.com/"));
```

```csharp
options.OnTrackAsync = async (data, services) =>
{
    var factory = services.GetRequiredService<IHttpClientFactory>();
    using var client = factory.CreateClient("events");
    using var response = await client.PostAsJsonAsync("ingest", data);
    response.EnsureSuccessStatusCode();
};
```

A slow destination adds latency to the POST. For durable ingestion, enqueue the event in your callback and handle delivery in a worker. Do not retain the request service provider or scoped services after the callback returns.

## Event reference

Every event includes `EventType`, `PageUrl` (path only) and `Timestamp` (server UTC). Optional fields are nullable.

| EventType | Switch | Default | Meaning |
| --- | --- | --- | --- |
| `page_view` | TrackPageViews | On | Initial start, restored page or new SPA path |
| `click` | TrackClicks | Off | EventName from the closest marked element |
| `scroll_depth` | TrackScrollDepth | Off | ScrollDepth of 25, 50, 75 or 100, once per page after scrolling |
| `time_on_page` | TrackTimeOnPage | Off | DurationMs for one visible interval. Sum intervals for total visible time |
| `custom` | TrackCustomEvents | On | EventName and a flat Properties dictionary |

Names and property keys start with an ASCII letter and allow letters, digits, periods, underscores and hyphens, up to 64 characters. Custom events allow up to 20 properties. Values may be strings of up to 256 UTF-16 code units, finite numbers, booleans or null. Each request is limited to 16 KiB of UTF-8 JSON. `track()` returning true means a send was attempted. Delivery is best effort and order is not guaranteed.

| Option | Default | Behavior |
| --- | --- | --- |
| OnTrackAsync | Required | Handles one accepted event per POST |
| Endpoint | /analytics/collect | Local JSON POST route |
| ScriptPath | /analytics/tracker.js | Local GET route for the embedded script |
| AutoStart | On | Starts when the script executes |
| TrackSessions | On | A random UUID stored in sessionStorage when available |
| TrackReferrer | On | Document referrer origin only |
| TrackBrowser | On | Approximate browser family |
| TrackOperatingSystem | On | Approximate OS family |
| TrackDevice | On | Desktop, tablet, mobile or unknown |
| TrackScreenResolution | Off | Screen dimensions in CSS pixels |
| TrackUtmParameters | On | utm_source, utm_medium, utm_campaign, utm_term and utm_content |
| TrackSpaNavigation | On | Observes pathname changes through pushState, replaceState and popstate |

## Operational notes

- Only mark the clicks you want to capture. The tracker does not read form values, button text or raw query strings into the event. It sends the selected UTM values separately. Paths, campaign fields and custom properties may still contain identifiers. Exclude sensitive routes and avoid personal data in those fields.
- The event model omits IP addresses and raw user agents. Infrastructure logs may still record them. The tracker uses no cookies or fingerprinting. POST requests omit browser credentials and the HTTP referrer. Configure the collection route accordingly if the host uses a fallback authorization policy.
- Session IDs are scoped to browser session storage, with no inactivity timeout. A duplicated tab may inherit an ID. If storage is blocked the ID is in memory. Without `crypto.randomUUID` a new ID is omitted. Prefer HTTPS.
- Hash-only and query-only changes do not generate new page views. Blazor enhanced navigation also uses the enhancedload hook when available at startup. Load the script once in the application shell. Validate navigation in your own router.
- Treat client events as untrusted telemetry. Never authorize actions or confirm payments from these values. Apply host-level rate limiting, for example `app.MapWebAnalytics().RequireRateLimiting("analytics")` with a registered ASP.NET Core policy and middleware. A same-origin browser check cannot authenticate callers.
- Malformed or disabled events return 400, disallowed fetch sites 403, oversized payloads 413 and unsupported content types 415. Callback exceptions propagate to the host. The browser does not retry. Closing the tab can lose events.

## Build from source

```sh
dotnet build WebAnalytics.sln -c Release
dotnet pack src/WebAnalytics/WebAnalytics.csproj -c Release -o ./artifacts
```

To install a local build in a separate application, append `--source /absolute/path/to/artifacts` to the install command.

See `docs/Architecture.md` in the source tree for the file guide and manual checks. Licensed under MIT.
