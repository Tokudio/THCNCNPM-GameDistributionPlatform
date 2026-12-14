# Phase 13.3 · Wallet Backend Foundation

## Baseline và trạng thái

- Branch `main`, HEAD `a220ba1688d517e678fe1a3fe30e127cac493ae9`. Working tree sạch và staging trống lúc preflight.
- Wallet foundation đã triển khai trong Backend. `Wallet:Enabled=false` là cấu hình mặc định. Schema SQL Server, Wallet Checkout và filtered index một Payment `Succeeded` cho mỗi Order còn chờ các bước riêng.
- Source đối chiếu gồm Order creation, Pending reuse, `MockPayment`, Free Claim, `UserLibrary` và download authorization. Các đường này giữ hành vi hiện tại. Không có method hoặc endpoint mới ghi Wallet Payment.

## Files tạo mới

Các tên trong mỗi dòng tương đối so với project được nêu.

| Project | Files |
| --- | --- |
| Domain | `Entities/Wallet.cs`, `Entities/WalletTopupRequest.cs`, `Entities/WalletTransaction.cs`, `Entities/WalletOperation.cs`, `Enums/WalletEnums.cs` |
| Application | `DTOs/WalletDtos.cs`, `Exceptions/WalletException.cs`, `Interfaces/IWalletService.cs`, `Wallet/WalletMoneyPolicy.cs`, `Wallet/WalletOptions.cs`, `Wallet/WalletRequestFingerprint.cs` |
| Infrastructure | `Data/Configurations/WalletConfiguration.cs`, `Data/Configurations/WalletTopupRequestConfiguration.cs`, `Data/Configurations/WalletTransactionConfiguration.cs`, `Data/Configurations/WalletOperationConfiguration.cs`, `Data/Wallet/IWalletDatabaseGuard.cs`, `Data/Wallet/SqlServerWalletBalanceWriter.cs`, `Services/WalletService.cs`, `Services/WalletTopupService.cs`, `Services/WalletOperationService.cs` |
| WebApi | `Controllers/WalletController.cs`, `Controllers/AdminWalletController.cs`, `Hosting/WalletFeatureGate.cs` |
| Infrastructure.Tests | `Wallet/WalletDomainTests.cs`, `Wallet/WalletMappingTests.cs` |
| WebApi.Tests | `Wallet/WalletEndpointTests.cs`, `Wallet/WalletTestHost.cs` |
| Documentation | `docs/phase-13.3-wallet-backend-implementation.md` |

## Files sửa

- Infrastructure `Data/AppDbContext.cs` đăng ký bốn DbSet, SQL Server rowversion, collation VND và fingerprint `binary(32)`.
- WebApi `Program.cs` đăng ký DI và mã lỗi wallet validation. `Exceptions/GlobalExceptionHandler.cs` map Wallet errors sang ProblemDetails. `appsettings.json` đặt flag Wallet OFF.
- WebApi.Tests `Fixtures/CustomWebApplicationFactory.cs` chuyển key-ring repository của test host sang bộ nhớ. Hosted warmup dùng repository này để chạy biệt lập cùng ephemeral data protector. Production key-ring configuration giữ nguyên.

## Domain, schema và tiền tệ

| Entity | Invariant |
| --- | --- |
| `Wallet` | Một ví VND cho mỗi user, tạo từ yêu cầu nạp hợp lệ đầu tiên. Balance và sequence khởi tạo bằng 0. Wallet Frozen chỉ đọc. Balance, sequence và rowversion không có public setter. |
| `WalletTopupRequest` | `Pending → Approved` hoặc `Pending → Rejected`. Hai trạng thái cuối bất biến qua command review. Reviewer, UTC và lý do nếu reject được giữ lại. |
| `WalletTransaction` | Posted ledger append-only. Lưu amount, số dư trước/sau và sequence. Mỗi operation, Top-up hoặc Payment nguồn có tối đa một bút toán. Credit phải cùng ví với Top-up theo FK ghép. |
| `WalletOperation` | Outcome đã commit, UUID v4 theo actor và operation, SHA-256 fingerprint có version và dữ liệu cần tái tạo receipt. |

EF mapping dùng `decimal(18,2)`, PK/FK, CHECK, unique indexes và filtered unique indexes cho các tham chiếu ledger nullable. Tất cả FK Wallet mới dùng `NO ACTION` để tránh cascade paths mới và giữ lịch sử. SQL Server dùng `rowversion` cho Wallet. SQLite kiểm thử dùng concurrency token thường. `AppDbContextModelSnapshot` và migration history chưa cập nhật.

