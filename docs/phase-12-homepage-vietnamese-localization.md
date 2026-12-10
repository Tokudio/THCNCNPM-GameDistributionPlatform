# Phase 12 · Việt hóa trang chủ

## Phạm vi

Trang chủ `/store` và đường dẫn gốc chuyển đến trang chủ dùng tiếng Việt. Phạm vi gồm shell và nút bỏ qua điều hướng, header, tìm kiếm nhanh, hero, trò chơi nổi bật, thể loại, trò chơi mới, hình minh họa, thẻ trò chơi và nút yêu thích. Các trạng thái đang tải, lỗi, thử lại và danh sách rỗng thuộc trang chủ cũng được Việt hóa.

Trang chủ chưa có footer, toast hay vùng kết quả tìm kiếm riêng. Ô tìm kiếm nhanh dẫn tới catalog. Các trang dùng chung header, thẻ trò chơi hoặc nút yêu thích tiếp tục nhận bộ nhãn tiếng Anh mặc định. Route, query parameters, logic kiểm tra phiên và WishlistStore giữ nguyên.

## Bảng đối chiếu giao diện

| Vị trí | English | Tiếng Việt |
| --- | --- | --- |
| Tab và lối tắt bàn phím | Game Distribution / Skip to main content | Trang chủ \| Game Distribution / Đến nội dung chính |
| Header | Game Distribution home / Menu / Store navigation | Trang chủ Game Distribution / Điều hướng / Điều hướng cửa hàng |
| Điều hướng | Home / Store / Categories | Trang chủ / Cửa hàng / Thể loại |
| Tìm kiếm | Quick game search / Search games / Search games by title / Search games… | Tìm nhanh trò chơi / Tìm kiếm trò chơi / Tìm trò chơi theo tên / Tìm trò chơi… |
| Tài khoản | Account / Log in / Sign up | Tài khoản / Đăng nhập / Đăng ký |
| Menu đã đăng nhập | Admin / My Library / My Wishlist / My profile / Sign out | Quản trị / Thư viện của tôi / Danh sách yêu thích / Hồ sơ của tôi / Đăng xuất |
| Hero | Discover the extraordinary / Your next great adventure | Sẵn sàng phiêu lưu / Khám phá thế giới trò chơi |
| Hero mô tả | Curated worlds. Epic stories. Unlimited possibilities. Explore a digital universe built for the games you love. | Tìm trò chơi yêu thích, khám phá những tựa game mới và xây dựng thư viện của riêng bạn. |
| Hero bìa và liên kết | Featured world / View featured game {title} / Artwork for {title} | Nổi bật / Xem trò chơi nổi bật {title} / Ảnh minh họa của {title} |
| Hero CTA | Explore all games / View featured | Khám phá trò chơi / Xem trò chơi nổi bật |
| Các nhóm | Featured picks / Featured games / Explore by genre / New and noteworthy | Trò chơi nổi bật / Nổi bật / Khám phá thể loại / Trò chơi mới đáng chú ý |
| Liên kết catalog | Browse all games | Xem tất cả trò chơi |
| Thẻ trò chơi | View details for {title} / Cover art for {title} / Free | Xem chi tiết {title} / Ảnh bìa của {title} / Miễn phí |
| Loading | Loading featured games… / Loading categories… | Đang tải trò chơi nổi bật… / Đang tải thể loại… |
| Empty | No published games are available yet. / No categories are available yet. | Chưa có trò chơi nào được phát hành. / Chưa có thể loại nào. |
| Error | Check your connection and try again. / The store could not load this content. Try again. | Hãy kiểm tra kết nối mạng rồi thử lại. / Không thể tải nội dung. Vui lòng thử lại. |
| Retry | Retry / Retry categories | Thử lại / Tải lại thể loại |
| Yêu thích, khách | Sign in to save {title} to your wishlist | Đăng nhập để lưu {title} vào danh sách yêu thích |
| Yêu thích, nhãn nút và tooltip | Wishlist for {title} / Add to wishlist / Remove from wishlist | Danh sách yêu thích: {title} / Thêm vào danh sách yêu thích / Xóa khỏi danh sách yêu thích |
| Yêu thích, đang chờ | Loading and pending indicators | Đang kiểm tra danh sách yêu thích… / Đang cập nhật danh sách yêu thích… |
| Yêu thích, đọc thất bại | Retry wishlist status for {title} / Could not check your wishlist. | Thử kiểm tra lại danh sách yêu thích cho {title} / Không thể kiểm tra danh sách yêu thích. |
| Yêu thích, cập nhật thất bại | Could not update your wishlist. Try again. / This game is no longer available to save. | Không thể cập nhật danh sách yêu thích. Vui lòng thử lại. / Trò chơi này không còn lưu được vào danh sách yêu thích. |

