# Phase 13.4.3A · Wallet Sandbox Baseline Gate B1

**GATE B1: PASS.** Đã apply đúng ba migrations qua Wishlist trên Wallet Sandbox. Catalog có schema baseline, 16 bảng dữ liệu đều có 0 hàng và chưa có Wallet schema. Gate C chờ approval riêng.

## Git, approval và SQL Server identity

- Branch `main`, HEAD `a220ba1688d517e678fe1a3fe30e127cac493ae9`. Staging trống. Historical migrations và designers của ba bước khớp Git HEAD. Giữ nguyên ModelSnapshot, source Wallet, sáu artifact Phase 13.4.1 và năm tracked `.vs` đã dirty.
- Chủ dự án duyệt ba migrations đầu tiên trên `GameDistributionPlatform_WalletSandbox` duy nhất. Không chạy SQL Wallet Up/Down hoặc migration latest.
- Server/machine `LAPTOP-UI1V2NBG`, default instance `MSSQLSERVER`, SQL Server 2022 Express 64-bit `16.0.1000.6`. Windows Integrated Authentication qua NTLM / Shared Memory. Operator và owner `LAPTOP-UI1V2NBG\VAN MANH`. User thực tế và default schema là `dbo`. Quyền CREATE TABLE và ALTER trên schema dbo được xác minh.
- Wallet Sandbox DB ID `44`, GUID `6A570BCC-EC63-4396-84A9-354AD52746A7`. ONLINE, MULTI_USER, READ_WRITE, SIMPLE, compatibility 160, AUTO_CLOSE OFF, AUTO_SHRINK OFF, RCSI ON, snapshot isolation OFF, collation `SQL_Latin1_General_CP1_CI_AS`. MDF/LDF, initial size, growth và maxsize khớp Gate A.
- Trước DDL, metadata xác nhận 0 user tables, 0 user objects, 0 custom schemas và 0 history objects. Không có other sessions, active requests hoặc transaction locks liên quan đến Sandbox theo kiểm tra DMV. Giữ exclusive application lock theo phiên trên Sandbox, kiểm tra lại sessions và identity giữa các batch. Application lock điều phối runner dùng cùng resource. DMV checks kiểm tra các kết nối khác. Không đổi database options và không kill process.

## Source review và offline SQL

Đã đọc ba migrations, designers, ModelSnapshot, offline factory và tool manifest. InitialCreate khai báo 15 Identity/business tables với Guid keys ở các entity nghiệp vụ và Identity user/role. Migration thứ hai thay đúng EmailIndex. Wishlist có một bảng với FK tới Users/Games. Không có business seed. SQL Server provider và `dotnet-ef 10.0.15` được dùng qua `OfflineAppDbContextFactory` có interceptor chặn mở kết nối. Release build của WebApi pass sau restore package cache. Warning NuGet `NU1900` liên quan nguồn vulnerability metadata. Không chạy lại offline test suites hoặc SQL Live trong Gate B1. **409 PASS** là baseline của Phase 13.4.1.

Tất cả artifacts ở `artifacts/phase1343a/`, được Git ignore. SHA-256 pin trước execution.

| SQL artifact | SHA-256 | ScriptDom SQL Server 2022 |
| --- | --- | --- |
| initial-create-up.sql | `D062998E2B6C9D4A24259EEB5B1BCA1064FD0F29461DDD3EA766126F797F5AE6` | PASS, 2 batches |
| normalized-email-index-up.sql | `493FABD0CAC106822023FA6140716BF731602174076A0A35D3E3B1EE20837044` | PASS, 1 batch |
| user-wishlists-up.sql | `6402E10E802501800F8CCB856EB0D7CDB9F38FFBA917AD428F68259CB695D955` | PASS, 1 batch |
| baseline-zero-to-wishlist.sql | `AE807AFD77390EB1CF91D2FE834E29B2794438D113A97E84C8F352FB231D264B` | PASS, 4 batches, audit only |

