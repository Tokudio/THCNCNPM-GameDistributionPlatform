# Phase 15 — Reviews & Ratings

## A. Executive Summary

Game Detail hiển thị điểm trung bình, đánh giá phân trang và form dành cho người sở hữu game. Tác giả quản lý đánh giá của mình ngay trên trang.

## B. Git Baseline

Bắt đầu trên `main` tại `0acb2ea24e5161e6997164c496956211d541eaa4` với working tree sạch. Các thay đổi nằm trong working tree và staging trống.

## C. Source Review

Games API giới hạn Store ở game Published. OrderService tạo UserLibrary sau thanh toán hoặc Free Claim. Game Detail dùng Library API để xác định quyền sở hữu. JWT và GlobalExceptionHandler cung cấp identity và ProblemDetails theo conventions hiện có.

## D. GameReview Entity

Lưu GameId, UserId, điểm nguyên 1–5, bình luận tùy chọn tối đa 1.000 ký tự và thời gian tạo hoặc sửa UTC. Domain trim nội dung và chuyển chuỗi trắng thành null.

## E. EF Core Configuration

Khóa ngoại đến Games và AspNetUsers dùng NoAction. CHECK giới hạn điểm. Unique index bảo vệ cặp UserId và GameId. Index thứ hai phục vụ phân trang theo GameId, CreatedAtUtc và Id.

## F. Migration Details

`20261215070015_AddGameReviews` tạo bảng Reviews, hai index và một mục EF history. SQL SHA-256 `C301043AB8FD65E2CF50A943A39F770952E9DB75E03ADDCE2411EC0B03C26D40`. Full COPY_ONLY backup có CHECKSUM đã qua HEADERONLY và VERIFYONLY. Backup set `06f701ef-a202-49a9-a1f1-7120c32661ed`. EF xác nhận model khớp snapshot.

## G. Review Service

IReviewService triển khai đọc và ghi. Query danh sách lấy DisplayName qua JOIN và phân trang trong cơ sở dữ liệu. Danh sách công khai và tạo mới yêu cầu game Published.

## H. Review API

Các route nằm dưới `/api/v1/games/{gameId}/reviews`.

| Method | Suffix | Kết quả |
| --- | --- | --- |
| GET | gốc | Danh sách mới nhất trước, tối đa 50 mục mỗi trang |
| GET | /summary | Điểm trung bình và tổng số đánh giá |
| GET | /my | Đánh giá của người gọi, 204 nếu chưa có |
| POST | gốc | 201 |
| PUT | /{reviewId} | 200 |
| DELETE | /{reviewId} | 204 |

## I. Ownership Authorization

Guest đọc được danh sách và summary. API ghi lấy UserId từ JWT và kiểm tra tài khoản active. Create kiểm tra UserLibrary. Update và Delete đối chiếu tác giả.

## J. Unique Review Constraint

Service trả `409 review_already_exists`. Unique index là lớp bảo vệ cuối cùng khi hai request chạy đồng thời.

## K. Rating Summary

SQL tính AVG và COUNT theo GameId. Game chưa được đánh giá trả hai giá trị bằng 0. UI tải lại summary sau khi ghi thành công.

## L. Angular Review UI

Phần Reviews nằm dưới nội dung Game Detail, dùng Dark Theme và bố cục co giãn. Thẻ review hiển thị tên, sao, bình luận dưới dạng text và thời gian tạo hoặc sửa.

## M. Review Form

Radio có nhãn số sao và textarea có giới hạn 1.000 ký tự. Nút submit yêu cầu điểm hợp lệ và được khóa khi có request đang chạy.

## N. Edit/Delete Behavior

Form chỉnh sửa lấy dữ liệu đang lưu. Xóa cần xác nhận trong dialog. Sau khi thành công, UI đọc lại trạng thái từ Backend. Lỗi API có thông báo tương ứng.

## O. ReviewStore / RxJS

Signals giữ ngữ cảnh game, phiên và số trang trong component. SwitchMap hủy GET cũ. Phản hồi ghi chỉ cập nhật ngữ cảnh yêu cầu ban đầu. Đổi trang tải lại danh sách, giữ summary hiện tại.

## P. Backend Tests

