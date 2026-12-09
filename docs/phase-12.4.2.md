# Phase 12.4.2 · Wishlist state synchronization và UX fixes

## Findings và cách sửa

| Finding | Root cause | Fix trong Angular |
| --- | --- | --- |
| P1-01 · Concurrent reads | Lượt đọc thứ hai cho cùng GameId thay ticket của lượt đầu. Nếu lượt thứ hai bị hủy, response của lượt đầu không còn quyền cập nhật entry. | Registry dùng chung lượt đọc đang chạy theo session và GameId. Chỉ các ID chưa có request mới được gom vào batch khác. |
| P1-02 · Stale cache | Các entry `saved` và `not-saved` được tái sử dụng hết phiên. Điều hướng và visibility không kích hoạt refresh. | Revalidate khi vào Home, Catalog hoặc Game Detail, khi visible IDs đổi và khi tab trở lại foreground. My Wishlist tải trang khi mở và khi foreground. |
| P2-01 · Focus | Loading thay danh sách và pagination trong DOM, làm mất focus của nút Remove hoặc điều hướng. | Ghi focus intent từ thao tác người dùng và thực hiện sau render. Sau Remove thành công, ưu tiên nút lân cận trên cùng trang. Khi danh sách rỗng, trang đổi hoặc phục hồi sang trang trước, focus về heading. Khi load sau thao tác báo lỗi, focus Retry. |
| P2-02 · Trang rỗng sai | Count và page read có thể quan sát hai thời điểm khác nhau. UI từng chọn empty state chỉ theo `items.length`. | Thử tối đa một trang hiệu chỉnh cho mỗi load. Trang rỗng với count dương sau giới hạn này hoặc ngay ở trang 1 hiển thị lỗi và Retry. |
| P3-01 · Phân loại 404 | Membership coi bất kỳ HTTP 404 nào là bookmark vắng mặt. | Chỉ JSON 404 có `code: wishlist_item_not_found` chuyển thành Not Saved. Route 404, HTML, malformed JSON, discriminator khác hoặc vắng mặt và network errors đưa về trạng thái retryable. `401` đi qua auth interceptor hiện có. |

## Concurrency, revalidation và session isolation

`WishlistStore` giữ một observable dùng chung cho mỗi nhóm IDs mới. Registry ánh xạ từng GameId trong nhóm tới observable đó. Batch giao nhau dùng lại các flights hiện có và chỉ gửi phần ID còn thiếu. `shareReplay({ bufferSize: 1, refCount: true })` duy trì upstream trong lúc còn subscriber. Khi complete, error hoặc subscriber cuối rời đi, store giải phóng registry và khôi phục entry chưa có kết quả nếu cần. Một subscriber đang xem game khác vẫn có thể giữ batch hoạt động cho các IDs game đó. Kết quả chỉ áp dụng cho các ID đã query và còn subscriber quan tâm.

Add/Remove bắt đầu bằng việc tách GameId khỏi lượt đọc cũ. Ticket theo từng entry bảo đảm lượt đọc đã khởi hành trước mutation không ghi đè trạng thái đã xác nhận. Việc dọn flight cũ cũng không xóa registry của request mới hơn. Scope session tiếp tục đổi khi logout, token hết hạn, chuyển tài khoản hoặc đăng nhập lại cùng UserId. Subscriber cũ bị hủy hoặc response bị guard bỏ qua.

Home và Catalog dùng batch tối đa 50 IDs. Detail đọc membership cho GameId đang xem. Foreground refresh dùng `visibilitychange` và bỏ qua trigger lặp khi refresh của view còn chạy. Cache giữ giá trị đã xác minh trong lúc refresh. Với batch thành công, ID được hỏi và có trong `savedGameIds` là Saved. ID đã hỏi mà vắng mặt là Not Saved. ID ngoài batch giữ nguyên. Một page Wishlist chỉ xác minh các bookmark có mặt trong page đó. Không có TTL, polling hay lưu cache mới trong browser storage.

## Pagination và focus

