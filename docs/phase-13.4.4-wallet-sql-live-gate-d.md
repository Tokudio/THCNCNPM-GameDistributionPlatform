# Phase 13.4.4 · Wallet SQL Server Live Gate D

**GATE D: PASS.** Lượt cuối đạt 15/15 Wallet SQL Server Live tests. Offline Backend đạt 409/409. Đối soát độc lập cả hai RunId đạt. Dữ liệu test được giữ trên Wallet Sandbox. Wallet mặc định OFF. Gate E chờ phê duyệt riêng.

## Phạm vi, Git và database identity

- `main`, HEAD `a220ba1688d517e678fe1a3fe30e127cac493ae9`. Staging trống. `git diff --check` PASS. Giữ nguyên source ứng dụng, migrations, ModelSnapshot, SQL artifacts, các báo cáo Gate trước và năm tracked `.vs` đã dirty.
- Chỉ Wallet Sandbox được phép ghi fixture. `LAPTOP-UI1V2NBG`, default instance `MSSQLSERVER`, SQL Server 2022 Express 64-bit `16.0.1000.6`. Windows Integrated Authentication, NTLM qua Shared Memory.
- `GameDistributionPlatform_WalletSandbox`, ID `44`, GUID `6A570BCC-EC63-4396-84A9-354AD52746A7`, user và default schema `dbo`. `ONLINE`, `MULTI_USER`, `READ_WRITE`, SIMPLE, compatibility 160, RCSI ON, AUTO_CLOSE và AUTO_SHRINK OFF, snapshot isolation OFF. Identity, options và MDF/LDF khớp trước và sau.
- Hai lần kiểm tra trước dữ liệu test đầu tiên đều xác nhận 20 application tables trống. Wallet Foundation metadata, Payment success filtered unique index và đúng năm EF history rows đã được kiểm tra. Fingerprints dùng lại canonical query của Gate B1/B2, UTF-8 không BOM.

| Fingerprint | SHA-256 trước và sau |
| --- | --- |
| Schema | `0DB0A6D8AE5F656F91FBC9AF488A44D741D8AE5D5049257C9B6C237A0F14A3B9` |
| EF Migration History | `F11882EFF777A34633A5348DECFB8EDF4FFBC8A86472B888D39E29AE3AF4A555` |

## Recovery evidence và protected catalogs

- Backup Gate C `GDP.WalletSandbox.GateC.20261211T090129355Z.7278e754ea57425fa6ef39380c333514.bak` giữ nguyên 4.771.840 bytes và SHA-256 `929180B55E9B83CF01F62A6BE29781521B0582FD4AB4970A965E2CF28A343B7B`. BackupSetGUID `BBB1255C-20A2-40AE-9802-DC95D3928CDA`, Full COPY_ONLY với checksum. Đối chiếu `msdb` với restore rehearsal và bằng chứng CHECKDB của Gate C.
- Wallet RestoreCheck ID `45`, GUID `2839C1AD-9A64-4422-A013-8EC5AA9A3F3C`, `ONLINE`, MDF/LDF riêng. Giữ nguyên ba migrations, 16 bảng trống, schema SHA-256 `5D0EBFAB28418D1182F3BA3A4EC0C54DFE460F735BDD0EE15A029BA2CD2B619A` và history SHA-256 `A70895E1729F25310C2C70F853161F49AB6F7FC2EA4FFE34A3251744707ED646`.
- Main `30`, Testing `33`, Demo `42`, Demo RestoreCheck `43` và Wallet RestoreCheck `45` chỉ được kiểm tra đọc. Catalog metadata, options, file paths và migration history khớp trước và sau.
- Published Demo `20261205T021516Z-d4cdcb37` khớp **127/127** file hashes. Manifest SHA-256 `C82C78418AE05042954D461D654464B98FA632C55C1602F9352A089A0ECD100F`.

## Fixture design và runtime SET options

