# Design pattern trong BlueMoon

## 1. Strategy – cách tính phí

**Vấn đề.** Mỗi khoản thu tính một kiểu: cố định, theo m², theo người, theo xe. Ở v1.0 việc này nằm trong một khối `switch` của controller, thêm cách tính là phải sửa hàm lập phí.

**Cách làm.** [FeeCalculators.cs](../src/BlueMoon.API/Services/Fees/FeeCalculators.cs)

| Vai trò | Lớp |
|---|---|
| Strategy | `IFeeCalculator` |
| Concrete strategy | `FixedFeeCalculator`, `AreaFeeCalculator`, `ResidentFeeCalculator`, `MotorbikeFeeCalculator`, `CarFeeCalculator` |
| Chọn strategy | `FeeCalculatorSelector` |
| Context | `FeeChargeService` |

**Được gì.** Thêm cách tính cần: một lớp mới, một dòng đăng ký trong `Program.cs`, tên cách tính trong `CalculationMethods` và nhãn ở frontend. `FeeChargeService` không đổi, trừ khi cách tính cần số liệu chưa có trong `BillingContext`.

**Giới hạn.** Thu hộ (`ProviderBill`) và tự nguyện (`Voluntary`) không có strategy vì số tiền không tính được từ đơn giá.

## 2. Observer – thông báo khi có sự kiện

**Vấn đề.** Thu tiền xong phải báo cho cư dân và cho nhân viên khác. Nếu viết thẳng trong hàm thu tiền thì mỗi loại thông báo mới lại làm hàm đó dài thêm.

**Cách làm.** [DomainEvents.cs](../src/BlueMoon.API/Services/Events/DomainEvents.cs), [NotificationHandlers.cs](../src/BlueMoon.API/Services/Events/NotificationHandlers.cs)

| Sự kiện | Nơi phát | Observer |
|---|---|---|
| `PaymentRecorded` | `PaymentService` | `PaymentReceiptForResident`, `PaymentAlertForStaff` |
| `ChargesGenerated` | `FeeChargeService` | `ChargesGeneratedAlert` |
| `FeePriceChanged` | `FeeCategoryService` | `FeePriceChangedAlert` |
| `DonationReceived` | `DonationService` | `DonationThanksForResident` |

Observer được đăng ký qua DI trong `Program.cs`, `DomainEventPublisher` gọi lần lượt.

**Được gì.** Observer chạy trước khi lưu và trong cùng transaction, nên không có chuyện báo "đã nhận tiền" khi phiếu thu bị hủy.

**Giới hạn.** Vì chạy đồng bộ, observer lỗi thì nghiệp vụ cũng bị hủy. Chấp nhận được khi observer chỉ ghi database; nếu gửi email thì cần hàng đợi. Một số thông báo khác, như đóng đợt thu hoặc nhắc nợ, vẫn gọi trực tiếp `NotificationService`.

## 3. Singleton – qua DI container

`PasswordHasher`, `JwtTokenService`, các `IFeeCalculator` và `FeeCalculatorSelector` được đăng ký bằng `AddSingleton` trong [Program.cs](../src/BlueMoon.API/Program.cs). Chúng không giữ trạng thái theo request nên dùng chung một đối tượng.

Nhóm không viết `static Instance` vì làm vậy khó thay thế khi test. Các service nghiệp vụ dùng `AddScoped` do phụ thuộc `AppDbContext`, vốn sống theo từng request.

## 4. MVC – phía API

| Thành phần | Ở đâu |
|---|---|
| Model | `Models/`, `Services/` |
| View | JSON theo `DTOs/`; React hiển thị |
| Controller | `Controllers/`: nhận request, kiểm tra quyền, gọi service |

**Giới hạn.** Chỉ phần thu phí, phương tiện và đóng góp theo đúng cách chia này. Controller căn hộ, hộ, nhân khẩu, tài khoản và thống kê còn chứa truy vấn và nghiệp vụ.
