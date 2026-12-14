# Phase 13.4.2A · Wallet Sandbox Readiness

**Preflight chỉ đọc hoàn tất. WALLET SANDBOX: NOT CREATED. Gate A chờ chủ dự án phê duyệt.** Không cấp phê duyệt DDL, migration, backup, restore, SQL Live Tests hoặc bật Wallet từ báo cáo này.

## Bằng chứng preflight

Khảo sát ngày 11/12/2026 trên `main`, HEAD `a220ba1688d517e678fe1a3fe30e127cac493ae9`. Staging trống. `git diff --check` pass. Giữ nguyên công việc Phase 13.3/13.4.1 và hai cache Copilot `.vs` đã dirty. Chỉ thêm tài liệu này vào working tree.

| Hạng mục | Kết quả |
| --- | --- |
| SQL Server | Server và machine `LAPTOP-UI1V2NBG`, default instance `MSSQLSERVER`, SQL Server 2022 Express 64-bit, `16.0.1000.6 RTM`. |
| Authentication | Windows Integrated, NTLM qua Shared Memory. Login ban đầu và hiệu lực trùng nhau. User và default schema của phiên khảo sát là `dbo`. |
| Quyền hiệu lực | Phiên khảo sát có `sysadmin`. SELECT metadata trả quyền `VIEW ANY DATABASE`, `CREATE ANY DATABASE`, `ALTER ANY DATABASE` và `CREATE DATABASE` trong master. Đây là năng lực kỹ thuật của phiên khảo sát. |
| Collation | Server, model và bốn catalog được bảo vệ dùng `SQL_Latin1_General_CP1_CI_AS`. |
| Dung lượng | Ổ C: còn 28,28 GiB, tổng 275,47 GiB. Ổ D: còn 22,63 GiB, tổng 200,19 GiB tại thời điểm đo. SQL Engine thấy 8 online schedulers và khoảng 15,36 GiB RAM vật lý trên host. |
| Giới hạn Express | Tối đa 10 GB relational data mỗi database, tối đa mức thấp hơn giữa 1 socket và 4 cores, buffer pool tối đa 1.410 MB mỗi instance. Nhiều catalog dùng chung tài nguyên instance. [SQL Server 2022 edition limits](https://learn.microsoft.com/en-us/sql/sql-server/editions-and-components-of-sql-server-2022?view=sql-server-ver16) |
| Patch level | Build RTM được ghi nhận qua SELECT. Lập lịch review servicing riêng nếu dùng instance ngoài môi trường dev cục bộ. [Microsoft SQL Server update history](https://learn.microsoft.com/en-us/troubleshoot/sql/releases/download-and-install-latest-updates) |
| Trùng tên | Không thấy `GameDistributionPlatform_WalletSandbox` hoặc `GameDistributionPlatform_WalletSandbox_RestoreCheck` trong danh mục cấp instance. Không thấy file trùng bốn tên đề xuất trên thư mục mặc định hoặc đường dẫn có basename WalletSandbox đăng ký trong `sys.master_files`. |

`MSSQLSERVER` đang chạy bằng `NT Service\MSSQLSERVER`. Default data và log cùng ở `C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\DATA\`. Default backup là `C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\Backup`. Hai thư mục tồn tại. ACL đọc được ghi explicit `Allow FullControl` cho service account ở cả hai thư mục. Chưa xác minh ACL cho đích khác và không thực hiện write probe.

### Catalogs được bảo vệ

| Catalog | DB ID | Trạng thái | Compatibility | Recovery | AUTO_CLOSE | RCSI | Snapshot isolation | History hiện tại |
| --- | ---: | --- | ---: | --- | --- | --- | --- | --- |
| `GameDistributionPlatformDb` | 30 | ONLINE | 160 | SIMPLE | ON | ON | OFF | Qua Wishlist, 3 migration rows |
| `GameDistributionPlatform_Test` | 33 | ONLINE | 160 | SIMPLE | ON | OFF | OFF | Hai migration đầu, chưa có Wishlist |
| `GameDistributionPlatform_Demo` | 42 | ONLINE | 160 | SIMPLE | OFF | OFF | OFF | Hai migration đầu |
| `GameDistributionPlatform_Demo_RestoreCheck` | 43 | ONLINE | 160 | SIMPLE | OFF | OFF | OFF | Hai migration đầu |

Tất cả có `AUTO_SHRINK=OFF`. Object inventory xác nhận `dbo.Payments`, các bảng Identity đã tra và `dbo.__EFMigrationsHistory` ở cả bốn catalog. Chưa có Wallet tables hoặc Payment success index ở các catalog này. Không đọc hàng nghiệp vụ. Testing còn sai điều kiện `AUTO_CLOSE=OFF` của Wishlist guard. Demo và Demo RestoreCheck nằm trong denylist của Wallet. Tên rehearsal đề xuất gắn với Sandbox, có scope và đích file riêng.

## Phương án Sandbox và cấu hình đề xuất

| Phương án | Isolation, fidelity và chi phí |
| --- | --- |
| **A. Catalog mới trên instance hiện tại** | Khớp engine/build và Windows auth hiện tại. Ít thiết lập và không cần thêm instance. Tách schema, credentials và test data. CPU, buffer pool, tempdb và I/O dùng chung, nên cần giới hạn tải và cửa sổ chạy. |
| **B. Instance riêng hoặc VM riêng** | Instance riêng tách quyền server, tempdb và vòng đời dịch vụ. VM và storage riêng tách thêm tài nguyên vật lý. Cần thêm dung lượng, cấu hình và đối chiếu engine/build, collation, options để giữ fidelity. Chưa xác minh hạ tầng đích thứ hai. |

**Chọn A cho sandbox dev có giới hạn.** Dùng catalog trống và fixture mới. Main và các catalog được bảo vệ không là nguồn clone, backup hoặc dữ liệu test.

| Mục | Đề xuất Gate A |
| --- | --- |
| Đích | Instance đã xác minh, exact catalog `GameDistributionPlatform_WalletSandbox`. |
| Data/log | Các file riêng `GameDistributionPlatform_WalletSandbox.mdf` và `GameDistributionPlatform_WalletSandbox_log.ldf` dưới default data/log path đã khảo sát. Rehearsal dùng hai filename riêng với hậu tố `_RestoreCheck` của catalog đích. |
| Size/growth | Data 128 MiB, log 64 MiB. Autogrowth cố định 64 MiB mỗi file, data cap 2 GiB và log cap 1 GiB. Đo lại dung lượng cho cả Sandbox, restore và backup trước khi thi hành. Mức dự phòng đề xuất 10 GiB nếu cả ba dùng chung volume, cần chủ dự án chốt. |
| Options | `SIMPLE`, compatibility `160`, `AUTO_CLOSE OFF`, `AUTO_SHRINK OFF`, `READ_COMMITTED_SNAPSHOT ON` để gần Main, `ALLOW_SNAPSHOT_ISOLATION OFF`, collation `SQL_Latin1_General_CP1_CI_AS`. |
| Owner và identities | Chốt owner ổn định do chủ dự án quản lý, tách khỏi principal runtime. Dùng operator có quyền tạo catalog trong cửa sổ Gate A. Migration identity chỉ có quyền DDL cần thiết trong Sandbox. Runtime có quyền dữ liệu tối thiểu, không DDL. Test identity riêng, chỉ đọc/ghi fixture đã duyệt trong Sandbox. |
| File permissions | Xác minh service account có quyền trên thư mục sẽ dùng. Kiểm tra name collision cả trên filesystem và `sys.master_files` ngay trước khi tạo. Giữ backup ngoài repo với ACL và retention đã duyệt. |

## Full migration chain và SQL integrity

1. `20261108032935_InitialCreate`
2. `20261114091110_AddUniqueIndexToNormalizedEmail`
3. `20261208081356_AddUserWishlists`
4. `20261211004854_AddWalletFoundation`
5. `20261211004923_EnforceSingleSucceededPaymentPerOrder`

| Trạng thái đích | Điều kiện lần chạy được duyệt |
| --- | --- |
| Catalog mới trống | Xác minh không có user objects hoặc EF history. Sinh và review SQL baseline từ `0` đến Wishlist. Sau checkpoint recovery, áp lần lượt Wallet Foundation và Payment index. Các legacy FK targets phải xuất hiện trước Wallet DDL. |
| Catalog qua Wishlist | History phải khớp đúng ba ID theo thứ tự, `dbo` và fingerprint kỳ vọng cho đích, không có Wallet tables/index mới. Kiểm tra `ProductVersion` theo manifest của catalog, vì Main và Testing có provenance khác nhau. |
| Wallet schema/history một phần | Block và đối chiếu object, history, transaction outcome và receipt của lần triển khai trước. Chỉ tiếp tục từ một checkpoint trung gian đã được xác minh. Idempotent script phục vụ đối chiếu, không tự sửa divergence. |

Sáu artifact trong `artifacts/phase1341/` khớp SHA-256 đã ghi nhận trong [Phase 13.4.1](phase-13.4.1-wallet-offline-migration-review.md). Sau khi build Release từ source hiện tại, sinh lại cả sáu vào thư mục tạm qua `OfflineAppDbContextFactory`. Cả sáu output khớp hash với artifacts gốc. Giữ nguyên artifacts gốc. Hai script Up từng bước là đầu vào review riêng. Script combined và idempotent dùng so sánh. Hai Down dùng audit phạm vi rollback, do Down Foundation xóa dữ liệu Wallet. Không thực thi script trong khảo sát.

## Schema và Payment index gate

Wallet migrations tạo bảng ở `dbo` rõ ràng. Legacy SQL dùng tên chưa định danh cho Identity, `Payments` và `__EFMigrationsHistory`. Trước mỗi batch, xác minh **default schema của migration identity thực tế** là `dbo`, khớp principal được duyệt và không có object trùng tên ở schema khác. Trên catalog trống, sau baseline kiểm tra các tên định danh `dbo` đã xuất hiện. Kiểm tra lại sau Wallet migration. Giữ migration source hiện tại. Nếu đích không thể đảm bảo name resolution, dừng để review một thay đổi riêng gồm schema mapping, snapshot, SQL và tests.

`PaymentStatus.Succeeded=1`. Trước khi thêm `dbo.Payments.IX_Payments_OrderId_Succeeded`, xác minh target schema, chưa có tên index hoặc history row tương ứng, và không có writer. Trong cửa sổ độc quyền, kiểm tra aggregate theo `OrderId` với `Status=1`, `HAVING COUNT_BIG(*) > 1`. Dừng nếu thấy duplicate và giữ nguyên dữ liệu. Xác minh session `ANSI_NULLS`, `ANSI_PADDING`, `ANSI_WARNINGS`, `ARITHABORT`, `CONCAT_NULL_YIELDS_NULL`, `QUOTED_IDENTIFIER` là ON và `NUMERIC_ROUNDABORT` là OFF cho DDL lẫn các kết nối DML cần thiết. [SQL Server filtered-index requirements](https://learn.microsoft.com/en-us/sql/t-sql/statements/create-index-transact-sql)

Sau migration, xác minh bốn Wallet tables, bốn PK, alternate key Top-up, tám FK trusted/enabled với NO ACTION, 11 CHECK trusted/enabled và 12 explicit indexes. Kiểm tra FK ghép Wallet/Top-up, tiền `decimal(18,2)`, rowversion, `binary(32)`, unique Wallet scope, ledger sequence, idempotency, filtered ledger source indexes và Payment uniqueness. Payment index phải là unique trên `OrderId`, filter chỉ `Status=1`, enabled, và có đúng history row. Xác minh năm migration IDs theo thứ tự.

**Fingerprint đề xuất.** Xuất JSON canonical UTF-8 theo thứ tự ổn định và SHA-256. Ghi schema/table, columns theo ordinal, type, precision, scale, length, nullable, collation, defaults, PK/UQ, FK columns và đích, delete/update rule, trust/enable, CHECK definitions, index key/include/order/filter và EF history. Pin instance/catalog/database identity và options trong manifest riêng. Loại object IDs, allocation stats và physical paths khỏi schema hash để hash có thể so sánh qua restore. Pin physical paths, source backup set và capacity riêng trong hồ sơ vận hành. Chỉ chốt expected live hash sau khi kiểm chứng bootstrap trên sandbox cô lập.

## Deployment guard fail-closed

| Kiểm tra | Điều kiện dừng |
| --- | --- |
| Target | Server/instance, catalog exact, DB ID, tên và trạng thái lệch manifest. Protected catalog phải bị từ chối kể cả biến thể casing. Kiểm tra lại trên chính session sẽ chạy DDL sau này. |
| Approval và catalog collision | Thiếu approval đã ký/nghiệm thu cho đúng gate. Tại Gate A, tên đã tồn tại hoặc file đã có/đăng ký thì dừng. Không thay thế. |
| Script/schema/history | SHA-256 khác, fingerprint khác, history thiếu/thừa, bảng lạ, shadow table hoặc default schema sai thì dừng. |
| Payment | Có duplicate success, index/history không như kỳ vọng, session SET sai hoặc quyền thực thi không đủ thì dừng. |
| Feature/config | Wallet chưa OFF, config có fallback sang DB được bảo vệ hoặc không thể kiểm soát effective config thì dừng. Không khởi động WebApi để apply schema. Startup Development/Testing hiện có seeding. |
| Recovery và writers | Thiếu checkpoint/rehearsal khi cần, thiếu bằng chứng độc quyền, không đọc được session metadata hoặc có writer ngoài danh sách thì dừng. Dừng app/IDE/CI/test writers theo phê duyệt và kiểm tra lại trước DDL. |
| Tài nguyên và quyền file | Path không được pin, ACL chưa xác minh, dung lượng dưới mức đã duyệt, hoặc config/policy không cho phép thì dừng. |

Bản này chỉ mô tả guard và thu thập bằng chứng read-only. Không có runner DDL. Lỗi giữa các batch phải được đối chiếu bằng history, schema và evidence trước khi quyết định tiếp tục. Không tự chạy lại hoặc restore khi commit outcome chưa rõ.

## Backup và restore rehearsal

- **Sandbox mới:** Catalog chưa tồn tại nên không có backup trước CREATE. Sau baseline qua Wishlist và trước Wallet DDL, đề xuất full checkpoint có checksum. Khi có schema Wallet đã nghiệm thu, cân nhắc thêm checkpoint sạch cho vòng test.
- **Sandbox đã tồn tại:** Gate B cần inventory dữ liệu và backup/rehearsal trước DDL. Giữ cửa sổ độc quyền. Backup mới có tên duy nhất ngoài repo, ACL hạn chế. Ghi checksum, file hash, backup set GUID, nguồn và thời điểm UTC. Với SIMPLE, RPO dựa vào checkpoint đã duyệt. Ghi thời lượng restore để đặt RTO.
- **Restore rehearsal:** Chỉ trên `GameDistributionPlatform_WalletSandbox_RestoreCheck` sau approval riêng. Kiểm tra backup header và file list, chạy VERIFYONLY với checksum, sau đó restore thực vào catalog và file paths mới bằng MOVE. Không dùng REPLACE. Kiểm tra DBCC CHECKDB, schema hash, history, tổng record counts và database options. Ghi evidence, quyền và thời lượng. VERIFYONLY kiểm tra khả năng đọc backup. Rehearsal chứng minh các bước restore và hậu kiểm. [SQL Server RESTORE VERIFYONLY](https://learn.microsoft.com/en-us/sql/t-sql/statements/restore-statements-verifyonly-transact-sql?view=sql-server-ver16)

## SQL Live và Feature Gate

| Case | Bằng chứng cần thu sau approval |
| --- | --- |
| Wallet creation | Hai contexts riêng cùng tạo cho một user, đúng một Wallet và đúng receipts. |
| Admin Top-up | Approve đúng một Credit, hai Admin cạnh tranh, Approve/Reject, self-review và role revocation. Đếm quyết định, Credit và kiểm tra balance. |
| Balance writer | Credit, Debit trực tiếp ở tầng writer trong transaction fixture, điều kiện đủ tiền và hai Debit cạnh tranh. Trước Phase 13.6, Debit test chỉ chứng minh SQL writer và rollback cô lập hoặc dùng fixture đủ Payment/ledger trong cùng transaction. |
| Idempotency | Same key, khác payload, race cùng key, mất phản hồi sau commit và xác nhận receipt bằng connection mới. |
| Payment uniqueness | Hai payment methods cạnh tranh ghi success cho cùng Order trên fixture. Một success. Kiểm tra SET options và rollback. |
| Phase 13.6 | Mock vs Wallet Checkout end-to-end, lỗi Library insert roll back Debit, ownership chỉ cấp một lần. Các ca này vẫn chờ Checkout implementation. |

SQL Live fixture hiện hữu pin `GameDistributionPlatform_Test` và schema trước Wishlist. Gate D cần fixture Wallet riêng, pin exact instance/catalog/schema, dùng connection/contexts độc lập, dữ liệu tổng hợp có run ID, cleanup giới hạn theo fixture đã tạo và đối soát. Không dùng fixture cũ để chạy trên Sandbox.

Gate E yêu cầu kiểm tra đầy đủ catalog identity, data permissions và migration/latest index trước khi cấu hình `Wallet:AllowedServer`, `AllowedCatalog`, `SchemaMigrationId`, mức giới hạn và `Enabled`. Runtime guard hiện kiểm tra Wallet Foundation và migration marker theo cấu hình. Gate E còn phải xác minh chính xác Payment success index trong manifest hậu kiểm. Chỉ chạy Development/Testing dành riêng cho Sandbox, với cấu hình startup và seed nằm trong approval fixture. Main, Testing hiện hữu, Demo và RestoreCheck tiếp tục ngoài phạm vi.

## Thứ tự phê duyệt

1. **Gate A / Phase 13.4.2B:** Phê duyệt instance, đúng catalog, file paths, size/growth, options, owner và operator. Kiểm tra lại name/file collisions, quyền và dung lượng. Chỉ tạo catalog trống, ghi DB ID và evidence options, rồi dừng.
2. **Gate B1:** Phê duyệt bootstrap `0 → Wishlist`. Pin SQL hash và verify schema/history.
3. **Gate C:** Phê duyệt checkpoint và restore rehearsal trước Wallet DDL.
4. **Gate B2:** Phê duyệt hai Wallet migration batches riêng. Kiểm tra duplicate và hậu kiểm sau từng batch.
5. **Gate D:** Phê duyệt fixture, writers, fault injection, concurrency, cleanup và đối soát. Tách approval cho việc bật API nếu test cần Wallet feature.
6. **Gate E:** Phê duyệt allowlist, quyền, limits, runtime config và enablement chỉ trên Sandbox.

**Kết quả bảo toàn:** SQL chỉ SELECT metadata. Không tạo catalog, apply migration, seed, backup/restore hoặc chạy SQL Live. Wallet mặc định OFF. Published Demo `20261205T021516Z-d4cdcb37` khớp **127/127** SHA-256. Không stage, commit hoặc push.
