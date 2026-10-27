/* ============================================================
   Auzigo - Phase 1 database
   02 - Create indexes
   ============================================================ */

-- Primary keys and UNIQUE constraints already create their own indexes, so
-- only the extra ones are listed here. SQL Server does not index foreign
-- key columns automatically, which is why several of these exist.


-- Finds the airports in a city and speeds up the City foreign key check.
CREATE INDEX IX_Airport_CityID
    ON Airport (CityID);

-- Route lookups by destination. Lookups by origin already use the unique constraint.
CREATE INDEX IX_AirportConnection_Destination
    ON AirportConnection (DestinationAirportID);

-- Finds the holiday period that contains a travel date.
CREATE INDEX IX_HolidayDate_Range
    ON HolidayDate (StartDate, EndDate);

-- Date-range searches for flights.
CREATE INDEX IX_Flight_FlightDate
    ON Flight (FlightDate);

-- Stops the same provider flight being imported twice later. Filtered so the many null values do not collide.
CREATE UNIQUE INDEX UX_Flight_ExternalRef
    ON Flight (ExternalRef)
    WHERE ExternalRef IS NOT NULL;

-- Core search: flights leaving an airport around a date.
CREATE INDEX IX_FlightSegment_Departure
    ON FlightSegment (DepartureAirportID, DepartureTime);

-- Flights arriving at an airport around a date.
CREATE INDEX IX_FlightSegment_Arrival
    ON FlightSegment (ArrivalAirportID, ArrivalTime);

-- Price history for one flight without touching the base table.
CREATE INDEX IX_FlightPrice_Current
    ON FlightPrice (FlightID, CabinClass, CapturedAt DESC, PriceID DESC, PriceUsdCents);

-- Cheapest fares for a destination.
CREATE INDEX IX_FlightPrice_Destination
    ON FlightPrice (DestinationID, PriceUsdCents);

-- Compares fares across holiday periods and supports the SET NULL rule.
CREATE INDEX IX_FlightPrice_HolidayDate
    ON FlightPrice (HolidayDateID);

-- Change history for a flight in time order.
CREATE INDEX IX_FlightChange_Flight_Changed
    ON FlightChange (FlightID, ChangedAt);

-- Loads a user's saved searches.
CREATE INDEX IX_SavedSearch_User
    ON SavedSearch (UserID);

-- Foreign key support for the origin airport.
CREATE INDEX IX_SavedSearch_Origin
    ON SavedSearch (OriginAirportID);

-- Foreign key support, and shows demand per destination.
CREATE INDEX IX_SavedSearch_Destination
    ON SavedSearch (DestinationID);

-- Bridge PK covers PreferenceID; cover reverse FK lookup for airline deletion.
CREATE INDEX IX_PreferredAirline_Airline ON PreferredAirline (AirlineID);
