using System.Globalization;
using System.Text;
using SIMS.Application.Common;
using SIMS.Application.Services;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;
using SIMS.Infrastructure.Csv;
using SIMS.Infrastructure.Repositories;

namespace SIMS.Infrastructure.Seeding;

/// <summary>
/// Developer-produced generator of the demonstration data set (chapter 6.2): departments, faculty, courses,
/// 100,000 students, about 300,000 enrolments and a sample of login accounts. It writes the CSV files
/// directly in streamed fashion, so it is fast; hashing the passwords is the slow part.
/// </summary>
public static class DataSeeder
{
    public const string AdminPassword = "Admin@123";
    public const string FacultyPassword = "Faculty@123";

    private static readonly string[] LastNames =
        ["Nguyen", "Tran", "Le", "Pham", "Hoang", "Vu", "Vo", "Dang", "Bui", "Do", "Ho", "Ngo", "Duong", "Ly", "Dinh"];
    private static readonly string[] MiddleNames =
        ["Van", "Thi", "Ngoc", "Minh", "Gia", "Anh", "Duc", "Quoc", "Huu", "Kim", "Bao", "Thanh", "Tuan", "Hoang"];
    private static readonly string[] FirstNames =
    [
        "An", "Anh", "Bao", "Binh", "Cam", "Chi", "Dung", "Duy", "Giang", "Hieu", "Hung", "Huy", "Khanh", "Khoa",
        "Lam", "Lan", "Linh", "Mai", "Minh", "Nam", "Ngan", "Phuc", "Quan", "Son", "Tam", "Thao", "Trung", "Tu",
        "Viet", "Yen"
    ];
    private static readonly string[] Topics =
    [
        "Programming", "Databases", "Networking", "Web Design", "Data Structures", "Algorithms",
        "Software Testing", "Cloud Computing", "Security", "Project Management"
    ];
    private static readonly string[] Levels =
    [
        "Fundamentals of", "Intermediate", "Advanced", "Applied", "Professional", "Specialist",
        "Principles of", "Topics in", "Practical", "Studies in"
    ];
    private static readonly int[] CreditCycle = [4, 5, 3];

