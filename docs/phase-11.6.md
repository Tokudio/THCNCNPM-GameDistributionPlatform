# Phase 11.6 — Hồ sơ tài liệu kỹ thuật

Ngày 05/12/2026, bộ tài liệu được đối chiếu với working tree trên `main`, HEAD `dae618b`, gồm các thay đổi Phase 11.2–11.5 chưa commit. Phạm vi của bước này là Markdown trong repository. Baseline **455 tests** thuộc Phase 11.5. Application tests không chạy lại trong Phase 11.6.

## Bản đồ tài liệu và nguồn

| Tài liệu | Nguồn dùng để đối chiếu |
|---|---|
| [README](../README.md) và [Architecture](architecture.md) | Project references, `Program.cs`, Angular routes, app config, manifest và lockfile. |
| [Database và ERD](database.md) | Domain Entities, Identity entity, DbContext, configurations, migrations và snapshot. |
| [API Reference](api.md) | Controller/action attributes, Health endpoint mapping, DTOs, service logic và global errors. |
| [Security](security.md) | JWT generation/validation, Identity, middleware và Angular guards/interceptor/AuthService. |
| [Checkout & Payment](checkout-payment.md) | OrderService, OrderPricing, SQL Server fixtures và bằng chứng Phase 11.4.2. |
| [My Library & Download](library-download.md) | LibraryController, Ownership queries, local storage và Angular Download flow. |
| [Deployment](deployment.md) và [Testing](testing.md) | PowerShell scripts, CI workflow, runbooks và kết quả Phase 11.2–11.5. |
| [User Guide](user-guide.md) | Route và UI labels trong Angular HTML/templates. |

## Các điểm cần dùng source hiện tại

- `GameService.LoadCategoriesAsync` yêu cầu Category IDs tồn tại. Category inactive vẫn gán được ở Admin Game API. Public Store ẩn category inactive khi hiển thị và lọc. Đây là quy tắc trong tài liệu mới. Bước chuẩn bị dữ liệu mẫu của Phase 11.4 vẫn dùng active categories.
- API có `GET /api/v1/orders/my`. Angular hiện tập trung Order UI cho Checkout, Result và Admin Orders. User Guide dùng các màn hình có route trong `app.routes.ts`.
- SQL error `1222` được kiểm tra trực tiếp trong SQL Server fixture. Handler của OrderService chỉ map `1205`, `2601` và `2627` sang conflict. Tài liệu Checkout giữ phạm vi chính xác của mỗi test.
- `PaymentMethod.VnPay` tồn tại trong enum. Code Checkout tạo `PaymentMethod.Mock`. ERD giữ cột `DemoDownloadUrl` theo migration, còn luồng download thực tế dùng mapping ZIP theo GameId.
- Startup validator ngoài Development/Testing hiện chặn tên catalog Development và Testing. Release review Production vẫn cần xác minh catalog đích riêng, bao gồm việc loại Demo và RestoreCheck. Chi tiết nằm trong [Security](security.md).

[GameService](../backend/src/GameDistributionPlatform.Infrastructure/Services/GameService.cs) · [Angular Routes](../frontend/src/app/app.routes.ts) · [OrderService](../backend/src/GameDistributionPlatform.Infrastructure/Services/OrderService.cs) · [SQL Server Concurrency Tests](../backend/tests/GameDistributionPlatform.WebApi.Tests/SqlServer/SqlServerConcurrencyTests.cs).

## Trạng thái và phạm vi đã chứng minh

Phase 11.4.2 lưu bằng chứng Published Chrome E2E và Restore Rehearsal ở catalog riêng. Login trên RestoreCheck nằm ngoài bằng chứng rehearsal hiện tại. Phase 11.5 lưu kết quả Health smoke và regression. **Remote GitHub Actions Execution — NOT EXECUTED. Public Deployment — NOT EXECUTED. External Monitoring — NOT CONFIGURED.** Giới hạn còn lại gồm Real Payment, Production Game Storage, Public Ingress, CSP và quy trình cấp Production Admin.

[Bằng chứng Local Demo](phase-11.4.md) · [Baseline và tình trạng CI](phase-11.5.md).

## Validation Phase 11.6

| Kiểm tra | Kết quả |
|---|---|
| Markdown | 11 file UTF-8, 146 relative links, 19 code blocks có cặp mở/đóng. |
| Mermaid | 8/8 sơ đồ đã parse và render thành SVG cục bộ bằng Mermaid 11.12.0 trong Chrome headless. Chưa xác minh render trên GitHub repository. |
| Backend contract | Đối chiếu 31 controller actions, 4 cặp method/route Health và 2 ví dụ JSON với DTOs. |
| Database ERD | Đối chiếu 16 bảng và 16 quan hệ FK, gồm cột, kiểu, PK và FK được vẽ. |
| Frontend | Đối chiếu 21 Angular routes và 24 UI labels với source. |
| Deployment | Bash và PowerShell code blocks qua kiểm tra cú pháp. Các lệnh run/deploy chỉ xuất hiện dưới dạng hướng dẫn. |
| Safety | Quét các mẫu raw JWT, SigningKey gán giá trị và connection string có password. Git whitespace check pass. |

Source runtime, scripts, workflow và các phase reports trước được bảo toàn. Phase 11.6 không kết nối SQL Server, chạy application tests, ghi database hoặc triển khai. Bộ tài liệu sẵn sàng cho Final Review.
