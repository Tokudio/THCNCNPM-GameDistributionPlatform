# Wishlist Testing migration · Runbook chuẩn bị

## Trạng thái Step 12.2.2B1

- **EXCLUSIVE TESTING WINDOW: NOT VERIFIED**
- **RECOVERY READINESS: PENDING**
- **SQL SERVER MIGRATION EXECUTION: NOT APPROVED**

Step này chuẩn bị runner và kiểm tra offline. Runner và checklist dành cho `LAPTOP-UI1V2NBG` / `GameDistributionPlatform_Test`. Development, Demo, RestoreCheck và system catalogs nằm ngoài phạm vi. SQL Server Live fixture hiện có vẫn dùng baseline trước Wishlist.

## Runner và SQL integrity

Từ repository root, chạy chế độ offline mặc định để xem target, migration ID và SHA-256 dự kiến.

```powershell
.\deploy\database\Invoke-WishlistTestingMigration.ps1
```

Runner dùng Windows PowerShell 5.1 và `System.Data.SqlClient`, với Windows Authentication qua Shared Memory, mã hóa bắt buộc và trust certificate chỉ cho instance local đã pin. Runner có đúng một target và một SQL Up. Không có connection string do caller truyền vào hoặc fallback. [Runner PowerShell](../deploy/database/Invoke-WishlistTestingMigration.ps1)

| Dữ liệu cần duyệt | Giá trị |
| --- | --- |
| Migration | `20261208081356_AddUserWishlists` |
| SHA-256 của raw SQL Up | `6402E10E802501800F8CCB856EB0D7CDB9F38FFBA917AD428F68259CB695D955` |
| Testing schema fingerprint trước migration | `B3230D3EF759A0281B15435ABEEAAD07C5DA6EDBBA0AC53AD1904C0999A28021` |