Amount trong DTO là chuỗi JSON. API nhận top-up nguyên VND, từ chối zero, âm, phân số, ký tự sai, vượt miền decimal và currency khác VND. API trả tiền dạng chuỗi với hai chữ số thập phân, ví dụ `"10000.00"`. Mức khuyến nghị là 10.000 VND tối thiểu, 5.000.000 VND mỗi yêu cầu, 10.000.000 VND Credit trong 24 giờ trượt và 20.000.000 VND balance. `WalletOptions` yêu cầu `LimitsApproved` và bốn giá trị explicit hợp lệ trước khi bật. Các số trên chỉ là defaults khuyến nghị và dữ liệu fixture.

## Top-up, authorization và atomic posting

Create khóa account đang active và kiểm tra operation key trong transaction `Serializable`. Khi chưa có ví, transaction thêm Wallet, tạo Pending Top-up rồi ghi receipt. GET ví, lịch sử và Top-up chỉ đọc. Unique `(UserId, Currency)` bảo vệ tạo ví trùng ở database.

Review dùng JWT role Admin hiện hành và kiểm tra lại membership, account, owner và trạng thái trong transaction. Admin không thể tự review. Lấy account locks theo thứ tự cố định, kiểm tra receipt và đọc lại request. Approve kiểm tra hạn mức theo Credit đã post, cộng số dư với SQL writer và ghi ledger, reviewer, quyết định cùng receipt. Reject ghi quyết định và receipt, không tạo Credit.

