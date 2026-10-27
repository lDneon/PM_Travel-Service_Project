/* ============================================================
   Auzigo - Phase 1 database
   04 - Test queries and basic INSERT / UPDATE / DELETE
   Target: Microsoft SQL Server 2019 or later (also Azure SQL / LocalDB)
   ============================================================ */
 
USE Auzigo;
GO
 
-- Part A: SELECT queries
 
-- Q1: Airports with their cities
SELECT a.IataCode, a.AirportName, c.CityName, c.StateRegion, c.Country
FROM Airport a
JOIN City c ON c.CityID = a.CityID
ORDER BY c.Country, a.IataCode;
GO
 
-- Q2: Flight itineraries with every segment in order
SELECT al.IataCode AS Airline, f.FlightNumber, f.FlightDate, s.SegmentOrder,
       dep.IataCode AS FromAirport, arr.IataCode AS ToAirport,
       s.DepartureTime, s.ArrivalTime
FROM Flight f
JOIN Airline al        ON al.AirlineID  = f.AirlineID
JOIN FlightSegment s   ON s.FlightID    = f.FlightID
JOIN Airport dep       ON dep.AirportID = s.DepartureAirportID
JOIN Airport arr       ON arr.AirportID = s.ArrivalAirportID
ORDER BY f.FlightDate, f.FlightNumber, s.SegmentOrder;
GO
 
-- Q3: Lowest economy fare seen per destination and holiday period
SELECT h.HolidayName, c.CityName AS Destination, MIN(p.PriceUsd) AS LowestEconomyUsd
FROM FlightPrice p
JOIN HolidayDate h         ON h.HolidayDateID = p.HolidayDateID
JOIN HolidayDestination d  ON d.DestinationID = p.DestinationID
JOIN City c                ON c.CityID        = d.CityID
WHERE p.CabinClass = 'Economy'
GROUP BY h.HolidayName, c.CityName
ORDER BY h.HolidayName, c.CityName;
GO
 
-- Q4: Price history for Qantas flight 11
SELECT p.CabinClass, p.CapturedAt, p.PriceUsd
FROM FlightPrice p
JOIN Flight f   ON f.FlightID  = p.FlightID
JOIN Airline a  ON a.AirlineID = f.AirlineID
WHERE a.IataCode = 'QF' AND f.FlightNumber = '11'
ORDER BY p.CabinClass, p.CapturedAt;
GO
 
-- Q5: Most recent price for each flight and cabin
WITH ranked AS (
    SELECT p.FlightID, p.CabinClass, p.PriceUsd, p.CapturedAt,
           ROW_NUMBER() OVER (PARTITION BY p.FlightID, p.CabinClass
                              ORDER BY p.CapturedAt DESC) AS rn
    FROM FlightPrice p
)
SELECT a.IataCode AS Airline, f.FlightNumber, r.CabinClass, r.PriceUsd, r.CapturedAt
FROM ranked r
JOIN Flight f  ON f.FlightID  = r.FlightID
JOIN Airline a ON a.AirlineID = f.AirlineID
WHERE r.rn = 1
ORDER BY a.IataCode, f.FlightNumber, r.CabinClass;
GO
 
-- Q6: Saved searches per user (users with none still appear)
SELECT u.FullName, COUNT(s.SearchID) AS SavedSearches
FROM AppUser u
LEFT JOIN SavedSearch s ON s.UserID = u.UserID
GROUP BY u.UserID, u.FullName
ORDER BY u.FullName;
GO
 
-- Q7: Preferred airlines for each user
SELECT u.FullName, a.AirlineName, p.MaxBudgetUsd, p.MaxStops
FROM AppUser u
JOIN UserPreference p  ON p.UserID       = u.UserID
JOIN PreferredAirline pa ON pa.PreferenceID = p.PreferenceID
JOIN Airline a         ON a.AirlineID    = pa.AirlineID
ORDER BY u.FullName, a.AirlineName;
GO
 
-- Q8: Recorded flight changes
SELECT a.IataCode AS Airline, f.FlightNumber, ch.ChangeType, ch.OldValue, ch.NewValue, ch.ChangedAt
FROM FlightChange ch
JOIN Flight f  ON f.FlightID  = ch.FlightID
JOIN Airline a ON a.AirlineID = f.AirlineID
ORDER BY ch.ChangedAt;
GO
 
-- Part B: INSERT, UPDATE and DELETE with a check after each step
 
-- C1 (INSERT): Add a new user
INSERT INTO AppUser (FullName, Email) VALUES ('Mia Carter', 'mia.carter@example.com');
GO
 
-- C2 (INSERT): Add a preference row for the new user
INSERT INTO UserPreference (UserID, MaxBudgetUsd, MaxStops, FlexibleDates)
    VALUES ((SELECT UserID FROM AppUser WHERE Email = 'mia.carter@example.com'), 1400.00, 1, 0);
GO
 
-- C3 (INSERT): Add a saved search for the new user
INSERT INTO SavedSearch (UserID, OriginAirportID, DestinationID, DepartureDate, ReturnDate)
    VALUES ((SELECT UserID FROM AppUser WHERE Email = 'mia.carter@example.com'),
            (SELECT AirportID FROM Airport WHERE IataCode = 'SYD'),
            (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID WHERE c.CityName = 'New York'),
            '2026-12-18', '2027-01-04');
GO
 
-- C4 (SELECT): Read the new user back with the preference and search
SELECT u.FullName, u.IsActive, p.MaxBudgetUsd, s.DepartureDate, s.ReturnDate
FROM AppUser u
JOIN UserPreference p ON p.UserID = u.UserID
JOIN SavedSearch s    ON s.UserID = u.UserID
WHERE u.Email = 'mia.carter@example.com';
GO
 
-- C5 (UPDATE): Raise the new user's budget
UPDATE UserPreference SET MaxBudgetUsd = 1800.00
WHERE UserID = (SELECT UserID FROM AppUser WHERE Email = 'mia.carter@example.com');
GO
 
-- C6 (UPDATE): Deactivate Jack Thompson's account
UPDATE AppUser SET IsActive = 0 WHERE Email = 'jack.thompson@example.com';
GO
 
-- C7 (SELECT): Check both updates
SELECT u.FullName, u.IsActive, p.MaxBudgetUsd
FROM AppUser u
LEFT JOIN UserPreference p ON p.UserID = u.UserID
WHERE u.Email IN ('mia.carter@example.com', 'jack.thompson@example.com')
ORDER BY u.FullName;
GO
 
-- C8 (DELETE): Delete the saved search that has no return date
DELETE FROM SavedSearch WHERE ReturnDate IS NULL;
GO
 
-- C9 (DELETE): Delete the new user (children should go with it)
DELETE FROM AppUser WHERE Email = 'mia.carter@example.com';
GO
 
-- C10 (SELECT): Confirm the cascade removed the preference and saved search
SELECT (SELECT COUNT(*) FROM AppUser WHERE Email = 'mia.carter@example.com') AS UsersLeft,
       (SELECT COUNT(*) FROM UserPreference WHERE MaxBudgetUsd = 1800.00) AS PreferencesLeft,
       (SELECT COUNT(*) FROM SavedSearch) AS SavedSearchesRemaining;
GO