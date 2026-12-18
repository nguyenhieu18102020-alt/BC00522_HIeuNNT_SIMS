using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Common;
using SIMS.Application.DataExchange;
using SIMS.Application.Observers;
using SIMS.Application.Reports;
using SIMS.Application.Services;
using SIMS.Application.Strategies;
using SIMS.Domain.Interfaces;
using SIMS.Infrastructure.Csv;
using SIMS.Infrastructure.DataExchange;
using SIMS.Infrastructure.Logging;
using SIMS.Infrastructure.Repositories;
using SIMS.Infrastructure.Security;
using SIMS.Infrastructure.Seeding;

var builder = WebApplication.CreateBuilder(args);

// ---- data folder and first-start data generation ------------------------------------------------
var dataDirectory = builder.Configuration["Sims:DataDirectory"] ?? "App_Data";
if (!Path.IsPathRooted(dataDirectory)) dataDirectory = Path.Combine(builder.Environment.ContentRootPath, dataDirectory);
var csvOptions = new CsvOptions(dataDirectory);

var seeded = DataSeeder.SeedIfEmpty(
    csvOptions, new Pbkdf2PasswordHasher(),
    builder.Configuration.GetValue("Sims:SeedStudents", 100_000),
    builder.Configuration.GetValue("Sims:SeedStudentAccounts", 1000),
    message => Console.WriteLine($"[SIMS seed] {message}"));
if (seeded) Console.WriteLine($"[SIMS seed] CSV data written to {csvOptions.DataDirectory}");

// ---- composition root (Dependency Inversion: concrete classes are bound to interfaces here only) -
builder.Services.AddSingleton(csvOptions);
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IAuditLogger, FileAuditLogger>();                  // Singleton lifetime
builder.Services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
builder.Services.AddSingleton<CsvStudentRepository>();
builder.Services.AddSingleton<IStudentRepository>(sp =>                          // Decorator
    new CachingStudentRepository(sp.GetRequiredService<CsvStudentRepository>()));
builder.Services.AddSingleton<IStudentReader>(sp => sp.GetRequiredService<IStudentRepository>());
builder.Services.AddSingleton<ICourseRepository, CsvCourseRepository>();
builder.Services.AddSingleton<IEnrollmentRepository, CsvEnrollmentRepository>();
builder.Services.AddSingleton<IUserRepository, CsvUserRepository>();
builder.Services.AddSingleton<IFacultyRepository, CsvFacultyRepository>();
builder.Services.AddSingleton<IDepartmentRepository, CsvDepartmentRepository>();
builder.Services.AddSingleton<IEnrollmentObserver, AuditEnrollmentObserver>();   // Observer
builder.Services.AddSingleton<IEnrollmentObserver, EmailEnrollmentObserver>();
builder.Services.AddSingleton<IGpaStrategySelector, GpaStrategySelector>();      // Strategy
builder.Services.AddScoped<StudentService>();
builder.Services.AddScoped<CourseService>();
builder.Services.AddScoped<EnrollmentService>();
builder.Services.AddScoped<EnrollmentFacade>();                                  // Facade
builder.Services.AddScoped<AuthService>();
builder.Services.AddTransient<ReportBuilder>();                                  // Builder
builder.Services.AddScoped<ExportService>();
builder.Services.AddScoped<StudentImportService>();
builder.Services.AddSingleton<IStudentImportReader, CsvStudentImportReader>();   // CSV import
builder.Services.AddSingleton<ITableExporter, CsvTableExporter>();               // CSV export
builder.Services.AddSingleton<CsvBenchmark>();

// ---- authentication, authorisation and MVC ------------------------------------------------------
builder.Services
    .AddAuthentication(Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "sims.auth";
        options.Cookie.HttpOnly = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());   // every page needs a sign-in

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());                                // anti-forgery on every POST
    // view-model properties such as lists for drop-downs are not "required" form fields
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});

builder.Services.AddHealthChecks();

var app = builder.Build();

if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Home/Error");

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();
