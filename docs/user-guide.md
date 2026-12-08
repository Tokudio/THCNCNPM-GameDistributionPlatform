# Hướng dẫn sử dụng

Mở URL do người vận hành cung cấp. Bản Local Published Demo mặc định dùng `https://localhost:7443/store`. Các tên nút bên dưới theo giao diện hiện tại.

## Guest — xem Store

1. Mở **Store** hoặc chọn **Explore all games** từ trang chủ.
2. Nhập tên vào ô **Search games by title** và dùng nút có nhãn **Search catalog**. Chọn category, sau đó bấm **Apply filters**. Trên màn hình hẹp, mở **Filters** trước. Có thể chọn category trực tiếp từ **Explore by genre** ở trang chủ.
3. Mở một game để xem giá, mô tả, media và yêu cầu hệ thống nếu có. Guest có thể bấm **Sign in to check ownership** để đăng nhập trước khi mua hoặc claim.

[Store Home](../frontend/src/app/features/store/store-home/store-home.html) · [Catalog UI](../frontend/src/app/features/store/game-catalog/game-catalog.html) · [Game Detail](../frontend/src/app/features/store/game-detail/game-detail.html).

## User — tài khoản, Checkout và My Library

### Đăng ký và đăng nhập

1. Chọn **Create account**. Điền **Display name**, **Email address**, **Password** và **Confirm password**, rồi bấm **Create account**.
2. Dùng **Sign in** với email và mật khẩu vừa đăng ký. Sau khi vào ứng dụng, mở **Profile** để xem thông tin tài khoản. Dùng **Log out** ở trang hồ sơ hoặc **Sign out** từ Store để kết thúc phiên.

### Mua game mô phỏng

1. Mở một game trả phí trong Demo và bấm **Buy game**. **Review your order** hiển thị giá gốc, Discount và tổng tiền.
2. Bấm **Continue to payment** và **Confirm payment** để mô phỏng thành công. **Simulate failure** chạy kịch bản thất bại. Đây là giao dịch Demo.
3. Khi thấy **Payment successful**, chọn **Go to My Library**. Nếu mất phản hồi, kiểm tra trạng thái đơn trên Checkout trước khi gửi lại.

### Free Claim và tải game

1. Với game có tổng tiền bằng 0, bấm **Claim game**. Khi thấy **Game claimed**, bấm **Go to My Library**.
2. Trong **My Library**, chọn game muốn mở. Từ Store Detail của game đã sở hữu, cũng có thể bấm **View in My Library**.
3. Khi chi tiết Library hiển thị **Tải game**, bấm nút để tải Demo ZIP. Nếu thấy thông báo game chưa có tệp, kiểm tra với người vận hành. Game Archived đã sở hữu vẫn có thể xuất hiện trong Library.

[Register UI](../frontend/src/app/features/auth/register-page.html) · [Login UI](../frontend/src/app/features/auth/login-page.html) · [Checkout UI](../frontend/src/app/features/checkout/order-checkout/order-checkout.html) · [Payment Result](../frontend/src/app/features/checkout/payment-result/payment-result.html) · [Library Detail](../frontend/src/app/features/library/library-game-detail/library-game-detail.html).

## Admin — quản trị catalog và xem báo cáo

Đăng nhập bằng tài khoản Admin đã được cấp qua quy trình vận hành. Mở `/admin`.

| Menu | Thao tác |
|---|---|
| **Tổng quan** | Xem tổng hợp Games, Categories, Users, Orders, doanh thu mô phỏng và các đơn gần đây. |
| **Quản lý game** | Bấm **Add game**, nhập thông tin và bấm **Create draft**. Dùng **Edit** và **Save changes** để sửa. Để Publish hoặc Archive, chọn trạng thái trong **Change status**, bấm **Review change** rồi **Confirm status change**. |
| **Danh mục** | Bấm **New category** để mở form, bấm **Add category** để lưu mới hoặc **Save category** để lưu chỉnh sửa. **Visible in the public catalog** điều khiển hiển thị. **Delete** và **Confirm delete** dành cho danh mục đủ điều kiện xóa. |
| **Đơn hàng** | Xem danh sách và chi tiết, lọc trạng thái Order hoặc Payment. Màn hình Admin Orders dùng để tra cứu. |
| **Người dùng** | Tìm và mở chi tiết tài khoản. Dùng **Tạm khóa tài khoản** hoặc **Kích hoạt tài khoản** rồi xác nhận theo màn hình. Hệ thống bảo vệ việc tự khóa và giữ ít nhất một Admin active. |

[Admin navigation](../frontend/src/app/features/admin/admin-layout/admin-layout.ts) · [Game form](../frontend/src/app/features/admin/games/game-form.html) · [Categories](../frontend/src/app/features/admin/categories/category-page.html) · [User status UI](../frontend/src/app/features/admin/users/user-detail/user-detail.html).
