-- Converted fixture: exact integer USD cents; original values otherwise retained.
/* ============================================================
   Auzigo - Phase 1 database
   03 - Sample data
   ============================================================ */

-- Everything here is made up for testing. Airline numbers, times and fares are not real.
-- Run after 01 and 02. Re-running without redoing 01 will cause failure on the unique constraints (which is expected :) )


-- Cities (3 Australian, 7 U.S.)
INSERT INTO City (CityName, StateRegion, Country) VALUES ('Sydney', 'NSW', 'Australia');
INSERT INTO City (CityName, StateRegion, Country) VALUES ('Melbourne', 'VIC', 'Australia');
INSERT INTO City (CityName, StateRegion, Country) VALUES ('Brisbane', 'QLD', 'Australia');
INSERT INTO City (CityName, StateRegion, Country) VALUES ('Los Angeles', 'CA', 'United States');
INSERT INTO City (CityName, StateRegion, Country) VALUES ('San Francisco', 'CA', 'United States');
INSERT INTO City (CityName, StateRegion, Country) VALUES ('New York', 'NY', 'United States');
INSERT INTO City (CityName, StateRegion, Country) VALUES ('Honolulu', 'HI', 'United States');
INSERT INTO City (CityName, StateRegion, Country) VALUES ('Las Vegas', 'NV', 'United States');
INSERT INTO City (CityName, StateRegion, Country) VALUES ('Orlando', 'FL', 'United States');
INSERT INTO City (CityName, StateRegion, Country) VALUES ('Dallas', 'TX', 'United States');

-- Airlines
INSERT INTO Airline (IataCode, AirlineName) VALUES ('QF', 'Qantas');
INSERT INTO Airline (IataCode, AirlineName) VALUES ('UA', 'United Airlines');
INSERT INTO Airline (IataCode, AirlineName) VALUES ('DL', 'Delta Air Lines');
INSERT INTO Airline (IataCode, AirlineName) VALUES ('AA', 'American Airlines');
INSERT INTO Airline (IataCode, AirlineName) VALUES ('HA', 'Hawaiian Airlines');

-- Airports
INSERT INTO Airport (IataCode, AirportName, CityID)
    SELECT 'SYD', 'Sydney Kingsford Smith Airport', CityID FROM City WHERE CityName = 'Sydney';
INSERT INTO Airport (IataCode, AirportName, CityID)
    SELECT 'MEL', 'Melbourne Airport', CityID FROM City WHERE CityName = 'Melbourne';
INSERT INTO Airport (IataCode, AirportName, CityID)
    SELECT 'BNE', 'Brisbane Airport', CityID FROM City WHERE CityName = 'Brisbane';
INSERT INTO Airport (IataCode, AirportName, CityID)
    SELECT 'LAX', 'Los Angeles International Airport', CityID FROM City WHERE CityName = 'Los Angeles';
INSERT INTO Airport (IataCode, AirportName, CityID)
    SELECT 'SFO', 'San Francisco International Airport', CityID FROM City WHERE CityName = 'San Francisco';
INSERT INTO Airport (IataCode, AirportName, CityID)
    SELECT 'JFK', 'John F. Kennedy International Airport', CityID FROM City WHERE CityName = 'New York';
INSERT INTO Airport (IataCode, AirportName, CityID)
    SELECT 'HNL', 'Daniel K. Inouye International Airport', CityID FROM City WHERE CityName = 'Honolulu';
INSERT INTO Airport (IataCode, AirportName, CityID)
    SELECT 'LAS', 'Harry Reid International Airport', CityID FROM City WHERE CityName = 'Las Vegas';
INSERT INTO Airport (IataCode, AirportName, CityID)
    SELECT 'MCO', 'Orlando International Airport', CityID FROM City WHERE CityName = 'Orlando';
INSERT INTO Airport (IataCode, AirportName, CityID)
    SELECT 'DFW', 'Dallas/Fort Worth International Airport', CityID FROM City WHERE CityName = 'Dallas';

