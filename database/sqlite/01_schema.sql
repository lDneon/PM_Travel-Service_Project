/* Auzigo SQLite foundation. Derived from preserved SQL Server Phase I.
   Requires SQLite >= 3.37.0. Run with foundation.py for atomic initialization.
   Approved target comparison policy; source SQL Server collation is unknown.
   Money columns contain INTEGER USD cents; dates/timestamps are canonical UTC.
   No destructive DROP statements. Identity IDs are not reused after committed deletion. */
PRAGMA foreign_keys = ON;

CREATE TABLE City (
    CityID INTEGER PRIMARY KEY AUTOINCREMENT,
    CityName TEXT NOT NULL,
    StateRegion TEXT NOT NULL,
    Country TEXT NOT NULL,
    CONSTRAINT UQ_City_Name UNIQUE (CityName, StateRegion, Country),
    CHECK (CityID IS NULL OR (typeof(CityID) = 'integer' AND CityID BETWEEN -2147483648 AND 2147483647)),
    CHECK (CityName IS NULL OR instr(CityName, char(0)) = 0),
    CHECK (CityName IS NULL OR length(CityName) <= 100),
    CHECK (StateRegion IS NULL OR instr(StateRegion, char(0)) = 0),
    CHECK (StateRegion IS NULL OR length(StateRegion) <= 50),
    CHECK (Country IS NULL OR instr(Country, char(0)) = 0),
    CHECK (Country IS NULL OR length(Country) <= 60)
) STRICT;

CREATE TABLE Airline (
    AirlineID INTEGER PRIMARY KEY AUTOINCREMENT,
    IataCode TEXT COLLATE NOCASE NOT NULL,
    AirlineName TEXT COLLATE NOCASE NOT NULL,
    CONSTRAINT UQ_Airline_IataCode UNIQUE (IataCode),
    CONSTRAINT UQ_Airline_Name UNIQUE (AirlineName),
    CHECK (AirlineID IS NULL OR (typeof(AirlineID) = 'integer' AND AirlineID BETWEEN -2147483648 AND 2147483647)),
    CHECK (IataCode IS NULL OR instr(IataCode, char(0)) = 0),
    CHECK (IataCode IS NULL OR length(IataCode) <= 2),
    CHECK (IataCode IS NULL OR (length(IataCode) > 0 AND IataCode COLLATE BINARY = trim(IataCode, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288)) COLLATE BINARY)),
    CHECK (length(IataCode) = 2 AND IataCode NOT GLOB '*[^A-Z0-9]*' AND IataCode COLLATE BINARY = upper(IataCode) COLLATE BINARY),
    CHECK (AirlineName IS NULL OR instr(AirlineName, char(0)) = 0),
    CHECK (AirlineName IS NULL OR length(AirlineName) <= 100),
    CHECK (AirlineName IS NULL OR (length(AirlineName) > 0 AND AirlineName COLLATE BINARY = trim(AirlineName, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288)) COLLATE BINARY))
) STRICT;

CREATE TABLE Airport (
    AirportID INTEGER PRIMARY KEY AUTOINCREMENT,
    IataCode TEXT COLLATE NOCASE NOT NULL,
    AirportName TEXT NOT NULL,
    CityID INTEGER NOT NULL,
    CONSTRAINT UQ_Airport_IataCode UNIQUE (IataCode),
    CONSTRAINT FK_Airport_City FOREIGN KEY (CityID) REFERENCES City (CityID) ON DELETE NO ACTION,
    CHECK (AirportID IS NULL OR (typeof(AirportID) = 'integer' AND AirportID BETWEEN -2147483648 AND 2147483647)),
    CHECK (IataCode IS NULL OR instr(IataCode, char(0)) = 0),
    CHECK (IataCode IS NULL OR length(IataCode) <= 3),
    CHECK (IataCode IS NULL OR (length(IataCode) > 0 AND IataCode COLLATE BINARY = trim(IataCode, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288)) COLLATE BINARY)),
    CHECK (length(IataCode) = 3 AND IataCode NOT GLOB '*[^A-Z]*' AND IataCode COLLATE BINARY = upper(IataCode) COLLATE BINARY),
    CHECK (AirportName IS NULL OR instr(AirportName, char(0)) = 0),
    CHECK (AirportName IS NULL OR length(AirportName) <= 120),
    CHECK (CityID IS NULL OR (typeof(CityID) = 'integer' AND CityID BETWEEN -2147483648 AND 2147483647))
) STRICT;

