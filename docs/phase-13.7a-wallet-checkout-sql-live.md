# Phase 13.7A – Wallet Checkout SQL Server Live

**GATE 13.7A: FAILED – FIXTURE INTEGRITY.** Production Wallet Checkout đạt các nhóm SQL Live A–K qua hai lượt có bằng chứng. Sandbox vẫn giữ một Mock Payment đối chứng được commit ngoài ý muốn bởi bộ test của lượt trước. Record này làm sai trạng thái Order/Payment của fixture và chặn nghiệm thu Gate. Persistent Wallet vẫn OFF.

## Baseline, phạm vi và kiểm tra trước ghi

- Ngày thực hiện 14/12/2026, múi giờ Asia/Saigon. Branch `main`, HEAD `a220ba1688d517e678fe1a3fe30e127cac493ae9`. Trước Gate có 33 modified, 83 untracked, staging trống và năm file `.vs` dirty.
- Phạm vi phê duyệt giới hạn ghi fixture vào `GameDistributionPlatform_WalletSandbox`. Chỉ dùng TestServer in-memory và Windows Integrated Authentication qua local Shared Memory. Giữ lại fixtures của mỗi RunId cho audit.
- SQL Server `LAPTOP-UI1V2NBG`, default instance `MSSQLSERVER`, SQL Server 2022 Express 64-bit `16.0.1000.6`. Sandbox ID `44`, GUID `6A570BCC-EC63-4396-84A9-354AD52746A7`, `ONLINE`, `MULTI_USER`, `READ_WRITE`, SIMPLE, compatibility 160, RCSI ON, AUTO_CLOSE/AUTO_SHRINK OFF, snapshot isolation OFF, dbo và MDF/LDF riêng. Preflight có khoảng 28,8 GB trống.
- Canonical JSON và SHA-256 dùng lại truy vấn Gate B2 với cùng thứ tự thuộc tính, thứ tự hàng và UTF-8. Metadata xác nhận năm EF migrations, bốn Wallet tables, PK/FK/CHECK/indexes, Wallet RowVersion, decimal precision và filtered index `IX_Payments_OrderId_Succeeded`.

| Fingerprint | SHA-256 trước và sau |
| --- | --- |
| Sandbox schema | `0DB0A6D8AE5F656F91FBC9AF488A44D741D8AE5D5049257C9B6C237A0F14A3B9` |
| Sandbox history | `F11882EFF777A34633A5348DECFB8EDF4FFBC8A86472B888D39E29AE3AF4A555` |
| Wallet RestoreCheck schema | `5D0EBFAB28418D1182F3BA3A4EC0C54DFE460F735BDD0EE15A029BA2CD2B619A` |
| Wallet RestoreCheck history | `A70895E1729F25310C2C70F853161F49AB6F7FC2EA4FFE34A3251744707ED646` |

## Recovery và dữ liệu đã có

Backup Gate C đã qua SHA-256 `929180B55E9B83CF01F62A6BE29781521B0582FD4AB4970A965E2CF28A343B7B` trong preflight và teardown. `msdb` khớp BackupSetGUID `BBB1255C-20A2-40AE-9802-DC95D3928CDA`, Full COPY_ONLY có checksum và restore rehearsal vào đúng Wallet RestoreCheck ID `45`. RestoreCheck còn ONLINE, đúng ba migrations đến Wishlist, không có Wallet tables và MDF/LDF tách riêng. Backup là checkpoint trước Wallet migrations. Gate này chỉ đọc recovery evidence.

Hai RunId Gate D `378cf4b6-37d7-440d-bf2a-53cb1f162458`, `9fb179bc-b3e3-4841-a97a-96c84b918126` và RunId Gate E `b37e30e6-f942-4283-9512-e9ce4d44741c` được giữ nguyên. Fixture so sánh toàn bộ row đã tồn tại theo khóa chính ở 20 application tables trước và sau mỗi lượt ghi, kể cả shared fixture roles. Số lượng trước Gate là 74 users, 6 games, 23 orders, 20 payments, 33 wallets, 40 ledger entries, 96 operations và 4 UserLibraries.

