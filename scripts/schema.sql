-- Optional SQL Server schema for the independent vehicle tracking demo.
-- Run manually in a database created for this sample; the API never creates a SQL Server database.
IF OBJECT_ID(N'dbo.Positions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Positions (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Positions PRIMARY KEY,
        VehicleId NVARCHAR(32) NOT NULL,
        Provider NVARCHAR(40) NOT NULL,
        EventId NVARCHAR(80) NOT NULL,
        Latitude FLOAT NOT NULL,
        Longitude FLOAT NOT NULL,
        RecordedAtUnixMilliseconds BIGINT NOT NULL,
        ReceivedAtUnixMilliseconds BIGINT NOT NULL
    );
    CREATE UNIQUE INDEX IX_Positions_Provider_EventId ON dbo.Positions (Provider, EventId);
    CREATE INDEX IX_Positions_VehicleId_RecordedAtUnixMilliseconds
        ON dbo.Positions (VehicleId, RecordedAtUnixMilliseconds);
END;
