using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.DataExchange;
using SIMS.Application.Reports;
using SIMS.Web.Models;

namespace SIMS.Web.Controllers;

[Authorize(Roles = Roles.FacultyOrAdministrator)]
public class ReportsController : Controller
{
    private readonly ReportBuilder _builder;
    private readonly ExportService _export;
    private readonly ITableExporter _exporter;

    public ReportsController(ReportBuilder builder, ExportService export, ITableExporter exporter)
    {
        _builder = builder;
        _export = export;
        _exporter = exporter;
    }

    public IActionResult Index(string? programme, string? course, string? sort, int page = 1)
    {
        // Builder: optional filters are set step by step, then Build() assembles the report
        var report = _builder.ForProgramme(programme)
                             .ForCourse(course)
                             .SortBy(sort)
                             .Page(page)
                             .Build();
        return View(new ReportViewModel { Page = report, Programme = programme, Course = course, Sort = sort ?? "id" });
    }

    public IActionResult Export(string? programme, string? course, string? sort) =>
        new TableExportResult(_export.Results(programme, course, sort, User.Identity?.Name ?? "anonymous"), _exporter);
}