- Tạo riêng `SqlServerWalletFixture`. `GDP_WALLET_SQL_LIVE=1` và `GDP_WALLET_SQL_RUN_ID` hợp lệ là điều kiện opt-in. Filter có tên `SqlServerWalletLiveTests` và trait `Database=SqlServer`. Legacy `GDP_SQLSERVER_LIVE_TESTS` được tắt. Rerun dùng RunId mới và danh sách RunIds đã được xác minh để giữ dữ liệu lượt trước.
- Connection string cố định, Windows Integrated Authentication, Shared Memory, pooling và connect retry OFF. Mỗi connection mở bởi EF được kiểm tra lại server, catalog, ID, GUID và options. Fixture giữ exclusive application locks chung với Gate B1/C/B2 và riêng Gate D. DMV kiểm tra sessions, requests, locks và transactions ngoài suite trước fixture writes. Dữ liệu fixture định danh qua RunId trong test users/games và liên kết FK. Không có cleanup hoặc reset.
- API tests chạy trên in-memory `TestServer`, ghép production Wallet controllers, resource filter, database guard, SQL balance writer và exception handler. JWT ký bằng khóa ngẫu nhiên dùng trong tiến trình test. Program startup và DatabaseSeeder không chạy. Services và `OrderService` được gọi trên SQL Server thật. EF batching giới hạn một statement batch để fault injection định vị được lệnh thất bại.
- Lượt cuối lấy mẫu **316** EF-opened SQL sessions. `ANSI_NULLS`, `ANSI_PADDING`, `ANSI_WARNINGS`, `CONCAT_NULL_YIELDS_NULL`, `QUOTED_IDENTIFIER` báo ON. `NUMERIC_ROUNDABORT` báo OFF. `SESSIONPROPERTY('ARITHABORT')` báo 0 trên cả 316. `ANSI_WARNINGS ON` cùng compatibility 160 làm `ARITHABORT` có hiệu lực ON đối với filtered index. Confirm bằng DML thật trên Wallet Ledger, Debit Writer và `OrderService` Mock Payment. Không thiết lập lại server/session để tạo kết quả PASS. [Microsoft Learn · Filtered index SET options](https://learn.microsoft.com/en-us/sql/t-sql/statements/create-index-transact-sql?view=sql-server-ver15)
- Concurrency dùng hai scopes, DbContexts và connections độc lập. Kiểm tra trực tiếp quan sát `LCK_M_U` khi debit thứ hai chờ debit đầu. Command timeout 8 giây, giới hạn HTTP request và suite bằng cancellation. Không chủ động tạo deadlock hoặc kill SQL Server.

## SQL Live results

| Nhóm | Kết quả |
| --- | --- |
| Wallet creation | GET giữ nguyên DB. Hai create đầu đồng thời tạo đúng một Wallet VND của đúng owner, balance và sequence 0. SQL unique index từ chối Wallet trùng. |
| Top-up | Min/max hợp lệ, loại ngoài hạn, zero, âm, fraction, malformed và USD. Pending giữ nguyên balance. Hai request cùng key chỉ tạo một Top-up và một durable receipt. |
| Approve / Reject | Approve tạo đúng một Credit. Reject không tạo Credit. Hai Admin approve hoặc approve/reject đồng thời chỉ có một quyết định. Same-key approval replay trả receipt gốc, different key sau quyết định trả conflict. Trạng thái cuối không mở lại. |
| Atomic Credit | Kiểm tra Frozen, max balance, rolling 24h, invalid amount, sequence sát `long.MaxValue`, tracked entity và hai approval đồng thời. Credit hợp lệ phản ánh đúng BalanceBefore/After và sequence. |
| Atomic Debit | Direct writer đủ tiền, bằng đúng balance, vượt balance, zero balance, Frozen, sai owner, invalid amount, rollback rồi thực hiện lại, hai debit chỉ đủ tiền cho một và debit/credit đồng thời. Currency ngoài VND bị SQL CHECK chặn từ trước khi writer có thể gặp trạng thái đó. |
| Ledger integrity | CHECK arithmetic và amount, composite Top-up FK và unique TopupRequestId, PaymentId, WalletOperationId đều chặn fixture sai trong transactions được rollback. Ledger được đọc lại bằng context mới. |
| Idempotency | Duplicate create và review đồng thời chỉ có một side effect. Cùng key khác fingerprint trả `idempotency_key_reused`. Unique receipt được thử bằng SQL error thật. |
| Unknown commit | Fault sau real commit trả durable receipt qua context mới. Fault trước commit trả `operation_outcome_unknown` và DB vẫn Pending. Fault sau commit kèm lỗi đọc receipt cũng fail closed. Retry cùng key truy hồi kết quả đã commit. [Microsoft Learn · EF Core transaction interception](https://learn.microsoft.com/en-us/ef/core/logging-events-diagnostics/interceptors) |
| Rollback | Lỗi ghi Ledger, Receipt và Top-up decision sau khi writer cập nhật đều giữ balance, sequence và Pending. Lỗi unique receipt sau khi Ledger đã được insert rollback cả debit, ledger, payment và receipts chưa commit. Cancellation trước commit được kiểm tra bằng context mới. |
| Payment Success index | Một success, nhiều failed và failed cùng success được phép theo constraints. Success thứ hai bị SQL `2601`, kể cả khác method và hai writers đồng thời dùng attempt/key riêng. |
| Mock Payment | `OrderService` create, Pending reuse, Mock success/failure, replay của cả hai outcomes và free claim đều PASS. UserLibrary grant đúng, free claim không tạo Payment. |
| Authorization | Guest 401, User review 403, Admin được duyệt, Admin tự duyệt bị chặn, stale Admin role sau revoke bị chặn, inactive account không ghi, User A không đọc Top-up của B. Payload giả status bị từ chối, route chỉnh số dư trực tiếp trả 404. |

## Test data inventory và reconciliation

| RunId | Live results | Users | Games | Orders | Payments | Wallets | Top-ups | Receipts | Ledger | Credits / Debits | Balance tổng |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `378cf4b6-37d7-440d-bf2a-53cb1f162458` | 13/14, reconciliation PASS | 31 | 3 | 11 | 10 | 14 | 21 | 39 | 17 | 13 / 4 | 10.091.000 VND |
| `9fb179bc-b3e3-4841-a97a-96c84b918126` | **15/15**, reconciliation PASS | 33 | 3 | 12 | 10 | 15 | 23 | 43 | 18 | 14 / 4 | 10.111.000 VND |

Sau hai lượt có 64 fixture users và user-role links, hai shared fixture roles, 6 games, 23 orders, 6 order items, 20 payments, 4 UserLibraries, 29 wallets, 44 top-ups, 82 receipts và 35 ledger entries. Claims, logins, tokens, categories, game links/media và Wishlist vẫn trống.

Đối soát độc lập trên toàn Sandbox xác nhận **20.280.000 VND credits − 78.000 VND debits = 20.202.000 VND balance**. Không có sequence gap, sai số dư, negative balance, ledger sai ownership hoặc duplicate credit/debit/receipt/successful-payment. Approved Top-up có đúng một Credit. Rejected và Pending không có Credit. Không có posted entries từ fixtures đã rollback.

## Build, lỗi gặp trong quá trình kiểm thử và Git status

- .NET Release solution build **PASS**, 0 warnings, 0 errors ở lượt cuối. Đã restore NuGet assets từ package cache khi lượt `--no-restore` đầu thiếu resolved dependencies.
- Offline **409/409 PASS**, Infrastructure 162, WebApi 247, 0 failed hoặc skipped trong filter offline. Bao gồm Orders, Wallet offline, LocalDemoHosting và Wishlist. Windows Event Log provider được tắt chỉ trong tiến trình test theo cách đã kiểm chứng ở Gate B2.
- Lượt Live đầu dừng tại đọc metadata do `DB_ID()` trả `smallint`. Sửa fixture cast sang `int`, bằng chứng sau lỗi xác nhận 20 bảng vẫn trống. Lượt ghi đầu có 13/14 PASS. Test CHECK arithmetic dùng Top-up đã có ledger nên bị unique index từ chối với `2601` trước khi chứng minh CHECK. Dùng Top-up chưa có ledger để cô lập CHECK, bổ sung case receipt constraint rollback. Lượt mới PASS đủ 15/15. Không sửa business source.
- Tạo năm source files test trong `backend/tests/GameDistributionPlatform.WebApi.Tests/SqlServer` gồm `SqlServerWalletFixture.cs`, `SqlServerWalletLiveTests.cs`, `SqlServerWalletLiveTests.Writes.cs`, `WalletSqlBaseline.cs` và `WalletSqlFaults.cs`. Tạo báo cáo này. Không sửa các file có trước. Staging trống, không commit/push.

## Gate E, Phase 13.5 và Phase 13.6

Gate D cung cấp bằng chứng SQL Server cho Wallet Foundation, top-up, transactions, authorization và Mock compatibility trên Sandbox. Wallet giữ `Wallet:Enabled=false`. Debit Writer dùng Payment/Order tham chiếu fixture. Wallet Checkout E2E có trạng thái **NOT RUN** vì chưa có implementation. Fault injection kiểm chứng commit acknowledgment ở ranh giới EF, còn sự cố mạng hoặc failover thật nằm ngoài lượt này. Gate E, Angular Wallet và bất kỳ Wallet Checkout hoặc enablement nào cần phê duyệt riêng. Không chạy thêm bước ngoài Gate D.