CREATE TABLE AirportConnection (
    ConnectionID INTEGER PRIMARY KEY AUTOINCREMENT,
    OriginAirportID INTEGER NOT NULL,
    DestinationAirportID INTEGER NOT NULL,
    DistanceKm INTEGER NOT NULL,
    TypicalDurationMin INTEGER NOT NULL,
    CONSTRAINT UQ_AirportConnection_Route UNIQUE (OriginAirportID, DestinationAirportID),
    CONSTRAINT CK_AirportConnection_Different CHECK (OriginAirportID <> DestinationAirportID),
    CONSTRAINT CK_AirportConnection_Distance CHECK (DistanceKm > 0),
    CONSTRAINT CK_AirportConnection_Duration CHECK (TypicalDurationMin > 0),
    CONSTRAINT FK_AirportConnection_Origin FOREIGN KEY (OriginAirportID) REFERENCES Airport (AirportID) ON DELETE NO ACTION,
    CONSTRAINT FK_AirportConnection_Destination FOREIGN KEY (DestinationAirportID) REFERENCES Airport (AirportID) ON DELETE NO ACTION,
    CHECK (ConnectionID IS NULL OR (typeof(ConnectionID) = 'integer' AND ConnectionID BETWEEN -2147483648 AND 2147483647)),
    CHECK (OriginAirportID IS NULL OR (typeof(OriginAirportID) = 'integer' AND OriginAirportID BETWEEN -2147483648 AND 2147483647)),
    CHECK (DestinationAirportID IS NULL OR (typeof(DestinationAirportID) = 'integer' AND DestinationAirportID BETWEEN -2147483648 AND 2147483647)),
    CHECK (DistanceKm IS NULL OR (typeof(DistanceKm) = 'integer' AND DistanceKm BETWEEN -2147483648 AND 2147483647)),
    CHECK (TypicalDurationMin IS NULL OR (typeof(TypicalDurationMin) = 'integer' AND TypicalDurationMin BETWEEN -2147483648 AND 2147483647))
) STRICT;

CREATE TABLE HolidayDestination (
    DestinationID INTEGER PRIMARY KEY AUTOINCREMENT,
    CityID INTEGER NOT NULL,
    Description TEXT NULL,
    PeakSeason TEXT NULL,
    CONSTRAINT UQ_HolidayDestination_City UNIQUE (CityID),
    CONSTRAINT FK_HolidayDestination_City FOREIGN KEY (CityID) REFERENCES City (CityID) ON DELETE NO ACTION,
    CHECK (DestinationID IS NULL OR (typeof(DestinationID) = 'integer' AND DestinationID BETWEEN -2147483648 AND 2147483647)),
    CHECK (CityID IS NULL OR (typeof(CityID) = 'integer' AND CityID BETWEEN -2147483648 AND 2147483647)),
    CHECK (Description IS NULL OR instr(Description, char(0)) = 0),
    CHECK (Description IS NULL OR length(Description) <= 500),
    CHECK (PeakSeason IS NULL OR instr(PeakSeason, char(0)) = 0),
    CHECK (PeakSeason IS NULL OR length(PeakSeason) <= 50)
) STRICT;

