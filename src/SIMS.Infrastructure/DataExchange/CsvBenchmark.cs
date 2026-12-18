using System.Diagnostics;
using System.Globalization;
using System.Text;
using SIMS.Application.Common;
using SIMS.Application.DataExchange;
using SIMS.Infrastructure.Csv;
using SIMS.Infrastructure.Repositories;

namespace SIMS.Infrastructure.DataExchange;

public sealed record BenchmarkRow(string Operation, string What, int Rows, double Milliseconds);

public sealed record BenchmarkReport(IReadOnlyList<BenchmarkRow> Rows, double IndexMb, double StudentListMb, double EnrollmentsMb);

/// <summary>
/// Developer-produced measuring tool (Table 14). Every operation runs once to warm up the JIT compiler and
/// the operating system's file cache and then three times; the median is reported.
/// </summary>
public sealed class CsvBenchmark
{
    private readonly CsvOptions _options;
    private readonly IAuditLogger _audit;

    public CsvBenchmark(CsvOptions options, IAuditLogger audit)
    {
        _options = options;
        _audit = audit;
    }

    public BenchmarkReport Run()
    {
        var rows = new List<BenchmarkRow>();

        // 1. load students.csv: stream the file and build the StudentId -> offset index
        var (loadRows, loadMs) = Measure(() => new CsvStudentRepository(_options, _audit).BuildIndex().Count);
        rows.Add(new("Load students.csv", "stream file, build StudentId → offset index", loadRows, loadMs));

        var students = new CsvStudentRepository(_options, _audit);
        var index = students.BuildIndex();
        var keys = index.Keys.ToList();

        // 2. find by id through the index (seek + parse one line)
        var random = new Random(7);
        var sample = Enumerable.Range(0, Math.Min(1000, keys.Count)).Select(_ => keys[random.Next(keys.Count)]).ToList();
        students.GetById(sample.FirstOrDefault() ?? "");              // builds the repository's own index
        var (findRows, findMs) = Measure(() => { foreach (var id in sample) students.GetById(id); return sample.Count; });
        rows.Add(new("Find student by ID", $"{sample.Count:N0} random lookups through the index (seek + parse)", findRows, findMs));

        // 3. search by name: full streamed scan
        var (scanRows, scanMs) = Measure(() =>
        {
            var scanned = 0;
            foreach (var s in students.GetAll())
            {
                scanned++;
                _ = s.FullName.Contains("Hieu", StringComparison.OrdinalIgnoreCase);
            }
            return scanned;
        });
        rows.Add(new("Search by name", "full streamed scan for \"Hieu\"", scanRows, scanMs));

        // 4. first page of a programme: stops after 20 matches
        var (pageRows, pageMs) = Measure(() =>
            students.GetAll().Where(s => s.Programme == Programmes.SoftwareEngineering).Take(20).Count());
        rows.Add(new("First page of a programme", "stream until 20 Software Engineering rows", pageRows, pageMs));

        // 5. load enrollments.csv with its two lookups
        var (enrRows, enrMs) = Measure(() => new CsvEnrollmentRepository(_options).Count());
        rows.Add(new("Load enrollments.csv", "parse all rows, build StudentId and CourseCode lookups", enrRows, enrMs));

        // 6. students of every course
        var enrollments = new CsvEnrollmentRepository(_options);
        enrollments.Count();
        var codes = new CsvCourseRepository(_options).GetAll().Select(c => c.CourseCode).ToList();
        var (lookupRows, lookupMs) = Measure(() => { foreach (var code in codes) enrollments.ByCourse(code); return codes.Count; });
        rows.Add(new("Students of every course", $"{codes.Count:N0} lookups by CourseCode", lookupRows, lookupMs));

        // 7. export students through CsvTableExporter
        var (expRows, expMs) = Measure(() =>
        {
            var written = 0;
            var table = students.GetAll().Select(s =>
            {
                written++;
                return (IReadOnlyList<string>)new[]
                {
                    s.StudentId, s.FullName, s.DateOfBirth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    s.Programme, s.Email, s.Status.ToString()
                };
            });
            new CsvTableExporter().Write(Stream.Null, ["StudentId", "FullName", "DateOfBirth", "Programme", "Email", "Status"], table);
            return written;
        });
        rows.Add(new("Export students to CSV", "stream every student through CsvTableExporter", expRows, expMs));

        // 8. validate a 5,000-row import (dry run)
        var fileBytes = BuildImportFile(5_000);
        var importer = new StudentImportService(new CsvStudentImportReader(), students, _audit);
        var (impRows, impMs) = Measure(() =>
        {
            using var stream = new MemoryStream(fileBytes);
            return importer.Import(stream, "benchmark", dryRun: true).TotalRows;
        });
        rows.Add(new("Validate 5,000-row import", "parse + validate every row, check IDs against the index (dry run)", impRows, impMs));

        // managed memory held by the three structures
        var indexMb = MeasureMemoryMb(() => new CsvStudentRepository(_options, _audit).BuildIndex());
        var listMb = MeasureMemoryMb(() => students.GetAll().ToList());
        var enrMb = MeasureMemoryMb(() =>
        {
            var repo = new CsvEnrollmentRepository(_options);
            repo.Count();
            return repo;
        });

        return new BenchmarkReport(rows, indexMb, listMb, enrMb);
    }

    private static (int Rows, double Milliseconds) Measure(Func<int> operation)
    {
        operation();                                              // warm-up
        var times = new List<double>();
        var rows = 0;
        for (var i = 0; i < 3; i++)
        {
            var sw = Stopwatch.StartNew();
            rows = operation();
            sw.Stop();
            times.Add(sw.Elapsed.TotalMilliseconds);
        }
        times.Sort();
        return (rows, times[1]);                                  // median of three
    }

    private static double MeasureMemoryMb(Func<object> build)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var before = GC.GetTotalMemory(forceFullCollection: true);
        var held = build();
        var after = GC.GetTotalMemory(forceFullCollection: true);
        GC.KeepAlive(held);
        return Math.Max(0, after - before) / 1_048_576.0;
    }

    private static byte[] BuildImportFile(int count)
    {
        var sb = new StringBuilder(StudentImportService.ExpectedHeader).Append('\n');
        for (var i = 1; i <= count; i++)
            sb.Append($"ZZ{i:D6},Benchmark Student {i},2004-05-06,Software Engineering,zz{i}@student.sims.edu.vn,Active\n");
        return new UTF8Encoding(false).GetBytes(sb.ToString());
    }
}
