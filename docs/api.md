# API Reference

Các bảng ghi route thật, bao gồm `:guid`. Khi gửi request, thay `{id:guid}` hoặc `{gameId:guid}` bằng giá trị GUID. JSON dùng camelCase. `Bearer` yêu cầu người gọi đã xác thực và tài khoản còn active. `Admin` yêu cầu thêm role Admin theo dữ liệu Identity hiện tại. `—` biểu thị request không có body hoặc query DTO tương ứng.

## Quy ước và lỗi

- `200` trả tài nguyên hoặc kết quả hợp lệ. `201` tạo tài nguyên. `204` thành công với body rỗng. Danh sách phân trang dùng `PageResponse<T>` có `pageNumber`, `pageSize`, `totalCount`, `totalPages` và `items`.
- Validation sai trả `400`. Thiếu JWT, JWT không hợp lệ hoặc user inactive trả `401` trên route yêu cầu Bearer. Role không đủ trả `403`. `404` được dùng cho tài nguyên không tồn tại hoặc nằm ngoài phạm vi Ownership. `409` biểu thị xung đột dữ liệu hoặc trạng thái. `429` áp dụng cho Login và Register khi vượt hạn mức.
- Lỗi API dùng `ProblemDetails` hoặc `ValidationProblemDetails` với `traceId`. Lỗi server ngoài các trường hợp được map trả `500` chung. Verify Mode có thể trả `503` cho controller sau khi request đã qua bước định tuyến, giới hạn tốc độ và phân quyền. Health readiness có contract plaintext riêng.
- Các enum trong JSON response dùng số. Giá Catalog là JSON number. Các monetary field được annotate trong Order và Admin Reporting, như `totalAmount`, `unitPrice` và `amount`, xuất dưới dạng JSON string để giữ độ chính xác decimal.

[Program.cs](../backend/src/GameDistributionPlatform.WebApi/Program.cs) · [GlobalExceptionHandler](../backend/src/GameDistributionPlatform.WebApi/Exceptions/GlobalExceptionHandler.cs).

## Authentication

| Method và route | Quyền | Request | Response | Status chính và nghiệp vụ |
|---|---|---|---|---|
| `POST /api/v1/auth/register` | Public | `RegisterRequest` | `UserInfoResponse` | `201` tạo user active và gán role User qua Identity trong một transaction. `400` validation hoặc password policy, `409` email trùng, `429` vượt quota. |
| `POST /api/v1/auth/login` | Public | `LoginRequest` | `AuthResponse` | `200` phát hành access token sau khi xác minh email, password và trạng thái active. `400` validation, `401` xác thực thất bại, `429` vượt quota. |
| `GET /api/v1/auth/me` | Bearer | — | `UserInfoResponse` | `200` trả hồ sơ và roles hiện tại. `401` khi phiên không còn hợp lệ. |

`RegisterRequest` nhận `email` hợp lệ, `password` tối thiểu 8 ký tự và còn qua Identity policy, `confirmPassword` khớp mật khẩu, `displayName` bắt buộc tối đa 100 ký tự. `LoginRequest` nhận `email` và `password`. `UserInfoResponse` gồm `id`, `email`, `displayName` và `roles`. `AuthResponse` gồm `accessToken`, `tokenType` là `Bearer` và `expiresAt`. Angular logout bằng cách xóa session cục bộ.

[AuthController](../backend/src/GameDistributionPlatform.WebApi/Controllers/AuthController.cs) · [AuthService](../backend/src/GameDistributionPlatform.Infrastructure/Services/AuthService.cs) · [Security guide](security.md).

## Public Game Store

| Method và route | Quyền | Request | Response | Status chính và nghiệp vụ |
|---|---|---|---|---|
| `GET /api/v1/games` | Public | Query `GameQuery` | `PageResponse<GameSummaryResponse>` | `200` danh sách Published, `400` query sai. Có tìm theo title, lọc category active, lọc theo giá niêm yết và sắp xếp. |
| `GET /api/v1/games/{id:guid}` | Public | — | `GameResponse` | `200` chi tiết Published gồm media, categories active và `mockPaymentAvailable`. `404` khi game ngoài catalog công khai hoặc ID không tồn tại. |