CREATE TABLE HolidayDate (
    HolidayDateID INTEGER PRIMARY KEY AUTOINCREMENT,
    HolidayName TEXT NOT NULL,
    Region TEXT NOT NULL,
    StartDate TEXT NOT NULL,
    EndDate TEXT NOT NULL,
    CONSTRAINT UQ_HolidayDate_NameStart UNIQUE (HolidayName, StartDate),
    CONSTRAINT CK_HolidayDate_Region CHECK (Region IN ('US','AU')),
    CONSTRAINT CK_HolidayDate_Range CHECK (EndDate >= StartDate),
    CHECK (HolidayDateID IS NULL OR (typeof(HolidayDateID) = 'integer' AND HolidayDateID BETWEEN -2147483648 AND 2147483647)),
    CHECK (HolidayName IS NULL OR instr(HolidayName, char(0)) = 0),
    CHECK (HolidayName IS NULL OR length(HolidayName) <= 100),
    CHECK (Region IS NULL OR instr(Region, char(0)) = 0),
    CHECK (Region IS NULL OR length(Region) <= 10),
    CHECK (StartDate IS NULL OR instr(StartDate, char(0)) = 0),
    CHECK (StartDate IS NULL OR (length(StartDate) = 10 AND StartDate BETWEEN '0001-01-01' AND '9999-12-31' AND date(StartDate, '+0 days') IS NOT NULL AND date(StartDate, '+0 days') = StartDate)),
    CHECK (EndDate IS NULL OR instr(EndDate, char(0)) = 0),
    CHECK (EndDate IS NULL OR (length(EndDate) = 10 AND EndDate BETWEEN '0001-01-01' AND '9999-12-31' AND date(EndDate, '+0 days') IS NOT NULL AND date(EndDate, '+0 days') = EndDate))
) STRICT;

CREATE TABLE Flight (
    FlightID INTEGER PRIMARY KEY AUTOINCREMENT,
    AirlineID INTEGER NOT NULL,
    FlightNumber TEXT NOT NULL,
    FlightDate TEXT NOT NULL,
    ExternalRef TEXT NULL,
    CreatedAt TEXT NOT NULL CONSTRAINT DF_Flight_CreatedAt DEFAULT (strftime('%Y-%m-%d %H:%M:%S','now')),
    CONSTRAINT UQ_Flight_AirlineNumberDate UNIQUE (AirlineID, FlightNumber, FlightDate),
    CONSTRAINT FK_Flight_Airline FOREIGN KEY (AirlineID) REFERENCES Airline (AirlineID) ON DELETE NO ACTION,
    CHECK (FlightID IS NULL OR (typeof(FlightID) = 'integer' AND FlightID BETWEEN -2147483648 AND 2147483647)),
    CHECK (AirlineID IS NULL OR (typeof(AirlineID) = 'integer' AND AirlineID BETWEEN -2147483648 AND 2147483647)),
    CHECK (FlightNumber IS NULL OR instr(FlightNumber, char(0)) = 0),
    CHECK (FlightNumber IS NULL OR length(FlightNumber) <= 10),
    CHECK (FlightNumber IS NULL OR (length(FlightNumber) > 0 AND FlightNumber COLLATE BINARY = trim(FlightNumber, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288)) COLLATE BINARY)),
    CHECK (FlightDate IS NULL OR instr(FlightDate, char(0)) = 0),
    CHECK (FlightDate IS NULL OR (length(FlightDate) = 10 AND FlightDate BETWEEN '0001-01-01' AND '9999-12-31' AND date(FlightDate, '+0 days') IS NOT NULL AND date(FlightDate, '+0 days') = FlightDate)),
    CHECK (ExternalRef IS NULL OR instr(ExternalRef, char(0)) = 0),
    CHECK (ExternalRef IS NULL OR length(ExternalRef) <= 100),
    CHECK (ExternalRef IS NULL OR (length(ExternalRef) > 0 AND ExternalRef COLLATE BINARY = trim(ExternalRef, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288)) COLLATE BINARY)),
    CHECK (CreatedAt IS NULL OR instr(CreatedAt, char(0)) = 0),
    CHECK (CreatedAt IS NULL OR (length(CreatedAt) = 19 AND CreatedAt BETWEEN '0001-01-01 00:00:00' AND '9999-12-31 23:59:59' AND strftime('%Y-%m-%d %H:%M:%S', CreatedAt, '+0 seconds') IS NOT NULL AND strftime('%Y-%m-%d %H:%M:%S', CreatedAt, '+0 seconds') = CreatedAt))
) STRICT;