Release build và backend offline regression đạt **475/475** gồm 162 Infrastructure và 313 Web API. Tests mới bao phủ Guest, JWT, Free Claim, ownership, validation, CRUD, concurrent create, phân trang, summary và thông tin công khai. Feed NuGet advisory không truy cập được trong lượt build và phát cảnh báo NU1900.

## Q. Frontend Vitest

TypeScript app/spec, production build và Vitest **243/243** đạt. Hai cảnh báo SCSS budget có từ trước. Suite Reviews kiểm tra điểm, thao tác, dialog, ownership, duplicate, loading, lỗi và đổi game hoặc phiên. Các spec Store, Checkout và Library dùng stub Reviews để bảo toàn phạm vi HTTP của từng suite.

## R. Chrome Main E2E

Guest mở Game Detail, thấy summary và dấu nhắc đăng nhập. List và Summary trả 200. Store có 11 game. Phiên đăng nhập kiểm thử xác minh Login, Library, Notifications, Admin Dashboard. Game chưa sở hữu hiển thị hướng dẫn và API trả `403 review_requires_ownership`. Game đã sở hữu cho phép tạo 5 sao (`201`), sửa thành 4 sao (`200`) và xóa sau xác nhận (`204`). Danh sách hiển thị fixture và summary trở về giá trị trước khi tạo sau khi xóa. Chrome xác nhận Dark Theme và bố cục trong viewport 390 px.

## S. Main Database Preservation

Main có DB ID 30 và GUID `ca3cdd46-1a97-4b70-acbe-2b8feda584b3`. Số dòng và SHA-256 của 22 bảng nghiệp vụ và Identity khớp trước và sau migration. EF history có đúng một mục mới. Lần đọc hậu kiểm đầu dùng danh sách migration cũ. Truy vấn chỉ đọc đã được sửa và xác nhận schema. Sau Chrome E2E, cả 23 mục đối chiếu, gồm EF history, vẫn khớp, và GameReviews có 0 dòng.

## T. Existing Feature Regression

Chrome Main xác minh Store, Login, My Library, Notifications và Admin. Suite offline giữ đầy đủ các test hiện có. Backend Release chạy với môi trường của profile Main trên 5105/7255 và Angular đã chạy sẵn trên 4200.

## U. Files Created/Modified

| Khu vực | File |
| --- | --- |
| Domain | GameReview.cs |
| Application | ReviewDtos.cs, IReviewService.cs, ReviewException.cs |
| Infrastructure | AppDbContext.cs, GameReviewConfiguration.cs, ReviewService.cs, AddGameReviews và EF snapshot |
| Web API và tests | ReviewsController.cs, Program.cs, GlobalExceptionHandler.cs, ReviewEndpointTests.cs |
| Angular | review-api.service.ts, game-reviews component và spec, Game Detail template và component, Store/Library/Checkout specs |
| Tài liệu | phase-15-reviews-ratings.md |

## V. Remaining Issues

Lượt Chrome đầu phát hiện lỗi mã hóa chữ tiếng Việt trong giao diện Reviews. Chuỗi đã được lưu lại bằng UTF-8 và các lượt Chrome, production build và Vitest cuối đều đạt.

## W. Final Acceptance

**PHASE 15 – REVIEWS & RATINGS: MAIN VERIFIED**

## Giải thích cho sinh viên

1. GameReview lưu từng đánh giá để có thể chỉnh sửa, xóa và tính lại điểm.
2. Mỗi Review thuộc một Game và một User. Mỗi Game và User có thể liên kết với nhiều Review.
3. Mỗi cặp User/Game có một đánh giá để một tài khoản chỉ đóng góp một điểm cho game.
4. Unique index kiểm tra cặp khóa tại thời điểm ghi, kể cả khi các request chạy đồng thời.
5. Backend đọc UserLibrary vì client có thể sửa nội dung request.
6. Backend dùng claim sub từ JWT đã xác thực để nhận diện tác giả.
7. SQL dùng AVG và COUNT trên các hàng có cùng GameId.
8. Signals cập nhật giao diện khi kết quả, ngữ cảnh hoặc trạng thái request đổi.
9. Hai request có thể cùng thấy chưa có bản ghi. Test đồng thời xác nhận chỉ một request tạo thành công.
10. Backup có kiểm chứng cho phép khôi phục trạng thái trước migration nếu triển khai gặp lỗi.
