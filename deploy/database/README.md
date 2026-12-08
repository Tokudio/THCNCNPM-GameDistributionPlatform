# Triển khai SQL Server cho Local Demo

Scripts trong thư mục này phục vụ `GameDistributionPlatform_Demo` trên `LAPTOP-UI1V2NBG`. Xem [runbook Phase 11.4](../../docs/phase-11.4.md) để biết preflight, cú pháp Runner và kết quả thực thi.

| Tác vụ | File |
|---|---|
| Chạy dry run và xác nhận catalog | [Invoke-DemoDatabase.ps1](Invoke-DemoDatabase.ps1) |
| Tạo Demo catalog mới | [create-demo-database.sql](create-demo-database.sql) |
| Áp dụng hai migrations trên catalog trống | [migrations-demo.sql](migrations-demo.sql) |
| Xác minh history và schema fingerprint | [verify-demo-schema.sql](verify-demo-schema.sql) |
| Tạo Admin và categories qua Identity | [DemoBootstrap](DemoBootstrap/DemoBootstrap.csproj) |
| Full backup Demo kèm checksum | [backup-demo.sql](backup-demo.sql) |
| Khôi phục sang catalog kiểm thử riêng | [restore-demo-guide.md](restore-demo-guide.md) |

Kiểm tra trạng thái hiện tại trước khi thực thi. Với Demo đã có schema, dùng `-Action Verify` để xác minh trước lúc khởi động. Restore rehearsal dùng riêng `GameDistributionPlatform_Demo_RestoreCheck`. Backup files và credentials được lưu tại các vị trí được cấp quyền ngoài repository.
