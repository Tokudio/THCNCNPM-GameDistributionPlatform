# Demo Database restore rehearsal

Step 11.4.2 đã diễn tập restore thành công ngày 05/12/2026. Catalog `GameDistributionPlatform_Demo_RestoreCheck` được giữ lại để review. Xem [kết quả thực thi](../../docs/phase-11.4.md#step-1142--kết-quả-thực-thi-ngày-05122026).

Khi có một lần rehearsal mới được phê duyệt, xác minh lại backup, catalog và vị trí file đích trước khi chạy. Runbook này dùng bản full backup từ Demo và đích riêng `GameDistributionPlatform_Demo_RestoreCheck` trên `LAPTOP-UI1V2NBG`. Bản `GameDistributionPlatform_Demo` đang dùng, Development và Testing nằm ngoài đích restore. Nếu RestoreCheck đã tồn tại, dừng trước thao tác restore.

## 1. Xác nhận backup, instance và file locations

1. Lấy path, thời điểm và kết quả Verify của file backup từ nhật ký Step 11.4.2. Xác nhận file thuộc lần backup đã duyệt. Nếu đã chép file sang nơi khác, đối chiếu SHA-256 với bản đã ghi nhận và kiểm tra ACL.
2. Kết nối `master` bằng `sqlcmd` ODBC hoặc SSMS qua Shared Memory và Windows Authentication. Kiểm tra máy là `LAPTOP-UI1V2NBG` và `GameDistributionPlatform_Demo_RestoreCheck` chưa tồn tại. Kiểm tra edition/version, dung lượng và trạng thái các catalog đang được bảo vệ trước khi tiếp tục.
3. Từ `RESTORE HEADERONLY`, xác nhận `DatabaseName = GameDistributionPlatform_Demo`, `BackupType = 1`, `HasBackupChecksums = 1`, `IsCopyOnly = 1`, `Position = 1` và timestamp mong đợi. Quy trình này dùng một backup set trong một file mới. Khi metadata sai hoặc khác dự kiến, dừng để review.
4. Từ `RESTORE FILELISTONLY`, lấy chính xác `LogicalName` cho DATA và LOG. Nếu output có thêm files, review và lập một `MOVE` cho từng file. Chọn path local tuyệt đối mới, ngoài repo, khác mọi file đã đăng ký trong `sys.master_files` và chưa tồn tại trên đĩa. SQL Server service account phải đọc được backup và có quyền tạo file trong hai thư mục đích.
5. Chạy `RESTORE VERIFYONLY WITH FILE = 1, CHECKSUM` trước khi restore. Verify kiểm tra khả năng đọc backup set và checksum khi có. Khả năng phục hồi và tính toàn vẹn dữ liệu cần được chứng minh bằng rehearsal ở catalog riêng. [SQL Server RESTORE VERIFYONLY](https://learn.microsoft.com/en-us/sql/t-sql/statements/restore-statements-verifyonly-transact-sql?view=sql-server-ver16).

Mẫu truy vấn để lấy metadata. Điền path đã phê duyệt vào từng vị trí trước khi chạy.

```sql
RESTORE HEADERONLY FROM DISK = N'<approved backup file>';
RESTORE FILELISTONLY FROM DISK = N'<approved backup file>' WITH FILE = 1;
RESTORE VERIFYONLY FROM DISK = N'<approved backup file>' WITH FILE = 1, CHECKSUM;
```

## 2. Restore vào catalog mới

Ví dụ dành cho backup có một DATA và một LOG. Operator điền đúng path và logical names đã xác minh. Mở một kết nối mới đến `master`, dùng xác thực như ở trên và thực thi cùng batch. Mẫu dùng `WITH MOVE` cùng `CHECKSUM` và `RECOVERY`; giữ chế độ từ chối khi catalog hoặc file đích đã tồn tại. [Restore sang vị trí mới SQL Server](https://learn.microsoft.com/en-us/sql/relational-databases/backup-restore/restore-a-database-to-a-new-location-sql-server?view=sql-server-ver16).

```sql
IF DB_NAME() COLLATE Latin1_General_100_BIN2 <> N'master'
   OR ISNULL(CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')), N'')
      COLLATE Latin1_General_100_CI_AS <> N'LAPTOP-UI1V2NBG'
   OR ISNULL(CONVERT(nvarchar(40), CONNECTIONPROPERTY('net_transport')), N'') <> N'Shared memory'
   OR ISNULL(CONVERT(nvarchar(40), CONNECTIONPROPERTY('auth_scheme')), N'') NOT IN (N'NTLM', N'KERBEROS')
   OR DB_ID(N'GameDistributionPlatform_Demo_RestoreCheck') IS NOT NULL
    THROW 50158, N'Restore refused. Review instance, connection and target catalog.', 1;

DECLARE @dataFile nvarchar(260) = N'<approved new data file path>';
DECLARE @logFile nvarchar(260) = N'<approved new log file path>';
IF @dataFile = @logFile
   OR EXISTS (SELECT 1 FROM sys.master_files WHERE physical_name IN (@dataFile, @logFile))
   OR NOT EXISTS (SELECT 1 FROM sys.dm_os_file_exists(@dataFile)
                  WHERE file_exists = 0 AND file_is_a_directory = 0 AND parent_directory_exists = 1)
   OR NOT EXISTS (SELECT 1 FROM sys.dm_os_file_exists(@logFile)
                  WHERE file_exists = 0 AND file_is_a_directory = 0 AND parent_directory_exists = 1)
    THROW 50159, N'Restore file paths are in use or could not be verified.', 1;

RESTORE DATABASE [GameDistributionPlatform_Demo_RestoreCheck]
FROM DISK = N'<approved backup file>'
WITH FILE = 1, CHECKSUM, RECOVERY,
     MOVE N'<data logical name>' TO @dataFile,
     MOVE N'<log logical name>' TO @logFile;
```

Nếu restore lỗi hoặc bị gián đoạn, ghi lại lỗi và kiểm tra trạng thái catalog và file trước khi lập kế hoạch tiếp theo. Operator không tự chạy lại trên đích đã tồn tại.

## 3. Kiểm tra bản khôi phục

1. Kiểm tra `sys.databases` xác nhận RestoreCheck ONLINE. Kiểm tra hai migration IDs và `ProductVersion = 10.0.15`. Trên đúng RestoreCheck, chạy đoạn chỉ đọc giữa `BEGIN SCHEMA FINGERPRINT` và `END SCHEMA FINGERPRINT` trong [verify-demo-schema.sql](verify-demo-schema.sql), sau đó `SELECT @SchemaFingerprint` cùng batch. Đối chiếu fingerprint, tables, PKs, FKs và indexes với [baseline Phase 11.4](../../docs/phase-11.4.md). Runner `-Action Verify` được giới hạn riêng cho catalog Demo runtime.
2. Chạy kiểm tra toàn vẹn `DBCC CHECKDB (N'GameDistributionPlatform_Demo_RestoreCheck') WITH NO_INFOMSGS, ALL_ERRORMSGS` sau phê duyệt rehearsal. Kiểm tra số liệu tổng hợp của games, categories, orders và ownership theo bản ghi khi backup. Giữ thông tin Identity và dữ liệu cá nhân ngoài báo cáo.
3. Kiểm thử login qua bản publish trên Windows VM hoặc instance local cô lập đã duyệt, có catalog `GameDistributionPlatform_Demo` mới được restore từ cùng file. Runtime xác minh tên catalog chính xác nên bước này dùng đích riêng đã kiểm tra trống với `MOVE` cho mọi file. Dùng HTTPS và JWT key riêng của rehearsal. Login bằng tài khoản giả lập, kiểm tra Store, My Library và Admin theo quyền. Nếu cần thử download, phục hồi mapping theo GameId và ZIP riêng đã xác minh, vì file package và signing key nằm ngoài SQL backup. Giữ trạng thái login rehearsal **NOT EXECUTED** nếu chưa có môi trường cô lập được phê duyệt.
4. Ghi thời gian bắt đầu và kết thúc, SQL version, tên catalog, backup set, file paths, kết quả Verify, CheckDB, history, fingerprint, access checks và người vận hành. Các thao tác xử lý bản thử sau rehearsal cần quyết định riêng.

## 4. RPO, RTO và recovery models

| Khái niệm | Áp dụng |
|---|---|
| RPO | Lượng dữ liệu tính theo thời gian có thể chấp nhận mất. Với SIMPLE và full backups của Demo, dữ liệu sau bản backup khôi phục được gần nhất có thể mất. Ghi mốc sau khi seed và sau E2E nếu cần giữ Orders/Ownership. |
| RTO | Thời gian chấp nhận để dịch vụ hoạt động lại. Đo từ lúc bắt đầu phục hồi qua file checks, restore, database verification, kết nối ứng dụng và login, Store và Library smoke. |
| SIMPLE | SQL Server tái sử dụng log khi phù hợp và không hỗ trợ transaction log backups. Dùng full hoặc full kết hợp differential nếu có differential base hợp lệ. |
| FULL | Sau khi có backup khởi tạo chuỗi log, cần log backups theo lịch. Chuỗi phù hợp hỗ trợ point-in-time recovery. Đánh giá nhu cầu này riêng khi triển khai Production. |
| Full backup | Bản sao đầy đủ để restore. Full `COPY_ONLY` dùng cho Demo và giữ differential base hiện tại. |
| Differential backup | Chứa thay đổi kể từ differential base, cần restore cùng full backup làm base. |
| Transaction log backup | Lưu log đã phát sinh theo chuỗi trên recovery model hỗ trợ, dùng để phục hồi đến mốc phù hợp. |

[Recovery models](https://learn.microsoft.com/en-us/sql/relational-databases/backup-restore/recovery-models-sql-server?view=sql-server-ver16), [Copy-only backups](https://learn.microsoft.com/en-us/sql/relational-databases/backup-restore/copy-only-backups-sql-server?view=sql-server-ver16).