-- Airport connections (approximate distances and times, sample values only)
INSERT INTO AirportConnection (OriginAirportID, DestinationAirportID, DistanceKm, TypicalDurationMin)
    VALUES ((SELECT AirportID FROM Airport WHERE IataCode = 'SYD'), (SELECT AirportID FROM Airport WHERE IataCode = 'LAX'), 12050, 840);
INSERT INTO AirportConnection (OriginAirportID, DestinationAirportID, DistanceKm, TypicalDurationMin)
    VALUES ((SELECT AirportID FROM Airport WHERE IataCode = 'SYD'), (SELECT AirportID FROM Airport WHERE IataCode = 'SFO'), 11940, 835);
INSERT INTO AirportConnection (OriginAirportID, DestinationAirportID, DistanceKm, TypicalDurationMin)
    VALUES ((SELECT AirportID FROM Airport WHERE IataCode = 'SYD'), (SELECT AirportID FROM Airport WHERE IataCode = 'HNL'), 8120, 570);
INSERT INTO AirportConnection (OriginAirportID, DestinationAirportID, DistanceKm, TypicalDurationMin)
    VALUES ((SELECT AirportID FROM Airport WHERE IataCode = 'SYD'), (SELECT AirportID FROM Airport WHERE IataCode = 'DFW'), 13800, 1035);
INSERT INTO AirportConnection (OriginAirportID, DestinationAirportID, DistanceKm, TypicalDurationMin)
    VALUES ((SELECT AirportID FROM Airport WHERE IataCode = 'MEL'), (SELECT AirportID FROM Airport WHERE IataCode = 'LAX'), 12750, 930);
INSERT INTO AirportConnection (OriginAirportID, DestinationAirportID, DistanceKm, TypicalDurationMin)
    VALUES ((SELECT AirportID FROM Airport WHERE IataCode = 'BNE'), (SELECT AirportID FROM Airport WHERE IataCode = 'LAX'), 11770, 810);
INSERT INTO AirportConnection (OriginAirportID, DestinationAirportID, DistanceKm, TypicalDurationMin)
    VALUES ((SELECT AirportID FROM Airport WHERE IataCode = 'LAX'), (SELECT AirportID FROM Airport WHERE IataCode = 'JFK'), 3980, 330);
INSERT INTO AirportConnection (OriginAirportID, DestinationAirportID, DistanceKm, TypicalDurationMin)
    VALUES ((SELECT AirportID FROM Airport WHERE IataCode = 'LAX'), (SELECT AirportID FROM Airport WHERE IataCode = 'LAS'), 380, 75);
INSERT INTO AirportConnection (OriginAirportID, DestinationAirportID, DistanceKm, TypicalDurationMin)
    VALUES ((SELECT AirportID FROM Airport WHERE IataCode = 'DFW'), (SELECT AirportID FROM Airport WHERE IataCode = 'MCO'), 1500, 155);

-- Holiday destinations
INSERT INTO HolidayDestination (CityID, Description, PeakSeason)
    SELECT CityID, 'Beaches, theme parks and the film studios', 'Jun-Aug' FROM City WHERE CityName = 'Los Angeles';
INSERT INTO HolidayDestination (CityID, Description, PeakSeason)
    SELECT CityID, 'Golden Gate, cable cars and wine country day trips', 'Sep-Oct' FROM City WHERE CityName = 'San Francisco';
INSERT INTO HolidayDestination (CityID, Description, PeakSeason)
    SELECT CityID, 'Broadway, museums and the holiday windows', 'Nov-Dec' FROM City WHERE CityName = 'New York';
INSERT INTO HolidayDestination (CityID, Description, PeakSeason)
    SELECT CityID, 'Surf beaches and volcano hikes', 'Dec-Mar' FROM City WHERE CityName = 'Honolulu';
