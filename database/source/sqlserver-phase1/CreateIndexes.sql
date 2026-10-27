/* ============================================================
   Auzigo - Phase 1 database
   02 - Create indexes
   ============================================================ */

-- Primary keys and UNIQUE constraints already create their own indexes, so
-- only the extra ones are listed here. SQL Server does not index foreign
-- key columns automatically, which is why several of these exist.
USE Auzigo;
GO

-- Finds the airports in a city and speeds up the City foreign key check.
CREATE INDEX IX_Airport_CityID
    ON Airport (CityID);
GO

-- Route lookups by destination. Lookups by origin already use the unique constraint.
CREATE INDEX IX_AirportConnection_Destination
    ON AirportConnection (DestinationAirportID);
GO

-- Finds the holiday period that contains a travel date.
CREATE INDEX IX_HolidayDate_Range
    ON HolidayDate (StartDate, EndDate);
GO

-- Date-range searches for flights.
CREATE INDEX IX_Flight_FlightDate
    ON Flight (FlightDate);
GO

-- Stops the same provider flight being imported twice later. Filtered so the many null values do not collide.
CREATE UNIQUE INDEX UX_Flight_ExternalRef
    ON Flight (ExternalRef)
    WHERE ExternalRef IS NOT NULL;
GO

-- Core search: flights leaving an airport around a date.
CREATE INDEX IX_FlightSegment_Departure
    ON FlightSegment (DepartureAirportID, DepartureTime);
GO

-- Flights arriving at an airport around a date.
CREATE INDEX IX_FlightSegment_Arrival
    ON FlightSegment (ArrivalAirportID, ArrivalTime);
GO

-- Price history for one flight without touching the base table.
CREATE INDEX IX_FlightPrice_Flight_Captured
    ON FlightPrice (FlightID, CapturedAt)
    INCLUDE (CabinClass, PriceUsd);
GO

-- Cheapest fares for a destination.
CREATE INDEX IX_FlightPrice_Destination
    ON FlightPrice (DestinationID)
    INCLUDE (PriceUsd);
GO

-- Compares fares across holiday periods and supports the SET NULL rule.
CREATE INDEX IX_FlightPrice_HolidayDate
    ON FlightPrice (HolidayDateID);
GO

-- Change history for a flight in time order.
CREATE INDEX IX_FlightChange_Flight_Changed
    ON FlightChange (FlightID, ChangedAt);
GO

-- Loads a user's saved searches.
CREATE INDEX IX_SavedSearch_User
    ON SavedSearch (UserID);
GO

-- Foreign key support for the origin airport.
CREATE INDEX IX_SavedSearch_Origin
    ON SavedSearch (OriginAirportID);
GO

-- Foreign key support, and shows demand per destination.
CREATE INDEX IX_SavedSearch_Destination
    ON SavedSearch (DestinationID);
GO