    /// <summary>Creates the data files when students.csv is missing or empty. Returns true when data was written.</summary>
    public static bool SeedIfEmpty(CsvOptions options, IPasswordHasher hasher, int studentCount = 100_000,
                                   int studentAccounts = 1000, Action<string>? log = null)
    {
        var studentsPath = options.PathFor("students.csv");
        if (File.Exists(studentsPath) && new FileInfo(studentsPath).Length > 100) return false;

        log ??= _ => { };
        var inv = CultureInfo.InvariantCulture;
        var random = new Random(2026);
        var programmes = Programmes.All;

        // ---- departments and faculty: one department per programme, twelve lecturers each ----------
        log("Writing departments.csv and faculty.csv ...");
        var departments = new List<string>();
        var faculty = new List<string>();
        var usedEmails = new HashSet<string>();
        for (var p = 0; p < programmes.Count; p++)
        {
            departments.Add(CsvParser.FormatLine([$"D{p + 1:D2}", $"Department of {programmes[p]}"]));
            for (var k = 0; k < 12; k++)
            {
                var staffNumber = p * 12 + k + 1;
                var (name, email) = staffNumber == 1
                    ? ("Tran Van Nhuom", "nhuom.tv@sims.edu.vn")
                    : RandomPerson(random, usedEmails, "sims.edu.vn");
                usedEmails.Add(email);
                faculty.Add(CsvParser.FormatLine([$"F{staffNumber:D3}", name, email, $"D{p + 1:D2}"]));
            }
        }
        CsvFile.WriteAtomic(options.PathFor("departments.csv"), CsvDepartmentRepository.Header, departments);
        CsvFile.WriteAtomic(options.PathFor("faculty.csv"), CsvFacultyRepository.Header, faculty);

        // ---- courses: 100 per programme (SE101-SE200, CS101-CS200 ...) ------------------------------
        log("Writing courses.csv ...");
        var courses = new List<string>();
        for (var p = 0; p < programmes.Count; p++)
        {
            for (var n = 101; n <= 200; n++)
            {
                var title = n == 101 && p == 0
                    ? "Applied Programming and Design Principles"
                    : $"{Levels[(n - 101) / 10]} {Topics[(n - 101) % 10]}";
                var credits = n == 101 ? 5 : CreditCycle[(n - 102) % 3];
                var staffId = $"F{p * 12 + (n - 101) % 12 + 1:D3}";
                courses.Add(CsvParser.FormatLine([$"{Programmes.CodePrefix(programmes[p])}{n}", title, programmes[p],
                                                  credits.ToString(inv), staffId]));
            }
        }
        CsvFile.WriteAtomic(options.PathFor("courses.csv"), CsvCourseRepository.Header, courses);

        // ---- students and enrolments (streamed straight to disk) ------------------------------------
        log($"Writing students.csv ({studentCount:N0} rows) and enrollments.csv ...");
        var enrolmentNumber = 0;
        using (var students = new StreamWriter(studentsPath, false, CsvFile.Utf8NoBom, 1 << 16) { NewLine = "\n" })
        using (var enrolments = new StreamWriter(options.PathFor("enrollments.csv"), false, CsvFile.Utf8NoBom, 1 << 16) { NewLine = "\n" })
        {
            students.WriteLine(CsvStudentRepository.Header);
            enrolments.WriteLine(CsvEnrollmentRepository.Header);
            var firstDay = new DateOnly(2025, 9, 1);

            for (var i = 1; i <= studentCount; i++)
            {
                var id = $"BC{i:D5}";
                var email = $"bc{i:D5}@student.sims.edu.vn";

                if (i == 522)                                       // the author of the report
                {
                    students.WriteLine(CsvParser.FormatLine([id, "Nguyen Ngoc Trung Hieu", "2005-09-17",
                                                             Programmes.SoftwareEngineering, email, "Active"]));
                    foreach (var (code, grade, date) in new[]
                    {
                        ("SE101", "8.5", "2025-10-06"), ("SE102", "7.0", "2025-10-06"),
                        ("SE105", "9.0", "2025-10-07"), ("SE110", "", "2026-11-02")
                    })
                    {
                        enrolmentNumber++;
                        enrolments.WriteLine(CsvParser.FormatLine([$"E{enrolmentNumber:D7}", id, code, date, grade]));
                    }
                    continue;
                }

                var programmeIndex = random.Next(programmes.Count);
                var (fullName, _) = RandomPerson(random, null, "x");
                var birth = new DateOnly(random.Next(2000, 2008), random.Next(1, 13), random.Next(1, 29));
                var status = random.Next(100) < 7 ? StudentStatus.Suspended : StudentStatus.Active;
                students.WriteLine(CsvParser.FormatLine([id, fullName, birth.ToString("yyyy-MM-dd", inv),
                                                         programmes[programmeIndex], email, status.ToString()]));

                // two to four courses of the student's own programme
                var wanted = random.Next(2, 5);
                var chosen = new List<int>(wanted);
                while (chosen.Count < wanted)
                {
                    var n = random.Next(101, 201);
                    if (!chosen.Contains(n)) chosen.Add(n);
                }
                foreach (var n in chosen)
                {
                    enrolmentNumber++;
                    var date = firstDay.AddDays(random.Next(0, 466));
                    var grade = random.Next(100) < 70
                        ? Math.Round(3.0 + random.NextDouble() * 7.0, 1).ToString("0.0", inv)
                        : "";
                    enrolments.WriteLine(CsvParser.FormatLine([
                        $"E{enrolmentNumber:D7}", id, $"{Programmes.CodePrefix(programmes[programmeIndex])}{n}",
                        date.ToString("yyyy-MM-dd", inv), grade]));
                }
            }
        }

        // ---- users: administrator, one lecturer and a sample of student accounts --------------------
        var accounts = Math.Min(studentAccounts, studentCount);
        log($"Writing users.csv ({accounts + 2:N0} accounts; hashing passwords, this takes a little while) ...");
        var hashes = new string[accounts];
        Parallel.For(0, accounts, i => hashes[i] = hasher.Hash(StudentService.DefaultPassword));
        var users = new List<string>
        {
            CsvParser.FormatLine(["U0001", "admin", hasher.Hash(AdminPassword), "Administrator", "", ""]),
            CsvParser.FormatLine(["U0002", "nhuom.tv", hasher.Hash(FacultyPassword), "Faculty", "", "F001"])
        };
        for (var i = 1; i <= accounts; i++)
        {
            var id = $"BC{i:D5}";
            users.Add(CsvParser.FormatLine([$"U-{id}", id.ToLowerInvariant(), hashes[i - 1], "Student", id, ""]));
        }
        CsvFile.WriteAtomic(options.PathFor("users.csv"), CsvUserRepository.Header, users);

        log("Seeding finished.");
        return true;
    }

    private static (string Name, string Email) RandomPerson(Random random, HashSet<string>? usedEmails, string domain)
    {
        for (var attempt = 0; ; attempt++)
        {
            var last = LastNames[random.Next(LastNames.Length)];
            var middle = MiddleNames[random.Next(MiddleNames.Length)];
            var first = FirstNames[random.Next(FirstNames.Length)];
            var email = $"{first}.{last[0]}{middle[0]}{(attempt == 0 ? "" : attempt.ToString())}@{domain}".ToLowerInvariant();
            if (usedEmails is null || !usedEmails.Contains(email)) return ($"{last} {middle} {first}", email);
        }
    }
}