CREATE TABLE FlightSegment (
    SegmentID INTEGER PRIMARY KEY AUTOINCREMENT,
    FlightID INTEGER NOT NULL,
    SegmentOrder INTEGER NOT NULL,
    DepartureAirportID INTEGER NOT NULL,
    ArrivalAirportID INTEGER NOT NULL,
    DepartureTime TEXT NOT NULL,
    ArrivalTime TEXT NOT NULL,
    CONSTRAINT UQ_FlightSegment_Order UNIQUE (FlightID, SegmentOrder),
    CONSTRAINT CK_FlightSegment_Order CHECK (SegmentOrder >= 1),
    CONSTRAINT CK_FlightSegment_Airports CHECK (DepartureAirportID <> ArrivalAirportID),
    CONSTRAINT CK_FlightSegment_Times CHECK (ArrivalTime > DepartureTime),
    CONSTRAINT FK_FlightSegment_Flight FOREIGN KEY (FlightID) REFERENCES Flight (FlightID) ON DELETE CASCADE,
    CONSTRAINT FK_FlightSegment_Departure FOREIGN KEY (DepartureAirportID) REFERENCES Airport (AirportID) ON DELETE NO ACTION,
    CONSTRAINT FK_FlightSegment_Arrival FOREIGN KEY (ArrivalAirportID) REFERENCES Airport (AirportID) ON DELETE NO ACTION,
    CHECK (SegmentID IS NULL OR (typeof(SegmentID) = 'integer' AND SegmentID BETWEEN -2147483648 AND 2147483647)),
    CHECK (FlightID IS NULL OR (typeof(FlightID) = 'integer' AND FlightID BETWEEN -2147483648 AND 2147483647)),
    CHECK (SegmentOrder IS NULL OR (typeof(SegmentOrder) = 'integer' AND SegmentOrder BETWEEN 0 AND 255)),
    CHECK (DepartureAirportID IS NULL OR (typeof(DepartureAirportID) = 'integer' AND DepartureAirportID BETWEEN -2147483648 AND 2147483647)),
    CHECK (ArrivalAirportID IS NULL OR (typeof(ArrivalAirportID) = 'integer' AND ArrivalAirportID BETWEEN -2147483648 AND 2147483647)),
    CHECK (DepartureTime IS NULL OR instr(DepartureTime, char(0)) = 0),
    CHECK (DepartureTime IS NULL OR (length(DepartureTime) = 19 AND DepartureTime BETWEEN '0001-01-01 00:00:00' AND '9999-12-31 23:59:59' AND strftime('%Y-%m-%d %H:%M:%S', DepartureTime, '+0 seconds') IS NOT NULL AND strftime('%Y-%m-%d %H:%M:%S', DepartureTime, '+0 seconds') = DepartureTime)),
    CHECK (ArrivalTime IS NULL OR instr(ArrivalTime, char(0)) = 0),
    CHECK (ArrivalTime IS NULL OR (length(ArrivalTime) = 19 AND ArrivalTime BETWEEN '0001-01-01 00:00:00' AND '9999-12-31 23:59:59' AND strftime('%Y-%m-%d %H:%M:%S', ArrivalTime, '+0 seconds') IS NOT NULL AND strftime('%Y-%m-%d %H:%M:%S', ArrivalTime, '+0 seconds') = ArrivalTime))
) STRICT;

