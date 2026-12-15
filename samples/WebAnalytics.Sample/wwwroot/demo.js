"use strict";
const byId = id => document.getElementById(id);
const tracker = window.webAnalytics;
let lastSnapshot;

function renderState() {
    const on = tracker.isEnabled();
    byId("state").textContent = on ? "Active" : "Stopped";
    byId("state").classList.toggle("on", on);
    byId("toggle").textContent = on ? "Stop tracking" : "Start tracking";
    for (const id of ["purchase", "marked", "route"]) byId(id).disabled = !on;
    byId("path").textContent = location.pathname;
}

byId("toggle").onclick = () => {
    if (tracker.isEnabled()) tracker.stop();
    else tracker.start();
    renderState();
};
byId("purchase").onclick = () => tracker.track("purchase", {
    productId: "PRD-001", amount: 149.99, currency: "USD"
});
byId("route").onclick = () => {
    history.pushState({}, "", location.pathname === "/" ? "/pricing" : "/");
    renderState();
};
window.addEventListener("popstate", renderState);
renderState();

// Render server-confirmed data as plain text, including untrusted property values.
async function refresh() {
    try {
        const response = await fetch("/demo/events");
        if (!response.ok) throw new Error();
        const events = await response.json();
        byId("message").hidden = events.length > 0;
        byId("message").textContent = "Waiting for the first event.";
        const snapshot = JSON.stringify(events);
        if (lastSnapshot === snapshot) return;
        lastSnapshot = snapshot;
        byId("count").textContent = events.length + " / 30";
        const list = byId("events");
        const expanded = new Set([...list.querySelectorAll("details[open]")].map(el => el.dataset.time));
        list.replaceChildren();
        for (const event of events) {
            const row = document.createElement("details");
            row.dataset.time = event.timestamp;
            row.open = expanded.has(event.timestamp) || events.length === 1;
            const summary = document.createElement("summary");
            const detail = event.eventName || (event.scrollDepth ? event.scrollDepth + "%" :
                event.durationMs != null ? event.durationMs + " ms" : event.pageUrl);
            summary.textContent = event.eventType + " / " + detail;
            const time = document.createElement("time");
            time.textContent = new Date(event.timestamp).toLocaleTimeString();
            summary.append(time);
            const payload = document.createElement("pre");
            payload.textContent = JSON.stringify(event, null, 2);
            row.append(summary, payload);
            list.append(row);
        }
    } catch {
        byId("message").hidden = false;
        byId("message").textContent = "Cannot reach the sample server. Retrying…";
    } finally { setTimeout(refresh, 1000); }
}
refresh();
