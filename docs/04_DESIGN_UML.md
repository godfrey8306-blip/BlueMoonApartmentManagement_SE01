# Thiết kế hệ thống – UML (v2.0)

Các sơ đồ vẽ theo code hiện tại, viết bằng Mermaid nên xem được trực tiếp trên GitHub.

## 1. Use case

Mermaid không có ký hiệu use case riêng nên hình bầu dục là use case, hình chữ nhật là tác nhân.

```mermaid
flowchart LR
  Admin[Ban quản trị]
  Acc[Kế toán]
  Res[Cư dân]

  subgraph BlueMoon
    UC0([Đăng nhập, đổi mật khẩu, hồ sơ])
    UC1([Quản lý căn hộ, hộ, nhân khẩu])
    UC2([Ghi biến động cư trú])
    UC3([Đăng ký phương tiện])
    UC4([Quản lý tài khoản, phân quyền])
    UC5([Mở đợt quyên góp])
    UC6([Quản lý khoản thu và đơn giá])
    UC7([Quản lý đợt thu, giấy báo])
    UC8([Lập danh sách phải thu])
    UC9([Nhập hóa đơn thu hộ])
    UC10([Thu tiền])
    UC11([Theo dõi công nợ, nhắc nợ])
    UC12([Ghi nhận đóng góp])
    UC13([Tra cứu, thống kê, báo cáo])
    UC14([Xem phí, biên nhận của hộ mình])
  end

  Admin --- UC0 & UC1 & UC2 & UC3 & UC4 & UC5
  Admin --- UC6 & UC7 & UC8 & UC9 & UC10 & UC11 & UC12 & UC13
  Acc --- UC0 & UC6 & UC7 & UC8 & UC9 & UC10 & UC11 & UC12 & UC13
  Res --- UC0 & UC14
```

Kế toán chỉ được xem căn hộ, hộ, nhân khẩu và phương tiện.

## 2. Activity – một kỳ thu phí

```mermaid
flowchart TD
  S((Bắt đầu)) --> A[Tạo đợt thu tháng, đặt hạn nộp]
  A --> B{Loại khoản thu?}
  B -->|Tính theo đơn giá| C[Xem trước danh sách phải thu]
  C --> D[Lập các khoản chưa có]
  B -->|Điện, nước, internet| E[Dán danh sách hóa đơn]
  E --> F{Có dòng lỗi?}
  F -->|Có| G[Sửa dòng lỗi]
  G --> E
  F -->|Không| D
  D --> H{Còn khoản thu khác?}
  H -->|Có| B
  H -->|Không| I[Phát hành giấy báo phí]
  I --> J[Thu tiền, cấp phiếu thu]
  J --> K{Đã thu đủ?}
  K -->|Chưa, quá hạn| L[Nhắc nợ]
  L --> J
  K -->|Rồi| M[Đóng đợt thu]
  M --> Z((Kết thúc))
```

## 3. Class – phần thu phí

```mermaid
classDiagram
  class FeeCategory {
    +string Code
    +string Name
    +string CalculationMethod
    +bool IsMandatory
    +bool IsActive
  }
  class FeePrice {
    +decimal UnitPrice
    +DateTime EffectiveFrom
  }
  class FeeCollection {
    +int Month
    +int Year
    +string Status
    +DateTime DueDate
  }
  class FeeCharge {
    +decimal Quantity
    +decimal UnitPrice
    +decimal Amount
    +decimal PaidAmount
    +string Status
    +Create()$ FeeCharge
    +ReceivePayment(amount)
    +ChangeQuantity(quantity)
  }
  class Payment {
    +string ReceiptNumber
    +decimal TotalAmount
  }
  class PaymentDetail {
    +decimal Amount
  }

  FeeCategory "1" *-- "1..*" FeePrice
  FeeCategory "1" --> "*" FeeCharge
  FeeCollection "1" --> "*" FeeCharge
  Payment "1" *-- "1..*" PaymentDetail
  FeeCharge "1" --> "*" PaymentDetail

  class FeeChargeService
  class PaymentService
  class FeeCategoryService
  class IFeeCalculator {
    <<interface>>
    +string Method
    +QuantityFor(BillingContext) decimal
  }
  class FeeCalculatorSelector {
    +For(FeeCategory) IFeeCalculator
  }
  class DomainEventPublisher {
    +PublishAsync(event)
  }
  class IDomainEventHandler~TEvent~ {
    <<interface>>
    +HandleAsync(event)
  }

  PaymentService ..> FeeChargeService : khóa khoản phải thu
  PaymentService ..> DomainEventPublisher
  FeeChargeService ..> FeeCategoryService : lấy đơn giá
  FeeChargeService ..> FeeCalculatorSelector
  FeeChargeService ..> DomainEventPublisher
  FeeCategoryService ..> DomainEventPublisher
  FeeCalculatorSelector o-- IFeeCalculator
  IFeeCalculator <|.. FixedFeeCalculator
  IFeeCalculator <|.. AreaFeeCalculator
  IFeeCalculator <|.. ResidentFeeCalculator
  IFeeCalculator <|.. MotorbikeFeeCalculator
  IFeeCalculator <|.. CarFeeCalculator
  DomainEventPublisher ..> IDomainEventHandler~TEvent~
```