SQL Up đã review nằm ở `artifacts/phase1221/wishlist-up.sql`. Nếu dùng bản lưu ở nơi khác, cung cấp đường dẫn qua `-SqlPath`. Kiểm tra raw SHA-256 trên file trước khi duyệt. Mọi thay đổi byte, kể cả BOM hoặc CRLF, cần được review lại. Khi apply, chính các byte đã đọc để tính hash được giải mã và kiểm tra envelope. Runner chỉ chấp nhận format EF một batch với `BEGIN TRANSACTION;`, `COMMIT;` và một `GO` cuối. Các statement trong batch giữ nguyên. Envelope được thay bằng transaction và guards của runner. SQL Up được truyền vào `sp_executesql` dưới dạng tham số, trong cùng session với guards. [SQL Server GO](https://learn.microsoft.com/en-us/sql/t-sql/language-elements/sql-server-utilities-statements-go)

Runner chỉ lấy đoạn query metadata giữa hai marker trong `verify-demo-schema.sql`, kiểm tra hash của đoạn query và dùng fingerprint Testing đã ghi nhận ở Phase 11. Guard của Demo và các script Demo hiện có giữ nguyên. SQL Testing kiểm tra instance, catalog, transport/auth, default schema, metadata permissions, database options, hai history rows, bảng Wishlist vắng mặt, parent PK, fingerprint và 15 bảng nghiệp vụ/Identity trống. Hoạt động ghi duy nhất thuộc migration Up đã pin. [SQL guard](../deploy/database/wishlist-testing-migration-guard.sql) · [Baseline fingerprint](phase-11.4.md)

Runner lấy transaction-owned applock `GameDistributionPlatform.WishlistTestingMigration` trước khi kiểm tra schema và dữ liệu. Return code `0` hoặc `1` mới được tiếp tục. Transaction dùng `XACT_ABORT ON`, `TRY/CATCH`, rollback khi còn transaction và kiểm tra trạng thái trước và sau commit. Giữ lock cho history và các bảng được kiểm tra trống trong transaction. Trước commit, xác minh 17 tables, 17 PK, 18 trusted FK, 22 non-PK indexes, 11 unique non-PK indexes, 3 history rows và định nghĩa mới của Wishlist. Chỉ trả receipt `APPLIED` sau commit đã xác nhận. Nếu mất kết nối, timeout hoặc không nhận receipt, kiểm tra lại catalog và history bằng SELECT trước khi quyết định xử lý. [SQL Server XACT_ABORT](https://learn.microsoft.com/en-us/sql/t-sql/statements/set-xact-abort-transact-sql) · [SQL Server application locks](https://learn.microsoft.com/en-us/sql/relational-databases/system-stored-procedures/sp-getapplock-transact-sql)

## Cửa sổ Testing độc quyền

1. Ghi rõ operator, thời gian bắt đầu/kết thúc UTC và reference của cửa sổ đã duyệt. Sau khi cửa sổ bắt đầu, đếm lại 15 bảng nghiệp vụ/Identity và xác minh signature baseline.
2. Kiểm kê local app/IDE/WebApi/TestServer, SQL Server Live Test Runner, migration runners khác, CI jobs, SSMS/sqlcmd, scripts và tool vận hành có thể ghi Testing. Xác minh configuration của từng nhóm và phối hợp người sở hữu để tạm ngưng writer trong cửa sổ.
3. Kiểm tra SQL sessions/activity của catalog theo quyền được duyệt ngay trước khi chạy. Xác nhận không có writer đã biết và không có job có thể tự khởi chạy giữa preflight và commit. Giữ cửa sổ tới khi postflight và các kiểm tra được duyệt hoàn tất.
4. Applock chỉ điều phối các runner sử dụng cùng resource. Live fixture hiện dùng resource khác. Mọi writer ngoài quy ước cần xác nhận riêng từ operator. Khi thiếu bằng chứng, giữ trạng thái **NOT VERIFIED**.

## Backup và recovery cho bước riêng sau approval

1. Dùng full backup của **`GameDistributionPlatform_Test`** trong cửa sổ Testing độc quyền và trước DDL. Dùng `CHECKSUM`. Chọn `COPY_ONLY` khi cần giữ nguyên differential base hiện có. Dùng tên file mới có UTC timestamp và định danh duy nhất trong thư mục ngoài repo, hạn chế ACL và không ghi đè media cũ. [SQL Server COPY_ONLY](https://learn.microsoft.com/en-us/sql/relational-databases/backup-restore/copy-only-backups-sql-server)
2. Xác minh quyền `BACKUP DATABASE` của operator, quyền ghi/đọc của SQL Server service account và dung lượng cho backup, restore files và logs trên volume đích. Xác minh quyền riêng cần thiết để đọc header, verify và restore.
3. Đọc backup header, ghi database name, loại Full, `BackupSetGUID`, vị trí backup set, thời điểm UTC và trạng thái checksum. Chạy `RESTORE VERIFYONLY` có checksum để kiểm tra khả năng đọc của đúng backup set. Rehearse restore cùng backup set sang catalog cô lập được duyệt riêng, với file paths riêng. Xác minh migration history, schema fingerprint và baseline counts trên catalog rehearsal. [SQL Server RESTORE VERIFYONLY](https://learn.microsoft.com/en-us/sql/t-sql/statements/restore-statements-verifyonly-transact-sql)
4. RPO là thời điểm của full backup trong cửa sổ đã quiesce. Với `SIMPLE`, kế hoạch lần này dựa vào full backup đã xác minh. Ghi thời lượng restore rehearsal để đặt kỳ vọng phục hồi và xin approval cho mọi restore thật.
5. Nếu migration thất bại trước commit, đối chiếu rollback bằng history, schema và counts. Nếu đã commit và cần phục hồi, dừng writers, xác định dữ liệu phát sinh sau backup và bảo toàn bookmark theo phương án được duyệt. Down xóa bảng và các bookmark trong bảng. Restore toàn catalog có thể làm mất mọi thay đổi sau backup.

## Evidence và approval cho Step 12.2.2B2

JSON do operator chuẩn bị bên ngoài repo sau khi thu thập bằng chứng. Runner kiểm tra target, hash, thời gian, xác nhận writers và phiên backup set/rehearsal trong JSON. Các trường `reference` trỏ tới hồ sơ vận hành đã review. Runner không đọc backup media hay thẩm định các xác nhận thay operator. Dùng UTC format `yyyy-MM-ddTHH:mm:ssZ`. Ví dụ dưới đây dùng placeholder và các giá trị `false` để thể hiện trạng thái chưa có bằng chứng.

```json
{
  "targetInstance": "LAPTOP-UI1V2NBG",
  "targetCatalog": "GameDistributionPlatform_Test",
  "migrationId": "20261208081356_AddUserWishlists",
  "sqlSha256": "6402E10E802501800F8CCB856EB0D7CDB9F38FFBA917AD428F68259CB695D955",
  "exclusiveWindow": {
    "confirmedBy": "<operator>",
    "reference": "<window-evidence>",
    "startsAtUtc": "<window-start-utc>",
    "endsAtUtc": "<window-end-utc>",
    "writersQuiesced": false
  },
  "recovery": {
    "verifiedBy": "<recovery-reviewer>",
    "reference": "<backup-header-verify-and-rehearsal-evidence>",
    "backupDatabase": "GameDistributionPlatform_Test",
    "backupType": "Full",
    "backupCompletedUtc": "<backup-finish-utc>",
    "backupSetGuid": "<backup-set-guid>",
    "restoredBackupSetGuid": "<rehearsal-backup-set-guid>",
    "restoreCatalog": "<approved-isolated-rehearsal-catalog>",
    "checksumVerified": false,
    "verifyOnlyPassed": false,
    "restoreRehearsalPassed": false
  }
}
```

Sau khi xác nhận evidence và có approval dành riêng cho migration, operator phải truyền đủ các tham số sau. Xác nhận dạng chuỗi là kiểm soát vận hành. Quyền SQL Server được cấp riêng.

```powershell
.\deploy\database\Invoke-WishlistTestingMigration.ps1 `
  -Apply `
  -TargetInstance 'LAPTOP-UI1V2NBG' `
  -TargetCatalog 'GameDistributionPlatform_Test' `
  -ApprovedMigrationId '20261208081356_AddUserWishlists' `
  -ApprovedSqlHash '6402E10E802501800F8CCB856EB0D7CDB9F38FFBA917AD428F68259CB695D955' `
  -OperatorConfirmation 'APPLY 20261208081356_AddUserWishlists TO LAPTOP-UI1V2NBG/GameDistributionPlatform_Test' `
  -ReadinessEvidencePath '<absolute path to approved evidence JSON>'
```

Sau receipt thành công, kiểm tra độc lập schema, history, trusted constraints và counts bằng SELECT. Chỉ chạy Live Tests sau khi fixture được cập nhật, test scope được duyệt và catalog tiếp tục cô lập.

## Offline verification và Live fixture plan

Chạy offline tests bằng Windows PowerShell 5.1. Cung cấp `-ScriptDomPath` trỏ tới bản `net472` của ScriptDom đã có trong NuGet cache để chạy cả kiểm tra cú pháp. Test harness thay SQL executor bằng fake và chỉ gọi CLI thật ở chế độ dry run hoặc kiểm tra parameter binding.

```powershell
.\deploy\database\tests\Invoke-WishlistTestingMigration.Tests.ps1
```

Fixture sau migration cần assert 17 tables, 17 PK, 18 FK trusted, 22 non-PK indexes, 11 unique non-PK indexes, 3 history rows, đúng FK actions và thứ tự index. Kiểm tra `UserWishlists` trống trước và sau suite. Track chính xác từng cặp `(UserId, GameId)` của scenario. Trong cleanup transaction, phát hiện bookmark ngoài scenario đang trỏ tới một parent thuộc fixture và dừng nếu có. Xóa đúng các bookmark thuộc scenario trước khi xóa parent.

Concurrency test cần hai SQL sessions độc lập với cùng user/game của scenario và đồng bộ trước insert. Kỳ vọng một HTTP `201`, một `200`, cùng `AddedAt`, một dòng Wishlist và 0 UserLibrary/ownership mới. Xác minh cleanup theo cặp ID và kiểm tra lại schema cùng row counts sau suite.
