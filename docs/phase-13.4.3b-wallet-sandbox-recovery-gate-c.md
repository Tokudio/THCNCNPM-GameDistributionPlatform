# Phase 13.4.3B · Wallet Sandbox Recovery Gate C

**GATE C: PASS.** Full COPY_ONLY backup có checksum, VERIFYONLY và restore rehearsal đã hoàn tất. DBCC CHECKDB trên RestoreCheck báo 0 allocation errors và 0 consistency errors. Schema, migration history và row counts của bản restore khớp nguồn. Chờ phê duyệt Gate B2.

## Baseline và phạm vi

- `main`, HEAD `a220ba1688d517e678fe1a3fe30e127cac493ae9`. Giữ nguyên source, migrations, artifacts, Gate B1 report và năm tracked `.vs` đã dirty. Staging trống, `git diff --check` pass.
- Chủ dự án duyệt một full backup của Wallet Sandbox, restore đúng một catalog mới với MOVE, CHECKDB và hậu kiểm. Không có approval apply migration hoặc bật Wallet.
- SQL Server `LAPTOP-UI1V2NBG`, default instance `MSSQLSERVER`, SQL Server 2022 Express 64-bit `16.0.1000.6`. Windows Integrated, NTLM qua Shared Memory. Operator và owner nguồn `LAPTOP-UI1V2NBG\VAN MANH`.
- Nguồn `GameDistributionPlatform_WalletSandbox`, DB ID `44`, GUID `6A570BCC-EC63-4396-84A9-354AD52746A7`. ONLINE, MULTI_USER, READ_WRITE. SIMPLE, compatibility 160, AUTO_CLOSE/OFF, AUTO_SHRINK/OFF, RCSI/ON, snapshot isolation/OFF, collation `SQL_Latin1_General_CP1_CI_AS`. Source MDF/LDF đúng Gate A.

## Source, storage và backup

Hậu kiểm trước backup xác nhận schema và history SHA-256 khớp Gate B1. 16 bảng dữ liệu đều trống. Không có Wallet tables hoặc Payment success index. Kiểm tra SQL DMVs không phát hiện session hoặc writer khác liên quan đến nguồn. Giữ exclusive application locks trên các resource Gate B1 và Gate C khi thực hiện backup hoặc restore.

Default Backup và DATA paths được xác minh qua server metadata và filesystem. Ổ C: còn **28,27 GiB**. ACL hai thư mục có explicit Allow FullControl cho `NT SERVICE\MSSQLSERVER`. Tên file backup mới có timestamp UTC và GUID, chưa tồn tại. Đích RestoreCheck và hai file đích chưa tồn tại ở preflight và lần kiểm tra ngay trước restore.

| Backup evidence | Giá trị |
| --- | --- |
| Full path | `C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\Backup\GDP.WalletSandbox.GateC.20261211T090129355Z.7278e754ea57425fa6ef39380c333514.bak` |
| Size | 4.771.840 bytes, khoảng 4,55 MiB |
| SHA-256 | `929180B55E9B83CF01F62A6BE29781521B0582FD4AB4970A965E2CF28A343B7B` |
| BackupSetGUID | `BBB1255C-20A2-40AE-9802-DC95D3928CDA` |
| Header identity | `DatabaseName=GameDistributionPlatform_WalletSandbox`, `BindingID=6A570BCC-EC63-4396-84A9-354AD52746A7`, `ServerName=LAPTOP-UI1V2NBG` |
| Backup type and flags | Full database, BackupType 1, Position 1, IsCopyOnly true, HasBackupChecksums true, IsDamaged false, compression OFF |
| Start / finish | Cả hai ghi nhận 16:01:30 ngày 11/12/2026 giờ Việt Nam, tương ứng 09:01:30 UTC, theo độ phân giải header |
| LSN | First `66000000166400001`, Last `66000000168800001` |
| Command duration | 0,138 giây |
| HEADERONLY / VERIFYONLY | PASS. Một backup set hợp lệ. VERIFYONLY dùng FILE=1, CHECKSUM và cùng hai MOVE paths chuẩn bị cho restore. |

