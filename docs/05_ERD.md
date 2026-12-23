# ERD (v2.0)

Nguồn: `src/BlueMoon.API/Data/AppDbContext.cs` và các migration. Sơ đồ chỉ ghi các cột chính.

```mermaid
erDiagram
  Apartments ||--o{ Households : "có"
  Households ||--o{ Residents : "gồm"
  Households |o--o{ Users : "tài khoản cư dân"
  Residents ||--o{ ResidenceHistories : "biến động"
  Apartments ||--o{ Vehicles : "gửi"
  Residents |o--o{ Vehicles : "chủ xe"

  FeeCategories ||--o{ FeePrices : "đơn giá theo thời gian"
  FeeCategories ||--o{ FeeCharges : "loại phí"
  FeeCollections ||--o{ FeeCharges : "thuộc đợt"
  Apartments ||--o{ FeeCharges : "phải nộp"
  Apartments ||--o{ Payments : "nộp"
  Residents |o--o{ Payments : "người nộp"
  Users ||--o{ Payments : "người thu"
  Payments ||--|{ PaymentDetails : "gồm"
  FeeCharges ||--o{ PaymentDetails : "được trả bởi"
  FeeCollections ||--o{ FeeNotices : "phát hành"
  Apartments ||--o{ FeeNotices : "nhận"

  FeeCategories ||--o{ DonationCampaigns : "quỹ"
  DonationCampaigns ||--o{ Donations : "nhận"
  Apartments ||--o{ Donations : "đóng góp"
  Users ||--o{ Donations : "người thu"
  Users ||--o{ Notifications : "nhận"

  Apartments {
    int Id PK
    text ApartmentCode UK
    text Building
    int Floor
    numeric Area
    text Status
  }
  Households {
    int Id PK
    text HouseholdCode UK
    int ApartmentId FK
    bool IsActive
  }
  Residents {
    int Id PK
    int HouseholdId FK
    text FullName
    text IdentityNumber UK
    bool IsHouseholdHead
    text Status
    text SearchName "tên không dấu"
  }
  ResidenceHistories {
    int Id PK
    int ResidentId FK
    text HistoryType
    timestamptz StartDate
    timestamptz EndDate
  }
  Users {
    int Id PK
    text Username UK
    text Email UK
    text PasswordHash
    text Role "Admin, User, Resident"
    int HouseholdId FK
    bool MustChangePassword
  }
  Vehicles {
    int Id PK
    int ApartmentId FK
    int ResidentId FK
    text VehicleType "Motorbike, Car"
    text LicensePlate
    timestamptz StartDate
    timestamptz EndDate
  }
  FeeCategories {
    int Id PK
    text Code UK
    text Name
    text CalculationMethod
    bool IsMandatory
    bool IsActive
  }
  FeePrices {
    int Id PK
    int FeeCategoryId FK
    numeric UnitPrice
    timestamptz EffectiveFrom
    int CreatedByUserId FK
  }
  FeeCollections {
    int Id PK
    int Month
    int Year
    text Status "Open, Closed, Cancelled"
    timestamptz DueDate
  }
  FeeCharges {
    int Id PK
    int FeeCollectionId FK
    int ApartmentId FK
    int FeeCategoryId FK
    numeric Quantity
    numeric UnitPrice "chép tại lúc lập"
    numeric Amount
    numeric PaidAmount
    text Status
  }
  Payments {
    int Id PK
    text ReceiptNumber UK
    int ApartmentId FK
    int ResidentId FK
    int ReceivedByUserId FK
    numeric TotalAmount
    timestamptz PaymentDate
  }
  PaymentDetails {
    int Id PK
    int PaymentId FK
    int FeeChargeId FK
    numeric Amount
  }
  FeeNotices {
    int Id PK
    int FeeCollectionId FK
    int ApartmentId FK
    text Type "Notice, Reminder"
    numeric OutstandingAmount
  }
  DonationCampaigns {
    int Id PK
    int FeeCategoryId FK
    text Name
    text Purpose
    timestamptz StartDate
    timestamptz EndDate
    bool IsClosed
  }
  Donations {
    int Id PK
    int CampaignId FK
    int ApartmentId FK
    int ReceivedByUserId FK
    numeric Amount
    timestamptz DonatedOn
  }
  Notifications {
    int Id PK
    int RecipientUserId FK
    text Type
    text Title
    timestamptz ReadAt
  }
```

## Ràng buộc do database giữ

| Ràng buộc | Mục đích |
|---|---|
| Unique (`FeeCollectionId`, `ApartmentId`, `FeeCategoryId`) trên `FeeCharges` | Một căn không bị lập hai lần cùng khoản trong một đợt |
| Unique (`Month`, `Year`) trên `FeeCollections` | Mỗi tháng một đợt thu |
| Unique `Households.ApartmentId` khi `IsActive` | Mỗi căn một hộ đang ở |
| Unique `Residents.HouseholdId` khi `IsHouseholdHead` | Mỗi hộ một chủ hộ |
| `CK_FeeCharges_PaidAmount`: 0 ≤ `PaidAmount` ≤ `Amount` | Không thu vượt số phải thu |
| Unique `LicensePlate` khi `EndDate` trống | Một xe chỉ có một đăng ký đang gửi |
| `CK_Vehicles_Dates`, `CK_DonationCampaigns_Dates` | Ngày kết thúc không trước ngày bắt đầu |
| `CK_FeePrices_UnitPrice`, `CK_Donations_Amount` | Đơn giá không âm, đóng góp lớn hơn 0 |

## Quyết định thiết kế

- **Đơn giá là bảng riêng.** Đổi giá là thêm dòng mới, nên còn lịch sử và hẹn được giá cho kỳ sau. `FeeCharges.UnitPrice` chép lại giá lúc lập để khoản cũ không đổi theo.
- **Đóng góp tách khỏi công nợ.** Khoản tự nguyện không bao giờ thành nợ quá hạn.
- **`Amount` và `PaidAmount` được lưu sẵn** để lọc và cộng công nợ nhanh. Chỉ `FeeCharge` được phép tính lại, trong lúc dòng đang bị khóa.
