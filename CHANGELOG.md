# Changelog

## 0.1.0-preview.1

First preview of WebAnalytics for ASP.NET Core 10.

- Serve an embedded JavaScript tracker from your application.
- Track page views, marked clicks, scroll milestones, visible time and custom events.
- Control tracking with start and stop methods and optional tab sessions.
- Route accepted events to your own storage or external service through `OnTrackAsync`.
- Inspect real callback payloads in a local sample application.

Delivery is best effort. This preview does not retry failed requests or guarantee event order.

```sh
dotnet add package EgeBozoglu.WebAnalytics --version 0.1.0-preview.1
```
