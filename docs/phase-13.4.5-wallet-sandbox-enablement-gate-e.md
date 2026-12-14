# Phase 13.4.5 · Wallet Sandbox enablement Gate E

**GATE E: PASS.** Bốn nhóm HTTP E2E trên SQL Server đạt. Offline Backend đạt 409/409. Wallet chỉ bật trong lifetime của TestServer. TestServer và SQL lease đã dispose. Cấu hình Wallet mặc định vẫn OFF. Phase 13.5 chờ phê duyệt.

## Git baseline, phạm vi và recovery

- `main` tại `a220ba1688d517e678fe1a3fe30e127cac493ae9`. Staging trống. `git diff --check` PASS. Năm tracked `.vs` và công việc trước Gate E được bảo toàn.
- Gate D có bằng chứng **15/15 Wallet SQL Live**, **409/409 offline** và reconciliation PASS cho hai RunId. Đã đọc lại kết quả. Toàn bộ Gate D SQL Live suite ở Gate E có trạng thái **NOT EXECUTED**.
- Chỉ Sandbox được phép ghi fixture. SQL Server `LAPTOP-UI1V2NBG`, default instance `MSSQLSERVER`, SQL Server 2022 Express 64-bit `16.0.1000.6`, Windows Integrated Authentication, NTLM qua Shared Memory. `GameDistributionPlatform_WalletSandbox`, DB ID `44`, GUID `6A570BCC-EC63-4396-84A9-354AD52746A7`. `ONLINE`, `MULTI_USER`, `READ_WRITE`, SIMPLE, compatibility 160, RCSI ON, AUTO_CLOSE và AUTO_SHRINK OFF, snapshot isolation OFF. Identity, options và physical files khớp trước và sau.
- Backup Gate C còn nguyên, 4.771.840 bytes, BackupSetGUID `BBB1255C-20A2-40AE-9802-DC95D3928CDA`, SHA-256 `929180B55E9B83CF01F62A6BE29781521B0582FD4AB4970A965E2CF28A343B7B`. `msdb` xác nhận đúng Full COPY_ONLY backup có checksum và record của restore rehearsal. Chứng cứ CHECKDB lấy từ Gate C.
- Wallet RestoreCheck ID `45`, GUID `2839C1AD-9A64-4422-A013-8EC5AA9A3F3C`, `ONLINE`, MDF/LDF riêng, đúng ba migrations và 16 bảng trống. Main ID `30`, Testing `33`, Demo `42`, Demo RestoreCheck `43` và Wallet RestoreCheck `45` được kiểm tra chỉ đọc. Metadata, EF history và file paths khớp trước/sau.

| Fingerprint | SHA-256 trước và sau |
| --- | --- |
| Sandbox schema | `0DB0A6D8AE5F656F91FBC9AF488A44D741D8AE5D5049257C9B6C237A0F14A3B9` |
| Sandbox migration history | `F11882EFF777A34633A5348DECFB8EDF4FFBC8A86472B888D39E29AE3AF4A555` |
| Wallet RestoreCheck schema | `5D0EBFAB28418D1182F3BA3A4EC0C54DFE460F735BDD0EE15A029BA2CD2B619A` |
| Wallet RestoreCheck migration history | `A70895E1729F25310C2C70F853161F49AB6F7FC2EA4FFE34A3251744707ED646` |
| Business rows thuộc hai RunId Gate D và shared fixture roles | `FF83B8A6FF1CB8E6CF11C9A55B7133A8BDD836F5D1511479555C6DDDAB2FC1DF` |

Sandbox vẫn đúng năm EF migrations, đủ bốn Wallet tables và `IX_Payments_OrderId_Succeeded` vẫn enabled, unique trên `OrderId` với filter `Status=1`. Cách canonical hóa schema/history giữ đúng Gate B1/B2. Fingerprint riêng của Gate D kiểm tra đầy đủ hàng thuộc hai RunId và shared roles, bổ sung cho kiểm kê số hàng.

## Feature gate và isolated host

