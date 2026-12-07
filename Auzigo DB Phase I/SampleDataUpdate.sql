/* ============================================================
Auzigo - Phase 1 database
07 - Sample data update (additive)
Run after the create, index and sample-data scripts.
Adds routes, holidays and flights dated Dec 2026 to Nov 2027
so searches fall inside the app's 365-day window.
All values are made up. Safe to rerun.
============================================================ */
USE Auzigo;
GO

-- Cities
INSERT INTO City (CityName, StateRegion, Country)
SELECT v.CityName, v.StateRegion, v.Country
FROM (VALUES
  ('Perth','WA','Australia'),
  ('Auckland','AUK','New Zealand'),
  ('Washington','DC','United States'),
  ('Seattle','WA','United States'),
  ('Chicago','IL','United States')
  ) AS v(CityName, StateRegion, Country)
WHERE NOT EXISTS (SELECT 1 FROM City c
  WHERE c.CityName = v.CityName AND c.StateRegion = v.StateRegion AND c.Country = v.Country);
GO

-- Airlines
INSERT INTO Airline (IataCode, AirlineName)
SELECT v.IataCode, v.AirlineName
FROM (VALUES ('VA','Virgin Australia'), ('NZ','Air New Zealand')) AS v(IataCode, AirlineName)
WHERE NOT EXISTS (SELECT 1 FROM Airline a WHERE a.IataCode = v.IataCode);
GO

-- Airports
INSERT INTO Airport (IataCode, AirportName, CityID)
SELECT v.IataCode, v.AirportName, c.CityID
FROM (VALUES
  ('PER','Perth Airport','Perth'),
  ('AKL','Auckland Airport','Auckland'),
  ('IAD','Washington Dulles International Airport','Washington'),
  ('SEA','Seattle-Tacoma International Airport','Seattle'),
  ('ORD','Chicago O''Hare International Airport','Chicago')
  ) AS v(IataCode, AirportName, CityName)
JOIN City c ON c.CityName = v.CityName
WHERE NOT EXISTS (SELECT 1 FROM Airport a WHERE a.IataCode = v.IataCode);
GO

-- Airport connections (approximate sample values)
INSERT INTO AirportConnection (OriginAirportID, DestinationAirportID, DistanceKm, TypicalDurationMin)
SELECT o.AirportID, d.AirportID, v.DistanceKm, v.DurationMin
FROM (VALUES
  ('SYD','IAD',15700,1230), ('SYD','SEA',12450,900), ('SYD','ORD',14900,1150),
  ('PER','LAX',15600,1260), ('BNE','SFO',11600,830), ('MEL','SFO',12600,900)
  ) AS v(Origin, Dest, DistanceKm, DurationMin)
JOIN Airport o ON o.IataCode = v.Origin
JOIN Airport d ON d.IataCode = v.Dest
WHERE NOT EXISTS (SELECT 1 FROM AirportConnection x
  WHERE x.OriginAirportID = o.AirportID AND x.DestinationAirportID = d.AirportID);
GO

-- Holiday destinations
INSERT INTO HolidayDestination (CityID, Description, PeakSeason)
SELECT c.CityID, v.Description, v.PeakSeason
FROM (VALUES
  ('Washington','Museums, monuments and cherry blossom season','Mar-Apr'),
  ('Seattle','Waterfront, markets and national parks nearby','Jun-Sep'),
  ('Chicago','Architecture, lakefront and food','May-Sep')
  ) AS v(CityName, Description, PeakSeason)
JOIN City c ON c.CityName = v.CityName
WHERE NOT EXISTS (SELECT 1 FROM HolidayDestination d WHERE d.CityID = c.CityID);
GO

-- Holiday periods
INSERT INTO HolidayDate (HolidayName, Region, StartDate, EndDate)
SELECT v.HolidayName, v.Region, v.StartDate, v.EndDate
FROM (VALUES
  ('US Memorial Day 2027','US','2027-05-28','2027-05-31'),
  ('Australian Winter School Holidays 2027','AU','2027-07-03','2027-07-18'),
  ('US Labor Day 2027','US','2027-09-03','2027-09-06'),
  ('US Thanksgiving 2027','US','2027-11-25','2027-11-28')
  ) AS v(HolidayName, Region, StartDate, EndDate)
WHERE NOT EXISTS (SELECT 1 FROM HolidayDate h
  WHERE h.HolidayName = v.HolidayName AND h.StartDate = v.StartDate);
GO

-- Staging tables for the new flights (temp tables last for this session)
IF OBJECT_ID('tempdb..#NewFlight') IS NOT NULL DROP TABLE #NewFlight;
IF OBJECT_ID('tempdb..#NewSegment') IS NOT NULL DROP TABLE #NewSegment;
IF OBJECT_ID('tempdb..#NewPrice') IS NOT NULL DROP TABLE #NewPrice;

