using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using WebAnalytics.Tracking;

namespace WebAnalytics;

public static class WebAnalyticsExtensions
{
    private const int MaxBodyBytes = 16 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 6,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict
    };

    public static IServiceCollection AddWebAnalytics(this IServiceCollection services,
        Action<WebAnalyticsOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var options = new WebAnalyticsOptions();
        configure(options);
        options.Validate();
        // Keep the startup snapshot private so script and receiver always agree.
        return services.AddSingleton(new Settings(options with { }));
    }

    // Return the collection route so hosts can apply their own rate limit or authorization policy.
    public static RouteHandlerBuilder MapWebAnalytics(this IEndpointRouteBuilder routes)
    {
        var options = routes.ServiceProvider.GetRequiredService<Settings>().Value;
        using var stream = typeof(WebAnalyticsExtensions).Assembly
            .GetManifestResourceStream("WebAnalytics.tracker.js")
            ?? throw new InvalidOperationException("Embedded analytics tracker was not found.");
        using var reader = new StreamReader(stream);
        var tracker = reader.ReadToEnd();

        routes.MapGet(options.ScriptPath, (HttpContext context) =>
        {
            // Send only public tracker settings. Never serialize server delegates or services.
            var config = new
            {
                endpoint = context.Request.PathBase.Add(new PathString(options.Endpoint)).ToUriComponent(),
                options.AutoStart, options.TrackSessions, options.TrackPageViews, options.TrackClicks,
                options.TrackScrollDepth, options.TrackTimeOnPage, options.TrackCustomEvents,
                options.TrackReferrer, options.TrackScreenResolution, options.TrackUtmParameters,
                options.TrackSpaNavigation
            };
            context.Response.Headers.CacheControl = "no-store";
            return Results.Text($"{tracker}\n({JsonSerializer.Serialize(config, Json)});",
                "application/javascript; charset=utf-8");
        }).ExcludeFromDescription();

        Func<HttpContext, Task<IResult>> collect = context => CollectAsync(context, options);
        return routes.MapPost(options.Endpoint, collect)
            .ExcludeFromDescription();
    }

    private static async Task<IResult> CollectAsync(HttpContext context, WebAnalyticsOptions options)
    {
        var request = context.Request;
        if (request.Headers.TryGetValue("Sec-Fetch-Site", out var site) && site != "same-origin")
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        if (!request.HasJsonContentType())
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        if (request.ContentLength > MaxBodyBytes)
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

        // Cap chunked requests too, without depending on Kestrel-specific features.
        var buffer = new byte[MaxBodyBytes + 1];
        var length = await request.Body.ReadAtLeastAsync(buffer, buffer.Length,
            throwOnEndOfStream: false, context.RequestAborted);
        if (length > MaxBodyBytes)
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

        TrackingPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<TrackingPayload>(buffer.AsSpan(0, length), Json);
        }
        catch (JsonException)
        {
            return Results.BadRequest();
        }

        var data = payload?.Normalize(options, new ClientInfo(request.Headers.UserAgent.ToString()));
        if (data is null) return Results.BadRequest();

        // Await the callback before disposing the request scope. Let host middleware handle failures.
        await options.OnTrackAsync!(data, context.RequestServices);
        return Results.NoContent();
    }

    private sealed record Settings(WebAnalyticsOptions Value);
}