INSERT INTO HolidayDestination (CityID, Description, PeakSeason)
    SELECT CityID, 'Shows, desert parks and the Grand Canyon nearby', 'Mar-May' FROM City WHERE CityName = 'Las Vegas';
INSERT INTO HolidayDestination (CityID, Description, PeakSeason)
    SELECT CityID, 'Theme parks', 'Jun-Aug' FROM City WHERE CityName = 'Orlando';

-- Holiday periods
INSERT INTO HolidayDate (HolidayName, Region, StartDate, EndDate) VALUES ('US Thanksgiving 2026', 'US', '2026-11-26', '2026-11-29');
INSERT INTO HolidayDate (HolidayName, Region, StartDate, EndDate) VALUES ('US Christmas and New Year 2026', 'US', '2026-12-20', '2027-01-03');
INSERT INTO HolidayDate (HolidayName, Region, StartDate, EndDate) VALUES ('Australian Summer School Holidays 2026-27', 'AU', '2026-12-19', '2027-01-27');
INSERT INTO HolidayDate (HolidayName, Region, StartDate, EndDate) VALUES ('Easter 2027', 'AU', '2027-03-26', '2027-03-29');
INSERT INTO HolidayDate (HolidayName, Region, StartDate, EndDate) VALUES ('US Independence Day 2027', 'US', '2027-07-02', '2027-07-05');

-- Flights (sample itineraries, not real schedules)
INSERT INTO Flight (AirlineID, FlightNumber, FlightDate) VALUES ((SELECT AirlineID FROM Airline WHERE IataCode = 'QF'), '11', '2026-12-20');
INSERT INTO Flight (AirlineID, FlightNumber, FlightDate) VALUES ((SELECT AirlineID FROM Airline WHERE IataCode = 'UA'), '100', '2026-12-21');
INSERT INTO Flight (AirlineID, FlightNumber, FlightDate) VALUES ((SELECT AirlineID FROM Airline WHERE IataCode = 'HA'), '456', '2026-12-22');
INSERT INTO Flight (AirlineID, FlightNumber, FlightDate) VALUES ((SELECT AirlineID FROM Airline WHERE IataCode = 'DL'), '41', '2026-11-22');
INSERT INTO Flight (AirlineID, FlightNumber, FlightDate) VALUES ((SELECT AirlineID FROM Airline WHERE IataCode = 'QF'), '7', '2026-12-20');
INSERT INTO Flight (AirlineID, FlightNumber, FlightDate) VALUES ((SELECT AirlineID FROM Airline WHERE IataCode = 'UA'), '840', '2027-03-24');