CREATE TABLE FlightPrice (
    PriceID INTEGER PRIMARY KEY AUTOINCREMENT,
    FlightID INTEGER NOT NULL,
    DestinationID INTEGER NULL,
    HolidayDateID INTEGER NULL,
    CabinClass TEXT NOT NULL CONSTRAINT DF_FlightPrice_CabinClass DEFAULT 'Economy',
    PriceUsdCents INTEGER NOT NULL,
    CapturedAt TEXT NOT NULL CONSTRAINT DF_FlightPrice_CapturedAt DEFAULT (strftime('%Y-%m-%d %H:%M:%S','now')),
    CONSTRAINT CK_FlightPrice_Cabin CHECK (CabinClass IN ('Economy','Premium Economy','Business','First')),
    CONSTRAINT CK_FlightPrice_Amount CHECK (PriceUsdCents > 0),
    CONSTRAINT FK_FlightPrice_Flight FOREIGN KEY (FlightID) REFERENCES Flight (FlightID) ON DELETE CASCADE,
    CONSTRAINT FK_FlightPrice_Destination FOREIGN KEY (DestinationID) REFERENCES HolidayDestination (DestinationID) ON DELETE NO ACTION,
    CONSTRAINT FK_FlightPrice_HolidayDate FOREIGN KEY (HolidayDateID) REFERENCES HolidayDate (HolidayDateID) ON DELETE SET NULL,
    CHECK (PriceID IS NULL OR (typeof(PriceID) = 'integer' AND PriceID BETWEEN -2147483648 AND 2147483647)),
    CHECK (FlightID IS NULL OR (typeof(FlightID) = 'integer' AND FlightID BETWEEN -2147483648 AND 2147483647)),
    CHECK (DestinationID IS NULL OR (typeof(DestinationID) = 'integer' AND DestinationID BETWEEN -2147483648 AND 2147483647)),
    CHECK (HolidayDateID IS NULL OR (typeof(HolidayDateID) = 'integer' AND HolidayDateID BETWEEN -2147483648 AND 2147483647)),
    CHECK (CabinClass IS NULL OR instr(CabinClass, char(0)) = 0),
    CHECK (CabinClass IS NULL OR length(CabinClass) <= 20),
    CHECK (PriceUsdCents IS NULL OR (typeof(PriceUsdCents) = 'integer' AND PriceUsdCents BETWEEN 1 AND 9999999999)),
    CHECK (CapturedAt IS NULL OR instr(CapturedAt, char(0)) = 0),
    CHECK (CapturedAt IS NULL OR (length(CapturedAt) = 19 AND CapturedAt BETWEEN '0001-01-01 00:00:00' AND '9999-12-31 23:59:59' AND strftime('%Y-%m-%d %H:%M:%S', CapturedAt, '+0 seconds') IS NOT NULL AND strftime('%Y-%m-%d %H:%M:%S', CapturedAt, '+0 seconds') = CapturedAt))
) STRICT;

CREATE TABLE FlightChange (
    ChangeID INTEGER PRIMARY KEY AUTOINCREMENT,
    FlightID INTEGER NOT NULL,
    ChangeType TEXT NOT NULL,
    OldValue TEXT NULL,
    NewValue TEXT NULL,
    ChangedAt TEXT NOT NULL CONSTRAINT DF_FlightChange_ChangedAt DEFAULT (strftime('%Y-%m-%d %H:%M:%S','now')),
    CONSTRAINT CK_FlightChange_Type CHECK (ChangeType IN ('Delay','Cancellation','Reschedule','Aircraft Change')),
    CONSTRAINT FK_FlightChange_Flight FOREIGN KEY (FlightID) REFERENCES Flight (FlightID) ON DELETE CASCADE,
    CHECK (ChangeID IS NULL OR (typeof(ChangeID) = 'integer' AND ChangeID BETWEEN -2147483648 AND 2147483647)),
    CHECK (FlightID IS NULL OR (typeof(FlightID) = 'integer' AND FlightID BETWEEN -2147483648 AND 2147483647)),
    CHECK (ChangeType IS NULL OR instr(ChangeType, char(0)) = 0),
    CHECK (ChangeType IS NULL OR length(ChangeType) <= 30),
    CHECK (OldValue IS NULL OR instr(OldValue, char(0)) = 0),
    CHECK (OldValue IS NULL OR length(OldValue) <= 100),
    CHECK (NewValue IS NULL OR instr(NewValue, char(0)) = 0),
    CHECK (NewValue IS NULL OR length(NewValue) <= 100),
    CHECK (ChangedAt IS NULL OR instr(ChangedAt, char(0)) = 0),
    CHECK (ChangedAt IS NULL OR (length(ChangedAt) = 19 AND ChangedAt BETWEEN '0001-01-01 00:00:00' AND '9999-12-31 23:59:59' AND strftime('%Y-%m-%d %H:%M:%S', ChangedAt, '+0 seconds') IS NOT NULL AND strftime('%Y-%m-%d %H:%M:%S', ChangedAt, '+0 seconds') = ChangedAt))
) STRICT;

