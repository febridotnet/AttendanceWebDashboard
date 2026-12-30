-- =============================================================
-- Script: add_nik_column.sql
-- Description: Add NIK column to AttendanceRecords and AbsenceDates
--              if it doesn't exist, then populate from Excel data
-- =============================================================

-- Step 1: Add NIK to AttendanceRecords (if not exists)
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('dbo.AttendanceRecords') AND name = 'NIK'
)
BEGIN
    ALTER TABLE dbo.AttendanceRecords ADD NIK NVARCHAR(50) NULL;
    PRINT 'Added NIK column to dbo.AttendanceRecords';
END
ELSE
    PRINT 'NIK column already exists in dbo.AttendanceRecords';

-- Step 2: Add NIK to AbsenceDates (if not exists)
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('dbo.AbsenceDates') AND name = 'NIK'
)
BEGIN
    ALTER TABLE dbo.AbsenceDates ADD NIK NVARCHAR(50) NULL;
    PRINT 'Added NIK column to dbo.AbsenceDates';
END
ELSE
    PRINT 'NIK column already exists in dbo.AbsenceDates';
GO