Query trang mặc định `pageNumber=1`, `pageSize=12`. Phạm vi lần lượt là 1–1.000.000 và 1–50. `search` tối đa 200 ký tự. `categoryId` là GUID. `minPrice`/`maxPrice` trong khoảng 0–9999999999999999.99, với min ≤ max. `sort` nhận `Newest=0`, `Title=1`, `PriceAsc=2` hoặc `PriceDesc=3`. `AdminGameQuery` bổ sung `status`.

[GamesController](../backend/src/GameDistributionPlatform.WebApi/Controllers/GamesController.cs) · [Game DTOs](../backend/src/GameDistributionPlatform.Application/DTOs/GameDtos.cs).

## Categories

| Method và route | Quyền | Request | Response | Status chính và nghiệp vụ |
|---|---|---|---|---|
| `GET /api/v1/categories` | Public | — | `CategoryResponse[]` | `200` danh mục active. |
| `GET /api/v1/categories/{id:guid}` | Public | — | `CategoryResponse` | `200` danh mục active, `404` nếu inactive hoặc vắng mặt. |
| `GET /api/v1/admin/categories` | Admin | — | `CategoryResponse[]` | `200` gồm cả inactive, `401` hoặc `403` theo phiên và role. |
| `GET /api/v1/admin/categories/{id:guid}` | Admin | — | `CategoryResponse` | `200` gồm chi tiết inactive, `401`, `403`, `404`. |
| `POST /api/v1/categories` | Admin | `SaveCategoryRequest` | `CategoryResponse` | `201` và Location trỏ đến Admin detail. `400`, `401`, `403` hoặc `409`, gồm trường hợp slug trùng. |
| `PUT /api/v1/categories/{id:guid}` | Admin | `SaveCategoryRequest` | `CategoryResponse` | `200` cập nhật. `400`, `401`, `403`, `404` hoặc `409` nếu trùng slug, sửa slug mặc định hoặc xung đột lưu. |
| `DELETE /api/v1/categories/{id:guid}` | Admin | — | Rỗng | `204` xóa category đủ điều kiện. `401`, `403`, `404` hoặc `409` nếu mặc định, đã gán game hay xảy ra xung đột. |

`SaveCategoryRequest` nhận `name` tối đa 100, `slug` tối đa 150, `description` tùy chọn tối đa 1000 ký tự và `isActive` mặc định true. Slug gồm chữ thường ASCII, chữ số và dấu gạch nối giữa các nhóm. `CategoryResponse` có thêm `id` và `isDefault`.

[CategoriesController](../backend/src/GameDistributionPlatform.WebApi/Controllers/CategoriesController.cs) · [Category DTOs](../backend/src/GameDistributionPlatform.Application/DTOs/CategoryDtos.cs) · [CategoryService](../backend/src/GameDistributionPlatform.Infrastructure/Services/CategoryService.cs).

## Admin Games

| Method và route | Quyền | Request | Response | Status chính và nghiệp vụ |
|---|---|---|---|---|
| `GET /api/v1/admin/games` | Admin | Query `AdminGameQuery` | `PageResponse<GameSummaryResponse>` | `200` truy vấn mọi trạng thái, `400`, `401`, `403`. |
| `GET /api/v1/admin/games/{id:guid}` | Admin | — | `GameResponse` | `200` chi tiết, gồm cả category inactive. `401`, `403`, `404`. |
| `POST /api/v1/admin/games` | Admin | `SaveGameRequest` | `GameResponse` | `201` tạo Draft. `400` validation hoặc category ID không tồn tại, `401`, `403`, `409` khi trùng slug hoặc xung đột dữ liệu. |
| `PUT /api/v1/admin/games/{id:guid}` | Admin | `SaveGameRequest` | `GameResponse` | `200` thay thông tin và hai tập Categories/Media theo payload. `400`, `401`, `403`, `404`, `409`. |
| `PATCH /api/v1/admin/games/{id:guid}/status` | Admin | `UpdateGameStatusRequest` | `GameResponse` | `200` gán trạng thái hợp lệ, kể cả khi không cần thay đổi. `400`, `401`, `403`, `404`, `409` khi xung đột lưu. |

