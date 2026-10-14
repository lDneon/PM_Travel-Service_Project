import test from "node:test";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

const source = await readFile(new URL("../../Auzigo_Project/wwwroot/js/holiday-recommendations.js", import.meta.url), "utf8");
const { recommendHolidays } = await import("data:text/javascript;base64," + Buffer.from(source).toString("base64"));

async function withBrowser(fetch, action) {
    const originalFetch = globalThis.fetch;
    const originalLocation = globalThis.location;
    globalThis.fetch = fetch;
    globalThis.location = { origin: "https://auzigo.example" };
    try { await action(); }
    finally {
        globalThis.fetch = originalFetch;
        if (originalLocation === undefined) delete globalThis.location;
        else globalThis.location = originalLocation;
    }
}

test("submits optional-destination discovery and preserves zero-valued filters", async () => {
    const abort = new AbortController();
    await withBrowser(async (url, options) => {
        assert.equal(url.pathname, "/api/holiday-recommendations");
        assert.equal(url.searchParams.get("DepartureAirport"), "SYD");
        assert.equal(url.searchParams.has("DestinationAirport"), false);
        assert.equal(url.searchParams.get("ChildCount"), "0");
        assert.equal(url.searchParams.get("MaximumStops"), "0");
        assert.equal(url.searchParams.has("Untrusted"), false);
        assert.equal(options.signal, abort.signal);
        assert.equal(options.method, "GET");
        assert.equal(options.cache, "no-store");
        return new Response(JSON.stringify({ recommendations: [] }), { status: 200 });
    }, async () => {
        assert.deepEqual(await recommendHolidays({
            DepartureAirport: "SYD", DestinationAirport: "", ChildCount: 0,
            MaximumStops: 0, Untrusted: "ignored"
        }, { signal: abort.signal }), { recommendations: [] });
    });
});

test("supports explicit destination and a Razor-generated path-base URL", async () => {
    await withBrowser(async url => {
        assert.equal(url.pathname, "/auzigo/api/holiday-recommendations");
        assert.equal(url.searchParams.get("DestinationAirport"), "LAX");
        assert.equal(url.searchParams.get("PreferredAirline"), "A & B");
        return new Response(JSON.stringify({ recommendations: [] }));
    }, () => recommendHolidays({ DestinationAirport: "LAX", PreferredAirline: "A & B" },
        { endpoint: "/auzigo/api/holiday-recommendations" }));
});

for (const status of [400, 501, 503, 500]) {
    test("exposes HTTP " + status + " details rather than pretending success", async () => {
        await withBrowser(async () => new Response(JSON.stringify({
            title: "Request failed", detail: "Test problem",
            errors: { AdultCount: ["Invalid count"] }
        }), { status }), async () => {
            await assert.rejects(recommendHolidays({}), error =>
                error.status === status && error.message === "Test problem" &&
                error.errors.AdultCount[0] === "Invalid count");
        });
    });
}

test("rejects off-origin endpoints without issuing a request", async () => {
    await withBrowser(() => assert.fail("fetch should not run"), async () => {
        await assert.rejects(recommendHolidays({}, { endpoint: "https://other.example/search" }),
            /same-origin/);
    });
});

test("pre-cancellation prevents request", async () => {
    const abort = new AbortController();
    abort.abort();
    await withBrowser(() => assert.fail("fetch should not run"), async () => {
        await assert.rejects(recommendHolidays({}, { signal: abort.signal }), { name: "AbortError" });
    });
});

test("propagates network cancellation", async () => {
    await withBrowser(async () => { throw new DOMException("Cancelled", "AbortError"); }, async () => {
        await assert.rejects(recommendHolidays({}), { name: "AbortError" });
    });
});

test("propagates body-read cancellation", async () => {
    await withBrowser(async () => ({
        ok: true, json: async () => { throw new DOMException("Cancelled", "AbortError"); }
    }), async () => {
        await assert.rejects(recommendHolidays({}), { name: "AbortError" });
    });
});

test("rejects malformed successful response", async () => {
    await withBrowser(async () => new Response("not json"), async () => {
        await assert.rejects(recommendHolidays({}), /Invalid holiday recommendation response/);
    });
});
