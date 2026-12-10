# Phase 12 · Việt hóa Cửa hàng và Header dùng chung

## Nguyên nhân và phạm vi

App shell dùng cùng một `StoreHeader` cho các route có `data.store`. Trước đây, shell chỉ truyền `vietnamese=true` ở Trang chủ. Catalog có chuỗi tiếng Anh trong template và phần thông báo, còn thẻ trò chơi ở đây chưa bật bộ nhãn tiếng Việt. Header của màn hình tài khoản và Admin thuộc các bố cục riêng.

Đã đối chiếu App Routes, App shell, TypeScript, HTML và SCSS của StoreHeader và GameCatalog, rồi kiểm tra GameCard, WishlistButton, store-presentation và các tests liên quan. Filter sidebar, mobile filter dialog, search, sort, category pills và trang kết quả cùng nằm trong GameCatalog.

StoreHeader phục vụ toàn bộ các route dùng chung bằng một bộ nhãn tiếng Việt. HTML của header khai báo `lang="vi"`. Shell và skip link dùng `lang="vi"` trên Trang chủ và Cửa hàng. Các trang có nội dung tiếng Anh giữ ngôn ngữ riêng và vẫn có thể dùng Header tiếng Việt. Kiểu bố cục 84 px, container tối đa 1600 px, breakpoint và CSS của Header giữ nguyên.

## Đối chiếu nhãn giao diện

| Vùng | English | Tiếng Việt |
| --- | --- | --- |
| Điều hướng | Home / Store / Categories / Menu | Trang chủ / Cửa hàng / Thể loại / Điều hướng |
| Tài khoản | Account / Admin / My profile / My Library / My Wishlist / Sign out | Tài khoản / Quản trị / Hồ sơ của tôi / Thư viện của tôi / Danh sách yêu thích / Đăng xuất |
| Khách | Log in / Sign up / Search games… | Đăng nhập / Đăng ký / Tìm trò chơi… |
| Trang | Explore all games / Browse games | Khám phá tất cả trò chơi / Duyệt trò chơi |
| Mô tả | Every world begins with discovery. Find your next obsession. | Khám phá những thế giới mới và tìm trò chơi yêu thích tiếp theo của bạn. |
| Bộ lọc | Filters / Reset / Categories / All categories / Apply filters / Close filters | Bộ lọc / Đặt lại / Thể loại / Tất cả thể loại / Áp dụng bộ lọc / Đóng bộ lọc |
| Khoảng giá | Price range / Min price / Max price / Any | Khoảng giá / Giá thấp nhất / Giá cao nhất / Không giới hạn |
| Tìm kiếm | Search catalog / Search games by title… / Quick category filters | Tìm kiếm trò chơi / Tìm theo tên trò chơi… / Lọc nhanh theo thể loại |
| Trạng thái | Loading games… / Loading categories… / Retry / Retry categories | Đang tải trò chơi… / Đang tải thể loại… / Thử lại / Tải lại thể loại |
| Danh sách rỗng | No games found / Try a different keyword or clear some filters. / Clear filters / Back to Store | Không tìm thấy trò chơi nào / Thử từ khóa khác hoặc xóa bớt bộ lọc. / Xóa bộ lọc / Về trang chủ |
| Kết quả và phân trang | n games found / Catalog pagination / Previous page / Next page / Page n | Tìm thấy n trò chơi / Phân trang kết quả / Trang trước / Trang sau / Trang n |
| Thẻ và Wishlist | Free / View details for {title} / Add to wishlist / Remove from wishlist | Miễn phí / Xem chi tiết {title} / Thêm vào danh sách yêu thích / Xóa khỏi danh sách yêu thích |

Sort theo mapping hiện có `0 = Mới nhất`, `1 = Tên A–Z`, `2 = Giá tăng dần`, `3 = Giá giảm dần`. Tám slug mặc định tiếp tục dùng `vietnameseCategoryName` từ Trang chủ. Filter sidebar, mobile pills và thẻ dùng cùng mapping. Slug ngoài danh sách dùng tên gốc từ API. Tên game, category ID, slug, ảnh và currency giữ nguyên.