CREATE TABLE #NewFlight (AirlineCode CHAR(2), FlightNumber NVARCHAR(10), FlightDate DATE);
CREATE TABLE #NewSegment (AirlineCode CHAR(2), FlightNumber NVARCHAR(10), FlightDate DATE, SegmentOrder TINYINT, FromCode CHAR(3), ToCode CHAR(3), DepTime DATETIME2(0), ArrTime DATETIME2(0));
CREATE TABLE #NewPrice (AirlineCode CHAR(2), FlightNumber NVARCHAR(10), FlightDate DATE, DestCity NVARCHAR(100) NULL, HolidayName NVARCHAR(100) NULL, CabinClass NVARCHAR(20), PriceUsd DECIMAL(10,2), CapturedAt DATETIME2(0));

INSERT INTO #NewFlight VALUES
('QF','12','2026-12-18'), ('UA','101','2026-12-23'), ('VA','23','2027-01-08'),
('NZ','6','2027-02-05'), ('AA','74','2027-02-10'), ('DL','43','2027-03-25'),
('HA','455','2027-04-10'), ('VA','25','2027-05-27'), ('QF','17','2027-07-02'),
('UA','862','2027-07-05'), ('UA','839','2027-09-24'), ('DL','45','2027-11-20');

-- Segment times are UTC. A flight's first segment departs on its FlightDate.
INSERT INTO #NewSegment VALUES
('QF','12','2026-12-18',1,'SYD','LAX','2026-12-18 05:30:00','2026-12-18 19:15:00'),
('UA','101','2026-12-23',1,'SYD','SFO','2026-12-23 04:00:00','2026-12-23 18:20:00'),
('VA','23','2027-01-08',1,'BNE','LAX','2027-01-08 06:00:00','2027-01-08 19:30:00'),
('NZ','6','2027-02-05',1,'SYD','AKL','2027-02-05 02:00:00','2027-02-05 05:30:00'),
('NZ','6','2027-02-05',2,'AKL','LAX','2027-02-05 08:00:00','2027-02-05 20:00:00'),
('AA','74','2027-02-10',1,'SYD','DFW','2027-02-10 06:00:00','2027-02-10 23:00:00'),
('DL','43','2027-03-25',1,'MEL','LAX','2027-03-25 06:30:00','2027-03-25 21:45:00'),
('DL','43','2027-03-25',2,'LAX','JFK','2027-03-26 01:30:00','2027-03-26 07:00:00'),
('HA','455','2027-04-10',1,'SYD','HNL','2027-04-10 07:00:00','2027-04-10 16:30:00'),
('VA','25','2027-05-27',1,'PER','SYD','2027-05-27 01:00:00','2027-05-27 05:00:00'),
('VA','25','2027-05-27',2,'SYD','LAX','2027-05-27 08:30:00','2027-05-27 22:30:00'),
('QF','17','2027-07-02',1,'SYD','LAX','2027-07-02 05:30:00','2027-07-02 19:30:00'),
('QF','17','2027-07-02',2,'LAX','SEA','2027-07-03 01:00:00','2027-07-03 03:50:00'),
('UA','862','2027-07-05',1,'SYD','SFO','2027-07-05 04:00:00','2027-07-05 18:15:00'),
('UA','862','2027-07-05',2,'SFO','ORD','2027-07-05 21:00:00','2027-07-06 01:15:00'),
('UA','839','2027-09-24',1,'SYD','SFO','2027-09-24 04:00:00','2027-09-24 18:00:00'),
('UA','839','2027-09-24',2,'SFO','IAD','2027-09-24 21:30:00','2027-09-25 03:00:00'),
('DL','45','2027-11-20',1,'BNE','LAX','2027-11-20 07:00:00','2027-11-20 20:30:00'),
('DL','45','2027-11-20',2,'LAX','JFK','2027-11-21 00:30:00','2027-11-21 06:00:00');

