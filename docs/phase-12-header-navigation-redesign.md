# Phase 12 · Thiết kế lại Header và Navigation

## Hiện trạng và source review

Header dùng chung của Store từng đặt tất cả thao tác tài khoản trong một hàng flex có thể tự xuống dòng. Với bộ nhãn tiếng Việt, Đăng xuất dễ đứng riêng hàng và ô tìm kiếm phải co lại. Nhãn điều hướng cũng có thể tách thành hai dòng. Đã đối chiếu template, SCSS và TypeScript của StoreHeader với App shell, global button và focus styles, các routes, AuthService và tests hiện có.

## Bố cục

| Vùng | Thiết kế |
| --- | --- |
| Container | Background phủ chiều rộng viewport, nội dung căn giữa với max-width 1600 px và padding ngang 16–40 px. Header desktop cao 84 px theo CSS. |
| Brand | Dấu G rộng 44 px trên desktop, cùng hàng với GAME DISTRIBUTION. Tên chính dùng cỡ chữ tối đa 22 px. Tài sản thương hiệu hiện có được tái sử dụng. |
| Điều hướng | Trang chủ, Cửa hàng và Thể loại dùng chữ 15 px, khoảng cách co giãn và underline tím cho route active. Hover dùng cyan. |
| Tìm kiếm | Ô tìm kiếm co giãn tới 336 px, cao 46 px, placeholder 14 px và nút tìm kiếm 44 px. Focus ring bao quanh cả ô. Enter tiếp tục gửi search đã trim tới catalog. |
| Tài khoản | Dùng disclosure Tài khoản với avatar để nhóm Hồ sơ của tôi, Thư viện của tôi, Danh sách yêu thích và Đăng xuất. Quản trị vẫn là liên kết riêng dành cho Admin. Đăng nhập và Đăng ký vẫn có returnUrl. |
| Đăng xuất | Nằm cuối panel, tách khỏi các liên kết bằng đường viền. Nút tiếp tục phát sự kiện signOut qua App shell. |

Breakpoint `66rem` dành đủ chỗ cho brand, điều hướng, ô tìm kiếm và hai thao tác tài khoản trên desktop. Ở kích thước compact, nút Điều hướng mở nav, search và account trong luồng trang. Panel tài khoản cũng mở trong luồng trên tablet và mobile. Ở desktop panel căn theo mép phải của nút.

## Accessibility và phạm vi ngôn ngữ

Header giữ các landmark nav, search, liên kết hiện tại, active state và skip link của shell. Nút disclosure dùng `aria-expanded` và `aria-controls`. Panel đóng loại các mục khỏi thứ tự Tab. Tab dùng thứ tự tự nhiên của nút và liên kết. Escape đóng panel tài khoản trước và trả focus về nút Tài khoản. Escape tiếp theo đóng menu compact và trả focus về nút Điều hướng. Click bên ngoài và chuyển focus ra ngoài cũng đóng panel. Đăng xuất trên trang chủ đưa focus về logo khi các nút tài khoản biến mất.

Giữ nguyên toàn bộ nhãn tiếng Việt trên trang chủ, bao gồm “Tìm trò chơi…”. Header tiếp tục dùng ngôn ngữ theo route như bản Việt hóa trước. Font family và bảng màu dark mode tím/xanh sử dụng token hiện có.

## Files sửa

- `frontend/src/app/features/store/components/store-header/store-header.html`
- `frontend/src/app/features/store/components/store-header/store-header.scss`
- `frontend/src/app/features/store/components/store-header/store-header.ts`
- `frontend/src/app/features/store/store.spec.ts`

Tài liệu này là file mới. Regression mở rộng các kiểm tra điều hướng theo role, search, Escape và focus hai cấp, click ngoài và sự kiện Đăng xuất.

## An toàn dữ liệu và Git

Baseline `73989e71ebd33362f68b0379ddbe0f0518a68efc` trên `main`. Giữ lại các thay đổi Việt hóa trong working tree. Thao tác Git chỉ đọc. Không thay đổi Backend, Database, cấu hình JWT, API, Checkout, Library hoặc WishlistStore. Smoke test trình duyệt dùng API fixtures trong bộ nhớ, với dữ liệu thử nghiệm chỉ tồn tại trong tiến trình kiểm thử.

## Kết quả kiểm thử

| Hạng mục | Kết quả |
| --- | --- |
| TypeScript App và Spec | PASS cả hai |
| Full Angular Vitest | 180/180, 11 files, tăng 2 so với baseline |
| Angular Production Build | PASS, initial bundle 320,63 kB, estimated transfer 89,68 kB. SCSS nằm trong budget hiện tại. |
| Browser Bundle Security | PASS bằng script CI của dự án |
| Published Demo | 127/127 SHA-256 khớp manifest của release `20261205T021516Z-d4cdcb37` |
| Git | `git diff --check` PASS, staging trống. 13 file thuộc lượt Việt hóa ngoài phạm vi chỉnh sửa khớp SHA-256 ban đầu. |

### Chrome

Đo và kiểm tra thật bằng Chrome headless trên production bundle. Kết quả dưới đây dùng phiên fixture có role Admin và đã mở menu Tài khoản. Phiên guest cũng được kiểm tra ở cả bảy chiều rộng.

| Viewport | Bố cục | Rộng ô tìm kiếm | Overflow, chồng lấn, cắt nhãn |
| ---: | --- | ---: | --- |
| 320 px | Compact | 288 px | Không phát hiện |
| 390 px | Compact | 358 px | Không phát hiện |
| 768 px | Compact | 715 px | Không phát hiện |
| 1105 px | Desktop | 250 px | Không phát hiện |
| 1200 px | Desktop | 326 px | Không phát hiện |
| 1440 px | Desktop | 336 px | Không phát hiện |
| 1920 px | Desktop | 336 px | Không phát hiện |

Ảnh của bảy viewport nằm trong thư mục local được Git ignore `artifacts/phase-12-header-navigation-redesign/browser/`. Chrome xác minh hover và active state, focus ring khi Tab, Enter mở disclosure, Escape và trả focus ở cả hai cấp, click ngoài, search bằng Enter, và quyền hiển thị Admin theo role. Đã kiểm tra điều hướng Profile, Library và Wishlist, Wishlist Add/Remove với fixtures, Đăng xuất giữ trang chủ ở route public và chuyển về Login từ route được bảo vệ.

### Giới hạn xác minh

Không phát hiện vấn đề bố cục ở các viewport đã kiểm tra. Browser smoke dùng Chrome và API fixtures. Backend tests, browser khác và E2E với SQL Server thật không chạy trong bước này.
