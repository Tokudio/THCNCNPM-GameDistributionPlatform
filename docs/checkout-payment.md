# Checkout, Mock Payment và Free Claim

Checkout nhận GUID của một Published Game. Backend lấy giá và Discount từ DB, áp dụng `decimal.Round(price * (100 - discountPercent) / 100m, 2, MidpointRounding.AwayFromZero)` một lần vào giá cuối. `OrderItem` lưu snapshot `GameTitle` và `UnitPrice`. `Order` lưu currency và `TotalAmount`. Phần giảm giá hiển thị được suy ra từ tổng giá gốc trừ tổng tiền đã lưu. Ví dụ Signal Path giá 80.000 VND giảm 25% tạo Order snapshot 60.000 VND.

## Luồng tạo Order

1. Angular gửi `POST /api/v1/orders` với `gameId`. API lấy UserId từ JWT. `OrderService` kiểm tra Checkout gate, active account, game Published và Ownership hiện có.
2. Nếu game đã sở hữu, service trả `409` với `code=game_already_owned`. Nếu có một Pending Order phù hợp, service trả đơn đó qua `200`.
3. Với Order mới, service tạo một OrderItem. Nếu tổng tiền dương, Order giữ `Pending`. Nếu tổng tiền bằng 0, `MarkPaid` gán `Paid`, `PaidAt` và Ownership vào OrderItem trong cùng transaction. Hai trường hợp tạo mới đều trả `201`.
4. Paid Checkout tiếp tục bằng `POST /api/v1/orders/{id}/mock-payment`. Backend xác định amount và currency từ snapshot đang lưu. Thành công tạo Payment Succeeded, gán Order Paid và cấp Ownership. Thất bại tạo Payment Failed, gán Order Cancelled và giữ Library của user.

```mermaid
sequenceDiagram
    actor user as User
    participant spa as Angular
    participant api as OrdersController
    participant order as OrderService
    participant sql as SQL Server
    user->>spa: Chọn Buy game hoặc Claim game
    spa->>api: POST /api/v1/orders với gameId
    api->>order: CreateAsync với UserId từ JWT
    order->>sql: BEGIN Serializable và khóa user active
    order->>sql: Đọc Published Game, Ownership và Pending Order
    alt Pending Order phù hợp đã tồn tại
        order->>sql: COMMIT
        order-->>api: Order hiện có
        api-->>spa: 200 OrderResponse
    else Tổng tiền bằng 0
        order->>sql: Lưu Order Paid, OrderItem và UserLibrary
        order->>sql: COMMIT
        api-->>spa: 201 OrderResponse, Free Claim
    else Tổng tiền dương và Order mới
        order->>sql: Lưu Order Pending và OrderItem snapshot
        order->>sql: COMMIT
        api-->>spa: 201 OrderResponse
        user->>spa: Confirm payment hoặc Simulate failure
        spa->>api: POST mock-payment với outcome
        api->>order: CompleteMockPaymentAsync
        order->>sql: BEGIN Serializable, khóa user và đọc Order
        alt Cùng outcome đã lưu
            order->>sql: COMMIT
            api-->>spa: 200 kết quả đã lưu
        else Success hợp lệ
            order->>sql: Lưu Payment Succeeded, Order Paid và UserLibrary
            order->>sql: COMMIT
            api-->>spa: 200 MockPaymentResponse
        else Failure hợp lệ
            order->>sql: Lưu Payment Failed và Order Cancelled
            order->>sql: COMMIT
            api-->>spa: 200 MockPaymentResponse
        else Order hoặc outcome xung đột
            order-->>api: Conflict, transaction rollback khi dispose
            api-->>spa: 409 ProblemDetails
        end
    end
```

Sơ đồ mô tả luồng hợp lệ và xung đột thanh toán. `OrderService` xử lý Mock Payment và ghi Ownership vào `UserLibraries` trong cùng transaction.

## Transaction và SQL Server Concurrency

- **Atomicity.** `WriteAsync` mở transaction `Serializable`. `SaveChangesAsync` lưu mutation, sau đó `CommitAsync` hoàn tất trước khi API trả response. Exception trước commit khiến transaction chưa commit bị dispose và rollback. Order, Payment và UserLibrary của một lần thanh toán thành công cùng tồn tại sau commit.
- **Consistency.** FK bảo vệ liên kết với OrderItem, unique index bảo vệ một ownership trên mỗi cặp `(UserId, GameId)`. Payment có unique index theo `(OrderId, AttemptNumber)` và `(OrderId, IdempotencyKey)`.
- **Isolation.** SQL Server lấy `UPDLOCK, HOLDLOCK` trên dòng `AspNetUsers` của người gọi để tuần tự hóa checkout writes của cùng user. Các thao tác vẫn có thể chờ lock hoặc gặp deadlock khi tranh chấp dữ liệu và tài nguyên khác.
- **Deadlock và lock timeout.** `OrderService` map SQL Server `1205` và unique violations `2601`/`2627` thành `409`. Test hiện có về `1222` xác nhận service ném `SqlException` khi fixture đặt lock timeout, chưa ghi Order và request mới có thể tiếp tục sau khi nhả lock. Checkout hiện không có mapping riêng từ `1222` sang `409`. Nếu lỗi truyền tới global handler, nó đi theo nhánh `500` chung.

## Idempotency và môi trường

Server sinh khóa `mock:{order.Id:N}` và dùng `AttemptNumber=1`. Gửi lại cùng outcome cho Order đã hoàn tất trả kết quả đã lưu. Outcome khác hoặc order không còn đủ điều kiện trả `409`. Với Success mới, game phải còn Published và user chưa sở hữu. Khi client mất phản hồi, kiểm tra Order hoặc replay cùng outcome để đọc kết quả.

Free Claim dùng cùng endpoint tạo Order, kể cả khi giá cuối bằng 0 do Discount. Order được ghi Paid và cấp Ownership ngay. Các write endpoints Checkout, gồm cả Free Claim qua Create, được gate bằng `CheckoutAvailability`. Chúng khả dụng trong Development/Testing, gồm Local Demo Mode, và bị tắt ở Verify, Staging và Production. Các route đọc có quy tắc riêng. Mock Payment ghi dữ liệu mô phỏng, chưa tích hợp nhà cung cấp thanh toán thật.

[OrderService](../backend/src/GameDistributionPlatform.Infrastructure/Services/OrderService.cs) · [OrderPricing](../backend/src/GameDistributionPlatform.Application/Orders/OrderPricing.cs) · [Payment configuration](../backend/src/GameDistributionPlatform.Infrastructure/Data/Configurations/PaymentConfiguration.cs) · [SQL Server checkout tests](../backend/tests/GameDistributionPlatform.WebApi.Tests/SqlServer/SqlServerCheckoutTests.cs) · [SQL Server concurrency tests](../backend/tests/GameDistributionPlatform.WebApi.Tests/SqlServer/SqlServerConcurrencyTests.cs) · [Bằng chứng Phase 10.5](phase-10.5.md) · [Published E2E Phase 11.4](phase-11.4.md).