CREATE TABLE AppUser (
    UserID INTEGER PRIMARY KEY AUTOINCREMENT,
    FullName TEXT NOT NULL,
    Email TEXT COLLATE NOCASE NOT NULL,
    DateJoined TEXT NOT NULL CONSTRAINT DF_AppUser_DateJoined DEFAULT (strftime('%Y-%m-%d %H:%M:%S','now')),
    IsActive INTEGER NOT NULL CONSTRAINT DF_AppUser_IsActive DEFAULT 1,
    CONSTRAINT UQ_AppUser_Email UNIQUE (Email),
    CHECK (UserID IS NULL OR (typeof(UserID) = 'integer' AND UserID BETWEEN -2147483648 AND 2147483647)),
    CHECK (FullName IS NULL OR instr(FullName, char(0)) = 0),
    CHECK (FullName IS NULL OR length(FullName) <= 100),
    CHECK (Email IS NULL OR instr(Email, char(0)) = 0),
    CHECK (Email IS NULL OR length(Email) <= 254),
    CHECK (Email IS NULL OR (length(Email) > 0 AND Email COLLATE BINARY = trim(Email, char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288)) COLLATE BINARY)),
    CHECK (Email COLLATE BINARY = lower(Email) COLLATE BINARY),
    CHECK (DateJoined IS NULL OR instr(DateJoined, char(0)) = 0),
    CHECK (DateJoined IS NULL OR (length(DateJoined) = 19 AND DateJoined BETWEEN '0001-01-01 00:00:00' AND '9999-12-31 23:59:59' AND strftime('%Y-%m-%d %H:%M:%S', DateJoined, '+0 seconds') IS NOT NULL AND strftime('%Y-%m-%d %H:%M:%S', DateJoined, '+0 seconds') = DateJoined)),
    CHECK (IsActive IS NULL OR (typeof(IsActive) = 'integer' AND IsActive BETWEEN 0 AND 1))
) STRICT;

CREATE TABLE UserPreference (
    PreferenceID INTEGER PRIMARY KEY AUTOINCREMENT,
    UserID INTEGER NOT NULL,
    MaxBudgetUsdCents INTEGER NULL,
    MaxStops INTEGER NULL,
    FlexibleDates INTEGER NOT NULL CONSTRAINT DF_UserPreference_FlexibleDates DEFAULT 0,
    CONSTRAINT UQ_UserPreference_User UNIQUE (UserID),
    CONSTRAINT CK_UserPreference_Budget CHECK (MaxBudgetUsdCents IS NULL OR MaxBudgetUsdCents > 0),
    CONSTRAINT CK_UserPreference_Stops CHECK (MaxStops IS NULL OR MaxStops <= 4),
    CONSTRAINT FK_UserPreference_User FOREIGN KEY (UserID) REFERENCES AppUser (UserID) ON DELETE CASCADE,
    CHECK (PreferenceID IS NULL OR (typeof(PreferenceID) = 'integer' AND PreferenceID BETWEEN -2147483648 AND 2147483647)),
    CHECK (UserID IS NULL OR (typeof(UserID) = 'integer' AND UserID BETWEEN -2147483648 AND 2147483647)),
    CHECK (MaxBudgetUsdCents IS NULL OR (typeof(MaxBudgetUsdCents) = 'integer' AND MaxBudgetUsdCents BETWEEN 1 AND 9999999999)),
    CHECK (MaxStops IS NULL OR (typeof(MaxStops) = 'integer' AND MaxStops BETWEEN 0 AND 255)),
    CHECK (FlexibleDates IS NULL OR (typeof(FlexibleDates) = 'integer' AND FlexibleDates BETWEEN 0 AND 1))
) STRICT;

