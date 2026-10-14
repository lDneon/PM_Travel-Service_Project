// Standalone ES module for frontend-owned pages; does not modify layout or DOM.
// Import recommendHolidays, pass form field values, and render returned data using
// textContent. Set endpoint to a Razor-generated URL when hosted under a path base.
// AbortSignal supports cancelling stale searches.
export async function recommendHolidays(criteria, {
    signal,
    endpoint = "/api/holiday-recommendations"
} = {}) {
    signal?.throwIfAborted();
    const url = new URL(endpoint, globalThis.location.origin);
    if (url.origin !== globalThis.location.origin) {
        throw new Error("Holiday recommendations require a same-origin endpoint.");
    }
    const fields = [
        "DepartureAirport", "DestinationAirport", "DepartureDate", "ReturnDate",
        "TripType", "AdultCount", "ChildCount", "Budget", "PreferredAirline", "MaximumStops"
    ];
    for (const field of fields) {
        const value = criteria[field];
        if (value !== undefined && value !== null && value !== "") {
            url.searchParams.set(field, String(value));
        }
    }
    const response = await fetch(url, {
        method: "GET", headers: { Accept: "application/json" },
        credentials: "same-origin", cache: "no-store", signal
    });
    const body = await response.json().catch(error => {
        if (error?.name === "AbortError") throw error;
        return null;
    });
    signal?.throwIfAborted();
    if (!response.ok) {
        const error = new Error(body?.detail || body?.title || "Holiday recommendation request failed.");
        error.status = response.status;
        error.errors = body?.errors || {};
        throw error;
    }
    if (!body || !Array.isArray(body.recommendations)) {
        throw new Error("Invalid holiday recommendation response.");
    }
    return body;
}