-- Flight segments (times are UTC)
INSERT INTO FlightSegment (FlightID, SegmentOrder, DepartureAirportID, ArrivalAirportID, DepartureTime, ArrivalTime)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'QF' AND f.FlightNumber = '11' AND f.FlightDate = '2026-12-20'), 1, (SELECT AirportID FROM Airport WHERE IataCode = 'SYD'), (SELECT AirportID FROM Airport WHERE IataCode = 'LAX'), '2026-12-20 05:00:00', '2026-12-20 19:00:00');
INSERT INTO FlightSegment (FlightID, SegmentOrder, DepartureAirportID, ArrivalAirportID, DepartureTime, ArrivalTime)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'UA' AND f.FlightNumber = '100' AND f.FlightDate = '2026-12-21'), 1, (SELECT AirportID FROM Airport WHERE IataCode = 'SYD'), (SELECT AirportID FROM Airport WHERE IataCode = 'SFO'), '2026-12-21 04:00:00', '2026-12-21 18:00:00');
INSERT INTO FlightSegment (FlightID, SegmentOrder, DepartureAirportID, ArrivalAirportID, DepartureTime, ArrivalTime)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'HA' AND f.FlightNumber = '456' AND f.FlightDate = '2026-12-22'), 1, (SELECT AirportID FROM Airport WHERE IataCode = 'SYD'), (SELECT AirportID FROM Airport WHERE IataCode = 'HNL'), '2026-12-22 07:00:00', '2026-12-22 16:30:00');
INSERT INTO FlightSegment (FlightID, SegmentOrder, DepartureAirportID, ArrivalAirportID, DepartureTime, ArrivalTime)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'DL' AND f.FlightNumber = '41' AND f.FlightDate = '2026-11-22'), 1, (SELECT AirportID FROM Airport WHERE IataCode = 'MEL'), (SELECT AirportID FROM Airport WHERE IataCode = 'LAX'), '2026-11-22 06:00:00', '2026-11-22 21:30:00');
INSERT INTO FlightSegment (FlightID, SegmentOrder, DepartureAirportID, ArrivalAirportID, DepartureTime, ArrivalTime)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'DL' AND f.FlightNumber = '41' AND f.FlightDate = '2026-11-22'), 2, (SELECT AirportID FROM Airport WHERE IataCode = 'LAX'), (SELECT AirportID FROM Airport WHERE IataCode = 'JFK'), '2026-11-23 02:00:00', '2026-11-23 07:30:00');
INSERT INTO FlightSegment (FlightID, SegmentOrder, DepartureAirportID, ArrivalAirportID, DepartureTime, ArrivalTime)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'QF' AND f.FlightNumber = '7' AND f.FlightDate = '2026-12-20'), 1, (SELECT AirportID FROM Airport WHERE IataCode = 'SYD'), (SELECT AirportID FROM Airport WHERE IataCode = 'DFW'), '2026-12-20 06:00:00', '2026-12-20 23:15:00');
INSERT INTO FlightSegment (FlightID, SegmentOrder, DepartureAirportID, ArrivalAirportID, DepartureTime, ArrivalTime)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'QF' AND f.FlightNumber = '7' AND f.FlightDate = '2026-12-20'), 2, (SELECT AirportID FROM Airport WHERE IataCode = 'DFW'), (SELECT AirportID FROM Airport WHERE IataCode = 'MCO'), '2026-12-21 02:00:00', '2026-12-21 04:30:00');
INSERT INTO FlightSegment (FlightID, SegmentOrder, DepartureAirportID, ArrivalAirportID, DepartureTime, ArrivalTime)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'UA' AND f.FlightNumber = '840' AND f.FlightDate = '2027-03-24'), 1, (SELECT AirportID FROM Airport WHERE IataCode = 'BNE'), (SELECT AirportID FROM Airport WHERE IataCode = 'LAX'), '2027-03-24 05:30:00', '2027-03-24 19:30:00');

