# Bug report – v2.0

Chỉ ghi các lỗi thật nhóm tìm thấy trong code v1.0 (`59f1994`).

| Mã | Mức | Tóm tắt | Trạng thái | Sửa ở |
|---|---|---|---|---|
| BUG-01 | L3 | Nhiều người cùng thu một khoản thì thu vượt nợ | Đã sửa | `9930aa3` |
| BUG-02 | L2 | Đổi hạn nộp đợt thu có thể chỉ lưu một nửa | Đã sửa | `9930aa3` |
| BUG-03 | L2 | Khoản của đợt đã hủy vẫn nằm trong danh sách nợ | Đã sửa | `2cdf583` |
| BUG-04 | L3 | Nhiều người thao tác cùng lúc tạo được đợt thu, hộ, chủ hộ trùng | Đã sửa | commit "enforce one …" |
| BUG-05 | L1 | Bấm thông báo nhắc nợ của nhân viên không lọc khoản quá hạn | Đã sửa | cùng commit BUG-04 |

Mức độ do nhóm tự đánh giá.

## BUG-01 – Thu vượt nợ khi nhiều người thu cùng lúc

- **Các bước:** tạo khoản 100.000 đ, gửi đồng thời 8 yêu cầu, mỗi yêu cầu nộp đủ 100.000 đ.
- **Mong đợi:** một phiếu thành công, các phiếu còn lại bị từ chối.
- **Thực tế:** cả 8 phiếu thành công, thu 800.000 đ.
- **Nguyên nhân:** số nợ được đọc và kiểm tra trước khi ghi mà không khóa dòng, nên cả 8 yêu cầu đều thấy còn nợ 100.000 đ.
- **Cách sửa:** `PaymentService.RecordAsync` mở transaction và khóa khoản phải thu bằng `SELECT … FOR UPDATE` trước khi kiểm tra. Thêm ràng buộc `CK_FeeCharges_PaidAmount` ở database làm lớp chặn thứ hai.
- **Bằng chứng:** cùng test TC-PAY-05, [trước khi sửa](evidence/BUG-01-before.txt) và [sau khi sửa](evidence/BUG-01-after.txt).

## BUG-02 – Đổi hạn nộp đợt thu có thể chỉ lưu một nửa

- **Tình huống:** đổi hạn nộp của đợt; hạn của các khoản đã được ghi nhưng bước lưu đợt thu sau đó thất bại.
- **Mong đợi:** đổi hết hoặc không đổi gì.
- **Thực tế:** các khoản mang hạn mới, đợt thu vẫn hạn cũ.
- **Nguyên nhân:** `ExecuteUpdateAsync` ghi ngay, nằm ngoài transaction của `SaveChangesAsync`.
- **Cách sửa:** gộp hai bước vào một transaction trong `FeeCollectionService.UpdateAsync`.
- **Bằng chứng:** tìm ra khi đọc code, chưa tái hiện tình huống lỗi. TC-FEE-10 chỉ kiểm tra trường hợp lưu thành công.

## BUG-03 – Khoản của đợt đã hủy vẫn nằm trong danh sách nợ

- **Các bước:** hủy một đợt thu, lọc "Còn nợ" ở trang Công nợ.
- **Mong đợi:** không còn khoản của đợt đó.
- **Thực tế:** vẫn hiện, trong khi cổng cư dân và thống kê thì không.
- **Nguyên nhân:** bộ lọc của `/api/fee-charges` thiếu điều kiện trạng thái đợt thu.
- **Cách sửa:** thêm điều kiện trong `FeeChargeService.Search`.
- **Bằng chứng:** tìm ra khi đọc code. TC-FEE-08 được viết sau khi sửa.

## BUG-04 – Tạo trùng khi nhiều người thao tác cùng lúc

- **Các bước:** gửi đồng thời 8 yêu cầu tạo đợt thu cho cùng một tháng. Làm tương tự với hộ trong một căn và chủ hộ trong một hộ.
- **Mong đợi:** chỉ một yêu cầu thành công.
- **Thực tế:** tạo được 8 đợt thu cùng tháng, 8 hộ đang ở cùng căn, 6 chủ hộ trong một hộ.
- **Nguyên nhân:** code kiểm tra trùng rồi mới ghi, database không có ràng buộc nên các yêu cầu đồng thời đều qua bước kiểm tra.
- **Cách sửa:** thêm ba unique index (migration `UniqueHouseholdHeadAndPeriod`). `ApiExceptionHandler` đổi lỗi trùng thành 409 kèm thông báo theo từng quy tắc trong `UniqueRules`.
- **Bằng chứng:** TC-UNI-01…03, [trước khi sửa](evidence/BUG-04-before.txt) và [sau khi sửa](evidence/test-results-v2.0.txt).

## BUG-05 – Thông báo nhắc nợ mở sai bộ lọc

- **Các bước:** nhân viên bấm thông báo "Đã gửi nhắc nợ quá hạn".
- **Mong đợi:** trang Công nợ chỉ hiện khoản quá hạn.
- **Thực tế:** hiện tất cả các khoản.
- **Nguyên nhân:** đường dẫn dùng `overdue=true` trong khi trang đọc tham số `view=overdue`.
- **Cách sửa:** sửa đường dẫn trong `FeeChargeService` và dữ liệu mẫu. Tìm ra khi đọc code, chưa có test tự động.