`SaveGameRequest` yêu cầu `title` và `slug` tối đa 200 ký tự, `description`, `price` không âm với giá trị tối đa 9999999999999999.99 và tối đa hai chữ số thập phân, `currency` gồm ba chữ in hoa mặc định `VND`, `discountPercent` từ 0 đến 100. `categoryIds` và `media` mặc định là mảng rỗng, mỗi mảng tối đa 100 mục. Category IDs phải tồn tại, khác nhau, khác GUID rỗng. Admin có thể gán category inactive. Public catalog chỉ hiển thị hoặc lọc theo category active.

Media dùng `mediaUrl` tuyệt đối HTTP(S) tối đa 500 ký tự, `type` là `Image=0` hoặc `Video=1`, `displayOrder` không âm. Cặp type và URL chuẩn hóa phải duy nhất. Các trường tùy chọn gồm `coverImageUrl`, `bannerImageUrl`, `trailerUrl`, `publisher`, `developer`, `releaseDate`, `minimumRequirements`, `recommendedRequirements`. URL yêu cầu host, không nhận thông tin đăng nhập trong URL. `UpdateGameStatusRequest` nhận `status` là `Draft=0`, `Published=1` hoặc `Archived=2`.

Ví dụ body hợp lệ để tạo Draft:

```json
{
  "title": "Signal Path",
  "slug": "signal-path",
  "description": "Điều phối các trạm chuyển tiếp hư cấu.",
  "price": 80000,
  "currency": "VND",
  "discountPercent": 25,
  "categoryIds": [],
  "media": []
}
```

`GameSummaryResponse` gồm ID, title, slug, price, currency, discount, status, cover và timestamps. `GameResponse` bổ sung description, banner/trailer, metadata phát hành/yêu cầu hệ thống, `categories` và `media`. `mockPaymentAvailable` chỉ được gán trong public Game Detail.

[AdminGamesController](../backend/src/GameDistributionPlatform.WebApi/Controllers/AdminGamesController.cs) · [GameService](../backend/src/GameDistributionPlatform.Infrastructure/Services/GameService.cs) · [Game DTOs](../backend/src/GameDistributionPlatform.Application/DTOs/GameDtos.cs).

## Orders

| Method và route | Quyền | Request | Response | Status chính và nghiệp vụ |
|---|---|---|---|---|
| `POST /api/v1/orders` | Bearer | `CreateOrderRequest` | `OrderResponse` | `201` tạo Order mới hoặc Free Claim. `200` tái sử dụng Pending Order cùng game. `400` body/ID sai, `401`, `403` khi Checkout gate tắt, `404` nếu game vắng mặt hoặc chưa Published, `409` nếu đã sở hữu hoặc xung đột. |
| `GET /api/v1/orders/my` | Bearer | Query `OrderQuery` | `PageResponse<OrderSummaryResponse>` | `200` đơn của người gọi, `400` query phân trang sai, `401`. |
| `GET /api/v1/orders/{id:guid}` | Bearer | — | `OrderResponse` | `200` chi tiết đơn của người gọi, `401`, `404` nếu đơn vắng mặt hoặc của user khác. |

`CreateOrderRequest` chỉ nhận `gameId`, GUID khác rỗng. `OrderQuery` dùng `pageNumber` và `pageSize` như Catalog. `OrderResponse` trả `id`, `orderCode`, `status`, `currency`, `createdAt`, `paidAt`, `originalAmount`, `discountAmount`, `totalAmount`, `items`, `paymentStatus`, `paymentMessage`, `ownershipGranted`, `mockPaymentAvailable`. Mỗi item gồm `gameId`, `gameTitle`, `coverImageUrl`, `categories` và `unitPrice`. Giá được lấy từ snapshot của Order/OrderItem, không lấy từ body client.

