IF OBJECT_ID(N'dbo.AttendanceRecords', N'U') IS NOT NULL
    DROP TABLE dbo.AttendanceRecords;
IF OBJECT_ID(N'dbo.AbsenceDates', N'U') IS NOT NULL
    DROP TABLE dbo.AbsenceDates;
GO

CREATE TABLE dbo.AbsenceDates
(
    Id           INT IDENTITY PRIMARY KEY,
    RecordKey    NVARCHAR(60) NOT NULL,
    AbsenceDate  DATE         NOT NULL,
    NIK          NVARCHAR(50)  NULL,
    EmpName      NVARCHAR(200) NOT NULL,
    LocationName NVARCHAR(200) NOT NULL,
    Unit         NVARCHAR(200) NULL,
    Position     NVARCHAR(200) NULL,
    Organization NVARCHAR(200) NULL,
    Division     NVARCHAR(200) NULL
);
CREATE INDEX IX_AbsenceDates_Date ON dbo.AbsenceDates(AbsenceDate);

CREATE TABLE dbo.AttendanceRecords
(
    Id               INT IDENTITY PRIMARY KEY,
    RecordKey        NVARCHAR(60) NOT NULL,
    NIK              NVARCHAR(50)  NULL,
    EmpName          NVARCHAR(200) NOT NULL,
    Email            NVARCHAR(200) NULL,
    LocationID       INT           NULL,
    LocationName     NVARCHAR(200) NOT NULL,
    Unit             NVARCHAR(200) NULL,
    Position         NVARCHAR(200) NULL,
    Organization     NVARCHAR(200) NULL,
    Division         NVARCHAR(200) NULL,
    [Month]          INT           NOT NULL,
    [Year]           INT           NOT NULL,
    AbsenceCount     INT           NOT NULL,
    DetailDate       NVARCHAR(500) NULL,
    IsEmailSent      BIT           NOT NULL DEFAULT 0,
    FirstNotif       INT           NOT NULL DEFAULT 0,
    FirstNotifDate   NVARCHAR(50)  NULL,
    SecondNotif      INT           NOT NULL DEFAULT 0,
    SecondNotifDate  NVARCHAR(50)  NULL,
    ThirdNotif       INT           NOT NULL DEFAULT 0,
    ThirdNotifDate   NVARCHAR(50)  NULL,
    PowerAppsId      NVARCHAR(100) NULL,
    CONSTRAINT UX_AttendanceRecords_RecordKey UNIQUE (RecordKey)
);
CREATE INDEX IX_AttendanceRecords_Location ON dbo.AttendanceRecords(LocationName);
CREATE INDEX IX_AttendanceRecords_YearMonth ON dbo.AttendanceRecords([Year], [Month]);
GO