`SqlServerWalletBalanceWriter` có parameterized Credit và Debit. Debit hiện chỉ là foundation, không có caller checkout. Writer chỉ chạy trên SQL Server với EF connection và explicit transaction `Serializable` hiện hành. `OUTPUT` trả số dư trước/sau, sequence và UTC. Predicate kiểm tra owner, VND, active status, caps hoặc đủ tiền, và giới hạn sequence. Kết quả 0 hàng được phân loại bằng read-only projection trong cùng transaction. Wallet đã tracked bị từ chối ở writer. Insert ledger hoặc receipt thất bại sẽ rollback balance, sequence và quyết định. [EF Core transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions) · [SQL Server OUTPUT](https://learn.microsoft.com/en-us/sql/t-sql/queries/output-clause-transact-sql)

## Idempotency và recovery

- Header `Idempotency-Key` chấp nhận đúng một UUID v4. Fingerprint chuẩn hóa amount, currency, operation, resource và quyết định hoặc lý do theo contract. Unique scope là actor, operation, key.
- Cùng key và fingerprint trả kết quả đã lưu. Replay Create trả `201` và `Pending` của lúc tạo, kể cả Top-up đã được duyệt. Trạng thái hiện tại lấy từ GET chi tiết. Khác fingerprint trả `409 idempotency_key_reused`.
- Business conflict, validation failure và write failure không lưu success receipt. Không có hàng persisted `InProgress`.
- Nếu mất xác nhận commit, dispose context cũ và đọc với context mới trên target đã pin. Có receipt khớp thì trả kết quả gốc. Nếu chưa xác minh được, trả `503 operation_outcome_unknown`. Client có thể kiểm tra hoặc gửi lại bằng cùng key. Chỉ command lấy được khóa và xác minh lại mới có thể ghi. Source không tự retry write. [EF Core connection resiliency](https://learn.microsoft.com/en-us/ef/core/miscellaneous/connection-resiliency#transaction-commit-failure-and-the-idempotency-issue)

## API contracts

Prefix `/api/v1`. Tất cả Wallet API dùng JWT và `Cache-Control: no-store`. Các API ghi và tra receipt cần header key. Lỗi nghiệp vụ dùng ProblemDetails với `code`, validation lỗi dùng ValidationProblemDetails khi model binding từ chối.

| Method và route | Kết quả |
| --- | --- |
| `GET /wallet/my` | `200 WalletSummary`. Khi chưa có ví, `exists=false`, `balance="0.00"`. |
| `GET /wallet/my/transactions` | Trang ledger, cursor theo sequence giảm dần. |
| `POST /wallet/my/topups` | Amount/currency, `201 WalletTopupResponse` và Location. |
| `GET /wallet/my/topups` và `/wallet/my/topups/{id}` | List hoặc detail theo JWT owner. Filter trạng thái tùy chọn ở list. |
| `GET /wallet/my/operations/create-topup` | Receipt theo actor và key. `404` nếu không tìm thấy trong scope. |
| `GET /admin/wallet/topups` và `/admin/wallet/topups/{id}` | List hoặc detail cho Admin, có ID chủ ví và reviewer khi đã review. |
| `POST /admin/wallet/topups/{id}/review` | `approve` hoặc `reject`, reason chỉ dành cho reject. `200 WalletOperationReceipt`. |
| `GET /admin/wallet/operations/review-topup` | Receipt Review theo Admin đã thực hiện và key. |

List tối đa 50 items mỗi page. Top-up dùng cursor theo thời điểm và ID, ledger theo sequence. User đọc dữ liệu cá nhân qua JWT `sub`. Admin role do API kiểm tra. Tạo và review có in-process rate limits theo phân vùng người dùng, lần lượt 10 và 30 mỗi phút.

## Feature gate

Flag OFF trả `404 wallet_unavailable` với caller đã xác thực. Flag ON phải đồng thời đạt local Development hoặc Testing, bên ngoài Published Demo và Verify, cấu hình limits được duyệt, đúng SQL Server instance/catalog cho phép, database writable, migration marker, schema protections và quyền runtime. Guard xác minh target trên chính connection dùng để xử lý. Main, Testing hiện hữu, Demo, RestoreCheck và system catalogs bị chặn theo policy giai đoạn này. Cấu hình bật nhưng không đạt trả `503 wallet_not_ready`. Startup không apply Wallet migration.

## Test evidence

| Hạng mục | Kết quả |
| --- | --- |
| .NET SDK | `10.0.404`. |
| Restore | PASS từ package cache. `NU1900` vì không truy cập được dịch vụ vulnerability metadata của NuGet. |
| Release build | PASS, 0 errors. Có warning `NU1900` như trên. |
| Infrastructure | **161 PASS**, gồm 25 Wallet cases. |
| WebApi | **243 PASS**, gồm 21 Wallet cases. Bao gồm LocalDemoHosting, Orders/Mock Payment, Library và Wishlist regression. |
| Tổng offline | **404 PASS**, 0 failed, 0 skipped trong suite đã lọc. |
| Regression chạy riêng | **87 PASS** cho LocalDemoHosting, Orders/Mock Payment, Library và Wishlist. Các case này đã nằm trong tổng offline. |
| SQL Server atomic update | **NOT LIVE VERIFIED**. |
| SQL Server Live và Concurrency | **NOT EXECUTED**. |
| Angular | **NOT EXECUTED**. |

Wallet cases bao gồm money/domain rules, SQL Server model inspection offline, chặn writer trên SQLite, feature gating, JWT và role, owner scope, frozen wallet, cursor, rolling limit, concurrent requests trên SQLite, replay, fault injection và unknown commit recovery. WebApi test host dùng SQLite in-memory và fake balance writer cùng transaction. Hai cuộc kiểm tra này không cung cấp bằng chứng runtime cho SQL Server locking, SQL command hoặc indexes.

Các lỗi phát hiện và xử lý khi triển khai gồm xung đột tên namespace Wallet, metadata validation của positional DTO records, EF translation của Top-up projection, và test host key-ring warmup cố dùng Windows key store. Debug build bị khóa DLL bởi WebApi đang chạy. Verification dùng Release để không gián đoạn tiến trình hiện có. Test invocation không dùng Windows EventLog provider do sandbox không cấp quyền ghi nguồn log này.

## Bảo toàn dữ liệu và Git

- Không kết nối SQL Server để chạy test hoặc ghi dữ liệu. Main, Testing, Demo và RestoreCheck không nhận schema, migration, seed hoặc cập nhật từ bước này. Hoạt động ghi test chỉ trên fixture SQLite in-memory.
- Published Demo `20261205T021516Z-d4cdcb37` khớp SHA-256 **127/127 tệp**, không có mismatch. Manifest `C82C78418AE05042954D461D654464B98FA632C55C1602F9352A089A0ECD100F`.
- Staging trống. Không commit, push hoặc thay đổi Git history. Hai tracked cache Copilot `CodeChunks.db` và `SemanticSymbols.db` xuất hiện trạng thái dirty trong lượt làm việc. Các cache đó không thuộc patch Wallet và được giữ nguyên.

## Rủi ro còn lại và Phase 13.4

Các giới hạn nghiệp vụ và receipt retention vẫn cần duyệt. In-process rate limiting cần đánh giá lại khi chạy nhiều instances. SQL Server cần xác minh transaction enlistment, apply schema, `OUTPUT`, update locks, duplicate replay và runtime guard trên catalog biệt lập.

Source sẵn sàng cho **review thiết kế migration**, cùng review SQL script, đích cô lập, backup và restore rehearsal sau phê duyệt. Chưa mở Wallet trên bất kỳ database hiện hữu nào. Trước Phase 13.6, Wallet Checkout còn cần một filtered unique index theo `OrderId` cho mọi Payment có `Status = Succeeded`. **Public Production Wallet: NOT READY.**
