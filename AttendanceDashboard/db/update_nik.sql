-- =============================================================
-- Script: update_nik.sql
-- Description: Update NIK column in AttendanceRecords and AbsenceDates
--              from Excel data (DailyAttendance.xlsx)
-- Usage: Run this script after importing data, or when NIK is missing
-- =============================================================

-- Step 1: Create a temporary table to hold the NIK mapping from Excel
IF OBJECT_ID('tempdb..#NikMapping') IS NOT NULL
    DROP TABLE #NikMapping;

CREATE TABLE #NikMapping (
    RecordKey NVARCHAR(60) PRIMARY KEY,
    NIK       NVARCHAR(50) NULL
);
GO

-- =============================================================
-- Step 2: Populate #NikMapping from the Excel source
--         (Run the PowerShell script first to generate nik_data.sql)
-- =============================================================
-- The PowerShell script generates INSERT statements like:
-- INSERT INTO #NikMapping (RecordKey, NIK) VALUES ('4175573|07|2026', '90880001');
-- =============================================================


-- Step 3: Update AttendanceRecords.NIK
UPDATE ar
SET ar.NIK = nm.NIK
FROM dbo.AttendanceRecords ar
INNER JOIN #NikMapping nm ON ar.RecordKey = nm.RecordKey
WHERE ar.NIK IS NULL OR ar.NIK = '';

PRINT CONCAT('AttendanceRecords updated: ', @@ROWCOUNT, ' rows');


-- Step 4: Update AbsenceDates.NIK
UPDATE ad
SET ad.NIK = nm.NIK
FROM dbo.AbsenceDates ad
INNER JOIN #NikMapping nm ON ad.RecordKey = nm.RecordKey
WHERE ad.NIK IS NULL OR ad.NIK = '';

PRINT CONCAT('AbsenceDates updated: ', @@ROWCOUNT, ' rows');


-- Step 5: Cleanup
DROP TABLE #NikMapping;


-- Step 6: Verification
SELECT
    (SELECT COUNT(*) FROM dbo.AttendanceRecords WHERE NIK IS NOT NULL AND NIK != '') AS AttendanceRecords_WithNIK,
    (SELECT COUNT(*) FROM dbo.AttendanceRecords WHERE NIK IS NULL OR NIK = '') AS AttendanceRecords_EmptyNIK,
    (SELECT COUNT(*) FROM dbo.AbsenceDates WHERE NIK IS NOT NULL AND NIK != '') AS AbsenceDates_WithNIK,
    (SELECT COUNT(*) FROM dbo.AbsenceDates WHERE NIK IS NULL OR NIK = '') AS AbsenceDates_EmptyNIK;
GO
