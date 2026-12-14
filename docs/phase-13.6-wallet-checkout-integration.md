# Phase 13.6 – Wallet Checkout Integration

**WALLET CHECKOUT IMPLEMENTATION: OFFLINE VERIFIED**

**WALLET CHECKOUT SQL LIVE: NOT VERIFIED**

## Baseline và phạm vi

- Branch `main`, HEAD `a220ba1688d517e678fe1a3fe30e127cac493ae9`. Working tree đã có source chưa commit của các phase Wallet trước và năm file `backend/.vs` dirty. Staging trống.
- Phạm vi được duyệt gồm Backend, Angular và kiểm thử offline. Phase 13.4 đã kiểm tra Balance Writer và Top-up trên Sandbox. Phase 13.5 đã triển khai Wallet UI và session isolation. Hai kết quả đó là baseline cho phần tích hợp Checkout lần này.
- Trước Phase 13.6, `OrderService` chịu trách nhiệm tạo hoặc tái sử dụng Pending Order, snapshot giá, Free Claim, Mock Payment và cấp UserLibrary. Wallet foundation đã có Balance Writer, ledger và operation receipt. Checkout dùng chung các quy tắc Order và các thành phần Wallet này.

## Transaction, eligibility và bảo toàn dữ liệu

1. `OrdersController` lấy actor từ JWT. Wallet gate kiểm tra feature, môi trường, catalog đã duyệt, phiên bản migration, schema, quyền và unique filtered index `IX_Payments_OrderId_Succeeded`. Index hiện có bao phủ mọi PaymentMethod theo `OrderId` với filter `Status = 1`.
2. Một scoped `AppDbContext` giữ một connection và một explicit `Serializable` transaction. `WalletOperationService` điều phối transaction và gọi các quy tắc Checkout trong `OrderService`. Wallet Checkout, Mock Checkout và Top-up dùng chung account lock `UPDLOCK, HOLDLOCK` trên `AspNetUsers`. Khi luồng Top-up cần khóa hai account, nó lấy khóa theo thứ tự UserId. Wallet Checkout lấy account lock trước khi đọc operation receipt với lock, rồi mới kiểm tra Order, entitlement và Wallet.
3. Checkout yêu cầu account Active, Order đúng chủ sở hữu và Pending, đúng một item, game đủ điều kiện theo quy tắc hiện tại, chưa có ownership hoặc Payment attempt không tương thích. Tiền lấy từ `Order.TotalAmount` dương và `Order.Currency = VND`. Order có tổng bằng 0 tiếp tục dùng Free Claim.
4. `SqlServerWalletBalanceWriter` thực hiện conditional UPDATE có parameter, yêu cầu ví Active, VND và đủ số dư. Cùng câu lệnh cập nhật `Balance` và `LastSequence`, trả balance trước/sau và sequence qua `OUTPUT`. OrderService lấy WalletId bằng projection không tracking để EF không ghi đè balance bằng snapshot cũ.
5. Transaction ghi ledger `PurchaseDebit` với amount, balance trước/sau, sequence, PaymentId, WalletOperationId và thời điểm, Payment `Succeeded` với attempt 1, và WalletOperation receipt. Order đổi sang `Paid` với `PaidAt` và cấp một UserLibrary qua shared transition. `Wallet = 2`, `Mock = 0`, `VnPay = 1`. Các thay đổi EF được lưu một lần bằng `SaveChangesAsync` sau debit rồi commit cùng debit.
6. Nếu ledger, Payment, UserLibrary hoặc receipt insert thất bại, transaction rollback cả debit và Order. Offline fault injection gây lỗi trong `SaveChangesAsync` sau khi balance đã được cập nhật. Insufficient funds trả conflict và không tạo success receipt. Account lock tuần tự hóa thao tác cùng user. Mock success trước khiến Wallet thấy Order đã Paid, Mock failure trước khiến Wallet thấy Cancelled, Wallet success trước khiến Mock không tạo attempt khác. Checkout vẫn có các ràng buộc unique Payment, ledger và UserLibrary ở tầng Database.

## HTTP contract, idempotency và khôi phục

| Operation | Request | Thành công |
| --- | --- | --- |
| `POST /api/v1/orders/{id}/wallet-payment` | JWT, Order GUID trên route, `Idempotency-Key` UUID v4, body rỗng | `200` và receipt |
| `GET /api/v1/wallet/my/operations/wallet-checkout` | JWT, `Idempotency-Key` UUID v4 | `200` và receipt của actor |

Các action Wallet trả `Cache-Control: no-store`. Receipt gồm `id`, `orderId`, `paymentId`, `walletTransactionId`, `amount`, `currency`, `balanceAfter`, `orderStatus`, `paymentStatus`, `ownedGameId` và `completedAtUtc`. `amount` và `balanceAfter` là JSON string canonical. `ProblemDetails` dùng machine-readable code để phân biệt `wallet_unavailable`, `wallet_not_ready`, Order không tồn tại hoặc thuộc actor khác, Paid/Cancelled, ví không đủ tiền hoặc bị khóa, xung đột key, xung đột thao tác và `operation_outcome_unknown`.

- Operation được scope theo actor, `WalletCheckout` và key. Fingerprint versioned ràng buộc OrderId. Cùng key và Order trả receipt gốc từ ledger và Payment dù số dư hiện tại đã đổi. Cùng key cho Order khác trả `409 idempotency_key_reused`. Key mới cho Order đã Paid trả business conflict.
- Nếu commit có outcome chưa rõ, coordinator dispose context cũ, mở một scope mới, xác minh target đã ghim và đọc receipt bằng deadline độc lập. Trả receipt sau khi kiểm tra fingerprint, hoặc `503 operation_outcome_unknown` khi chưa thể xác minh. SQL conflict trước commit yêu cầu xử lý lại với cùng key theo quyết định của người dùng. Luồng này không tự chạy lại transaction.