Nếu page vượt `totalPages`, giảm về page hợp lệ gần nhất. Nếu page rỗng và count vẫn dương trong giới hạn cũ, thử một page trước đó. Một response không nhất quán sau lần thử giới hạn hiển thị lỗi và Retry. Nếu kết quả xác nhận toàn bộ danh sách rỗng, lần tải tiếp theo bắt đầu ở page 1. Scope và request identity được kiểm tra trước cả lần tải hiệu chỉnh.

Sau Remove thành công, index của item bị xóa chọn item kế tiếp hoặc item trước đó nếu đã ở cuối. Heading có `tabindex="-1"` để phục hồi focus khi cần và giữ nguyên thứ tự Tab. Có live region để thông báo page mới. Background refresh giữ page hiện tại trong lúc tải và không đặt focus intent. Nếu background refresh lỗi, UI giữ nội dung và cung cấp Retry.

## Red/Green và kết quả thực thi

RED trước fix chạy hai spec files với HTTP mocks. **9 failed, 23 passed**. Các case thất bại xác nhận request trùng, thiếu revalidation, 404 sai contract, mất focus và trang rỗng sai. GREEN tập trung đạt **73/73** trước khi thêm case láng giềng cuối danh sách và kiểm tra Retry của background refresh. Full regression trên source cuối đạt **177/177** tại 11 spec files, tăng 22 case so với baseline 155.

| Kiểm tra | Kết quả |
| --- | --- |
| TypeScript Application và Spec | PASS |
| Angular Vitest | 177 passed, 0 failed, 0 skipped |
| Angular Production Build | PASS, initial bundle 314,98 kB và estimated transfer 88,27 kB |
| Browser Bundle Security | PASS. API base `/api/v1` tương đối, không có source maps, API localhost hardcode hoặc dấu hiệu secrets theo scan |
| Backend non-SQL regression | NOT EXECUTED trong bước này. Backend và API contract giữ nguyên |
| Browser focus và E2E độc lập | PENDING |

Regression bao phủ hủy subscriber ở cả hai thứ tự, batch giao nhau, hủy toàn bộ và retry, foreground và route revisit, old batch sau Add và Remove, logout và re-login, case 401, network failure, 404 đúng và sai contract, focus sau Remove ở giữa và cuối, pagination, bounded correction, background success và error. Test Store giữ Search/Filter/Pagination, điều hướng Detail, auth flow, ownership, Checkout và Free Claim.

## Git, database và release safety

Branch `main`, HEAD `caf4272a56e3b6dce9a1e4db6b5cdbfe3fbe2d3e`. Chỉ cập nhật Angular Wishlist state, UI và các specs liên quan, cộng tài liệu này. Staging trống và bốn file `.vs` dirty từ trước giữ nguyên. Không sửa dependency manifests, Backend source, EF Core Migration, SQL guard hay runner.

Không kết nối hoặc ghi SQL Server, apply migration, chạy backup/restore, seed hoặc Live Tests. Đã đối chiếu 127 SHA-256 file của artifact Demo Phase 11 `20261205T021516Z-d4cdcb37`, đích của `latest.txt` và hash của runner cùng migration SQL đã duyệt.

## Giới hạn và Phase 12.4.3

JSDOM xác minh phần tử nhận focus và sự hiện diện của live region. Cần xác minh thao tác bàn phím và thông báo screen reader trên browser thật trong Phase 12.4.4. Hai cửa sổ cùng hiển thị sẽ hội tụ trạng thái khi có lượt revalidation tiếp theo. Cơ chế hiện tại không phát sự kiện đồng bộ giữa tab.

Đề xuất review Phase 12.4.2 trước khi bắt đầu preflight vận hành riêng cho Phase 12.4.3. Theo lần kiểm tra SQL Server gần nhất, Testing còn chặn do `AUTO_CLOSE = ON` trong khi guard yêu cầu `OFF`, exclusive window chưa xác minh, backup readiness và restore rehearsal còn pending. Wishlist migration `20261208081356_AddUserWishlists` chưa apply. Các kết quả Angular trong bước này không xác nhận readiness cho SQL Server hoặc production.