## Dữ liệu và trình bày

| Slug từ API | Nhãn trang chủ và thẻ |
| --- | --- |
| `action` | Hành động |
| `adventure` | Phiêu lưu |
| `rpg` | Nhập vai (RPG) |
| `strategy` | Chiến thuật |
| `simulation` | Mô phỏng |
| `sports` | Thể thao |
| `racing` | Đua xe |
| `horror` | Kinh dị |

Mapping chỉ áp dụng khi hiển thị. Slug, category ID và tên do API trả về giữ nguyên. Slug ngoài mapping dùng nguyên tên từ API. Tên game, Game Distribution, tên hãng, mã tiền tệ và nội dung trong artwork thuộc dữ liệu hoặc thương hiệu gốc. Trang chủ không hiển thị ngày phát hành.

Giá vẫn dùng phép tính `BigInt` từ giá dạng chuỗi, định dạng `vi-VN` và giữ đúng currency. Ví dụ `299.000 ₫` hoặc `9,99 USD`. Nhãn giá bằng không trên trang chủ là **Miễn phí**.

## Accessibility và responsive

- Shell trang chủ và nút bỏ qua điều hướng khai báo `lang="vi"`. Document mặc định giữ `lang="en"` cho các trang chưa Việt hóa.
- Accessible names, tooltip và alt text có nội dung dùng tiếng Việt. Artwork dự phòng tiếp tục là ảnh trang trí với alt rỗng. Nút yêu thích giữ tên toggle ổn định, `aria-pressed`, `aria-busy` và phản hồi `role="alert"`. Menu giữ `aria-expanded`, phím Escape và việc trả focus về nút.
- Dùng placeholder ngắn “Tìm trò chơi…” để vừa tại ngưỡng desktop khi có menu quản trị. Accessible name đầy đủ là “Tìm trò chơi theo tên”. Điều chỉnh nhẹ khoảng cách và padding của header tiếng Việt trên desktop để giữ nhãn điều hướng trên một dòng. Breakpoint và grid giữ nguyên.

## Files và an toàn

- File mới là tài liệu này.
- Shell và route sửa `app.html`, `app.ts` và `app.routes.ts`.
- Trang chủ và phần trình bày sửa `store-home.html`, `store-home.ts`, `store-presentation.ts`, `store-header.html`, `store-header.ts`, `store-header.scss`, `game-card.html`, `game-card.ts`, `wishlist-button.html` và `wishlist-button.ts`.
- Tests sửa `app.spec.ts`, `store.spec.ts` và `wishlist-button.spec.ts`.
- Baseline được duyệt lại là `73989e71ebd33362f68b0379ddbe0f0518a68efc` trên `main`. Thao tác Git chỉ đọc. Các file IDE trong baseline được bảo toàn.
- Backend và các database Main, Testing, Demo, RestoreCheck nằm ngoài phạm vi thao tác. Browser smoke dùng server loopback với API fixtures trong bộ nhớ. Backend regression và migrations không chạy.

## Kết quả kiểm tra

| Hạng mục | Kết quả |
| --- | --- |
| TypeScript App và Spec | PASS cả hai |
| Full Angular Vitest | 178/178, 11 files, so với baseline 177 |
| Angular Production Build | PASS, initial bundle 317,15 kB, transfer 88,88 kB |
| Browser Bundle Security | PASS với script CI của dự án, API base vẫn tương đối `/api/v1` |
| Published Demo | 127/127 SHA-256 khớp manifest của release `20261205T021516Z-d4cdcb37` |
| Git | `git diff --check` PASS, staging trống |

Vitest xác minh phạm vi ngôn ngữ theo route, nhãn header và tìm kiếm, dữ liệu và trạng thái trang chủ, mapping theo slug, fallback tên gốc, tên trò chơi và giá chính xác. Wishlist regression xác minh nhãn toggle, trạng thái đang chờ, Add/Remove, phản hồi lỗi và điều hướng khách.

Chrome headless chạy production bundle ở 320, 390, 768, 1105, 1200 và 1440 px cho khách và phiên fixture có menu quản trị. Không phát hiện tràn ngang, nhãn đè lên nhau hoặc placeholder bị cắt. Đã kiểm tra hình render ở 390 và 1440 px, focus sau Escape, chuyển sang Login với `returnUrl`, điều hướng card và thể loại, tìm kiếm về catalog, phản hồi đang tải, thử lại và danh sách rỗng. Batch Wishlist và Add/Remove được kiểm tra trên API fixtures cục bộ.