CREATE TABLE SavedSearch (
    SearchID INTEGER PRIMARY KEY AUTOINCREMENT,
    UserID INTEGER NOT NULL,
    OriginAirportID INTEGER NOT NULL,
    DestinationID INTEGER NOT NULL,
    DepartureDate TEXT NOT NULL,
    ReturnDate TEXT NULL,
    MaxPriceUsdCents INTEGER NULL,
    SavedAt TEXT NOT NULL CONSTRAINT DF_SavedSearch_SavedAt DEFAULT (strftime('%Y-%m-%d %H:%M:%S','now')),
    CONSTRAINT CK_SavedSearch_Dates CHECK (ReturnDate IS NULL OR ReturnDate >= DepartureDate),
    CONSTRAINT CK_SavedSearch_Price CHECK (MaxPriceUsdCents IS NULL OR MaxPriceUsdCents > 0),
    CONSTRAINT FK_SavedSearch_User FOREIGN KEY (UserID) REFERENCES AppUser (UserID) ON DELETE CASCADE,
    CONSTRAINT FK_SavedSearch_Origin FOREIGN KEY (OriginAirportID) REFERENCES Airport (AirportID) ON DELETE NO ACTION,
    CONSTRAINT FK_SavedSearch_Destination FOREIGN KEY (DestinationID) REFERENCES HolidayDestination (DestinationID) ON DELETE NO ACTION,
    CHECK (SearchID IS NULL OR (typeof(SearchID) = 'integer' AND SearchID BETWEEN -2147483648 AND 2147483647)),
    CHECK (UserID IS NULL OR (typeof(UserID) = 'integer' AND UserID BETWEEN -2147483648 AND 2147483647)),
    CHECK (OriginAirportID IS NULL OR (typeof(OriginAirportID) = 'integer' AND OriginAirportID BETWEEN -2147483648 AND 2147483647)),
    CHECK (DestinationID IS NULL OR (typeof(DestinationID) = 'integer' AND DestinationID BETWEEN -2147483648 AND 2147483647)),
    CHECK (DepartureDate IS NULL OR instr(DepartureDate, char(0)) = 0),
    CHECK (DepartureDate IS NULL OR (length(DepartureDate) = 10 AND DepartureDate BETWEEN '0001-01-01' AND '9999-12-31' AND date(DepartureDate, '+0 days') IS NOT NULL AND date(DepartureDate, '+0 days') = DepartureDate)),
    CHECK (ReturnDate IS NULL OR instr(ReturnDate, char(0)) = 0),
    CHECK (ReturnDate IS NULL OR (length(ReturnDate) = 10 AND ReturnDate BETWEEN '0001-01-01' AND '9999-12-31' AND date(ReturnDate, '+0 days') IS NOT NULL AND date(ReturnDate, '+0 days') = ReturnDate)),
    CHECK (MaxPriceUsdCents IS NULL OR (typeof(MaxPriceUsdCents) = 'integer' AND MaxPriceUsdCents BETWEEN 1 AND 9999999999)),
    CHECK (SavedAt IS NULL OR instr(SavedAt, char(0)) = 0),
    CHECK (SavedAt IS NULL OR (length(SavedAt) = 19 AND SavedAt BETWEEN '0001-01-01 00:00:00' AND '9999-12-31 23:59:59' AND strftime('%Y-%m-%d %H:%M:%S', SavedAt, '+0 seconds') IS NOT NULL AND strftime('%Y-%m-%d %H:%M:%S', SavedAt, '+0 seconds') = SavedAt))
) STRICT;

CREATE TABLE PreferredAirline (
    PreferenceID INTEGER NOT NULL CHECK (PreferenceID BETWEEN -2147483648 AND 2147483647),
    AirlineID INTEGER NOT NULL CHECK (AirlineID BETWEEN -2147483648 AND 2147483647),
    CONSTRAINT PK_PreferredAirline PRIMARY KEY (PreferenceID, AirlineID),
    CONSTRAINT FK_PreferredAirline_Preference FOREIGN KEY (PreferenceID) REFERENCES UserPreference (PreferenceID) ON DELETE CASCADE,
    CONSTRAINT FK_PreferredAirline_Airline FOREIGN KEY (AirlineID) REFERENCES Airline (AirlineID) ON DELETE NO ACTION
) STRICT;