## 4. Sequence – thu tiền

Khoản phải thu bị khóa trước khi kiểm tra số nợ. Người thu thứ hai phải chờ, sau đó đọc được số tiền người thứ nhất vừa thu.

```mermaid
sequenceDiagram
  actor KT as Kế toán
  participant UI as PaymentsPage
  participant C as PaymentsController
  participant S as PaymentService
  participant F as FeeChargeService
  participant E as DomainEventPublisher
  participant DB as PostgreSQL

  KT->>UI: Chọn căn hộ, khoản nợ, số tiền
  UI->>C: POST /api/payments
  C->>S: RecordAsync(dto, actor)
  S->>DB: Kiểm tra người thu, mã phiếu, căn hộ
  S->>DB: BEGIN
  S->>F: LockAsync(ids)
  F->>DB: SELECT đợt thu FOR SHARE
  F->>DB: SELECT khoản phải thu FOR UPDATE, theo thứ tự Id
  F-->>S: Các khoản đã khóa
  alt Số tiền vượt nợ hoặc đợt thu đã hủy
    S-->>C: BusinessException 409
    Note over S,DB: Transaction bị hủy
    C-->>UI: { message }
  else Hợp lệ
    S->>S: FeeCharge.ReceivePayment
    S->>E: PublishAsync(PaymentRecorded)
    E->>E: Tạo thông báo cho cư dân và nhân viên
    S->>DB: Lưu phiếu thu, công nợ, thông báo
    S->>DB: COMMIT
    S-->>C: Phiếu thu
    C-->>UI: 201 Created
  end
```

## 5. Sequence – lập danh sách phải thu

```mermaid
sequenceDiagram
  actor KT as Kế toán
  participant C as FeeChargesController
  participant S as FeeChargeService
  participant K as FeeCalculatorSelector
  participant P as FeeCategoryService
  participant DB as PostgreSQL

  KT->>C: POST /api/fee-charges/generate
  C->>S: Lập danh sách
  S->>K: For(khoản thu)
  K-->>S: IFeeCalculator tương ứng
  S->>P: PriceForPeriodAsync(tháng, năm)
  P-->>S: Giá có hiệu lực ngày 1 của tháng
  S->>DB: Đọc diện tích, nhân khẩu, số xe theo kỳ
  S->>S: Số lượng × đơn giá, bỏ căn đã có khoản này
  alt preview = true
    S-->>KT: Danh sách xem trước, không ghi gì
  else
    S->>DB: Lưu khoản phải thu và thông báo
    S-->>KT: Số khoản đã lập
  end
```

## 6. Component

```mermaid
flowchart LR
  subgraph Browser["Trình duyệt – React"]
    Pages[pages] --> Comp[components, hooks]
    Pages --> Lib[lib/services.ts]
    Lib --> Client[apiClient: gắn JWT, dịch lỗi]
  end
  subgraph API["BlueMoon.API"]
    Auth[JWT và phân quyền] --> Ctl[Controllers]
    Ctl --> Svc[Services thu phí, xe, đóng góp]
    Svc --> Fees[Fees: cách tính phí]
    Svc --> Ev[Events: thông báo]
    Svc --> Ctx[AppDbContext]
    Ev --> Ctx
    Ctl -.->|căn hộ, cư dân, thống kê| Ctx
  end
  Client -->|REST, JSON| Auth
  Ctx --> DB[(PostgreSQL)]
```

Đường nét đứt: các controller căn hộ, hộ, nhân khẩu, tài khoản và thống kê vẫn gọi thẳng `AppDbContext`, chưa tách service.

## 7. Deployment

Hiện hệ thống chạy trên một máy phát triển, chưa triển khai lên máy chủ.

```mermaid
flowchart LR
  subgraph PC["Máy phát triển"]
    B[Trình duyệt] -->|HTTP :5173| V[Vite dev server]
    V -->|proxy /api, HTTP :5016| K[ASP.NET Core Kestrel]
    K -->|TCP :5432| P[(PostgreSQL)]
  end
```
