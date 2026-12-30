# =============================================================
# Script: generate_nik_update.ps1
# Description: Read NIK from DailyAttendance.xlsx and generate
#              SQL UPDATE statements for both tables
# Output: update_nik_data.sql
# =============================================================

param(
    [string]$ExcelPath = "C:\Users\Febri.nugraha\Downloads\DailyAttendance.xlsx",
    [string]$OutputPath = "C:\Users\Febri.nugraha\OneDrive - AS Watson Group\Download\WebDashboard\AttendanceDashboard\db\update_nik_data.sql"
)

if (-not (Test-Path $ExcelPath)) {
    Write-Error "Excel file not found: $ExcelPath"
    exit 1
}

Write-Host "Reading Excel file: $ExcelPath"
$excel = New-Object -ComObject Excel.Application
$excel.Visible = $false
$excel.DisplayAlerts = $false
$wb = $excel.Workbooks.Open($ExcelPath)

$ws = $wb.Sheets.Item("Sheet1")
$usedRange = $ws.UsedRange
$rowCount = $usedRange.Rows.Count

# Find column indices from header row
$colMap = @{}
for ($c = 1; $c -le 20; $c++) {
    $header = $ws.Cells.Item(1, $c).Text
    if ($header) { $colMap[$header.Trim()] = $c }
}

if (-not $colMap.ContainsKey("ID") -or -not $colMap.ContainsKey("NIK")) {
    Write-Error "Required columns (ID, NIK) not found in Excel"
    $wb.Close($false)
    $excel.Quit()
    exit 1
}

$cId = $colMap["ID"]
$cNik = $colMap["NIK"]

Write-Host "Found columns: ID=Col$cId, NIK=Col$cNik"
Write-Host "Total data rows: $($rowCount - 1)"

# Generate SQL
$sql = @()
$sql += "-- Auto-generated NIK update from $([System.IO.Path]::GetFileName($ExcelPath))"
$sql += "-- Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
$sql += ""
$sql += "BEGIN TRANSACTION;"
$sql += ""
$sql += "DECLARE @NikMap TABLE (RecordKey NVARCHAR(60), NIK NVARCHAR(50));"
$sql += ""

# Batch inserts into table variable
$batchSize = 100
$batch = @()
$insertedCount = 0

for ($r = 2; $r -le $rowCount; $r++) {
    $key = $ws.Cells.Item($r, $cId).Text
    $nik = $ws.Cells.Item($r, $cNik).Text

    if ([string]::IsNullOrWhiteSpace($key)) { continue }
    $key = $key.Trim()
    $nik = if ([string]::IsNullOrWhiteSpace($nik)) { "" } else { $nik.Trim() }

    # Escape single quotes
    $keyEsc = $key.Replace("'", "''")
    $nikEsc = $nik.Replace("'", "''")

    $batch += "INSERT INTO @NikMap VALUES (N'$keyEsc', N'$nikEsc');"
    $insertedCount++

    if ($batch.Count -ge $batchSize) {
        $sql += $batch
        $sql += ""
        $batch = @()
    }
}

if ($batch.Count -gt 0) {
    $sql += $batch
    $sql += ""
}

$sql += "-- Total records: $insertedCount"
$sql += ""
$sql += "UPDATE ar SET ar.NIK = nm.NIK"
$sql += "FROM dbo.AttendanceRecords ar"
$sql += "INNER JOIN @NikMap nm ON ar.RecordKey = nm.RecordKey;"
$sql += "PRINT CONCAT('AttendanceRecords updated: ', @@ROWCOUNT, ' rows');"
$sql += ""
$sql += "UPDATE ad SET ad.NIK = nm.NIK"
$sql += "FROM dbo.AbsenceDates ad"
$sql += "INNER JOIN @NikMap nm ON ad.RecordKey = nm.RecordKey;"
$sql += "PRINT CONCAT('AbsenceDates updated: ', @@ROWCOUNT, ' rows');"
$sql += ""
$sql += "COMMIT TRANSACTION;"
$sql += ""
$sql += "-- Verification"
$sql += "SELECT"
$sql += "    (SELECT COUNT(*) FROM dbo.AttendanceRecords WHERE NIK IS NOT NULL AND NIK != '') AS AttendanceRecords_WithNIK,"
$sql += "    (SELECT COUNT(*) FROM dbo.AbsenceDates WHERE NIK IS NOT NULL AND NIK != '') AS AbsenceDates_WithNIK;"

# Write to file
$sqlContent = $sql -join "`r`n"
[System.IO.File]::WriteAllText($OutputPath, $sqlContent, [System.Text.Encoding]::UTF8)

Write-Host "Generated SQL for $insertedCount records"
Write-Host "Output saved to: $OutputPath"

$wb.Close($false)
$excel.Quit()
[System.Runtime.Interopservices.Marshal]::ReleaseComObject($wb) | Out-Null
[System.Runtime.Interopservices.Marshal]::ReleaseComObject($excel) | Out-Null

Write-Host "Done!"