- `Program.cs` lấy Wallet options qua `WalletFeatureGate.ReadOptions`, chỉ cho local Development/Testing và truyền Published Demo safety state từ `LocalDemoHosting`. Database guard yêu cầu bật flag, giới hạn hợp lệ, SQL Server, server/catalog thực tế đúng cấu hình, đủ migration, bảng, cột, constraints, indexes và runtime permissions. `LocalDemoHosting` gửi cả Demo và Verify vào nhánh bị chặn.
- Sửa hai điểm trong production guard. Denylist trước Gate E thiếu `GameDistributionPlatform_WalletSandbox_RestoreCheck`. Guard cũng kiểm tra catalog mismatch sau khi mở kết nối. Đã thêm denylist entry và so sánh catalog cấu hình trước khi mở, đồng thời giữ kiểm tra server/catalog thực tế và schema trên connection đã mở. Không thêm quyền, bỏ bớt điều kiện hoặc đổi persistent defaults.
- Suite yêu cầu `GDP_WALLET_GATE_E=1` và `GDP_WALLET_GATE_E_RUN_ID` hợp lệ. Connection được pin vào Sandbox, kiểm tra ID/GUID ở mọi phiên, giữ application locks, xác minh schema/history và Gate C recovery trước fixture writes. Lần chạy này dùng RunId mới `b37e30e6-f942-4283-9512-e9ce4d44741c`. Hai RunId đã duyệt của Gate D chỉ được giữ và đối chiếu.
- `TestServer` in-memory dùng production Wallet controllers, services, DI implementations, guard, option binder và exception handler. Không chạy `Program` startup, `DatabaseSeeder`, public listener hoặc hosted WebApi thường. Test JWT do production `JwtService` ký bằng khóa ngẫu nhiên test-scoped. JwtBearer kiểm tra issuer, audience, signature và expiry. Test callback dùng ASP.NET Core Identity trên Sandbox để kiểm tra account active và đọc lại roles thật, kể cả khi JWT vẫn mang claim cũ. [Microsoft Learn · ASP.NET Core integration tests](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests?view=aspnetcore-10.0)
- Cấu hình in-memory áp dụng 10.000 VND minimum top-up, 5.000.000 VND maximum top-up, 10.000.000 VND rolling 24h credit limit và 20.000.000 VND maximum balance. Các mức này chỉ dùng cho Sandbox. Không tạo SQL login hoặc cấp quyền mới.

## HTTP E2E và security

| Nhóm | Kết quả |
| --- | --- |
| Summary | `GET /api/v1/wallet/my` trả 200, `Cache-Control: no-store`, Balance JSON string. Account mới GET `0.00` và chưa có Wallet row. |
| Create Top-up | POST trả 201 và `Location`, status Pending, chưa credit. Receipt truy hồi được qua operation API và thuộc actor tạo. |
| Admin review | Admin khác owner approve hoặc reject qua API. Approve ghi một Credit và một review receipt. Reject giữ reason và không ghi Ledger. Balance refresh phản ánh SQL Server. |
| Transaction History | Hai credits 10.000 và 25.000 VND, sequence `1` và `2`, BalanceAfter `10.000` và `35.000`. `limit=1` và cursor đi đúng hai trang mà không lặp. |
| Top-up History | Pending/Approved filtering, cursor, user detail, admin list và admin detail đều đạt. User detail có review timestamp. Admin detail có đúng owner và reviewer IDs. |
| Idempotency | Create và review replay giữ receipt gốc. Concurrent create cùng key chỉ tạo một Top-up; cùng key khác payload trả 409 `idempotency_key_reused`. |
| Lost response / unknown outcome | Test HTTP handler bỏ response sau real commit. Retry cùng key trả kết quả đã lưu. Fault sau commit kèm lỗi đọc receipt trả 503 `operation_outcome_unknown`; sau đó đọc receipt và retry cùng key giữ nguyên Ledger và Balance. |
| Authorization | Guest 401, User review 403, Admin tự review 403, token mang Admin role cũ bị từ chối sau revoke, inactive account 401. Thiếu hoặc JWT sai sau session boundary trả 401. |
| Cross-user và validation | User khác chỉ thấy ví/lịch sử của mình và nhận 404 cho Top-up hoặc receipt ngoài actor scope. Frozen, amount/currency sai, malformed key, giả status, approve/reject lại đều bị chặn. |

## Feature gate negative matrix