INSERT INTO #NewPrice VALUES
('QF','12','2026-12-18','Los Angeles','Australian Summer School Holidays 2026-27','Economy',1480.00,'2026-12-01 09:00:00'),
('QF','12','2026-12-18','Los Angeles','Australian Summer School Holidays 2026-27','Economy',1535.00,'2026-12-05 09:00:00'),
('QF','12','2026-12-18','Los Angeles','Australian Summer School Holidays 2026-27','Business',5400.00,'2026-12-05 09:00:00'),
('UA','101','2026-12-23','San Francisco','Australian Summer School Holidays 2026-27','Economy',1590.00,'2026-12-02 09:00:00'),
('UA','101','2026-12-23','San Francisco','Australian Summer School Holidays 2026-27','Premium Economy',2350.00,'2026-12-02 09:00:00'),
('VA','23','2027-01-08','Los Angeles','Australian Summer School Holidays 2026-27','Economy',1260.00,'2026-12-03 09:00:00'),
('NZ','6','2027-02-05','Los Angeles',NULL,'Economy',1385.00,'2026-12-04 09:00:00'),
('AA','74','2027-02-10',NULL,NULL,'Economy',1620.00,'2026-12-03 09:00:00'),
('DL','43','2027-03-25','New York','Easter 2027','Economy',1710.00,'2026-12-02 09:00:00'),
('DL','43','2027-03-25','New York','Easter 2027','Premium Economy',2480.00,'2026-12-02 09:00:00'),
('HA','455','2027-04-10','Honolulu',NULL,'Economy',1090.00,'2026-12-06 09:00:00'),
('HA','455','2027-04-10','Honolulu',NULL,'Premium Economy',1640.00,'2026-12-06 09:00:00'),
('HA','455','2027-04-10','Honolulu',NULL,'Business',3250.00,'2026-12-06 09:00:00'),
('VA','25','2027-05-27','Los Angeles','US Memorial Day 2027','Economy',1560.00,'2026-12-05 09:00:00'),
('QF','17','2027-07-02','Seattle','US Independence Day 2027','Economy',1670.00,'2026-12-04 09:00:00'),
('UA','862','2027-07-05','Chicago','Australian Winter School Holidays 2027','Economy',1810.00,'2026-12-04 09:00:00'),
('UA','839','2027-09-24','Washington',NULL,'Economy',1750.00,'2026-12-02 09:00:00'),
('UA','839','2027-09-24','Washington',NULL,'Economy',1720.00,'2026-12-06 09:00:00'),
('DL','45','2027-11-20','New York','US Thanksgiving 2027','Economy',1895.00,'2026-12-05 09:00:00');

INSERT INTO Flight (AirlineID, FlightNumber, FlightDate)
SELECT a.AirlineID, n.FlightNumber, n.FlightDate
FROM #NewFlight n
JOIN Airline a ON a.IataCode = n.AirlineCode
WHERE NOT EXISTS (SELECT 1 FROM Flight f
  WHERE f.AirlineID = a.AirlineID AND f.FlightNumber = n.FlightNumber AND f.FlightDate = n.FlightDate);

INSERT INTO FlightSegment (FlightID, SegmentOrder, DepartureAirportID, ArrivalAirportID, DepartureTime, ArrivalTime)
SELECT f.FlightID, s.SegmentOrder, dep.AirportID, arr.AirportID, s.DepTime, s.ArrTime
FROM #NewSegment s
JOIN Airline a ON a.IataCode = s.AirlineCode
JOIN Flight f ON f.AirlineID = a.AirlineID AND f.FlightNumber = s.FlightNumber AND f.FlightDate = s.FlightDate
JOIN Airport dep ON dep.IataCode = s.FromCode
JOIN Airport arr ON arr.IataCode = s.ToCode
WHERE NOT EXISTS (SELECT 1 FROM FlightSegment x
  WHERE x.FlightID = f.FlightID AND x.SegmentOrder = s.SegmentOrder);

INSERT INTO FlightPrice (FlightID, DestinationID, HolidayDateID, CabinClass, PriceUsd, CapturedAt)
SELECT f.FlightID, d.DestinationID, h.HolidayDateID, p.CabinClass, p.PriceUsd, p.CapturedAt
FROM #NewPrice p
JOIN Airline a ON a.IataCode = p.AirlineCode
JOIN Flight f ON f.AirlineID = a.AirlineID AND f.FlightNumber = p.FlightNumber AND f.FlightDate = p.FlightDate
LEFT JOIN City c ON c.CityName = p.DestCity
LEFT JOIN HolidayDestination d ON d.CityID = c.CityID
LEFT JOIN HolidayDate h ON h.HolidayName = p.HolidayName
WHERE NOT EXISTS (SELECT 1 FROM FlightPrice x
  WHERE x.FlightID = f.FlightID AND x.CabinClass = p.CabinClass AND x.CapturedAt = p.CapturedAt);

-- Flight changes
INSERT INTO FlightChange (FlightID, ChangeType, OldValue, NewValue, ChangedAt)
SELECT f.FlightID, v.ChangeType, v.OldValue, v.NewValue, v.ChangedAt
FROM (VALUES
  ('UA','839','2027-09-24','Aircraft Change','B777','B787','2026-12-03 10:00:00'),
  ('NZ','6','2027-02-05','Delay','02:00','03:10','2026-12-04 08:15:00')
  ) AS v(AirlineCode, FlightNumber, FlightDate, ChangeType, OldValue, NewValue, ChangedAt)
JOIN Airline a ON a.IataCode = v.AirlineCode
JOIN Flight f ON f.AirlineID = a.AirlineID AND f.FlightNumber = v.FlightNumber AND f.FlightDate = v.FlightDate
WHERE NOT EXISTS (SELECT 1 FROM FlightChange x
  WHERE x.FlightID = f.FlightID AND x.ChangeType = v.ChangeType AND x.ChangedAt = v.ChangedAt);

DROP TABLE #NewFlight; DROP TABLE #NewSegment; DROP TABLE #NewPrice;
GO

-- Quick check of the row counts after the script runs
SELECT (SELECT COUNT(*) FROM Flight) AS Flights,
(SELECT COUNT(*) FROM FlightSegment) AS Segments,
(SELECT COUNT(*) FROM FlightPrice) AS Prices;
GO
