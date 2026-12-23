# BlueMoon – Quản lý thu phí chung cư

Bài tập lớn học phần **IT3180 – Nhập môn Công nghệ phần mềm**, nhóm **SE_01**.

Ứng dụng web giúp Ban quản trị và Kế toán quản lý căn hộ, hộ gia đình, nhân khẩu, phương tiện, các khoản thu, công nợ và quyên góp. Cư dân có cổng riêng để xem phí và biên nhận của hộ mình.

## 1. Công nghệ

| Thành phần | Công nghệ |
|---|---|
| Backend | ASP.NET Core Web API (.NET 10), Entity Framework Core 10, JWT |
| Frontend | React 19, TypeScript, Vite |
| Cơ sở dữ liệu | PostgreSQL (đã chạy với bản 18), dùng extension `pg_trgm` có sẵn |
| Kiểm thử | xUnit, gọi API thật trên PostgreSQL |

## 2. Chạy từ mã nguồn

### Cần cài trước

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- [Node.js 24](https://nodejs.org/)
- [PostgreSQL](https://www.postgresql.org/download/)
- Công cụ migration: `dotnet tool install --global dotnet-ef --version "10.*"`

### Bước 1 – Cấu hình

Chạy ở thư mục gốc của repo. Thay `MAT_KHAU` bằng mật khẩu PostgreSQL; `Jwt:Secret` là chuỗi bất kỳ từ 32 ký tự. Hai giá trị này lưu trong user-secrets trên máy, không nằm trong repo.

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=bluemoon_db;Username=postgres;Password=MAT_KHAU" --project src/BlueMoon.API
dotnet user-secrets set "Jwt:Secret" "thay-bang-chuoi-bi-mat-dai-it-nhat-32-ky-tu" --project src/BlueMoon.API
```

### Bước 2 – Tạo cơ sở dữ liệu và dữ liệu mẫu

```bash
dotnet build BlueMoon.slnx
dotnet ef database update --project src/BlueMoon.API
dotnet run --project src/BlueMoon.API -- --seed --exit
```

Phải build trước thì `dotnet ef` mới chạy được trên bản clone mới. Lệnh thứ hai tự tạo database nếu chưa có, lệnh thứ ba nạp dữ liệu mẫu rồi thoát.

### Bước 3 – Chạy

Mở hai cửa sổ dòng lệnh:

```bash
dotnet run --project src/BlueMoon.API --launch-profile http
```

```bash
cd frontend
npm ci
npm run dev
```

Mở <http://localhost:5173>. API chạy ở <http://localhost:5016>.

### Tài khoản mẫu

| Vai trò | Tên đăng nhập | Mật khẩu |
|---|---|---|
| Ban quản trị | `admin` | `Admin@123` |
| Kế toán | `ketoan` | `Ketoan@123` |
| Cư dân, nợ quá hạn | `hk-a0101` | `Cudan@123` |
| Cư dân, đóng đủ các kỳ đã qua | `hk-a0102` | `Cudan@123` |
| Cư dân, mới đóng một phần | `hk-a0103` | `Cudan@123` |

Tài khoản cư dân phải đổi mật khẩu ở lần đăng nhập đầu.

### Dữ liệu mẫu

48 căn hộ ở 2 tòa, khoảng 120 nhân khẩu, 4 đợt thu gần nhất tính theo ngày chạy lệnh. Đợt thu của tháng hiện tại chưa có hóa đơn điện, nước, internet. Để thử chức năng nhập hóa đơn, mở **Công nợ → Nhập hóa đơn thu hộ** và dán nội dung file [hoa-don-dien-mau.csv](docs/demo/hoa-don-dien-mau.csv).

Tạo lại dữ liệu mẫu từ đầu, ví dụ ngay trước buổi demo:

```bash
dotnet run --project src/BlueMoon.API -- --seed --reset --exit
```

**Lệnh này xóa toàn bộ dữ liệu nghiệp vụ** đang có trong database, chỉ giữ tài khoản nhân viên.

## 3. Nâng cấp từ v1.0

Sao lưu trước khi chạy migration:

```bash
pg_dump -h localhost -U postgres -Fc -f bluemoon_db.backup bluemoon_db
dotnet build BlueMoon.slnx
dotnet ef database update --project src/BlueMoon.API
```

- Đơn giá cũ được chép sang bảng lịch sử giá, áp dụng từ 01/01/2000. Khoản thu cũ nhận mã `KT0001`, `KT0002`…
- Migration dừng lại nếu database đang có khoản bị thu vượt số phải thu (hậu quả của [BUG-01](reports/BUG_REPORT.md)). Tìm các khoản đó bằng câu lệnh dưới rồi đối chiếu với phiếu thu:

```sql
SELECT * FROM "FeeCharges" WHERE "PaidAmount" > "Amount" OR "PaidAmount" < 0;
```

- Migration cũng dừng nếu có hai đợt thu cùng tháng, hai hộ đang ở cùng một căn hoặc hai chủ hộ trong một hộ ([BUG-04](reports/BUG_REPORT.md)). Cần xử lý dữ liệu trùng trước rồi chạy lại.

Khôi phục bản sao lưu: `pg_restore -h localhost -U postgres --clean -d bluemoon_db bluemoon_db.backup`.

## 4. Kiểm thử

```bash
dotnet test BlueMoon.slnx
```

Bộ test tự tạo một database tạm `bluemoon_test_…` trên PostgreSQL và xóa nó khi xong, không đụng tới dữ liệu của ứng dụng. Mặc định dùng kết nối ở Bước 1; muốn dùng máy chủ khác thì đặt biến môi trường `BLUEMOON_TEST_CONNECTION`.

## 5. Cấu trúc repo

```text
src/BlueMoon.API/      Backend
  Controllers/         Nhận request, kiểm tra quyền, trả response
  Services/            Nghiệp vụ thu phí, phương tiện, đóng góp
    Fees/              Các cách tính phí (Strategy)
    Events/            Sự kiện và thông báo (Observer)
  Models/, Data/       Entity, DbContext, dữ liệu mẫu
  Migrations/          Lịch sử thay đổi database
frontend/src/          Giao diện: pages, components, hooks, lib
tests/                 Test tích hợp
docs/                  Yêu cầu và thiết kế
reports/               Kế hoạch test, test case, kết quả, bug
```

## 6. Tài liệu

- [Yêu cầu và backlog](docs/01_REQUIREMENTS_AND_BACKLOG.md)
- [Truy vết yêu cầu → code → test](docs/03_USER_STORY_TRACEABILITY.md)
- [Thiết kế: UML](docs/04_DESIGN_UML.md) · [ERD](docs/05_ERD.md) · [Design pattern](docs/06_DESIGN_PATTERNS.md)
- [Kế hoạch test và test case](reports/TEST_PLAN_AND_CASES.md) · [Kết quả chạy](reports/evidence/test-results-v2.0.txt) · [Bug report](reports/BUG_REPORT.md) · [Regression checklist](reports/REGRESSION_CHECKLIST.md)

## 7. Thành viên

| MSSV | Họ tên |
|---|---|
| 20226114 | Nguyễn Lâm Tường Minh |
| 20226119 | Nguyễn Hải Phong |
| 202417247 | Lê Xuân Lương |
| 202417258 | Nguyễn Tuấn Nghĩa |

## 8. Nhánh Git

- `main`: bản ổn định
- `develop`: nhánh phát triển chung
- `feature/*`: nhánh cho từng chức năng
