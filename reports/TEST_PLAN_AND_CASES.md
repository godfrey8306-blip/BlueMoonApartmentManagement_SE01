# Kế hoạch test và test case – v2.0

## 1. Phạm vi

| Mức | Cách làm | Trạng thái |
|---|---|---|
| Tích hợp API | xUnit gọi API qua HTTP, chạy trên PostgreSQL thật | 48/48 lượt đạt, [kết quả](evidence/test-results-v2.0.txt) |
| Hệ thống | Đi hết luồng nghiệp vụ trên trình duyệt với ba vai trò (mục 4) | Đạt, chạy ngày 23/12/2026 |
| Migration | Nâng cấp bản sao có dữ liệu v1.0, lùi lại, nâng cấp lần nữa (mục 5) | Đạt, chạy ngày 23/12/2026 |

Ưu tiên phần thu phí vì sai ở đây là sai tiền. Phần hộ và nhân khẩu mới có test chống trùng. Chưa có test tự động cho căn hộ, biến động cư trú, đăng nhập, tài khoản, giấy báo, thống kê và giao diện.

**Vì sao dùng PostgreSQL thật:** code dựa vào khóa dòng (`FOR UPDATE`), `pg_trgm` và ràng buộc của database. Database giả trong bộ nhớ không có những thứ này nên không phát hiện được BUG-01.

**Tiêu chí đạt:** mọi test tự động đạt; không còn bug L1–L3 mở.

## 2. Kỹ thuật thiết kế test

- **Phân lớp tương đương:** năm cách tính phí; số tiền hợp lệ, vượt nợ, bằng 0, âm.
- **Giá trị biên:** số tiền thừa 0,01 đ; xe bắt đầu hoặc ngừng đúng ngày đầu kỳ; ngày đóng góp trước ngày mở đợt một ngày.
- **Chuyển trạng thái:** khoản phải thu Unpaid → PartiallyPaid → Paid; đợt thu Open → Closed, Cancelled.
- **Đồng thời:** nhiều người cùng thu một khoản, cùng tạo đợt thu, hộ hoặc chủ hộ.

## 3. Test case tự động

Code ở `tests/BlueMoon.API.Tests`.

