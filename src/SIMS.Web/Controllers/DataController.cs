using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.DataExchange;
using SIMS.Domain.Exceptions;
using SIMS.Infrastructure.DataExchange;
using SIMS.Web.Models;

namespace SIMS.Web.Controllers;

/// <summary>CSV import, export and measurements (administrators only).</summary>
[Authorize(Roles = Roles.Administrator)]
public class DataController : Controller
{
    private readonly StudentImportService _import;
    private readonly ExportService _export;
    private readonly ITableExporter _exporter;
    private readonly CsvBenchmark _benchmark;   // accepted breach of DIP: the benchmark only makes sense for CSV files

    public DataController(StudentImportService import, ExportService export, ITableExporter exporter, CsvBenchmark benchmark)
    {
        _import = import;
        _export = export;
        _exporter = exporter;
        _benchmark = benchmark;
    }

    public IActionResult Index() => View(new DataViewModel());

    [HttpPost]
    [RequestSizeLimit(50_000_000)]
    public IActionResult Import(IFormFile? file, bool validateOnly)
    {
        if (file is null || file.Length == 0)
        {
            TempData["Error"] = "Choose a CSV file to upload.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            using var stream = file.OpenReadStream();
            var result = _import.Import(stream, User.Actor(), validateOnly);
            return View("Index", new DataViewModel { FileName = file.FileName, Import = result });
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;                   // wrong header, too many rows
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost]
    public IActionResult Benchmark() => View("Index", new DataViewModel { Benchmark = _benchmark.Run() });

    public IActionResult ExportStudents(string? programme) =>
        new TableExportResult(_export.Students(programme, null, User.Actor()), _exporter);

    public IActionResult ExportCourses(string? programme) =>
        new TableExportResult(_export.Courses(programme, User.Actor()), _exporter);

    public IActionResult ExportResults(string? programme) =>
        new TableExportResult(_export.Results(programme, null, null, User.Actor()), _exporter);
}
