using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;

namespace AttendanceDashboard.Services;

public sealed class FirstWarningDocumentService(IWebHostEnvironment environment)
{
    private const string DocumentEntryPath = "word/document.xml";
    private const string EmployeeNamePlaceholder = "(Nama Karyawan)";
    private const string LocationPlaceholder = "(Lokasi Kerja)";
    private const string DatePlaceholder = "Hari,Bulan Tahun";
    private const string MeetingDatePlaceholder = "Hari / Tanggal Bulan Tahun";
    private const string IssueDatePlaceholder = "TANGGAL TERBIT";

    public GeneratedDocument Generate(
        string employeeName,
        DateOnly firstFiveDayAbsenceDate,
        string locationName)
    {
        var culture = CultureInfo.GetCultureInfo("id-ID");
        var trimmedLocationName = locationName.Trim();
        var locationText = string.Equals(trimmedLocationName, "Head Office", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmedLocationName, "Warehouse", StringComparison.OrdinalIgnoreCase)
            ? trimmedLocationName
            : $"Store {trimmedLocationName}";
        var absenceDayName = culture.TextInfo.ToTitleCase(firstFiveDayAbsenceDate.ToString("dddd", culture));
        var absenceMonthName = culture.TextInfo.ToTitleCase(firstFiveDayAbsenceDate.ToString("MMMM", culture));
        var dateText = $"{absenceDayName}, {firstFiveDayAbsenceDate.Day} {absenceMonthName} {firstFiveDayAbsenceDate.Year}";
        var nextDate = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        var nextDayName = culture.TextInfo.ToTitleCase(nextDate.ToString("dddd", culture));
        var nextMonthName = culture.TextInfo.ToTitleCase(nextDate.ToString("MMMM", culture));
        var meetingDateText = $"{nextDayName} / {nextDate.Day} {nextMonthName} {nextDate.Year}";
        var meetingDateCommaText = $"{nextDayName}, {nextDate.Day} {nextMonthName} {nextDate.Year}";
        var issueDateText = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        var templateFile = Path.Combine(environment.ContentRootPath, "Templates", "Surat Panggilan 1.docx");
        using var templateStream = File.OpenRead(templateFile);
        using var templateArchive = new ZipArchive(templateStream, ZipArchiveMode.Read);
        using var outputStream = new MemoryStream();

        var replacedName = false;
        using (var outputArchive = new ZipArchive(outputStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in templateArchive.Entries)
            {
                var outputEntry = outputArchive.CreateEntry(entry.FullName, CompressionLevel.Optimal);
                outputEntry.LastWriteTime = entry.LastWriteTime;

                using var input = entry.Open();
                using var output = outputEntry.Open();
                if (entry.FullName == DocumentEntryPath)
                {
                    var document = XDocument.Load(input, LoadOptions.PreserveWhitespace);
                    replacedName = ReplacePlaceholders(
                        document,
                        employeeName,
                        dateText,
                        meetingDateText,
                        meetingDateCommaText,
                        locationText,
                        issueDateText);
                    document.Save(output, SaveOptions.DisableFormatting);
                }
                else
                {
                    input.CopyTo(output);
                }
            }
        }

        if (!replacedName)
            throw new InvalidDataException("The first summons template is missing a required placeholder.");

        var fileName = $"Surat Panggilan 1 - {MakeSafeFileName(employeeName)}.docx";
        var content = outputStream.ToArray();
        var outputDirectory = Path.Combine(environment.ContentRootPath, "doc");
        Directory.CreateDirectory(outputDirectory);

        var outputPath = Path.Combine(outputDirectory, fileName);
        var temporaryPath = outputPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporaryPath, content);
            File.Move(temporaryPath, outputPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }

        return new GeneratedDocument(fileName, content);
    }

    private static bool ReplacePlaceholders(
        XDocument document,
        string employeeName,
        string dateText,
        string meetingDateText,
        string meetingDateCommaText,
        string locationText,
        string issueDateText)
    {
        XNamespace wordNamespace = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var replacedName = false;
        var replacedDate = false;
        var replacedMeetingDate = false;
        var replacedIssueDate = false;
        var replacedLocation = false;

        foreach (var paragraph in document.Descendants(wordNamespace + "p"))
        {
            var textNodes = paragraph.Descendants(wordNamespace + "t").ToList();
            replacedName |= ReplaceText(textNodes, EmployeeNamePlaceholder, employeeName);
            replacedDate |= ReplaceText(textNodes, DatePlaceholder, dateText)
                || ReplaceText(textNodes, "Hari, Bulan Tahun", dateText)
                || ReplaceText(textNodes, "Hari, Bulan, Tahun", dateText);
            replacedMeetingDate |= ReplaceText(textNodes, MeetingDatePlaceholder, meetingDateText)
                || ReplaceText(textNodes, "Hari, Tanggal Bulan Tahun", meetingDateCommaText);
            replacedIssueDate |= ReplaceText(textNodes, IssueDatePlaceholder, issueDateText);
            replacedLocation |= ReplaceText(textNodes, LocationPlaceholder, locationText);
        }

        return replacedName && replacedDate && replacedMeetingDate && replacedIssueDate && replacedLocation;
    }

    private static bool ReplaceText(IReadOnlyList<XElement> textNodes, string searchText, string replacement)
    {
        var paragraphText = string.Concat(textNodes.Select(node => node.Value));
        var matchStart = paragraphText.IndexOf(searchText, StringComparison.Ordinal);
        if (matchStart < 0)
            return false;

        var matchEnd = matchStart + searchText.Length;
        var offset = 0;
        var insertedReplacement = false;
        foreach (var textNode in textNodes)
        {
            var nodeText = textNode.Value;
            var nodeStart = offset;
            var nodeEnd = nodeStart + nodeText.Length;
            var overlapStart = Math.Max(matchStart, nodeStart);
            var overlapEnd = Math.Min(matchEnd, nodeEnd);
            if (overlapStart < overlapEnd)
            {
                var localStart = overlapStart - nodeStart;
                var localEnd = overlapEnd - nodeStart;
                textNode.Value = nodeText[..localStart]
                    + (insertedReplacement ? "" : replacement)
                    + nodeText[localEnd..];
                insertedReplacement = true;
            }
            offset = nodeEnd;
        }

        return true;
    }

    private static string MakeSafeFileName(string employeeName)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars().ToHashSet();
        var safeName = new string(employeeName
            .Select(character => invalidCharacters.Contains(character) ? '_' : character)
            .ToArray())
            .Trim()
            .TrimEnd('.');
        return string.IsNullOrWhiteSpace(safeName) ? "Employee" : safeName;
    }
}

public sealed record GeneratedDocument(string FileName, byte[] Content);