## Payments

| Method và route | Quyền | Request | Response | Status chính và nghiệp vụ |
|---|---|---|---|---|
| `POST /api/v1/orders/{id:guid}/mock-payment` | Bearer | `MockPaymentRequest` | `MockPaymentResponse` | `200` xử lý Success, Failure hoặc replay outcome đã lưu. `400` body sai, `401`, `403` khi gate tắt, `404` nếu ngoài Ownership của Order, `409` nếu kết quả khác outcome đã lưu hoặc Order/Game không còn đủ điều kiện. |

`MockPaymentRequest` chỉ nhận `outcome` là `Success=0` hoặc `Failure=1`. Cả request tạo Order và Mock Payment đều từ chối field JSON ngoài DTO. `MockPaymentResponse` gồm `orderId`, `orderStatus`, `paymentStatus`, `currency`, `amount` dạng string và `message`. Failure được mô phỏng vẫn trả `200` với `orderStatus=2` và `paymentStatus=2`. Free Claim thực hiện qua Order, không có Payment record riêng.

Ví dụ response Success với dữ liệu minh họa:

```json
{
  "orderId": "aaaaaaaa-1111-4111-8111-aaaaaaaaaaaa",
  "orderStatus": 1,
  "paymentStatus": 1,
  "currency": "VND",
  "amount": "60000.00",
  "message": "The simulated payment succeeded. No money was charged."
}
```

[OrdersController](../backend/src/GameDistributionPlatform.WebApi/Controllers/OrdersController.cs) · [Order DTOs](../backend/src/GameDistributionPlatform.Application/DTOs/OrderDtos.cs) · [Checkout & Payment](checkout-payment.md).

## My Library và Secure Download

| Method và route | Quyền | Request | Response | Status chính và nghiệp vụ |
|---|---|---|---|---|
| `GET /api/v1/library/my` | Bearer | Query `LibraryQuery` | `PageResponse<LibraryGameResponse>` | `200` quyền sở hữu của người gọi, kể cả game Archived. `400` query sai, `401`. |
| `GET /api/v1/library/my/{gameId:guid}` | Bearer | — | `LibraryGameDetailResponse` | `200` chi tiết Owned Game. `401`, `404` với `code=library_game_not_found` khi không tìm được game thuộc thư viện. |
| `GET /api/v1/library/my/{gameId:guid}/download-info` | Bearer | — | `LibraryDownloadInfoResponse` | `200` với cờ available hoặc unavailable sau khi kiểm tra Ownership. `401`, `404` nếu chưa sở hữu. |
| `GET /api/v1/library/my/{gameId:guid}/download` | Bearer | — | Stream `application/zip` | `200` với attachment filename. `401` nếu thiếu phiên hợp lệ. `404` nếu chưa sở hữu hoặc gói không sẵn sàng, phân biệt bằng `code`. |

`LibraryQuery` có phân trang như Catalog và `search` theo title tối đa 200 ký tự. Library DTOs dùng `gameId`, metadata hiện tại, `acquiredAt`, danh sách category names active và `isOwned`. Download Info gồm `gameId`, `isOwned`, `isDownloadAvailable`, `fileName`, `fileSize` tính bằng byte và `message`.

[LibraryController](../backend/src/GameDistributionPlatform.WebApi/Controllers/LibraryController.cs) · [Library DTOs](../backend/src/GameDistributionPlatform.Application/DTOs/LibraryDtos.cs) · [Library & Secure Download](library-download.md).

## Admin Dashboard

| Method và route | Quyền | Request | Response | Status chính và nghiệp vụ |
|---|---|---|---|---|
| `GET /api/v1/admin/dashboard/summary` | Admin | — | `DashboardSummaryResponse` | `200` số liệu games, categories, users, orders, doanh thu theo currency và tối đa năm đơn gần nhất. `401`, `403`. |

Revenue gộp theo currency từ Order Paid hợp lệ, gồm free claim tổng 0 và đơn dương có Payment Succeeded khớp số tiền và currency. Chuỗi doanh thu ngày dùng bảy ngày UTC. Các cờ đếm riêng ghi Orders Paid chưa xác minh hoặc thiếu `paidAt`.

