# From a click to a callback

A host application has two integration points. Register the destination once with `AddWebAnalytics`, then call `MapWebAnalytics` to expose an embedded script and a local JSON endpoint. No service is started in the background.

## Source map

All library paths below are relative to `src/WebAnalytics`.

| File | Responsibility | Change it when… |
| --- | --- | --- |
| WebAnalytics.csproj | Sets the NuGet identity and embeds the tracker under a fixed resource name. | Changing the version, target framework or packaged files. |
| WebAnalyticsOptions.cs | Defines defaults and validates the local paths and required callback. | Adding a feature switch or changing a default. |
| WebAnalyticsExtensions.cs | Registers a private configuration snapshot, maps GET and POST, limits request size and awaits the host callback. | Changing HTTP behavior or passing another public switch to JavaScript. |
| Tracking/tracker.js | Exposes the browser API, observes marked clicks, tracks navigation and measures visible time. | Changing the browser-side measurement logic. |
| Tracking/TrackingPayload.cs | Converts the wire model to a normalized event and enforces feature flags on the server. | Accepting a new payload field or event type. |
| Tracking/ClientInfo.cs | Reduces user agent text to broad categories. | Adjusting the browser, device or OS classification rules. |
| AnalyticsEvent.cs | Defines the public record received by the host. | Changing the callback contract. Consider compatibility with existing consumers. |

## Walk through a marked click

1. At startup, the host enables `TrackClicks` and registers an async delegate. Missing callbacks and invalid paths fail immediately.
2. The browser requests the tracker. The GET handler reads the embedded function captured when routes were mapped and appends its public options. The callback and service provider stay on the server.
3. Once tracking is active, a click on a nested icon bubbles through a marked button. The capture listener finds the nearest `data-analytics-event` and takes its value. Unmarked clicks are ignored.
4. The browser sends one JSON request to the local collection route. A minimal click body looks like this.

```json
{
  "eventType": "click",
  "eventName": "pricing_clicked",
  "pageUrl": "/pricing"
}
```

5. The POST handler reads at most 16 KiB plus one detection byte. The normalizer checks that the event type is enabled, validates the event name, strips query and fragment text and sets a server timestamp. Disabled optional fields are omitted or null.
6. The callback receives `AnalyticsEvent` and `HttpContext.RequestServices`. Resolve scoped dependencies here. Multiple requests can run concurrently, so avoid shared mutable state in the delegate.
7. The sample adds the event to a bounded queue under a lock. Only the sample exposes `/demo/events`. The production library has no event history, read API or data retention policy.

## Manual verification

Run the sample and open the browser's Network and Storage panels. Filter requests by `collect` to distinguish analytics traffic from the sample's event list polling.

| Action | Expected observation |
| --- | --- |
| Open `/?utm_source=sample&token=private#fragment` in a fresh tab. | No analytics POST or new session key until Start tracking. |
| Start tracking. | One page view for `/`, with only `utm_source` in campaign data. |
| Select the marked button, then send a purchase. | A click named `pricing_clicked` and a custom event with numeric amount and string currency. |
| Change SPA route and use Back. | Page views for new paths and visible intervals attributed to previous paths. |
| Scroll to the bottom twice without navigating. | Each crossed milestone appears once for that page. Delivery order may vary. |
| Switch tabs and return. | Visible intervals exclude background time. |
| Stop tracking and call `webAnalytics.track("example")`. | The call returns false and no new analytics POST is initiated. Existing history remains visible. |

To test a package independently, pack it into a local directory, use an empty ASP.NET Core project targeting .NET 10, and follow the local install and registration steps in the README. Verify the script loads without copying tracker.js to the consuming project.