Giá sử dụng tiện ích string/BigInt hiện có. Tỷ lệ giảm, URL và query parameters, xử lý search cùng số trang giữ nguyên. Số lượng hiển thị lấy từ `totalCount` và định dạng `vi-VN`. Hint nhập giá giải thích cách dùng dấu chấm thập phân của form hiện tại. GameCard truyền bộ nhãn tiếng Việt cho WishlistButton. Batch, Add/Remove và session isolation dùng WishlistStore hiện có.

## Accessibility và responsive

Giữ native form và dialog, skip link, `aria-expanded`, `aria-pressed`, `aria-current`, live status, alert và focus management. Accessible names, alt text, tooltip, loading/error/empty và phân trang của catalog dùng tiếng Việt. Ảnh trang trí giữ alt rỗng.

Thanh lọc mobile dành phần rộng còn lại cho select sắp xếp. Nhãn Sắp xếp giữ một dòng và select có thêm chỗ ở breakpoint tablet. Hai ô khoảng giá chia rộng hơn cho giá tối đa và xếp một cột ở 23rem trở xuống để placeholder không bị cắt. Giữ nguyên color tokens, grid thẻ, sidebar và CSS header.

## Files

- Shell và route sửa `app.routes.ts`, `app.ts`, `app.html`.
- Header sửa `store-header.ts` và `store-header.html`.
- Catalog sửa `game-catalog.ts`, `game-catalog.html` và `game-catalog.scss`.
- Cập nhật `app.spec.ts` và `store.spec.ts`. Regression bao phủ Header trên ba route, role User/Admin, nhãn catalog, mapping, lỗi và thử lại, phân trang, search/filter/sort, cùng bộ nhãn và phản hồi Wishlist.
- Tạo tài liệu này.

## An toàn và phần chưa Việt hóa

Baseline `73989e71ebd33362f68b0379ddbe0f0518a68efc` trên `main`. Các thay đổi Trang chủ và Header redesign được bảo toàn. Backend, AuthService, WishlistStore, Database, migrations, API contracts và published Demo nằm ngoài phạm vi chỉnh sửa. Kiểm thử trình duyệt dùng API fixtures cục bộ.

Nội dung của Chi tiết trò chơi, Profile, Thư viện, Wishlist, Checkout và các màn hình đăng nhập/đăng ký nằm ngoài phạm vi Việt hóa này. Những trang dùng StoreHeader vẫn nhận Header tiếng Việt. Dữ liệu động từ API có thể chứa tên tiếng Anh.

## Kết quả và bằng chứng

| Hạng mục | Kết quả |
| --- | --- |
| TypeScript App và Spec | PASS cả hai |
| Angular Vitest | 181/181, 11 files, thêm 1 test so với baseline |
| Angular Production Build | PASS, initial bundle 320,13 kB và estimated transfer 89,54 kB |
| Browser Bundle Security | PASS bằng script CI |
| Chrome headless | PASS với API fixtures tại 320, 390, 768, 1105, 1200, 1440 và 1920 px |
| Published Demo | 127/127 SHA-256 khớp manifest của release `20261205T021516Z-d4cdcb37` |
| Git | `git diff --check` PASS, staging trống |

Chrome kiểm tra điều hướng Trang chủ → Cửa hàng → Trang chủ, Game Detail, Guest/User/Admin, tìm kiếm bằng Enter, category ID, minPrice, sort value, phân trang, Apply/Reset desktop và mobile, Wishlist Add/Remove trên fixtures, Escape và focus trở về nút, các trạng thái rỗng, lỗi và thử lại. Fixture GRAND THEFT AUTO V hiển thị 459.000 ₫, −20% và 367.200 ₫. Cả bảy viewport đạt kiểm tra bề ngang, select sắp xếp và ô giá tối đa. Ảnh chụp nằm trong thư mục local được Git ignore `artifacts/phase-12-store-vietnamese-localization/browser/`.

Build báo một cảnh báo style budget vì CSS catalog vượt ngưỡng 4,00 kB thêm 86 byte. Không chạy E2E với SQL Server hoặc backend regression trong bước này.