| Mã | Nội dung | Kết quả mong đợi |
|---|---|---|
| TC-PAY-01 | Nộp đủ một khoản | Khoản chuyển sang Paid |
| TC-PAY-02 | Nộp một phần rồi nộp nốt | PartiallyPaid, sau đó Paid |
| TC-PAY-03 | Nộp vượt nợ 0,01 đ / bằng 0 / âm | 409 / 400 / 400 |
| TC-PAY-04 | Thu khoản của căn khác | Bị từ chối |
| TC-PAY-05 | 8 yêu cầu cùng thu đủ một khoản | Chỉ một phiếu thành công |
| TC-FEE-01 | Căn 75,5 m², 3 người, 2 xe máy, 1 ô tô | Đúng số tiền với cả năm cách tính |
| TC-FEE-02 | Lập hai lần cùng đợt và khoản thu | Lần hai không tạo thêm |
| TC-FEE-03 | Xem trước | Không ghi dữ liệu |
| TC-FEE-04 | Đổi giá 10.000 → 12.000 cho kỳ sau | Kỳ trước giữ 10.000, kỳ sau 12.000, lịch sử có hai mức giá |
| TC-FEE-05 | Mã khoản thu trùng, khác hoa thường | 409 |
| TC-FEE-06 | Đơn giá âm | 400 |
| TC-FEE-07 | Lập phí cho đợt đã đóng | 409 |
| TC-FEE-08 | Hủy đợt thu | Khoản không còn trong danh sách nợ, không thu được |
| TC-FEE-09 | Hủy đợt thu đã có thanh toán | 409 |
| TC-FEE-10 | Đổi hạn nộp của đợt | Khoản dùng hạn chung đổi theo |
| TC-VEH-01 | Đăng ký `30k-123.45` rồi `30K12345` | 409 |
| TC-VEH-02 | Ngày gửi ở hai bên ranh giới kỳ thu | Chỉ tính xe còn gửi trong kỳ |
| TC-VEH-03 | Ngày ngừng gửi trước ngày bắt đầu | 400 |
| TC-BILL-01 | Nhập hai hóa đơn hợp lệ | Hai khoản đúng số tiền |
| TC-BILL-02 | Có dòng trùng căn, sai mã, số tiền 0 | Báo đúng dòng 2, 3, 4; không ghi khoản nào |
| TC-BILL-03 | Lập tự động cho khoản thu hộ | 409 |
| TC-DON-01 | Hai căn đóng ba lần | Tổng 170.000 đ, 3 lượt, 2 căn; không sinh công nợ |
| TC-DON-02 | Số tiền 0; ngày tương lai; trước ngày mở đợt | 400 |
| TC-DON-03 | Lập khoản phải thu từ quỹ tự nguyện | 409 |
| TC-ACC-01 | Gọi năm API khi chưa đăng nhập | 401 |
| TC-ACC-02 | Kế toán đăng ký xe, mở đợt quyên góp | 403 |
| TC-ACC-03 | Cư dân xem phí | Chỉ thấy khoản của căn mình, bị chặn ở API nhân viên, nhận thông báo khi nộp tiền |
| TC-UNI-01 | 8 yêu cầu cùng tạo đợt thu một tháng | Một thành công, còn lại 409 |
| TC-UNI-02 | 8 yêu cầu cùng thêm hộ vào một căn | Một thành công, còn lại 409 |
| TC-UNI-03 | 8 yêu cầu cùng thêm chủ hộ | Một thành công, còn lại 409 |
| TC-ERR-01 | Đăng nhập với tên trống, mật khẩu quá ngắn | 400, thông báo tiếng Việt cho từng trường |
| TC-ERR-02 | Xem nhân khẩu không tồn tại | 404, thông báo tiếng Việt |
| TC-SEED-01 | Tạo dữ liệu mẫu trên database trống | Số đã thu khớp phiếu thu; ba căn demo đúng tình huống |

## 4. Kiểm tra hệ thống trên trình duyệt

Chrome, dữ liệu mẫu. Các bước được điều khiển bằng script; script không nằm trong repo.

| Bước | Vai trò | Kết quả |
|---|---|---|
| Đăng ký ô tô `30z-999.88` cho căn A-0101 | Ban quản trị | Lưu thành `30Z99988` |
| Mở trang Phương tiện | Kế toán | Không có nút đăng ký |
| Lập phí gửi ô tô tháng 1/2027 | Kế toán | A-0101 có khoản 1.200.000 đ |
| Nhập hóa đơn điện có một mã căn sai | Kế toán | Báo lỗi đúng dòng, không cho ghi |
| Sửa và nhập lại | Kế toán | Ghi 2 khoản |
| Thu 1.712.300 đ (bước này gọi API, chỉ mở form trên giao diện) | Kế toán | Tạo phiếu thu |
| Xem mục Đã đóng | Cư dân A-0101 | Thấy đúng phiếu thu |
| Mở đợt quyên góp, ghi nhận 123.456 đ | Ban quản trị, Kế toán | Tổng đợt và tổng theo hộ đúng |
| Hẹn giá gửi xe máy mới từ 01/03/2027 | Kế toán | Giá hiện tại vẫn 70.000 đ, lịch sử có hai mức |
| Mở `/vehicles` | Cư dân | Bị đưa về cổng cư dân |

## 5. Kiểm tra migration

Trên bản sao database v1.0 có 1.575 khoản phải thu:

- Sau nâng cấp: tổng phải thu 309.239.000 đ và đã thu 251.946.000 đ, bằng trước khi nâng cấp. Bốn khoản thu giữ nguyên đơn giá.
- Lùi về v1.0: bốn đơn giá trở lại đúng cột cũ.
- Nâng cấp lần hai: chạy được.

Migration `UniqueHouseholdHeadAndPeriod` được thử trên bản sao database v1.0 khác, có 1.729 khoản: tổng phải thu 385.036.000 đ và đã thu 256.344.500 đ không đổi.

Trên database trống: chạy được; bộ test làm việc này ở mỗi lần chạy.
