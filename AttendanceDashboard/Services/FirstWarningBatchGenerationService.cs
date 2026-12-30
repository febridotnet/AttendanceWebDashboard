using System.IO.Compression;
using Microsoft.Extensions.DependencyInjection;

namespace AttendanceDashboard.Services;

public sealed class FirstWarningBatchGenerationService(
    IServiceScopeFactory scopeFactory,
    FirstWarningGenerationJobStore jobs,
    ILogger<FirstWarningBatchGenerationService> logger)
{
    public Guid Start(int month, int year, string? employeeType)
    {
        var jobId = jobs.Create();
        _ = Task.Run(() => Generate(jobId, month, year, employeeType));
        return jobId;
    }

    private void Generate(Guid jobId, int month, int year, string? employeeType)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var attendanceService = scope.ServiceProvider.GetRequiredService<AttendanceService>();
            var documentService = scope.ServiceProvider.GetRequiredService<FirstWarningDocumentService>();
            var records = attendanceService.GetFirstWarningReportRecords(month, year, employeeType);
            if (records.Count == 0)
                throw new InvalidOperationException("There are no unchecked records with five consecutive absence days to generate.");
            if (records.Any(record => !record.FirstFiveDayAbsenceDate.HasValue))
                throw new InvalidOperationException("A qualifying record is missing its first consecutive absence date.");

            using var zipStream = new MemoryStream();
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create, leaveOpen: true))
            {
                var entryNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (var index = 0; index < records.Count; index++)
                {
                    var record = records[index];
                    var document = documentService.Generate(
                        record.EmployeeName,
                        record.FirstFiveDayAbsenceDate!.Value,
                        record.LocationName);
                    var entryName = document.FileName;
                    var duplicateNumber = 2;
                    while (!entryNames.Add(entryName))
                    {
                        var extension = Path.GetExtension(document.FileName);
                        var nameWithoutExtension = Path.GetFileNameWithoutExtension(document.FileName);
                        entryName = $"{nameWithoutExtension} ({duplicateNumber++}){extension}";
                    }

                    var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                    using var entryStream = entry.Open();
                    entryStream.Write(document.Content);

                    var progress = (int)Math.Ceiling((index + 1) * 95d / records.Count);
                    jobs.UpdateProgress(jobId, progress);
                }
            }

            var recordKeys = records.Select(record => record.RecordKey).ToArray();
            if (!attendanceService.MarkFirstWarningsGenerated(recordKeys))
                throw new InvalidOperationException("One or more records are no longer eligible. No warning statuses were updated.");

            jobs.Complete(
                jobId,
                $"Surat Panggilan 1 - {year}-{month:00}.zip",
                zipStream.ToArray());
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(exception, "First-warning generation job {JobId} could not complete.", jobId);
            jobs.Fail(jobId, exception.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "First-warning generation job {JobId} failed.", jobId);
            jobs.Fail(jobId, "Document generation failed. Check the server logs for details.");
        }
    }
}

public sealed class FirstWarningGenerationJobStore
{
    private static readonly TimeSpan JobLifetime = TimeSpan.FromHours(1);
    private readonly object _lock = new();
    private readonly Dictionary<Guid, Job> _jobs = new();

    public Guid Create()
    {
        lock (_lock)
        {
            RemoveExpiredJobs();
            var jobId = Guid.NewGuid();
            _jobs.Add(jobId, new Job(DateTime.UtcNow));
            return jobId;
        }
    }

    public void UpdateProgress(Guid jobId, int progress)
    {
        lock (_lock)
        {
            if (_jobs.TryGetValue(jobId, out var job))
                job.Progress = Math.Clamp(progress, 0, 99);
        }
    }

    public void Complete(Guid jobId, string fileName, byte[] content)
    {
        lock (_lock)
        {
            if (_jobs.TryGetValue(jobId, out var job))
            {
                job.Progress = 100;
                job.Completed = true;
                job.FileName = fileName;
                job.Content = content;
            }
        }
    }

    public void Fail(Guid jobId, string error)
    {
        lock (_lock)
        {
            if (_jobs.TryGetValue(jobId, out var job))
            {
                job.Completed = true;
                job.Error = error;
            }
        }
    }

    public FirstWarningGenerationStatus? GetStatus(Guid jobId)
    {
        lock (_lock)
        {
            RemoveExpiredJobs();
            return _jobs.TryGetValue(jobId, out var job)
                ? new FirstWarningGenerationStatus(job.Progress, job.Completed, job.Error)
                : null;
        }
    }

    public FirstWarningGenerationFile? GetFile(Guid jobId)
    {
        lock (_lock)
        {
            RemoveExpiredJobs();
            return _jobs.TryGetValue(jobId, out var job) && job.Completed && job.Content is not null
                ? new FirstWarningGenerationFile(job.FileName!, job.Content)
                : null;
        }
    }

    private void RemoveExpiredJobs()
    {
        var expiredBefore = DateTime.UtcNow - JobLifetime;
        foreach (var jobId in _jobs
                     .Where(pair => pair.Value.Completed && pair.Value.CreatedAt < expiredBefore)
                     .Select(pair => pair.Key)
                     .ToList())
            _jobs.Remove(jobId);
    }

    private sealed class Job(DateTime createdAt)
    {
        public DateTime CreatedAt { get; } = createdAt;
        public int Progress { get; set; }
        public bool Completed { get; set; }
        public string? Error { get; set; }
        public string? FileName { get; set; }
        public byte[]? Content { get; set; }
    }
}

public sealed record FirstWarningGenerationStatus(int Progress, bool Completed, string? Error);
public sealed record FirstWarningGenerationFile(string FileName, byte[] Content);
