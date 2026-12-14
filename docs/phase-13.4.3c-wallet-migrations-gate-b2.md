# Phase 13.4.3C · Wallet migrations Gate B2

**GATE B2: PASS.** Hai migrations đã commit tuần tự trên `GameDistributionPlatform_WalletSandbox` ID `44`. Hậu kiểm độc lập sau mỗi migration đạt. Wallet vẫn OFF. Gate D chờ phê duyệt riêng.

## Phạm vi, Git và identity

- Phê duyệt chỉ áp dụng cho hai Up migrations trên Sandbox ID `44`. Các catalog còn lại chỉ được đọc metadata và migration history. Không chạy Down, backup, restore, seed, SQL Live hoặc WebApi startup.
- `main` tại `a220ba1688d517e678fe1a3fe30e127cac493ae9`. Staging trống. Source Phase 13.3, migrations, ModelSnapshot, SQL artifacts và năm file `.vs` đã dirty được bảo toàn.
- SQL Server `LAPTOP-UI1V2NBG`, default instance `MSSQLSERVER`, 2022 Express 64-bit `16.0.1000.6`. Windows Integrated Authentication, NTLM qua Shared Memory. Login và owner `LAPTOP-UI1V2NBG\VAN MANH`. Database user và default schema đều là `dbo`.
- Sandbox `GameDistributionPlatform_WalletSandbox`, DB ID `44`, GUID `6A570BCC-EC63-4396-84A9-354AD52746A7`. `ONLINE`, `MULTI_USER`, `READ_WRITE`, SIMPLE, compatibility 160, RCSI ON, AUTO_CLOSE OFF, AUTO_SHRINK OFF, snapshot isolation OFF. Collation `SQL_Latin1_General_CP1_CI_AS`.
- Source MDF/LDF nằm dưới `C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\DATA\`, đúng tên `GameDistributionPlatform_WalletSandbox.mdf` và `GameDistributionPlatform_WalletSandbox_log.ldf`. Identity, options, file paths, sizes, growth và max size khớp trước/sau.
- Main `30`, Testing `33`, Demo `42`, Demo RestoreCheck `43` và Wallet RestoreCheck `45` đều `ONLINE`. Protected metadata, file paths và EF histories khớp trước/sau. Wallet RestoreCheck GUID `2839C1AD-9A64-4422-A013-8EC5AA9A3F3C`, MDF/LDF riêng và vẫn ở baseline Wishlist.

## Recovery evidence và SQL artifact integrity

- Backup Gate C `GDP.WalletSandbox.GateC.20261211T090129355Z.7278e754ea57425fa6ef39380c333514.bak` còn trong default Backup directory, **4.771.840 bytes**, SHA-256 `929180B55E9B83CF01F62A6BE29781521B0582FD4AB4970A965E2CF28A343B7B`. Dung lượng ổ C tại preflight khoảng 27,84 GiB.
- `msdb` xác nhận backup set `BBB1255C-20A2-40AE-9802-DC95D3928CDA`, đúng source GUID, FULL, COPY_ONLY, có checksum, position 1 và có một lần restore vào đúng Wallet RestoreCheck với recovery, `replace=false`. Báo cáo Gate C ghi VERIFYONLY PASS, actual restore PASS và CHECKDB 0 allocation errors, 0 consistency errors. Verify lại hash backup và fingerprint của RestoreCheck sau Migration 2.
- Đọc cả hai `Up` trong migration source và SQL artifacts. `dotnet-ef 10.0.15` sinh lại hai scripts vào thư mục tạm bằng `OfflineAppDbContextFactory` có interceptor chặn mở kết nối. Bytes khớp manifest Phase 13.4.1. ScriptDom `TSql160Parser` parse thành công, mỗi script một batch thực thi. AST gồm transaction, create table/index theo phạm vi và đúng một EF history insert cho mỗi script. SQL không chứa lệnh chuyển catalog, destructive DDL hoặc business seed.

| Up artifact | SHA-256 |
| --- | --- |
| `wallet-foundation-up.sql` | `35CACDDE4282134642723A065F662A2F8737FB649D8A2F1564C882FFCD432EC9` |
| `single-succeeded-payment-up.sql` | `C735A3D42A3E7FC2CBB7B36B6959A852285EDCBFEF18885BC215DF2B0CFAC79E` |

## Session và thao tác thực thi

- Identity, SQL version, GUID, DB ID, options và permissions được kiểm tra trên connection chạy DDL của từng migration. `AspNetUsers`, `Payments` và `__EFMigrationsHistory` không schema-qualified trong artifacts đều resolve đúng bảng `dbo`. Hai batch dùng bytes đã hash, giữ `BEGIN TRANSACTION` và `COMMIT` của EF, xử lý `GO` ở runner.
- Giữ exclusive session application locks với các resource Gate B1, C và B2. Ngay trước từng DDL, DMV không phát hiện session, request, transaction hoặc lock khác liên quan Sandbox. Application lock điều phối những runner dùng chung resource. Không đổi database options hoặc kill process.
- Session có `ANSI_NULLS`, `ANSI_PADDING`, `ANSI_WARNINGS`, `ARITHABORT`, `CONCAT_NULL_YIELDS_NULL`, `QUOTED_IDENTIFIER` ON và `NUMERIC_ROUNDABORT` OFF. `XACT_ABORT ON`, `IMPLICIT_TRANSACTIONS OFF`, `LOCK_TIMEOUT 5000`. Đọc lại options trên đúng connection trước mỗi batch và xác nhận `@@TRANCOUNT=0` sau commit. [SQL Server filtered index SET options](https://learn.microsoft.com/en-us/sql/t-sql/statements/create-index-transact-sql?view=sql-server-ver17)
- Source enum xác nhận `PaymentStatus.Succeeded = 1`. Duplicate-success query trên Sandbox trả 0 groups trước DDL, trước khi tạo index và sau commit. `dbo.Payments` có 0 rows trong cả ba lần hậu kiểm.

| Migration | Thực thi và hậu kiểm |
| --- | --- |
| `20261211004854_AddWalletFoundation` | Commit `16:23:18` ngày `11/12/2026` giờ Việt Nam, 0,025 giây. Phiên độc lập xác nhận 4 EF history rows, đúng bốn Wallet tables, chưa có Payment success index. |
| `20261211004923_EnforceSingleSucceededPaymentPerOrder` | Commit `16:25:22` ngày `11/12/2026` giờ Việt Nam, 0,008 giây. Phiên độc lập xác nhận 5 EF history rows và `IX_Payments_OrderId_Succeeded` đúng metadata. |

## Object-level verification

So sánh từng bảng, 39 cột, bốn PK, một alternate key, tám FK, 11 CHECK và 12 explicit indexes với Wallet Foundation artifact. Đối chiếu key column order, ASC/DESC, uniqueness, filters và CHECK expressions theo biểu thức SQL sau canonical hóa. Tám FK đều enabled, trusted, `NO_ACTION` cho DELETE và UPDATE, không thêm cascade edge. Metadata legacy khớp Gate B1 ngoài Payment index đã duyệt. Sau Migration 2, metadata Wallet khớp kết quả hậu kiểm Migration 1.

| Object | Hậu kiểm |
| --- | --- |
| `dbo.Wallets` | Unique `(UserId, Currency)`. Currency `VND` bằng `varchar(3)` với binary collation. Balance và LastSequence không âm, Status hợp lệ. `RowVersion` NOT NULL, 8 bytes, SQL metadata type `timestamp`, tên hệ thống của `rowversion`. |
| `dbo.WalletTopupRequests` | Amount dương và nguyên VND. CHECK ràng buộc status với reviewer, thời gian review và lý do từ chối. Alternate key `(WalletId, Id)` và FK tới Wallet, Identity reviewer. |
| `dbo.WalletTransactions` | Unique `(WalletId, Sequence)` và `WalletOperationId`. Hai filtered unique indexes trên `TopupRequestId` và `PaymentId` với `IS NOT NULL`. Composite FK `(WalletId, TopupRequestId)` tới `(WalletId, Id)` của Top-up. CHECK xác thực nguồn credit/debit, số dư trước/sau và phép cộng/trừ amount. |
| `dbo.WalletOperations` | Unique `(ActorUserId, Operation, IdempotencyKey)`. `RequestHash binary(32)`, receipt metadata và operation type checks. |
| Kiểu dữ liệu | Năm cột tiền đều `decimal(18,2)`. Các cột UTC đều `datetime2(7)` với nullability đúng artifact. Kiểm tra mapping không xác nhận runtime luôn truyền giá trị UTC. |
| `dbo.Payments` | `IX_Payments_OrderId_Succeeded` enabled, unique, nonclustered, một key `OrderId`, filter thực tế `([Status]=(1))`. Áp dụng cho mọi phương thức vì filter chỉ kiểm tra Status. Không thử INSERT. |

| Giai đoạn | Tables gồm EF history | PK | FK | CHECK | Explicit non-PK indexes | Tất cả non-PK indexes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Baseline | 17 | 17 | 18 | 4 | 22 | 22 |
| Sau Foundation | 21 | 21 | 26 | 15 | 34 | 35 |
| Sau Payment | 21 | 21 | 26 | 15 | 35 | 36 |

Chênh lệch một index giữa hai cột cuối là unique index nội bộ backing `AK_WalletTopupRequests_WalletId_Id`.

## Fingerprints, migration history và dữ liệu

Dùng nguyên truy vấn canonical JSON của Gate B1, UTF-8 không BOM, loại các định danh vận hành như DB ID và physical path khỏi schema fingerprint. Đọc hai lần trên mỗi phiên hậu kiểm để xác nhận metadata ổn định.

| Giai đoạn | Schema SHA-256 | History SHA-256 |
| --- | --- | --- |
| Baseline và Wallet RestoreCheck | `5D0EBFAB28418D1182F3BA3A4EC0C54DFE460F735BDD0EE15A029BA2CD2B619A` | `A70895E1729F25310C2C70F853161F49AB6F7FC2EA4FFE34A3251744707ED646` |
| Sau Foundation | `3B8A61EF4675E752B76E4ED1CB5A53266A8C8C7F92D0A57F4B61713166C53DFC` | `0F952C324F41EA055C526C701CE2C5F14A7110439662657EE629B1E815270CA8` |
| Sau Payment | `0DB0A6D8AE5F656F91FBC9AF488A44D741D8AE5D5049257C9B6C237A0F14A3B9` | `F11882EFF777A34633A5348DECFB8EDF4FFBC8A86472B888D39E29AE3AF4A555` |

Năm entries trên Sandbox có `ProductVersion=10.0.15`:

1. `20261108032935_InitialCreate`
2. `20261114091110_AddUniqueIndexToNormalizedEmail`
3. `20261208081356_AddUserWishlists`
4. `20261211004854_AddWalletFoundation`
5. `20261211004923_EnforceSingleSucceededPaymentPerOrder`

`COUNT_BIG(*)` trả 0 cho từng bảng trong 16 application tables cũ và bốn Wallet tables mới. Wallet RestoreCheck có ba EF entries đầu tiên và cả 16 application tables trống.

## Nghiệm thu và giới hạn

- Wallet vẫn `Wallet:Enabled=false` và không có shell override. Không chạy SQL Live, gọi Wallet API, thử INSERT, seed hoặc kiểm chứng runtime DML SET options. Gate D cần bao phủ SQL Server runtime connections, Mock/Wallet compatibility, concurrency, idempotency, rollback và receipt recovery trên fixture được duyệt.
- .NET WebApi Release build PASS. Offline Backend Regression **409/409 PASS**, gồm Infrastructure **162/162** và WebApi **247/247**, 0 failed, 0 skipped. Filter `Database!=SqlServer` và `GDP_SQLSERVER_LIVE_TESTS=0`. WebApi tests sử dụng SQLite in-memory.
- Lượt regression đầu thiếu resolved references. Khôi phục NuGet assets từ cache, sau đó lần chạy kế tiếp gặp lỗi quyền Windows Event Log trong sandbox. Lượt cuối dùng `Logging__EventLog__LogLevel__Default=None` chỉ trong tiến trình test. Không sửa source, test hoặc cấu hình ứng dụng. WebApi Release build đầu báo `NU1900` do không tải được vulnerability metadata.
- Lần sinh script đầu lỗi cú pháp EF CLI, lần đọc preflight đầu lỗi xử lý encoding của wrapper khi đối chiếu bằng chứng Gate C. Đã sửa lệnh chạy và xác minh lại trước DDL. SQL Server apply đúng một lần mỗi migration. Không có partial SQL failure hoặc recovery action.
- Published Demo `20261205T021516Z-d4cdcb37` khớp **127/127** SHA-256, manifest `C82C78418AE05042954D461D654464B98FA632C55C1602F9352A089A0ECD100F`.
- Chỉ thêm báo cáo này vào worktree. Sáu SQL artifacts Phase 13.4.1 giữ đúng hashes. Giữ nguyên backup, RestoreCheck và báo cáo Gate B1/C. Git staging trống, `git diff --check` PASS. Không commit hoặc push.
- Dừng sau Gate B2. Chờ phê duyệt riêng cho Gate D và bất kỳ recovery action nào có side effects.
