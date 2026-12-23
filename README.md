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

## 2. Cài đặt và chạy

Hướng dẫn này dành cho người chạy dự án lần đầu. Các lệnh dùng được trong PowerShell.

### Bước 1 – Cài phần mềm

| Phần mềm | Phiên bản | Kiểm tra |
|---|---|---|
| [Git](https://git-scm.com/downloads) | bất kỳ | `git --version` |
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | 10 | `dotnet --version` |
| [Node.js](https://nodejs.org/) | 24 | `node -v` |
| [PostgreSQL](https://www.postgresql.org/download/) | 18 | dịch vụ đang chạy ở cổng 5432 |

Khi cài PostgreSQL, hãy nhớ mật khẩu đặt cho tài khoản `postgres`. Sau đó cài công cụ tạo database:

```bash
dotnet tool install --global dotnet-ef --version "10.*"
```

### Bước 2 – Tải mã nguồn

```bash
git clone https://github.com/godfrey8306-blip/BlueMoonApartmentManagement_SE01.git
cd BlueMoonApartmentManagement_SE01
```

Các lệnh ở bước 3 và 4 đều chạy tại thư mục này.

### Bước 3 – Khai báo mật khẩu database

Thay `MAT_KHAU` bằng mật khẩu PostgreSQL ở bước 1. `Jwt:Secret` là khóa ký phiên đăng nhập, dùng luôn chuỗi bên dưới hoặc thay bằng chuỗi khác từ 32 ký tự.

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=bluemoon_db;Username=postgres;Password=MAT_KHAU" --project src/BlueMoon.API
dotnet user-secrets set "Jwt:Secret" "thay-bang-chuoi-bi-mat-dai-it-nhat-32-ky-tu" --project src/BlueMoon.API
```

Hai giá trị này chỉ lưu trên máy, không nằm trong repo.

### Bước 4 – Tạo database và dữ liệu mẫu

Chạy lần lượt:

```bash
dotnet build BlueMoon.slnx
dotnet ef database update --project src/BlueMoon.API
dotnet run --project src/BlueMoon.API -- --seed --exit
```

Lệnh thứ hai tự tạo database `bluemoon_db`, không cần tạo tay. Lệnh thứ ba nạp dữ liệu mẫu rồi tự thoát.

### Bước 5 – Chạy ứng dụng

Cần **hai cửa sổ dòng lệnh**, cùng mở tại thư mục gốc của repo và để chạy song song.

Cửa sổ 1, backend:

```bash
dotnet run --project src/BlueMoon.API --launch-profile http
```

Chờ tới khi hiện `Now listening on: http://localhost:5016`.

Cửa sổ 2, frontend:

```bash
cd frontend
npm ci
npm run dev
```

Mở **<http://localhost:5173>** và đăng nhập bằng tài khoản ở mục 3. Dừng ứng dụng bằng `Ctrl+C` ở mỗi cửa sổ. Những lần sau chỉ cần làm lại bước 5, bỏ qua `npm ci`.

### Lỗi thường gặp

| Hiện tượng | Cách xử lý |
|---|---|
| `dotnet ef` không được nhận ra | Đóng và mở lại cửa sổ dòng lệnh sau khi cài `dotnet-ef` |
| `password authentication failed for user "postgres"` | Sai mật khẩu: chạy lại lệnh đầu tiên ở bước 3 |
| `Failed to connect to 127.0.0.1:5432` | PostgreSQL chưa chạy, hoặc dùng cổng khác: mở dịch vụ, hoặc sửa `Port` ở bước 3 |
| `Jwt:Secret must be at least 32 characters long` | Chưa chạy lệnh thứ hai ở bước 3, hoặc chuỗi quá ngắn |
| `address already in use` ở cổng 5016 | Một backend khác đang chạy: tắt nó rồi chạy lại |
| PowerShell báo `npm.ps1 cannot be loaded` | Dùng `npm.cmd ci` và `npm.cmd run dev` |
| Trang web mở được nhưng không đăng nhập hay tải dữ liệu được | Kiểm tra cửa sổ backend còn chạy ở cổng 5016 |

## 3. Dùng thử

### Tài khoản mẫu

| Vai trò | Tên đăng nhập | Mật khẩu |
|---|---|---|
| Ban quản trị | `admin` | `Admin@123` |
| Kế toán | `ketoan` | `Ketoan@123` |
| Cư dân, nợ quá hạn | `hk-a0101` | `Cudan@123` |
| Cư dân, đóng đủ các kỳ đã qua | `hk-a0102` | `Cudan@123` |
| Cư dân, mới đóng một phần | `hk-a0103` | `Cudan@123` |

Tài khoản cư dân phải đổi mật khẩu ở lần đăng nhập đầu.

### Các chức năng nên thử

| Đăng nhập | Vào menu | Thử |
|---|---|---|
| `admin` | Căn hộ, Hộ gia đình, Nhân khẩu, Phương tiện | Xem, tìm kiếm, thêm và sửa |
| `admin` | Biến động cư trú | Ghi nhận chuyển đến, chuyển đi, tạm vắng |
| `ketoan` | Công nợ → **Nhập hóa đơn thu hộ** | Dán nội dung [hoa-don-dien-mau.csv](docs/demo/hoa-don-dien-mau.csv), chọn tiền điện của đợt thu tháng này |
| `ketoan` | Thanh toán → **Ghi nhận thanh toán** | Thu tiền cho căn `A-0103` |
| `ketoan` | Đóng góp tự nguyện | Ghi nhận một khoản đóng góp |
| `hk-a0101` | Cổng cư dân | Xem khoản phải đóng và thông báo nhắc nợ của hộ |

### Dữ liệu mẫu

48 căn hộ ở 2 tòa, khoảng 120 nhân khẩu, 4 đợt thu gần nhất tính theo ngày chạy lệnh. Hóa đơn điện, nước, internet của tháng hiện tại được để trống để thử chức năng nhập hóa đơn. Tiền điện, nước là số ngẫu nhiên.

Tạo lại dữ liệu mẫu từ đầu:

```bash
dotnet run --project src/BlueMoon.API -- --seed --reset --exit
```

**Lệnh này xóa toàn bộ dữ liệu nghiệp vụ** đang có trong database, chỉ giữ tài khoản nhân viên.

## 4. Kiểm thử

```bash
dotnet test BlueMoon.slnx
```

Bộ test tự tạo một database tạm `bluemoon_test_…` trên PostgreSQL và xóa nó khi xong, không đụng tới dữ liệu của ứng dụng. Mặc định dùng kết nối ở bước 3 của mục 2; muốn dùng máy chủ khác thì đặt biến môi trường `BLUEMOON_TEST_CONNECTION`.

## 5. Cấu trúc mã nguồn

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

Nên đọc theo luồng thu tiền, vì nó đi qua đủ các lớp:

1. [PaymentsPage.tsx](frontend/src/pages/PaymentsPage.tsx): màn hình ghi nhận thanh toán
2. [services.ts](frontend/src/lib/services.ts): nơi frontend gọi API
3. [PaymentsController.cs](src/BlueMoon.API/Controllers/PaymentsController.cs): nhận request, kiểm tra quyền
4. [PaymentService.cs](src/BlueMoon.API/Services/PaymentService.cs): nghiệp vụ, transaction và khóa dòng
5. [AppDbContext.cs](src/BlueMoon.API/Data/AppDbContext.cs): bảng, quan hệ và ràng buộc

Phần thu phí, phương tiện và đóng góp đã tách sang `Services/`. Phần cư dân, căn hộ, tài khoản và thống kê vẫn truy vấn database ngay trong controller.

## 6. Tài liệu

- [Yêu cầu và backlog](docs/01_REQUIREMENTS_AND_BACKLOG.md)
- [Truy vết yêu cầu → code → test](docs/03_USER_STORY_TRACEABILITY.md)
- [Thiết kế: UML](docs/04_DESIGN_UML.md) · [ERD](docs/05_ERD.md) · [Design pattern](docs/06_DESIGN_PATTERNS.md)
- [Kế hoạch test và test case](reports/TEST_PLAN_AND_CASES.md) · [Kết quả chạy](reports/evidence/test-results-v2.0.txt) · [Bug report](reports/BUG_REPORT.md) · [Regression checklist](reports/REGRESSION_CHECKLIST.md)

## 7. Nâng cấp database từ v1.0

Chỉ dành cho máy đã có database của bản v1.0. Cài mới thì bỏ qua mục này.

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

## 8. Thành viên

| MSSV | Họ tên |
|---|---|
| 20226114 | Nguyễn Lâm Tường Minh |
| 20226119 | Nguyễn Hải Phong |
| 202417247 | Lê Xuân Lương |
| 202417258 | Nguyễn Tuấn Nghĩa |

## 9. Nhánh Git

- `main`: bản ổn định
- `develop`: nhánh phát triển chung
- `feature/*`: nhánh cho từng chức năng