Backup được tạo một lần với COPY_ONLY và CHECKSUM. Không dùng FORMAT, INIT hoặc nén. SHA-256 được kiểm tra lại trước và sau restore. [SQL Server COPY_ONLY backups](https://learn.microsoft.com/en-us/sql/relational-databases/backup-restore/copy-only-backups-sql-server?view=sql-server-ver16) · [RESTORE VERIFYONLY](https://learn.microsoft.com/en-us/sql/t-sql/statements/restore-statements-verifyonly-transact-sql?view=sql-server-ver16)

## FILELISTONLY và actual restore

`FILELISTONLY` trả đúng hai file có mặt đầy đủ. Logical names được xác minh trước MOVE. Các path trong bảng đều nằm dưới `C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\DATA\`.

| Type | Logical name | Source filename | RestoreCheck filename | Size |
| --- | --- | --- | --- | ---: |
| Data, PRIMARY | `GameDistributionPlatform_WalletSandbox` | `GameDistributionPlatform_WalletSandbox.mdf` | `GameDistributionPlatform_WalletSandbox_RestoreCheck.mdf` | 128 MiB |
| Log | `GameDistributionPlatform_WalletSandbox_log` | `GameDistributionPlatform_WalletSandbox_log.ldf` | `GameDistributionPlatform_WalletSandbox_RestoreCheck_log.ldf` | 64 MiB |

Restore thực chạy một lần trên phiên master đã pin cùng instance, dùng FILE=1, MOVE, CHECKSUM và RECOVERY. Không dùng WITH REPLACE. Metadata msdb xác nhận đúng BackupSetGUID, restore_type D, recovery true và replace false. Restore command mất **0,293 giây**. [SQL Server · Restore to a new location](https://learn.microsoft.com/en-us/sql/relational-databases/backup-restore/restore-a-database-to-a-new-location-sql-server)

| RestoreCheck identity | Kết quả |
| --- | --- |
| Catalog | `GameDistributionPlatform_WalletSandbox_RestoreCheck` |
| DB ID / GUID | `45` / `2839C1AD-9A64-4422-A013-8EC5AA9A3F3C` |
| Owner | `LAPTOP-UI1V2NBG\VAN MANH` |
| Created local | 16:03:51.560, 11/12/2026, UTC+07:00 |
| State | ONLINE, MULTI_USER, READ_WRITE |
| Options | SIMPLE, compatibility 160, AUTO_CLOSE OFF, AUTO_SHRINK OFF, RCSI ON, snapshot isolation OFF, collation `SQL_Latin1_General_CP1_CI_AS` |
| Files | Hai physical paths tách nguồn. Growth 64 MiB, giới hạn 2 GiB data và 1 GiB log |
| Instance inventory | 44 → 45 catalog, chỉ thêm RestoreCheck đã duyệt |

## CHECKDB, fingerprints và hậu kiểm dữ liệu

**DBCC CHECKDB PASS** trên RestoreCheck ID 45, với **0 allocation errors và 0 consistency errors**. Không dùng repair. Thời gian câu lệnh **0,325 giây**. [SQL Server DBCC CHECKDB](https://learn.microsoft.com/en-us/sql/t-sql/database-console-commands/dbcc-checkdb-transact-sql?view=sql-server-ver16)

| So sánh | Nguồn sau restore và RestoreCheck |
| --- | --- |
| Schema SHA-256 | `5D0EBFAB28418D1182F3BA3A4EC0C54DFE460F735BDD0EE15A029BA2CD2B619A` |
| History SHA-256 | `A70895E1729F25310C2C70F853161F49AB6F7FC2EA4FFE34A3251744707ED646` |
| Schema | 17 tables gồm EF history, 17 PK, 18 trusted FK, 4 CHECK, 22 non-PK indexes, 11 unique non-PK indexes |
| History | 3 migrations từ InitialCreate đến AddUserWishlists, cùng ProductVersion 10.0.15 |
| Application data | 0 rows trên cả 16 application tables. Không có Wallet tables, records hoặc Payment success index |

Đã dùng lại nguyên truy vấn canonical và encoding UTF-8 không BOM của Gate B1. Tên catalog, database ID và physical file paths nằm ngoài fingerprint. Hậu kiểm xác nhận DB ID 44, GUID, options, file paths, schema và dữ liệu nguồn giữ nguyên.

## Safety, retention và bước tiếp theo

- Main ID 30, Testing ID 33, Demo ID 42 và Demo RestoreCheck ID 43 đều ONLINE. Metadata, database options và EF histories khớp trước/sau. Chỉ dùng SELECT trên bốn catalog được bảo vệ.
- Giữ nguyên backup ngoài repository và catalog RestoreCheck mới. Không DROP, detach, cleanup, restore đè hoặc chỉnh owner/permissions. Native backup/restore history được SQL Server ghi nhận.
- Lần khởi chạy ban đầu của lệnh restore bị Windows chặn vì độ dài command line, trước khi có SQL session. Dùng lệnh ngắn hơn với cùng guard. SQL Server thực thi restore đúng một lần và không có partial recovery failure.
- Published Demo `20261205T021516Z-d4cdcb37` khớp SHA-256 **127/127 tệp**, 0 mismatch, manifest `C82C78418AE05042954D461D654464B98FA632C55C1602F9352A089A0ECD100F`.
- Wallet vẫn OFF. Không apply migrations, seed, chạy SQL Live hoặc thay allowlist. Chỉ tạo tài liệu này trong workspace. Không stage, commit hoặc push.
- Gate C đã cung cấp backup và actual restore evidence cho bản baseline Wishlist. **Gate B2 chờ phê duyệt riêng**, chỉ trên Sandbox nguồn ID 44 sau khi xác minh lại identity, baseline hashes, SQL hashes và không có duplicate success. RestoreCheck ID 45 được giữ làm bằng chứng rehearsal.