AST audit xác minh đúng danh sách statements, tables, indexes và ba lệnh INSERT history. Combined có cùng chuỗi statements với ba scripts riêng. Chỉ DROP INDEX EmailIndex để thay nó trong migration đã duyệt. Không DROP bảng, seed, đổi catalog hoặc chứa Wallet DDL. Đã pin bytes của từng script và thực thi từng batch qua cùng phiên đã guard. Giữ transaction boundaries do EF sinh. InitialCreate tạo history table ở batch riêng trước transaction chính. Session SET options cho filtered indexes được xác minh trước khi ghi. [EF Core migration scripts](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying) · [SQL Server application locks](https://learn.microsoft.com/en-us/sql/relational-databases/system-stored-procedures/sp-getapplock-transact-sql?view=sql-server-ver16)

## Kết quả từng bước

| Bước | Migration | Kết quả |
| --- | --- | --- |
| B1.1 | `20261108032935_InitialCreate` | APPLIED. 1 history row, 16 bảng ở dbo gồm EF history, 16 PK, 16 trusted FK, 20 non-PK indexes và 10 unique non-PK indexes. |
| B1.2 | `20261114091110_AddUniqueIndexToNormalizedEmail` | APPLIED. 2 history rows. EmailIndex unique trên NormalizedEmail, filter IS NOT NULL. Giữ 20 non-PK indexes, tăng số unique lên 11. |
| B1.3 | `20261208081356_AddUserWishlists` | APPLIED. 3 history rows. 17 bảng ở dbo gồm EF history, 17 PK, 18 trusted FK, 22 non-PK indexes, 11 unique non-PK indexes. |

Cả ba history rows ghi `ProductVersion=10.0.15` do tool sinh SQL bản hiện hành. Hậu kiểm từ phiên độc lập xác nhận 116 columns, 4 CHECK constraints, 0 disabled/untrusted FK trong phạm vi kiểm tra. `dbo.UserWishlists` có PK `(UserId, GameId)`, `AddedAt datetime2(7) NOT NULL`, hai FK trusted CASCADE tới `dbo.AspNetUsers(Id)` và `dbo.Games(Id)`, indexes `(GameId)` và `(UserId ASC, AddedAt DESC, GameId ASC)`.

Không có Wallet tables, history rows của hai Wallet migrations hoặc `IX_Payments_OrderId_Succeeded`. Cả 16 bảng dữ liệu trả `COUNT_BIG(*) = 0`. Không seed Admin, Category, User, Game, Order, Payment hoặc Wishlist.

## Schema fingerprint

Đích pin cho Gate C là `LAPTOP-UI1V2NBG/MSSQLSERVER`, catalog `GameDistributionPlatform_WalletSandbox`, DB ID `44`, GUID `6A570BCC-EC63-4396-84A9-354AD52746A7`. Hậu kiểm fingerprint lúc **15:46:16.6096404 ngày 11/12/2026, UTC+07:00**.

| Artifact | SHA-256 |
| --- | --- |
| schema-metadata.canonical.json | `5D0EBFAB28418D1182F3BA3A4EC0C54DFE460F735BDD0EE15A029BA2CD2B619A` |
| migration-history.canonical.json | `A70895E1729F25310C2C70F853161F49AB6F7FC2EA4FFE34A3251744707ED646` |

JSON canonical SQL-generated, key và row order cố định, encoding UTF-8 không BOM. Schema artifact gồm schemas, tables, columns, types, nullability, identity/default/computed metadata, PK/UQ, FK, CHECK, indexes, key order/filter và EF history. History có fingerprint riêng. Không hash object IDs, physical paths hoặc hàng nghiệp vụ. Kết quả metadata giống nhau qua hai lần đọc trong phiên hậu kiểm riêng.

## Errors, data safety và recovery

- Không có partial migration failure. Lần build đầu thiếu resolve packages, phục hồi bằng restore cache. Hai lỗi kiểm tra trước/sau DDL liên quan giả định XACT_STATE trong câu SELECT và cách PowerShell đếm phần tử JSON. Đã sửa phép kiểm tra và xác nhận lại bằng SELECT. Không chạy lại DDL.
- SQL Server phát cảnh báo khóa clustered của Identity có chiều dài khai báo tối đa **1.800 bytes** ở `PK_AspNetUserLogins` và **1.816 bytes** ở `PK_AspNetUserTokens`, vượt mức 900 bytes nếu giá trị thực đủ dài. Đây là cảnh báo từ legacy schema. Không thay đổi historical migrations.
- Main, Testing, Demo và Demo RestoreCheck giữ DB IDs 30, 33, 42, 43. ONLINE. Metadata và history được đối chiếu trước/sau bằng SELECT và khớp. Không ghi vào các catalog này.
- `Wallet:Enabled=false`, không startup WebApi hoặc thay allowlist. SQL Live, Backup, VerifyOnly, Restore và seed chưa thực hiện.
- Published Demo `20261205T021516Z-d4cdcb37` khớp SHA-256 127/127 files. Manifest `C82C78418AE05042954D461D654464B98FA632C55C1602F9352A089A0ECD100F`.
- Git staging trống. Không commit, push, reset, clean, stash, checkout hoặc rebase. Chỉ thêm tài liệu Gate B1 và tạo SQL/hash/fingerprint artifacts trong thư mục ignored.

## Gate C

Sandbox đã đạt baseline Wishlist và có hai fingerprint để trình duyệt **Gate C**. Chủ dự án cần duyệt backup destination, backup with checksum, VERIFYONLY và actual restore vào Wallet RestoreCheck riêng với file paths riêng. Đối chiếu schema/history fingerprints và dữ liệu trống sau restore. Hai Wallet migrations thuộc Gate B2 và chờ Gate C được nghiệm thu.