## Admin Orders

| Method và route | Quyền | Request | Response | Status chính và nghiệp vụ |
|---|---|---|---|---|
| `GET /api/v1/admin/orders` | Admin | Query `AdminOrderQuery` | `PageResponse<AdminOrderSummaryResponse>` | `200` tìm theo order GUID chính xác hoặc order code/tên/email, lọc trạng thái và sort. `400`, `401`, `403`. |
| `GET /api/v1/admin/orders/{id:guid}` | Admin | — | `AdminOrderDetailResponse` | `200` chi tiết order, items và payment attempts. `401`, `403`, `404`, `409` nếu deadlock trong lúc đọc. |

`AdminOrderQuery` dùng phân trang, `search`, `status`, `paymentStatus` và `oldestFirst`. Chi tiết chứa `order`, `paidAt`, `items`, `payments`, `originalAmount`, `discountAmount`. Payment records của Admin detail chỉ có attempt number, status, method, currency, timestamps và amount.

## Admin Users

| Method và route | Quyền | Request | Response | Status chính và nghiệp vụ |
|---|---|---|---|---|
| `GET /api/v1/admin/users` | Admin | Query `AdminUserQuery` | `PageResponse<AdminUserSummaryResponse>` | `200` tìm tên/email và lọc role/trạng thái. `400`, `401`, `403`. |
| `GET /api/v1/admin/users/{id:guid}` | Admin | — | `AdminUserDetailResponse` | `200` hồ sơ, role, tổng số đơn và game đã sở hữu. `401`, `403`, `404`. |
| `PATCH /api/v1/admin/users/{id:guid}/status` | Admin | `UpdateAdminUserStatusRequest` | Rỗng | `204` lưu `isActive` hoặc xác nhận trạng thái đã đúng. `400`, `401`, `403`, `404`, `409` khi tự khóa, còn một Admin active hoặc xảy ra xung đột lưu. |

`AdminUserQuery` dùng phân trang, `search`, `isActive` và `role` (`Admin` hoặc `User`). Payload update là boolean `isActive` bắt buộc. API lấy actor ID từ JWT, kiểm tra lại actor sau khi có khóa dùng chung cho Admin status update.

[AdminDashboardController](../backend/src/GameDistributionPlatform.WebApi/Controllers/AdminDashboardController.cs) · [AdminOrdersController](../backend/src/GameDistributionPlatform.WebApi/Controllers/AdminOrdersController.cs) · [AdminUsersController](../backend/src/GameDistributionPlatform.WebApi/Controllers/AdminUsersController.cs) · [Admin DTOs](../backend/src/GameDistributionPlatform.Application/DTOs/AdminDtos.cs) · [AdminReportingService](../backend/src/GameDistributionPlatform.Infrastructure/Services/AdminReportingService.cs).

## Health Checks

| Method và route | Quyền | Request | Response | Status chính và nghiệp vụ |
|---|---|---|---|---|
| `GET /health/live` | Public | — | `text/plain` | `200 Healthy` khi process phản hồi. |
| `HEAD /health/live` | Public | — | Headers | Cùng status và cache policy như GET, không gửi body. |
| `GET /health/ready` | Public | — | `text/plain` | `200 Healthy` khi probe database thành công, `503 Unhealthy` khi database không truy cập được hoặc Verify Mode. |
| `HEAD /health/ready` | Public | — | Headers | Cùng status và cache policy như GET, không gửi body. |

Hai đường dẫn có `Cache-Control: no-store` và chạy trước JWT lookup. Development có thêm Swagger UI tại `/swagger` và OpenAPI tại `/openapi/v1.json`. Các trang tài liệu runtime này thuộc môi trường Development.

[HealthEndpoints](../backend/src/GameDistributionPlatform.WebApi/Hosting/HealthEndpoints.cs) · [Program.cs](../backend/src/GameDistributionPlatform.WebApi/Program.cs).
