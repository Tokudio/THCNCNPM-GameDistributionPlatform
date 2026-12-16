# Phase 15.1 — Reviews & Ratings

## A. Executive Summary

Game Detail gửi đúng URL, nhưng tiến trình Web API đang phục vụ một bản Debug cũ thiếu ReviewsController. Bản Debug Main đã được build và khởi động lại. Giao diện hiển thị độc lập kết quả danh sách, điểm tổng hợp và đánh giá cá nhân.

## B. Bug Reproduction

Ngày 16/12/2026, Chrome mở Store Catalog, chọn Tiny Tactics rồi vào Game Detail. Trang hiện “Không tải được đầy đủ đánh giá.” Nhấn “Thử lại” gửi lại List và Summary, và cả hai vẫn trả 404.

## C. Chrome Network Evidence

GameId lấy từ Store là `a2e7ccdb-9d2f-48ab-9179-d3675f63e20d`. Các đường dẫn bên dưới cùng bắt đầu bằng `http://localhost:4200/api/v1/games/{gameId}/reviews`.

| Request trước khi sửa | Status | Thời gian probe trong Chrome | Body / Content-Type / Location |
| --- | --- | --- | --- |
| GET `?pageNumber=1` | 404 | 22,4 ms | Rỗng / không có / không có |
| GET `/summary` | 404 | 22,2 ms | Rỗng / không có / không có |
| GET `/my` ở phiên Guest | 404 | 22,7 ms | Rỗng / không có / không có |

Chrome Console ghi `Failed to load resource: the server responded with a status of 404 (Not Found)`. Phiên cũ chạy dưới Visual Studio Debug Console và không có file stdout của phiên đó trong tác vụ này. Các bằng chứng từ Kestrel trước sửa là phản hồi 404 rỗng, HTTP 307 và OpenAPI thiếu route. Log của phiên mới ghi nhận hai cổng lắng nghe và truy vấn EF trên `dbo.GameReviews` trong khi kiểm thử. File stderr của phiên mới rỗng.

## D. Backend Process & Ports

Ban đầu PID `16772` giữ HTTP 5105 và HTTPS 7255, chạy `bin/Debug/net10.0/GameDistributionPlatform.WebApi.exe` dưới Visual Studio. Angular PID `8260` giữ 4200. PID `23868` thay PID API cũ bằng bản đã build tại `bin/Debug/local-main`, chạy với biến môi trường của profile `GameDistributionPlatform (Main)`. Angular PID `8260` tiếp tục phục vụ.

## E. Direct API vs Proxy Results

| Đường gọi | List / Summary / My trước sửa | List / Summary / My sau sửa ở phiên Guest |
| --- | --- | --- |
| HTTP 5105 | 307 / 307 / 307 sang HTTPS 7255 | 200 / 200 / 401 |
| HTTPS 7255 | 404 / 404 / 404 | 200 / 200 / 401 |
| Angular proxy 4200 | 404 / 404 / 404 | 200 / 200 / 401 |

Dữ liệu sau sửa của Tiny Tactics là `items: []`, `totalCount: 0`, `totalPages: 0` và `averageRating: 0`, `totalReviews: 0`. List và Summary trả `application/json; charset=utf-8`. My trả `application/problem+json` khi Guest.

## F. Root Cause

OpenAPI của PID cũ không có các route Reviews. DLL trong thư mục Debug mà tiến trình đó dùng có thời gian sửa 14/12/2026 và không chứa type `ReviewsController`. Phiên Phase 15 ngày 15/12 dùng binary mới có controller. Ngày 16/12, tiến trình quan sát được chạy từ thư mục Debug cũ. Không có bằng chứng về thao tác cụ thể đã khởi chạy phiên đó.

SQL Server xác nhận đúng `GameDistributionPlatformDb` và migration `20261215070015_AddGameReviews` đã có. Bảng Reviews có một bản ghi từ trước tác vụ. Tiny Tactics có danh sách rỗng hợp lệ sau khi API đúng được khởi động.

## G. Files Modified

- `review-api.service.ts`
- `game-reviews.ts` và `game-reviews.html`
- `game-reviews.spec.ts`
- `ReviewEndpointTests.cs`
- Báo cáo này

## H. Backend Fix

