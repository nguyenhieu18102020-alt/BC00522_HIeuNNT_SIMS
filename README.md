# SIMS — Student Information Management System

Dự án dựng lại từ báo cáo *Assignment Final – Unit 20: Applied Programming and Design Principles*
(BC00522 – Nguyen Ngoc Trung Hieu). ASP.NET Core 8 MVC, kiến trúc Clean Architecture 5 project,
dữ liệu lưu trong các file CSV. **Không cần cài thêm package NuGet nào** (kể cả phần test).

## 1. Yêu cầu

- .NET SDK 8.0 trở lên (`dotnet --version`) — tải tại https://dotnet.microsoft.com/download
- Windows, macOS hoặc Linux. Không cần database.

## 2. Chạy web

```bash
cd SIMS
dotnet run -c Release --project src/SIMS.Web
```

Mở trình duyệt tại **http://localhost:5080**.

**Lần chạy đầu tiên** chương trình tự sinh dữ liệu vào `src/SIMS.Web/App_Data/`:
5 phòng ban, 60 giảng viên, 500 môn (SE101–SE200, CS…, IS…, BU…, GD…), **100.000 sinh viên**,
khoảng **300.000 lượt đăng ký môn** và 1.002 tài khoản đăng nhập. Bước băm mật khẩu (PBKDF2, 100.000 vòng)
mất khoảng 20–60 giây tuỳ CPU; các lần sau khởi động ngay. Muốn sinh lại: tắt web, xoá thư mục `App_Data`, chạy lại.
Muốn dữ liệu nhỏ hơn: sửa `Sims:SeedStudents` trong `src/SIMS.Web/appsettings.json`.

### Tài khoản đăng nhập

| Vai trò | Username | Mật khẩu | Trang đầu |
|---|---|---|---|
| Administrator | `admin` | `Admin@123` | Dashboard |
| Faculty (giảng viên SE101) | `nhuom.tv` | `Faculty@123` | My classes |
| Student (sinh viên BC00522) | `bc00522` | `Student@123` | Profile & results |

Sinh viên BC00001–BC01000 đều có tài khoản `bcNNNNN` / `Student@123`.
Sinh viên đăng ký mới (Students → Register student) cũng được tạo tài khoản `bcNNNNNN` / `Student@123`.

## 3. Cách ra lại các màn hình trong báo cáo

| Màn hình trong báo cáo | Cách làm |
|---|---|
| Đăng nhập, 3 vai trò | `/Account/Login`, dùng bảng tài khoản ở trên |
| Dashboard (4 số liệu, sinh viên theo chương trình, Recent activity) | Đăng nhập `admin` |
| Danh sách sinh viên, tìm kiếm, phân trang 20 dòng/trang | Admin → **Students**, gõ `Hieu` hoặc `BC00522` |
| Đăng ký sinh viên + thông báo lỗi trùng ID / ngày sinh tương lai / tên rỗng | Students → **Register student** (thử `BC00522` để thấy lỗi trùng) |
| Đăng ký thành công + dòng "Login: bc… / Student@123" | Đăng ký ID mới, ví dụ `BC100001` |
| Hồ sơ sinh viên + bảng điểm + GPA | Students → bấm `BC00522` (SE101 8.5, SE102 7.0, SE105 9.0, SE110 đang học, GPA 8.19) |
| Courses theo tab chương trình, thêm/sửa/xoá | Admin → **Courses** → **Add course** (ví dụ `SE201`) |
| Assign to course, thông báo thành công và lỗi khác chương trình / đã đăng ký | Admin → **Assign to course**, nhập `BC100001` + `SE201`; thử môn `GD101` để thấy lỗi |
| Reports: lọc chương trình/môn, sắp xếp, Export CSV | Admin hoặc Faculty → **Reports** |
| Data (CSV): import có báo lỗi từng dòng | Admin → **Data (CSV)** → chọn `sample-data/students_import_2026.csv` → *Upload and import* (kết quả: 4 imported, 8 rejected) |
| Data (CSV): bảng *Measured times* và bộ nhớ | Data (CSV) → **Run measurements** (nên chạy bản `-c Release`) |
| Faculty: lớp học, nhập điểm, tải class list | Đăng nhập `nhuom.tv` → **My classes** → `SE101` |
| Student: kết quả, đăng ký môn, tải transcript | Đăng nhập `bc00522` |
| Trang 403 Access denied | Đăng nhập `bc00522` rồi mở `/Students` |

Con số thời gian và dung lượng bộ nhớ trong bảng *Measured times* phụ thuộc máy bạn nên sẽ khác báo cáo.
Số sinh viên/đăng ký sau khi sinh dữ liệu cũng xấp xỉ (100.000 sinh viên, ~300.000 đăng ký), không trùng từng con số.

## 4. Chạy test (30 test: 16 unit + 14 integration)

```bash
dotnet run -c Release --project tests/SIMS.Tests
```

Bộ test dùng runner `MiniTest` tự viết trong `tests/SIMS.Tests/Framework` (như báo cáo mô tả), nên không cần xUnit/Moq.
Kết quả in ra dạng `Passed TC07 AuthServiceTests.CorrectCredentials_ForEachRole_SignIn [… ms]` và dòng tổng kết
`Passed! - Failed: 0, Passed: 30, …`. Test TC12 in thêm thời gian dựng index và 1.000 lần tra cứu trên 100.000 dòng.

### Kiểm tra phân quyền theo vai trò (TC09)

Khi web đang chạy, mở terminal thứ hai:

```bash
python scripts/check_access.py http://localhost:5080
```

Script đăng nhập lần lượt 3 vai trò, gọi 6 khu vực và in `21/21 answers were correct`.

## 5. Cấu trúc thư mục

```
SIMS/
├── SIMS.sln
├── src/
│   ├── SIMS.Domain/          Entities (Student, Course, Enrollment, User…), interfaces, DomainException
│   ├── SIMS.Application/     Services, Strategies (GPA), Factories, Observers, ReportBuilder,
│   │                         DataExchange (import/export), Common (Programmes, PagedResult)
│   ├── SIMS.Infrastructure/  Csv (parser, file, lock), Repositories (CSV + Decorator cache),
│   │                         Security (PBKDF2), Logging (audit + observers), Seeding, DataExchange
│   └── SIMS.Web/             Controllers, Views (Razor), wwwroot (css/js), Program.cs (composition root)
├── tests/SIMS.Tests/         Framework (MiniTest), Fakes, Unit, Integration
├── sample-data/              students_import_2026.csv (12 dòng: 4 hợp lệ, 8 lỗi)
└── scripts/                  check_access.py
```

Design pattern có trong code: Factory Method (`UserFactory`), Builder (`ReportBuilder`), Singleton (`FileAuditLogger`
qua DI, `CsvFileLock`), Decorator (`CachingStudentRepository`), Facade (`EnrollmentFacade`), Strategy (`IGpaStrategy`),
Observer (`IEnrollmentObserver`: audit + email ghi ra `outbox.csv`).

## 6. Khác biệt so với báo cáo

- Bảng thống kê dashboard đếm sinh viên theo chương trình **một lượt** qua file (báo cáo ghi nhận bản gốc quét 5 lần — mục tự đánh giá).
- Chưa có: load test k6, đo code coverage, test controller bằng WebApplicationFactory (báo cáo cũng nêu là hạn chế).
- Email chỉ ghi ra `App_Data/outbox.csv`; không có SMTP.