-- Flight prices (QF 11 has two observations so the history can be tested)
INSERT INTO FlightPrice (FlightID, DestinationID, HolidayDateID, CabinClass, PriceUsdCents, CapturedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'QF' AND f.FlightNumber = '11' AND f.FlightDate = '2026-12-20'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'Los Angeles'), (SELECT HolidayDateID FROM HolidayDate WHERE HolidayName = 'Australian Summer School Holidays 2026-27'), 'Economy', 145000, '2026-10-01 09:00:00');
INSERT INTO FlightPrice (FlightID, DestinationID, HolidayDateID, CabinClass, PriceUsdCents, CapturedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'QF' AND f.FlightNumber = '11' AND f.FlightDate = '2026-12-20'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'Los Angeles'), (SELECT HolidayDateID FROM HolidayDate WHERE HolidayName = 'Australian Summer School Holidays 2026-27'), 'Economy', 138500, '2026-10-10 09:00:00');
INSERT INTO FlightPrice (FlightID, DestinationID, HolidayDateID, CabinClass, PriceUsdCents, CapturedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'QF' AND f.FlightNumber = '11' AND f.FlightDate = '2026-12-20'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'Los Angeles'), (SELECT HolidayDateID FROM HolidayDate WHERE HolidayName = 'Australian Summer School Holidays 2026-27'), 'Business', 520000, '2026-10-01 09:00:00');
INSERT INTO FlightPrice (FlightID, DestinationID, HolidayDateID, CabinClass, PriceUsdCents, CapturedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'UA' AND f.FlightNumber = '100' AND f.FlightDate = '2026-12-21'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'San Francisco'), (SELECT HolidayDateID FROM HolidayDate WHERE HolidayName = 'Australian Summer School Holidays 2026-27'), 'Economy', 152000, '2026-10-05 09:00:00');
INSERT INTO FlightPrice (FlightID, DestinationID, HolidayDateID, CabinClass, PriceUsdCents, CapturedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'HA' AND f.FlightNumber = '456' AND f.FlightDate = '2026-12-22'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'Honolulu'), (SELECT HolidayDateID FROM HolidayDate WHERE HolidayName = 'Australian Summer School Holidays 2026-27'), 'Economy', 119000, '2026-10-08 09:00:00');
INSERT INTO FlightPrice (FlightID, DestinationID, HolidayDateID, CabinClass, PriceUsdCents, CapturedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'HA' AND f.FlightNumber = '456' AND f.FlightDate = '2026-12-22'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'Honolulu'), (SELECT HolidayDateID FROM HolidayDate WHERE HolidayName = 'Australian Summer School Holidays 2026-27'), 'Premium Economy', 189000, '2026-10-08 09:00:00');
INSERT INTO FlightPrice (FlightID, DestinationID, HolidayDateID, CabinClass, PriceUsdCents, CapturedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'DL' AND f.FlightNumber = '41' AND f.FlightDate = '2026-11-22'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'New York'), (SELECT HolidayDateID FROM HolidayDate WHERE HolidayName = 'US Thanksgiving 2026'), 'Economy', 164000, '2026-10-02 09:00:00');
INSERT INTO FlightPrice (FlightID, DestinationID, HolidayDateID, CabinClass, PriceUsdCents, CapturedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'DL' AND f.FlightNumber = '41' AND f.FlightDate = '2026-11-22'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'New York'), (SELECT HolidayDateID FROM HolidayDate WHERE HolidayName = 'US Thanksgiving 2026'), 'Economy', 171000, '2026-10-12 09:00:00');
INSERT INTO FlightPrice (FlightID, DestinationID, HolidayDateID, CabinClass, PriceUsdCents, CapturedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'QF' AND f.FlightNumber = '7' AND f.FlightDate = '2026-12-20'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'Orlando'), (SELECT HolidayDateID FROM HolidayDate WHERE HolidayName = 'US Christmas and New Year 2026'), 'Economy', 171000, '2026-10-03 09:00:00');
INSERT INTO FlightPrice (FlightID, DestinationID, HolidayDateID, CabinClass, PriceUsdCents, CapturedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'UA' AND f.FlightNumber = '840' AND f.FlightDate = '2027-03-24'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'Los Angeles'), (SELECT HolidayDateID FROM HolidayDate WHERE HolidayName = 'Easter 2027'), 'Economy', 132500, '2026-10-06 09:00:00');
INSERT INTO FlightPrice (FlightID, DestinationID, HolidayDateID, CabinClass, PriceUsdCents, CapturedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'UA' AND f.FlightNumber = '840' AND f.FlightDate = '2027-03-24'), NULL, NULL, 'Economy', 134000, '2026-10-14 09:00:00');

-- Flight changes
INSERT INTO FlightChange (FlightID, ChangeType, OldValue, NewValue, ChangedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'QF' AND f.FlightNumber = '11' AND f.FlightDate = '2026-12-20'), 'Delay', '05:00', '06:15', '2026-10-12 14:00:00');
INSERT INTO FlightChange (FlightID, ChangeType, OldValue, NewValue, ChangedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'HA' AND f.FlightNumber = '456' AND f.FlightDate = '2026-12-22'), 'Reschedule', '2026-12-22', '2026-12-23', '2026-10-13 08:30:00');
INSERT INTO FlightChange (FlightID, ChangeType, OldValue, NewValue, ChangedAt)
    VALUES ((SELECT f.FlightID FROM Flight f JOIN Airline a ON a.AirlineID = f.AirlineID
         WHERE a.IataCode = 'QF' AND f.FlightNumber = '7' AND f.FlightDate = '2026-12-20'), 'Aircraft Change', 'A380', 'B787', '2026-10-14 11:45:00');