Build bản Web API từ HEAD hiện tại và xác nhận binary chứa ReviewsController trước khi thay tiến trình. Chỉ dừng PID Web API đã xác minh. Build thêm output Debug mặc định để đồng bộ artifact dùng trong Visual Studio. Business rules và schema giữ nguyên trong lượt sửa.

## I. Frontend Fix

Danh sách, Summary và My có trạng thái tải riêng. Nút Thử lại chỉ gọi lại phần lỗi. Kiểm tra cấu trúc JSON trước khi render và chỉ xem `204` của My là chưa có đánh giá. Kết quả My lỗi giữ ẩn các thao tác ghi. Đổi game hoặc phiên hủy yêu cầu đọc cũ và loại kết quả đến muộn.

## J. Empty/Error State

Danh sách rỗng hợp lệ hiển thị “Chưa có đánh giá nào. Hãy là người đầu tiên đánh giá game này!” Lỗi chỉ xuất hiện ở phần có request thất bại hoặc payload không hợp lệ. Trong Chrome, chặn tạm request List vẫn để Summary hiện, rồi gỡ chặn và nhấn Thử lại để khôi phục Empty State.

## K. Guest Test

Chrome thấy Empty State, List và Summary trả 200, My trả 401. Giao diện hướng dẫn đăng nhập và ẩn form ghi.

## L. Authenticated User Test

Chrome đăng nhập thành công với HTTP 200, xác nhận phiên qua `/auth/me` và quay về Store. Sau khi tải lại Game Detail, phiên vẫn được khôi phục và form đúng với game đã sở hữu. Endpoint My trả 204 cho game chưa có đánh giá của tài khoản.

## M. Review Create/Edit/Delete

Chrome tạo fixture 5 sao qua form và nhận 201. Bình luận fixture xuất hiện trong danh sách và summary tăng đúng một lượt. Sửa xuống 4 sao trả 200, điểm trên giao diện và summary cập nhật. Xóa qua dialog trả 204, My trả lại 204 và Summary trở về giá trị trước test.

## N. Ownership Verification

Trên Chrome Main, game chưa sở hữu hiển thị hướng dẫn sở hữu và không có form. Backend từ chối POST với `403 review_requires_ownership`. Các trường hợp sửa hoặc xóa của người khác được kiểm tra trong suite offline.

## O. Backend Tests

Offline **477/477** đạt, gồm 162 Infrastructure và 315 Web API. Hai test bổ sung kiểm tra JSON rỗng, Summary bằng 0, My 401/204 và ProblemDetails 404 cho game không tồn tại trên route có đăng ký. Các test cũ vẫn chạy, gồm ghi đánh giá, authorization, phân trang và concurrent create.

## P. Frontend Vitest

TypeScript app/spec và Angular Production Build đạt, còn hai cảnh báo SCSS budget có từ trước. Vitest đạt **246/246**. Các test bổ sung mô phỏng route 404, retry, lỗi My khi khôi phục phiên và payload Summary sai. Lượt production build đầu phát hiện lỗi thu hẹp kiểu trong template. Các nhánh template được sửa và build lại thành công.

## Q. Chrome Main Regression

Store hiển thị 11 game Published. Games và Categories trả 200, Categories có 8 mục. Game Detail, Reviews, Login, Library, Notifications, Admin Dashboard, Admin Orders và Wishlist đạt. Danh sách Orders cá nhân được xác minh qua API từ phiên Chrome đã đăng nhập và trả 200.

## R. Database Preservation

Baseline được chụp trên `LAPTOP-UI1V2NBG\MSSQLSERVER`, DB ID 30 và GUID `ca3cdd46-1a97-4b70-acbe-2b8feda584b3`. Sau E2E, cả 24 mục đối chiếu số dòng và SHA-256 đều khớp, gồm Identity, catalog, order, payment, UserLibrary, Notifications, Wallet, GameReviews và EF history. Bản ghi Review có sẵn vẫn còn nguyên. GameReviews có 1 dòng trước và sau, EF history có 8 dòng.

## S. Git Safety

Nhánh `main`, HEAD `0b26ef41897a8319fdd2d578cf3aa398e3734768`. Bốn file `.vs` dirty từ trước tác vụ. Staging trống. Không có commit, push hoặc migration mới.

## T. Final Acceptance

**PHASE 15.1 – REVIEWS & RATINGS: MAIN BUG FIXED & VERIFIED**
