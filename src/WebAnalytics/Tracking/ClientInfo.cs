namespace WebAnalytics.Tracking;

// Broad categories only. User-Agent strings may be missing, reduced or spoofed.
internal readonly struct ClientInfo(string agent)
{
    private bool Has(string value) => agent.Contains(value, StringComparison.OrdinalIgnoreCase);

    public string Browser =>
        Has("Edg/") || Has("EdgiOS/") || Has("EdgA/") ? "Edge" :
        Has("OPR/") ? "Opera" :
        Has("Firefox/") || Has("FxiOS/") ? "Firefox" :
        Has("Chrome/") || Has("CriOS/") ? "Chrome" :
        Has("Safari/") ? "Safari" : "Unknown";

    public string OperatingSystem =>
        Has("Android") ? "Android" :
        Has("iPad") || Has("iPhone") || Has("iPod") ? "iOS" :
        Has("Windows") ? "Windows" :
        Has("Macintosh") ? "macOS" :
        Has("Linux") ? "Linux" : "Unknown";

    public string Device =>
        Has("iPad") || Has("Tablet") || (Has("Android") && !Has("Mobile")) ? "Tablet" :
        Has("Mobile") || Has("iPhone") ? "Mobile" :
        OperatingSystem is "Windows" or "macOS" or "Linux" ? "Desktop" : "Unknown";
}
