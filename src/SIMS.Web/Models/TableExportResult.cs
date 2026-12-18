using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.DataExchange;

namespace SIMS.Web.Models;

/// <summary>Streams an ExportTable to the browser as a CSV download without building the file in memory.</summary>
public sealed class TableExportResult : IActionResult
{
    private readonly ExportTable _table;
    private readonly ITableExporter _exporter;

    public TableExportResult(ExportTable table, ITableExporter exporter)
    {
        _table = table;
        _exporter = exporter;
    }

    public Task ExecuteResultAsync(ActionContext context)
    {
        var response = context.HttpContext.Response;
        response.ContentType = "text/csv; charset=utf-8";
        response.Headers["Content-Disposition"] = $"attachment; filename=\"{_table.FileName}\"";

        // The exporter writes synchronously in blocks; allow it for this response only.
        var bodyControl = context.HttpContext.Features.Get<IHttpBodyControlFeature>();
        if (bodyControl is not null) bodyControl.AllowSynchronousIO = true;

        _exporter.Write(response.Body, _table.Header, _table.Rows);
        return Task.CompletedTask;
    }
}