-- Users (made-up people, example.com addresses)
INSERT INTO AppUser (FullName, Email, DateJoined) VALUES ('Olivia Bennett', 'olivia.bennett@example.com', '2026-09-15 02:10:00');
INSERT INTO AppUser (FullName, Email, DateJoined) VALUES ('Liam Nguyen', 'liam.nguyen@example.com', '2026-09-20 11:30:00');
INSERT INTO AppUser (FullName, Email, DateJoined) VALUES ('Chloe Walker', 'chloe.walker@example.com', '2026-10-01 07:45:00');
INSERT INTO AppUser (FullName, Email, DateJoined) VALUES ('Jack Thompson', 'jack.thompson@example.com', '2026-10-09 22:05:00');

-- User preferences (Jack has none yet, which is allowed)
INSERT INTO UserPreference (UserID, MaxBudgetUsdCents, MaxStops, FlexibleDates)
    VALUES ((SELECT UserID FROM AppUser WHERE Email = 'olivia.bennett@example.com'), 150000, 1, 1);
INSERT INTO UserPreference (UserID, MaxBudgetUsdCents, MaxStops, FlexibleDates)
    VALUES ((SELECT UserID FROM AppUser WHERE Email = 'liam.nguyen@example.com'), 200000, 0, 0);
INSERT INTO UserPreference (UserID, MaxBudgetUsdCents, MaxStops, FlexibleDates)
    VALUES ((SELECT UserID FROM AppUser WHERE Email = 'chloe.walker@example.com'), NULL, 2, 1);

-- Saved searches (one is one-way, so ReturnDate is NULL)
INSERT INTO SavedSearch (UserID, OriginAirportID, DestinationID, DepartureDate, ReturnDate, MaxPriceUsdCents, SavedAt)
    VALUES ((SELECT UserID FROM AppUser WHERE Email = 'olivia.bennett@example.com'), (SELECT AirportID FROM Airport WHERE IataCode = 'SYD'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'Honolulu'), '2026-12-22', '2027-01-05', 150000, '2026-10-05 03:00:00');
INSERT INTO SavedSearch (UserID, OriginAirportID, DestinationID, DepartureDate, ReturnDate, MaxPriceUsdCents, SavedAt)
    VALUES ((SELECT UserID FROM AppUser WHERE Email = 'olivia.bennett@example.com'), (SELECT AirportID FROM Airport WHERE IataCode = 'SYD'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'Los Angeles'), '2026-12-20', '2027-01-10', 160000, '2026-10-06 03:00:00');
INSERT INTO SavedSearch (UserID, OriginAirportID, DestinationID, DepartureDate, ReturnDate, MaxPriceUsdCents, SavedAt)
    VALUES ((SELECT UserID FROM AppUser WHERE Email = 'liam.nguyen@example.com'), (SELECT AirportID FROM Airport WHERE IataCode = 'MEL'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'Las Vegas'), '2027-03-25', '2027-04-04', NULL, '2026-10-07 10:20:00');
INSERT INTO SavedSearch (UserID, OriginAirportID, DestinationID, DepartureDate, ReturnDate, MaxPriceUsdCents, SavedAt)
    VALUES ((SELECT UserID FROM AppUser WHERE Email = 'chloe.walker@example.com'), (SELECT AirportID FROM Airport WHERE IataCode = 'BNE'), (SELECT d.DestinationID FROM HolidayDestination d JOIN City c ON c.CityID = d.CityID
         WHERE c.CityName = 'Orlando'), '2027-06-28', NULL, 180000, '2026-10-11 06:15:00');