## TestServer, source review và bằng chứng transaction

- Suite opt-in bằng `GDP_WALLET_CHECKOUT_SQL_LIVE=1` và `GDP_WALLET_CHECKOUT_SQL_RUN_ID`. `GDP_WALLET_SQL_RETAINED_RUN_IDS` liệt kê các lượt đã có dữ liệu. Lượt chạy lại G–K dùng `GDP_WALLET_CHECKOUT_SQL_START_GROUP=G` và log rõ các nhóm trước không chạy trong RunId đó. Test runner dùng `Database=SqlServer&FullyQualifiedName~SqlServerWalletCheckoutTests` và tắt Gate D, Gate E, Legacy SQL flags. Khi tắt opt-in, test báo `NOT RUN`.
- Fixture khóa application lease, kiểm tra SQL sessions, transactions và locks từ bên ngoài, xác minh recovery, metadata, history và retained data trước khi tạo account. Mỗi kết nối EF có identity guard. Pooling, MARS và connection retry đều OFF. Suite chạy tuần tự theo group, trừ các race hai request có giới hạn, timeout và kết nối riêng. Fixture users và games mang prefix theo RunId, các thực thể còn lại truy vết qua FK và operation actor.
- Isolated TestServer dùng production controllers, services, SQL Server provider, SQL Balance Writer, Wallet Feature Gate và ASP.NET Core JwtBearer. Nó tái dùng cấu hình kiểm tra issuer, audience, chữ ký, lifetime với zero skew và đọc lại account/roles bằng Identity. Khóa ký fixture tạm ở memory. Thành phần test host ghép pipeline riêng nên không chạy `Program` startup seeding hoặc mở public listener.
- Review source backend và Angular xác nhận JWT `sub` xác định actor, OrderId lấy từ route, body rỗng và UUID v4 qua `Idempotency-Key`. `Amount` đến từ Order snapshot. `PaymentMethod.Wallet = 2`. Account lock dùng chung với Mock, operation lock đến sau account lock. Giao diện dùng receipt và xác minh Order/Library. Label `Ví (mô phỏng)` có coverage từ Phase 13.6.
- Interceptor đọc được balance đã debit trước EF DML trên cùng `DbConnection` và `DbTransaction`, `@@TRANCOUNT = 1`, `Serializable`. Nó quan sát EF ghi Payment, Order, Library, ledger và receipt trên cùng đối tượng transaction rồi thấy commit. Read-back qua scope mới xác nhận đủ bản ghi. EF savepoints khả dụng, MARS OFF và execution strategy không tự retry. Một race dùng hai TestServers trong cùng process và SQL session ID khác nhau.
- `ANSI_NULLS`, `ANSI_PADDING`, `ANSI_WARNINGS`, `CONCAT_NULL_YIELDS_NULL`, `QUOTED_IDENTIFIER` đều ON, `NUMERIC_ROUNDABORT` OFF. Ở hai lượt có bằng chứng A–K, 668 và 538 samples EF đều báo explicit `ARITHABORT` OFF. `ANSI_WARNINGS ON` ở compatibility 160 làm `ARITHABORT` có hiệu lực, và DML trên filtered index chạy thực tế thành công. [Microsoft Learn – filtered index SET options](https://learn.microsoft.com/en-us/sql/t-sql/statements/create-index-transact-sql#required-set-options-for-filtered-indexes)

## Kết quả SQL Live

| Nhóm | Kết quả có bằng chứng |
| --- | --- |
| A – Success | PASS. HTTP 200, debit 20.000,50 VND trên số dư 50.000 VND, còn 29.999,50 VND. Sequence, một Payment Wallet, một ledger, một ownership và receipt đều xác minh bằng connection mới. |
| B – Snapshot | PASS. Đổi giá catalog fixture thành 999.999 VND sau khi tạo Order. Debit vẫn 20.000,50 VND. Reject body có UserId, Amount, PaymentStatus và object rỗng. |
| C – Eligibility | PASS. Missing Wallet hoặc Order, insufficient balance, frozen, currency khác VND, cancelled, paid/free, already owned và key sai. Owner khác và inactive được kiểm tra thêm ở J. |
| D – Idempotency | PASS. Same key replay và concurrent same key trả receipt gốc, khác Order với cùng key trả 409, khác key cho Paid Order bị từ chối. |
| E – Wallet concurrency | PASS. Cùng Order khác key chỉ một debit. Hai Order cùng ví với đủ tiền ghi sequence liên tục. Nếu chỉ đủ cho một Order, Order còn lại Pending. |
| F – Mock concurrency | PASS. Cả hai thứ tự success, concurrent success qua hai TestServers và concurrent failure. Không thêm debit khi Mock thắng. |
| G – Filtered unique index | PASS ở lượt chạy lại. Mock/Wallet và Wallet/Wallet duplicate Succeeded bị từ chối, Failed và Succeeded có thể cùng tồn tại ở tầng index. Writer SQL thứ hai bị chặn khi Checkout chưa commit và nhận lỗi unique sau commit. Lượt trước để lại một record đối chứng được ghi dưới đây. |
| H – Rollback | PASS 9 điểm. Sau debit, ledger, Payment, Order, UserLibrary, receipt, trước commit, lỗi unique constraint và cancellation. Đọc lại bằng scope mới xác nhận số dư, sequence và state cũ. |
| I – Unknown commit | PASS. Mất HTTP response sau commit, gián đoạn acknowledgment sau SQL commit, và receipt read tạm unavailable. Backend fail-closed với 503 khi chưa biết outcome. Retry cùng key sau khi đọc được trả receipt gốc. |
| J – JWT/Authorization | PASS. Guest, expired, malformed và account bị vô hiệu hóa trả 401. User/Admin khác owner trả 404. Wallet OFF trả 404. Năm protected catalogs trả 503 trên đường GET với cấu hình từ chối và 0 lần mở connection. |
| K – Existing flows | PASS. Create/reuse Order, Mock success/replay, Free Claim, My Library, Admin Order Detail trả Wallet method 2. Download authorization phân biệt owner và non-owner bằng API download-info/download. Không có package binary riêng cho fixture. |

Lượt `1226d2c9-9db5-4f9b-9d0f-59b656344243` có A–F PASS và dừng ở G. Lượt `63b0a68a-3d4c-4154-9440-41b9383e38ba` có G–K PASS, xUnit 1 passed, 0 failed, 0 skipped. Các lượt trước đó có một lỗi audit bảng rỗng trước write, một lỗi định dạng chuỗi whole VND khi cấp credit và một lỗi bộ đo bỏ sót schema `dbo`. Lượt kiểm tra `dbo` đã commit một Wallet Checkout hợp lệ và đối soát đúng.

## Lỗi fixture và hậu kiểm

Trong lượt `1226d2c9-9db5-4f9b-9d0f-59b656344243`, hàm chờ writer thứ hai so sánh `ServerProcessId` dạng `Int32` với `blocking_session_id` SQL dạng `smallint`, bằng so sánh object. Bộ chờ hết hạn và production Wallet transaction rollback. Câu `INSERT` đối chứng chạy bằng autocommit sau khi khóa được giải phóng, để lại Mock Payment `26D202E2-2177-4641-AFAB-75FDB05975C9` trạng thái Succeeded trên Pending Order `B52D15A3-A213-4030-833B-6F303425A15F`. Wallet của fixture còn nguyên 50.000 VND, sequence 1, 0 debit, 0 checkout receipt, 0 ownership. Không có Payment Succeeded thứ hai cho Order đó. Production code không tạo Payment đối chứng này.

Harness đã ép giá trị DMV về `int` và đưa writer đối chứng vào explicit rollback-only transaction. Reconciliation theo RunId nay yêu cầu mọi Payment Succeeded phải có Paid Order và ownership. Lượt sửa đạt G–K. Record của lượt lỗi vẫn tồn tại để audit. Gate này không được duyệt cleanup các record đã commit.

| Dữ liệu | Trước Gate | Sau Gate | Tổng tăng |
| --- | ---: | ---: | ---: |
| Users | 74 | 134 | 60 |
| Games | 6 | 56 | 50 |
| Orders | 23 | 73 | 50 |
| Payments | 20 | 43 | 23 |
| Wallets | 33 | 66 | 33 |
| Ledger entries | 40 | 89 | 49 |
| Operations | 96 | 178 | 82 |
| UserLibraries | 4 | 26 | 22 |
| Top-ups | 52 | 85 | 33 |

| RunId | Users | Games | Orders | Payments | Wallets | Ledger | Operations | Libraries |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `095bfe07-a795-4c62-840e-b36c20f81e1f` | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| `d8b069ff-3149-4df9-b204-c88fd5ae1755` | 3 | 1 | 0 | 0 | 0 | 0 | 0 | 0 |
| `4f150520-f999-48c5-a85d-5c20037fa974` | 3 | 1 | 1 | 1 | 1 | 2 | 3 | 1 |
| `1226d2c9-9db5-4f9b-9d0f-59b656344243` | 28 | 28 | 29 | 16 | 17 | 27 | 44 | 14 |
| `63b0a68a-3d4c-4154-9440-41b9383e38ba` | 26 | 20 | 20 | 6 | 15 | 20 | 35 | 7 |

Hậu kiểm SQL độc lập trên toàn Sandbox xác nhận `21.945.000 − 398.008 = 21.546.992 VND`. Có 0 negative wallets, 0 sequence hoặc balance-chain breaks, 0 wallet mismatches, 0 duplicate ledger operation, 0 duplicate Payment Succeeded theo Order và 0 duplicate ownership. Tất cả 16 Wallet Checkout đã commit trong Gate khớp debit, Payment, receipt và ownership. Hậu kiểm tìm đúng một `Succeeded` trên unpaid Order trong các RunId Gate 13.7A, là record đối chứng mô tả ở trên.

## Build, files và quyết định mở Gate

- .NET Release Build PASS với 0 warnings và 0 errors sau khi phục hồi NuGet assets từ cache. Offline Backend 436/436 PASS, Infrastructure 162 và WebApi 274, 0 failed, 0 skipped. Legacy SQL, Gate D và Gate E ở lượt này **NOT RUN**. Frontend 231/231 là bằng chứng Phase 13.6. Angular giữ nguyên nên lượt này không chạy lại Vitest.
- Thêm `SqlServerWalletCheckoutFixture.cs`, `CheckoutSqlTrace.cs`, `SqlServerWalletCheckoutTests.cs` và `SqlServerWalletCheckoutTests.Transactions.cs`. Chỉnh test harness hiện có trong `SqlServerWalletFixture.cs` và `WalletSqlTestHost.cs`. Source Backend runtime và Angular giữ nguyên.
- Main ID 30, Testing ID 33, Demo ID 42, Demo RestoreCheck ID 43 và Wallet RestoreCheck ID 45 giữ nguyên metadata, history và file paths trước/sau. Guard chỉ cấp kết nối runtime cho Sandbox ID 44. Không migration, seeding qua startup, schema change, backup/restore operation hoặc protected catalog write. Sáu source fingerprints của migrations/snapshot/factory và sáu SQL review artifacts khớp baseline. Published Demo `20261205T021516Z-d4cdcb37` khớp 127/127 SHA-256.
- Staging trống, năm file `.vs` giữ trạng thái dirty, working tree có 33 modified và 88 untracked sau khi thêm báo cáo. Không commit hoặc push. Persistent `Wallet.Enabled=false`.
- Gate 13.7A chưa đạt nghiệm thu do fixture integrity. Giữ Wallet OFF và bảo toàn record để chủ dự án review. Phase 13.7B chờ quyết định riêng về fixture, cùng phê duyệt cho Browser Live E2E. Các giới hạn còn lại gồm hai TestServers cùng process, fault injection mô phỏng gián đoạn transport sau commit, và download chỉ xác minh authorization trên fixture không có binary.