## Angular, session và reporting

- Checkout mặc định giữ luồng Mock. Khi chọn Ví, UI lấy Wallet Summary qua API, hiển thị trạng thái và giá Order snapshot theo định dạng VND `string`/`BigInt`. Feature OFF, ví Frozen, ví chưa có và số dư thấp đều có trạng thái riêng. Link nạp tiền là thao tác chủ động của người dùng.
- Xác nhận có điểm focus bàn phím. Trong lúc submit, UI khóa double click và phương thức Mock cho cùng Order. UI giữ nguyên số dư cho đến khi có dữ liệu backend mới.
- Khi nhận receipt, UI lấy lại Order và Library Detail. Chỉ hiển thị thành công sau khi Order `Paid` với Payment `Succeeded` bằng Wallet và Library xác nhận đúng game đã owned. Sau đó Wallet Summary được làm mới một lần. Nếu một lượt đọc thất bại, UI cho kiểm tra lại Order và Library mà không gửi debit nữa.
- Timeout hoặc outcome chưa rõ vẫn giữ key trong memory của phiên. Có thể tra receipt, kiểm tra Order/Library, hoặc chủ động gửi lại cùng key. Full reload làm mất key và lần mở trang tiếp theo đọc lại Order. Logout hoặc đổi account hủy request cũ và xóa correlation state. Mọi callback thanh toán kiểm tra session trước khi cập nhật UI.
- Admin nhận diện `Ví (mô phỏng)`. Dashboard ghi rõ doanh thu bao gồm thanh toán mô phỏng và giữ công thức hiện có. Order History và quyền tải dựa trên Order và UserLibrary thật ở tầng lưu trữ.

## Files triển khai trong Phase 13.6

| Layer | Thêm | Chỉnh |
| --- | --- | --- |
| Domain/Application |  | `PaymentMethod.cs`, `OrderDtos.cs`, `WalletDtos.cs`, `IWalletService.cs`, `WalletRequestFingerprint.cs` |
| Infrastructure | `CheckoutAccountLock.cs`, `WalletCheckoutService.cs` | `IWalletDatabaseGuard.cs`, `OrderService.cs`, `WalletOperationService.cs` |
| WebApi |  | `OrdersController.cs`, `WalletController.cs`, `WalletFeatureGate.cs`, `Program.cs` |
| Backend tests | `WalletCheckoutTests.cs` | `WalletTestHost.cs` |
| Angular core | `wallet-checkout-store.ts` | `order.models.ts`, `wallet.models.ts`, `wallet-api.service.ts`, `wallet-store.ts` |
| Angular features | `wallet-payment.ts`, `wallet-payment.html`, `wallet-payment.scss`, `wallet-checkout.spec.ts` | `checkout-state.ts`, `order-checkout.ts`, `order-checkout.html`, `order-checkout.scss`, `payment-result.ts`, `payment-result.html`, `admin-presentation.ts`, `dashboard.html` |

## Verification và giới hạn

| Hạng mục | Kết quả |
| --- | --- |
| .NET Release Build | PASS, 0 warnings và 0 errors |
| Infrastructure offline | 162/162 PASS |
| WebApi offline | 274/274 PASS, gồm 27 cases mới |
| Backend offline tổng | 436/436 PASS, từ baseline 409 |
| TypeScript application/spec | PASS cả hai |
| Angular production build | PASS, initial 321,68 kB. Cảnh báo SCSS `game-catalog` có trước, vượt budget 86 bytes |
| Vitest | 231/231 PASS, từ baseline 219, gồm 12 Wallet Checkout cases mới |
| Chrome headless, production bundle và HTTP mock | PASS cho Wallet, focus, xác minh Order/Library, refresh balance, timeout và tra receipt, Feature OFF và Mock fallback. Layout 390 px không cuộn ngang |

WebApi offline sử dụng SQLite với Balance Writer mô phỏng và transaction fault injection. Test bao phủ success, JWT, owner, eligibility, snapshot pricing, replay, xung đột khóa, chạy đồng thời, rollback sau debit, unknown commit trước/sau, Feature OFF, Wallet chưa sẵn sàng và unique index. Vitest dùng Angular HTTP testing để kiểm tra payload, double click, timeout, same-key retry, verify Order/Library, refresh và session isolation. Chrome phục vụ API giả từ loopback bằng dữ liệu trong memory và dùng Chrome profile tạm.

Phase này không mở kết nối SQL Server. Main, Testing, Demo, RestoreCheck và Wallet Sandbox được giữ ngoài phạm vi thao tác. Persistent `Wallet.Enabled` vẫn `false`. Hai migration cùng designer, EF snapshot và offline factory khớp sáu SHA-256 baseline. Published Demo khớp đủ 127 SHA-256 theo release manifest. Angular build ghi vào `frontend/dist/frontend`, dùng `/api/v1` tương đối và không phát sinh source maps. Staging trống, năm file `.vs` giữ trạng thái dirty ban đầu, không commit hoặc push.

Phase 13.7 cần phê duyệt riêng để kiểm tra lock trên SQL Server cùng driver và isolation thật, Mock/Wallet và Wallet/Wallet concurrency, filtered index và effective permissions, fault injection sau UPDATE, unknown commit bằng kết nối mới, JWT HTTP E2E trên Sandbox và bảo toàn DB sau diễn tập. Tính đúng của một lần commit và rollback trên SQL Server ở trạng thái **NOT VERIFIED**.
