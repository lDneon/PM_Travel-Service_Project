-- Historical price ranking only. No holiday eligibility or cabin-selection policy.
-- Budget and other fare filters belong AFTER ranking, never before it.
WITH ranked AS (
    SELECT p.*, ROW_NUMBER() OVER (
        PARTITION BY FlightID, CabinClass
        ORDER BY CapturedAt DESC, PriceID DESC
    ) AS rn
    FROM FlightPrice AS p
)
SELECT PriceID, FlightID, DestinationID, HolidayDateID, CabinClass,
       PriceUsdCents, CapturedAt
FROM ranked WHERE rn = 1
ORDER BY FlightID, CabinClass;