| Tình huống | Kết quả và phạm vi bằng chứng |
| --- | --- |
| OFF | HTTP 404 `wallet_unavailable`, 0 lần mở SQL. |
| ON, approved Sandbox | HTTP 200 và full Top-up E2E với SQL thật. |
| Main, Testing, Demo, Demo RestoreCheck, Wallet RestoreCheck | HTTP 503 `wallet_not_ready` ở từng config candidate. 0 lần mở SQL, kể cả khi candidate đồng thời được đưa vào test allowlist. |
| Unknown catalog hoặc connection trỏ Main với Sandbox allowlist | HTTP 503, 0 lần mở SQL. |
| Invalid schema | Probe chỉ đọc dùng nguyên production readiness query trên metadata của RestoreCheck trước Wallet với migration Wishlist hợp lệ, trả `0`. RestoreCheck không làm runtime database của TestServer. |
| Invalid migration history | HTTP 503 sau 1 kết nối đọc tới Sandbox. Test yêu cầu migration ID không tồn tại và giữ nguyên EF history. |
| Server mismatch | HTTP 503 sau 1 kết nối đọc tới Sandbox, không chuyển server. |
| Thiếu maximum balance hoặc Production host environment | HTTP 503, 0 lần mở SQL. |
| Published Demo / Verify | HTTP 503, 0 lần mở SQL với production PublishedDemo safety signal trong test profile. Không khởi động Published Demo hoặc Verify process. |

## Fixture inventory và reconciliation

| Dữ liệu | Trước Gate E | Thêm ở Gate E | Sau Gate E |
| --- | ---: | ---: | ---: |
| Users / user-role links | 64 / 64 | 10 / 10 | 74 / 74 |
| Wallets | 29 | 4 | 33 |
| Top-ups | 44 | 8 | 52 |
| Wallet operations / receipts | 82 | 14 | 96 |
| Ledger | 35 | 5 | 40 |
| Games / Orders / Payments / UserLibraries | 6 / 23 / 20 / 4 | 0 / 0 / 0 / 0 | 6 / 23 / 20 / 4 |

Đối soát riêng RunId Gate E cho kết quả **75.000 VND credits − 0 VND debits = 75.000 VND balance**. Toàn Sandbox **20.355.000 VND credits − 78.000 VND debits = 20.277.000 VND balance**. Kiểm tra bằng SQL read-only riêng xác nhận 0 sai lệch balance, sequence, arithmetic, owner, top-up decision, duplicate credit, debit, receipt hoặc successful payment. Dữ liệu fixture được giữ nguyên theo RunId.

## Build, source changes và hậu kiểm OFF

- .NET Release solution build PASS, 0 warnings, 0 errors. Offline Infrastructure **162/162**, WebApi **247/247**, tổng **409/409**, 0 failed hoặc skipped trong offline filter. Orders/Mock, Wallet offline, Wishlist và LocalDemoHosting nằm trong lượt này. Gate E HTTP Live **4/4 PASS**, 0 failed hoặc skipped. Windows Event Log provider được tắt chỉ trong tiến trình test offline.
- Tạo `WalletSandboxApiFixture.cs`, `WalletSandboxApiTests.cs` và `WalletSqlTestHost.cs` trong `backend/tests/GameDistributionPlatform.WebApi.Tests/SqlServer/` cùng tài liệu này. Sửa `SqlServerWalletFixture.cs` và `WalletSqlBaseline.cs` để dùng lại fixture, session guards và canonical checks. Sửa `WalletFeatureGate.cs` cho hai chốt catalog. Không sửa auth architecture, Checkout, schema, migrations, snapshot hoặc frontend.
- TestServer và SQL lease đã dispose, test runner đã thoát. Không có WebApi process mới sau Gate E. WebApi PID `7664` đã tồn tại ở preflight và vẫn có trong hậu kiểm. Gate E không dùng process này.
- `appsettings.json` vẫn `Wallet:Enabled=false`, `appsettings.Development.json` giữ nguyên. Hash hai file khớp trước/sau. Không có Wallet override trong process/user/machine environment được kiểm tra, launch profiles hoặc user secrets của project. Không có persistent allowlist hoặc Wallet Checkout route.
- Published Demo `20261205T021516Z-d4cdcb37` khớp **127/127** SHA-256 files. Giữ nguyên Gate C backup, RestoreCheck và các Gate trước. Không chạy DDL, backup/restore, cleanup, stage, commit hoặc push.

## Nghiệm thu và phạm vi còn lại

**Gate E PASS.** Negative tests dùng cấu hình TestServer cho candidate và production guard. Schema negative dùng probe chỉ đọc. Phiên test không thực thi login UI, production startup, LocalDemoHosting startup, sự cố mạng thật hoặc Wallet Checkout. Hậu kiểm xác nhận Wallet vẫn OFF trong cấu hình persistent. Kết quả sẵn sàng để chủ dự án review Phase 13.5. Wallet Checkout E2E thuộc Phase 13.6 và có trạng thái **NOT EXECUTED**.
