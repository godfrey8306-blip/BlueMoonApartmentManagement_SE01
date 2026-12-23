# Regression checklist

Chạy trước mỗi lần gộp vào `develop` hoặc `main`. Đánh dấu vào bản sao trong Pull Request, không sửa file này.

## Tự động

- [ ] `dotnet build BlueMoon.slnx` không có lỗi
- [ ] `dotnet test BlueMoon.slnx` đạt hết
- [ ] Trong `frontend`: `npm ci` và `npm run build` không có lỗi
- [ ] Nếu có migration mới: chạy được trên database trống và trên bản sao có dữ liệu

## Bằng tay, với dữ liệu mẫu

**Ban quản trị**
- [ ] Đăng nhập, đăng xuất, đổi mật khẩu
- [ ] Thêm, sửa căn hộ, hộ, nhân khẩu; ghi một biến động cư trú
- [ ] Đăng ký xe; đăng ký lại cùng biển số thì bị từ chối
- [ ] Mở đợt quyên góp
- [ ] Trang Tổng quan hiện doanh thu và tuổi nợ

**Kế toán**
- [ ] Không thấy nút thêm, sửa ở Căn hộ, Nhân khẩu, Phương tiện
- [ ] Đổi đơn giá với ngày áp dụng ở kỳ sau; lịch sử có mức mới
- [ ] Tạo đợt thu, xem trước, lập phí; lập lại thì bỏ qua căn đã có
- [ ] Nhập hóa đơn thu hộ có dòng sai, sửa rồi ghi
- [ ] Thu một phần, thu nốt; công nợ và trạng thái đúng
- [ ] Nhắc nợ căn quá hạn, in giấy báo
- [ ] Ghi nhận đóng góp, xuất CSV

**Cư dân**
- [ ] Lần đầu đăng nhập phải đổi mật khẩu
- [ ] Chỉ thấy phí, biên nhận, giấy báo của hộ mình
- [ ] Mở `/fee-charges` thì bị đưa về cổng cư dân
