# Phase 13.4.2B · Wallet Sandbox Gate A

**GATE A: PASS.** Đã tạo đúng một catalog trống là `GameDistributionPlatform_WalletSandbox`. Đích đã được xác minh và chưa apply EF migrations. Gate B1 chờ phê duyệt riêng.

## Baseline và phạm vi

- Branch **main**, HEAD **a220ba1688d517e678fe1a3fe30e127cac493ae9**. Staging trống trước và sau. Giữ nguyên source, migrations, SQL artifacts và năm file .vs đã dirty từ preflight.
- Approval từ chủ dự án chỉ bao gồm CREATE catalog mới, các ALTER cần thiết trên chính catalog đó và xác minh metadata.
- Cấu hình Wallet trong source vẫn OFF. Sáu SQL artifacts Phase 13.4.1 khớp SHA-256 tài liệu baseline. Không chạy các artifacts đó.
- Báo cáo Gate A là file mới duy nhất trong workspace. Không tạo DDL runner trong repository.

## Preflight và đích SQL Server

| Kiểm tra | Kết quả |
| --- | --- |
| Instance | LAPTOP-UI1V2NBG, default instance MSSQLSERVER. SQL Server 2022 Express 64-bit, 16.0.1000.6. |
| Operator | LAPTOP-UI1V2NBG\VAN MANH. Windows Integrated, NTLM qua Shared Memory. Original login trùng effective login. Quyền sysadmin, VIEW ANY DATABASE, CREATE ANY DATABASE và CREATE DATABASE trong master đã được xác minh. |
| Catalog collision | Không có catalog trùng tên ở bất kỳ trạng thái nào, gồm RESTORING. |
| File collision | Không có MDF/LDF trùng trong thư mục DATA hoặc trong sys.master_files. |
| Paths và ACL | Default data và log path là C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\DATA\. Service chạy với NT SERVICE\MSSQLSERVER. ACL DATA cấp Allow FullControl cho service account, không thấy deny trực tiếp quyền tạo file. |
| Storage | Ổ C: còn 26,09 GiB trên tổng 275,47 GiB ngay trước lúc tạo. Initial allocation tổng 192 MiB, tổng trần file 3 GiB. |
| Template và transaction mode | Không phát hiện custom user objects hoặc tables trong model. Phiên CREATE xác minh autocommit và transaction count bằng 0. |
| Protected catalogs | Main, Testing, Demo và Demo RestoreCheck đều ONLINE và đúng DB IDs đã ghi nhận. Options trong phạm vi kiểm tra khớp baseline. |

Kiểm tra collision, permissions, dung lượng và đối chiếu instance được lặp ngay trong phiên DDL. Phiên kết nối master trên đúng instance đã pin. CREATE chạy ở chế độ autocommit. Sau khi ghi nhận DB ID và database GUID, mỗi ALTER được giới hạn vào cùng catalog vừa tạo. [SQL Server CREATE DATABASE](https://learn.microsoft.com/en-us/sql/t-sql/statements/create-database-transact-sql?view=sql-server-ver16)

## Sandbox sau khi tạo

| Thuộc tính | Giá trị đã xác minh |
| --- | --- |
| Catalog | GameDistributionPlatform_WalletSandbox |
| Database ID | 44 |
| Database GUID | 6A570BCC-EC63-4396-84A9-354AD52746A7 |
| Owner | LAPTOP-UI1V2NBG\VAN MANH |
| Created | 11/12/2026 15:33:59.297 UTC+07:00, tương ứng 08:33:59.297 UTC |
| Status | ONLINE, MULTI_USER, READ_WRITE |
| Recovery | SIMPLE |
| Compatibility | 160 |
| AUTO_CLOSE | OFF |
| AUTO_SHRINK | OFF |
| READ_COMMITTED_SNAPSHOT | ON |
| ALLOW_SNAPSHOT_ISOLATION | OFF |
| Collation | SQL_Latin1_General_CP1_CI_AS |

Chỉ cần hai ALTER trên Sandbox mới để đặt AUTO_CLOSE OFF và READ_COMMITTED_SNAPSHOT ON. Các options còn lại đã khớp ngay sau CREATE. Không thêm login, quyền server hoặc quyền cho WebApi runtime.

| File | Logical name | Physical filename trong default DATA path | Size | Growth | Max |
| --- | --- | --- | ---: | ---: | ---: |
| Data | GameDistributionPlatform_WalletSandbox | GameDistributionPlatform_WalletSandbox.mdf | 128 MiB | 64 MiB | 2 GiB |
| Log | GameDistributionPlatform_WalletSandbox_log | GameDistributionPlatform_WalletSandbox_log.ldf | 64 MiB | 64 MiB | 1 GiB |

Hai file ở trạng thái ONLINE, tăng theo dung lượng cố định. Metadata trả về 0 user tables, 0 user objects ngoài hệ thống, 0 Wallet tables và 0 EF history objects. Phiên chỉ đọc độc lập kết nối trực tiếp vào Sandbox xác nhận DB ID, GUID, options và schema trống.

## Bảo toàn và hậu kiểm

| Catalog được bảo vệ | DB ID | Preflight | Postflight |
| --- | ---: | --- | --- |
| GameDistributionPlatformDb | 30 | ONLINE | ONLINE, metadata khớp |
| GameDistributionPlatform_Test | 33 | ONLINE | ONLINE, metadata khớp |
| GameDistributionPlatform_Demo | 42 | ONLINE | ONLINE, metadata khớp |
| GameDistributionPlatform_Demo_RestoreCheck | 43 | ONLINE | ONLINE, metadata khớp |

Inventory instance tăng từ 43 lên 44 catalog, chỉ thêm Wallet Sandbox. Metadata đã đối chiếu của bốn catalog được bảo vệ gồm identity, trạng thái, chế độ truy cập, recovery, compatibility và các database options liên quan. Không ghi vào các catalog đó.

- CREATE và ALTER đều thành công. Không có partial DDL failure. Lần hậu kiểm độc lập đầu tiên gặp lỗi kiểu dữ liệu khi đọc DB_ID, sau đó đã điều chỉnh truy vấn SELECT và xác minh lại thành công. Không lặp CREATE hoặc ALTER.
- Không có business tables, Wallet records, migration history, seed hoặc WebApi startup. Wallet OFF. Không sửa allowlist.
- Backup, restore, RestoreCheck riêng cho Wallet và SQL Live Tests chưa thực hiện.
- Published Demo 20261205T021516Z-d4cdcb37 khớp SHA-256 127/127 tệp, 0 mismatch. Manifest SHA-256 C82C78418AE05042954D461D654464B98FA632C55C1602F9352A089A0ECD100F.
- Git diff --check pass. Không stage, commit, push, reset, clean, stash, checkout hoặc rebase.

## Gate B1

Sandbox trống đã sẵn sàng để trình duyệt Phase 13.4.3. Phạm vi đề xuất của Gate B1 là bootstrap từ 0 đến 20261208081356_AddUserWishlists, bắt đầu bằng 20261108032935_InitialCreate và 20261114091110_AddUniqueIndexToNormalizedEmail. Gate B1 phải pin DB ID 44, GUID, schema dbo, permissions và SQL hash, sau đó hậu kiểm history và schema. Gate C, B2, D và E tiếp tục cần phê duyệt riêng.
