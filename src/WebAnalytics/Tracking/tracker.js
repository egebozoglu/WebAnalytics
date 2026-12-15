// The ASP.NET endpoint appends the public configuration as the argument to this function.
(function (config) {
    "use strict";
    if (window.webAnalytics) return;

    const sessionKey = "webAnalytics.session:" + config.endpoint;
    const validName = name => typeof name === "string" && /^[A-Za-z][A-Za-z0-9_.-]{0,63}$/.test(name);
    const campaignKeys = ["utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content"];
    let enabled = false;
    let sessionId;
    let page;
    let visibleSince;
    let reached = 0;
    let frame = 0;
    let suspended = false;
    let navigationInstalled = false;

    function session() {
        if (!config.trackSessions) return;
        let id;
        try { id = sessionStorage.getItem(sessionKey); } catch { /* Storage may be blocked. */ }
        if (!id && window.crypto?.randomUUID) {
            id = crypto.randomUUID();
            try { sessionStorage.setItem(sessionKey, id); } catch { /* Keep it in memory. */ }
        }
        return id || undefined;
    }

    function snapshot() {
        const url = new URL(location.href);
        const data = { pageUrl: url.pathname };
        if (config.trackReferrer && document.referrer) {
            try {
                const source = new URL(document.referrer);
                if (["http:", "https:"].includes(source.protocol)) data.referrer = source.origin;
            } catch { /* Ignore malformed referrers. */ }
        }
        if (config.trackUtmParameters) {
            const utm = {};
            for (const key of campaignKeys) {
                const value = url.searchParams.get(key);
                if (value && value.length <= 128) utm[key] = value;
            }
            if (Object.keys(utm).length) data.utmParameters = utm;
        }
        if (config.trackScreenResolution) data.screenResolution = screen.width + "x" + screen.height;
        return data;
    }

    function send(eventType, fields = {}) {
        if (!enabled || suspended) return false;
        try {
            const body = JSON.stringify({ eventType, ...page, sessionId, ...fields });
            if (new TextEncoder().encode(body).length > 16384) return false;
            // A failed telemetry request must never break a user interaction.
            void fetch(config.endpoint, {
                method: "POST", body, headers: { "Content-Type": "application/json" },
                credentials: "omit", mode: "same-origin", redirect: "error",
                referrerPolicy: "no-referrer", keepalive: true
            }).catch(() => {});
            return true;
        } catch { return false; }
    }

    function track(eventName, properties = {}) {
        if (!enabled || !config.trackCustomEvents || !validName(eventName)) return false;
        if (!properties || typeof properties !== "object" || Array.isArray(properties)) return false;
        const entries = Object.entries(properties);
        if (entries.length > 20) return false;
        for (const [key, value] of entries) {
            if (!validName(key)) return false;
            if (value !== null && typeof value !== "boolean" && !Number.isFinite(value) &&
                !(typeof value === "string" && value.length <= 256)) return false;
        }
        return send("custom", { eventName, properties: Object.fromEntries(entries) });
    }

    function click(event) {
        if (!enabled || !config.trackClicks) return;
        const target = event.target.closest?.("[data-analytics-event]");
        const eventName = target?.getAttribute("data-analytics-event");
        if (validName(eventName)) send("click", { eventName });
    }

    function checkScroll() {
        frame = 0;
        if (!enabled || suspended || !config.trackScrollDepth) return;
        const height = document.documentElement.scrollHeight;
        if (height <= innerHeight) return;
        const percent = (scrollY + innerHeight + 1) * 100 / height;
        for (const scrollDepth of [25, 50, 75, 100]) {
            if (scrollDepth > reached && percent >= scrollDepth) {
                reached = scrollDepth;
                send("scroll_depth", { scrollDepth });
            }
        }
    }

    function scrolled() {
        if (enabled && config.trackScrollDepth && !frame) frame = requestAnimationFrame(checkScroll);
    }

    // Report non-overlapping visible intervals. A hidden tab contributes no background time.
    function beginInterval() {
        if (config.trackTimeOnPage && !document.hidden && visibleSince === undefined)
            visibleSince = performance.now();
    }

    function finishInterval() {
        if (visibleSince === undefined) return;
        const durationMs = Math.round(performance.now() - visibleSince);
        visibleSince = undefined;
        if (durationMs > 0) send("time_on_page", { durationMs });
    }

    function beginPage() {
        page = snapshot();
        reached = 0;
        beginInterval();
        if (config.trackPageViews) send("page_view");
    }

    function navigate() {
        if (!enabled || suspended || location.pathname === page.pageUrl) return;
        finishInterval();
        beginPage();
    }

    function installNavigation() {
        if (navigationInstalled || !config.trackSpaNavigation) return;
        navigationInstalled = true;
        for (const key of ["pushState", "replaceState"]) {
            const original = history[key];
            history[key] = function (...args) {
                const result = original.apply(this, args);
                navigate();
                return result;
            };
        }
        window.addEventListener("popstate", navigate);
        // Blazor enhanced navigation can notify the tracker after the DOM update.
        window.Blazor?.addEventListener?.("enhancedload", navigate);
    }

    function start() {
        if (enabled) return;
        enabled = true;
        suspended = false;
        sessionId = session();
        beginPage();
        installNavigation();
    }

    function stop() {
        enabled = false;
        visibleSince = page = sessionId = undefined;
        if (frame) cancelAnimationFrame(frame);
        frame = 0;
        if (config.trackSessions) {
            try { sessionStorage.removeItem(sessionKey); } catch { /* No storage access. */ }
        }
    }

    if (config.trackClicks) document.addEventListener("click", click, true);
    if (config.trackScrollDepth) window.addEventListener("scroll", scrolled, { passive: true });
    if (config.trackTimeOnPage) document.addEventListener("visibilitychange", () => {
        if (!enabled || suspended) return;
        if (document.hidden) finishInterval();
        else beginInterval();
    });
    window.addEventListener("pagehide", () => {
        if (!enabled) return;
        finishInterval();
        suspended = true;
    });
    window.addEventListener("pageshow", event => {
        if (event.persisted && enabled) {
            suspended = false;
            beginPage();
        }
    });

    window.webAnalytics = Object.freeze({ start, stop, track, isEnabled: () => enabled });
    if (config.autoStart) start();
})
