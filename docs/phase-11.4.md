# Phase 11.4 — Chuẩn bị Demo Database

Step 11.4.1 kiểm tra SQL Server chỉ đọc, chuẩn bị scripts và kiểm thử offline. Step 11.4.2 thực thi trên môi trường Demo độc lập theo phê duyệt của chủ dự án. Phần dưới đây ghi thiết kế ban đầu và [kết quả thực thi](#step-1142--kết-quả-thực-thi-ngày-05122026).

## 1. SQL Server và database isolation

Audit ngày 05/12/2026 trên `LAPTOP-UI1V2NBG`. SQL Server 2022 Express x64 báo phiên bản `16.0.1000.6`. Kết nối kiểm tra dùng Shared Memory, Windows Authentication (NTLM) và mã hóa. Audit chỉ đọc catalog hệ thống và migration history.

| Database | Mục đích | Trạng thái audit |
|---|---|---|
| `GameDistributionPlatformDb` | Development | ONLINE, compatibility 160, SIMPLE, RCSI ON, hai migrations ghi bằng EF 9.0.2 |
| `GameDistributionPlatform_Test` | SQL Server Live Tests | ONLINE, compatibility 160, SIMPLE, RCSI OFF, hai migrations ghi bằng EF 10.0.15 |
| `GameDistributionPlatform_Demo` | Published Local Demo | Chưa tồn tại. Thiết kế compatibility 160, SIMPLE, RCSI OFF, AUTO_CLOSE OFF |
| `GameDistributionPlatform_Demo_RestoreCheck` | Restore rehearsal | Chưa tồn tại. Catalog riêng dành cho kiểm thử recovery đã được duyệt |
| Production | Triển khai public sau này | Ngoài phạm vi Phase 11.4 |

Development, Testing và `model` đều dùng `SQL_Latin1_General_CP1_CI_AS`. `model` có 0 user objects. Demo lấy cùng collation và dùng file locations được cấu hình sẵn trên instance. Người vận hành xác nhận dung lượng và quyền thư mục trước khi tạo. Demo cần SQL principal vận hành dành cho các bước create/schema/backup, còn Web API dùng Windows account được cấp đúng quyền đọc và ghi dữ liệu nghiệp vụ trên Demo. Quyền xem metadata cần có cho bước xác minh. Không cấp quyền vận hành schema hoặc backup cho tài khoản runtime. Review quyền thực tế trước khi chạy.

Môi trường Staging và Production cần kết nối và secrets riêng, chứng chỉ SQL Server hợp lệ, SQL Server được duy trì bản vá, dữ liệu và quyền truy cập tách riêng, backup có lịch và restore rehearsal. Chính sách hiện tại tắt Mock Payment, Demo ZIP mapping và startup seed trong các môi trường đó.

## 2. Migrations và kiểm tra schema

`AppDbContext` dùng SQL Server provider. EF Core 10.0.15 xác nhận model khớp snapshot. SQL sinh offline theo thứ tự sau.

1. `20261108032935_InitialCreate` tạo schema nghiệp vụ và Identity.
2. `20261114091110_AddUniqueIndexToNormalizedEmail` đổi `EmailIndex` thành unique filtered index cho `NormalizedEmail IS NOT NULL`.

SQL Server Testing có 16 user tables gồm `__EFMigrationsHistory`, 16 primary keys, 16 enabled/trusted foreign keys, 11 enabled unique non-PK indexes và 4 enabled/trusted check constraints. Fingerprint `B3230D3EF759A0281B15435ABEEAAD07C5DA6EDBBA0AC53AD1904C0999A28021` được tính từ catalog metadata gồm tên schema, tables, columns, types, defaults, indexes, keys và constraints. Giá trị dựa trên phiên bản hiện tại của project và snapshot audit. Khi source schema đổi, review baseline trước khi cập nhật fingerprint. Fingerprint là kiểm tra cấu trúc của các đối tượng đã nêu. Data integrity và recovery có bước xác minh riêng.

[create-demo-database.sql](../deploy/database/create-demo-database.sql) chỉ nhận đúng local instance, `master`, kết nối Windows Shared Memory và Demo chưa tồn tại. Script kiểm tra Development và Testing đang ONLINE, kiểm tra `model` rồi tạo đúng một catalog. `CREATE DATABASE` và thay đổi database options chạy autocommit. Nếu bước cấu hình sau tạo lỗi, dừng và kiểm tra catalog mới trước khi xử lý tiếp.

[migrations-demo.sql](../deploy/database/migrations-demo.sql) đóng gói nguyên văn SQL EF sinh với `MigrationsSqlGenerationOptions.NoTransactions`. Phần bao ngoài mở một transaction trên cùng session giữa các batch `GO`, giữ khóa chuẩn bị Demo, kiểm tra catalog trống và đối chiếu [verify-demo-schema.sql](../deploy/database/verify-demo-schema.sql) trước commit. Script yêu cầu default schema `dbo`, bật `QUOTED_IDENTIFIER`, `ANSI_NULLS` và các SET options dành cho filtered index. `XACT_ABORT ON` và `sqlcmd -b` dừng lỗi. Khi session lỗi đóng mà transaction chưa commit, SQL Server rollback transaction. Verify kiểm tra cả migration IDs, EF version và fingerprint. Nếu Demo đã có đối tượng, chạy Verify và review kết quả trước khi quyết định cách xử lý. [EF Core migration scripts](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying), [SQL Server filtered indexes](https://learn.microsoft.com/en-us/sql/relational-databases/indexes/create-filtered-indexes?view=sql-server-ver16).

## 3. Lệnh chuẩn bị

Chạy từ repo root bằng Windows PowerShell với `sqlcmd` bản ODBC. Preview cho ba hành động ghi kết thúc trước khi mở kết nối.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\database\Invoke-DemoDatabase.ps1 -Action Create
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\database\Invoke-DemoDatabase.ps1 -Action Migrate
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\database\Invoke-DemoDatabase.ps1 -Action Backup
dotnet run --project deploy/database/DemoBootstrap -- --plan
```

Sau khi Step 11.4.2 được duyệt, chạy từng lệnh và chỉ tiếp tục khi lệnh trước thành công. Xác nhận catalog chưa tồn tại và quy trình backup trước khi tạo.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\database\Invoke-DemoDatabase.ps1 -Action Create -Apply -ConfirmTarget GameDistributionPlatform_Demo
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\database\Invoke-DemoDatabase.ps1 -Action Migrate -Apply -ConfirmTarget GameDistributionPlatform_Demo
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\database\Invoke-DemoDatabase.ps1 -Action Verify
```

Runner dùng `-E -N -I -b -X1`. `-X1` vô hiệu hóa startup script và lệnh shell của sqlcmd. Nếu instance local có certificate tự ký và người vận hành chấp nhận ngoại lệ cho kết nối này, dùng `-TrustLocalCertificate` để bổ sung `-C`. Kết nối vẫn mã hóa. Kestrel HTTPS và trust policy của trình duyệt được cấu hình riêng theo Phase 11.3. [Tùy chọn sqlcmd ODBC](https://learn.microsoft.com/en-us/sql/tools/sqlcmd/sqlcmd-utility?view=sql-server-ver16).

## 4. Bootstrap Admin

Cấp `ConnectionStrings__LocalDemo` cho tiến trình PowerShell qua cấu hình local. Ví dụ cấu hình chỉ có máy, catalog và Windows Authentication.

```text
Server=lpc:LAPTOP-UI1V2NBG;Initial Catalog=GameDistributionPlatform_Demo;Integrated Security=True;Encrypt=True;TrustServerCertificate=False
```

Nếu ngoại lệ certificate local đã được duyệt, công cụ .NET nhận `TrustServerCertificate=True` trên connection string này. Dùng terminal tương tác sau khi Verify thành công.

```powershell
dotnet run --configuration Release --project deploy/database/DemoBootstrap -- --apply GameDistributionPlatform_Demo
```

CLI yêu cầu gõ lại tên catalog và xác minh kết nối thực tế cùng schema. Operator nhập và xác nhận password ẩn cho `demo-admin@example.test` lần đầu. Không truyền password qua command line, file, biến môi trường hoặc logs. Bootstrap dùng `UserManager` và `RoleManager` với `RequireUniqueEmail`, policy Identity mặc định và cùng `AppDbContext` như Web API. Một transaction lưu roles, categories và Admin sau khi giữ khóa chuẩn bị và kiểm tra lại schema. Rerun giữ nguyên password và quyền của Admin đang active. Nếu email dành riêng đã tồn tại nhưng inactive hoặc thiếu quyền, hoặc đã có một Admin khác khi email dành riêng chưa tồn tại, công cụ dừng để review. Không dùng CLI này khi API đang chạy hoặc có operator khác chỉnh dữ liệu Demo. Startup của bản publish bỏ qua bootstrap.

## 5. Dữ liệu mẫu và kịch bản chức năng

CLI dùng tám active categories của `SeedConstants` là Action, Adventure, RPG, Strategy, Simulation, Sports, Racing và Horror. Nó thêm các slug còn thiếu. Nếu slug đã tồn tại nhưng inactive, kiểm tra bằng Admin API trước khi dùng, vì game mới chỉ nhận category IDs active.

| Title và slug | Mô tả hư cấu | Category slugs | Giá VND | Discount | Kịch bản |
|---|---|---|---:|---:|---|
| Signal Path (`signal-path`) | Điều phối trạm chuyển tiếp trong một thung lũng hư cấu. | Strategy, Simulation | 80.000 | 25% | Published, checkout 60.000 VND, có ZIP |
| Orbit Courier (`orbit-courier`) | Vận chuyển tín hiệu giữa các trạm quỹ đạo. | Adventure, Racing | 0 | 0% | Published, Free Claim |
| Mosaic Ruins (`mosaic-ruins`) | Khám phá di tích và khôi phục các tấm khảm. | Adventure, RPG | 35.000 | 0% | Published, tìm bằng tên hoặc lọc Adventure. Tùy chọn mua trước rồi chuyển Archived để thử My Library |

Đăng nhập Admin, lấy category GUIDs bằng `GET /api/v1/admin/categories`. Với từng game, kiểm tra slug trước khi tạo. Gửi vào `POST /api/v1/admin/games` với `title`, `slug`, `description`, `price`, `currency: "VND"`, `discountPercent`, `categoryIds` và `media: []`. Dùng số JSON cho giá và discount, tối đa hai chữ số thập phân cho giá, slug chữ thường có dấu gạch nối, title và slug tối đa 200 ký tự. IDs phải khác nhau, tồn tại và active. Có thể bỏ media URLs và dùng placeholder của Store. Nếu thêm URL, dùng HTTP(S) tuyệt đối. Lưu `id` trả về từ `201`. Game mới là Draft. Gửi `PATCH /api/v1/admin/games/{id}/status` với `{"status":1}` để Published và `{"status":2}` để Archive khi cần.

Đăng ký `demo-buyer@example.test` và `demo-visitor@example.test` qua UI bằng password riêng do operator nhập. Mua Signal Path bằng Checkout và Mock Payment Success. API mới tạo OrderItems, Payment và Ownership qua nghiệp vụ hiện tại. Free Claim Orbit Courier tạo Order trạng thái Paid và Ownership với tổng 0 VND. Sau đó kiểm tra My Orders, My Library, và Admin Dashboard. Dùng buyer đã mua và visitor chưa mua để kiểm tra cùng một game. Guest nhận 401 ở download API, visitor nhận 404, buyer được tải gói ZIP. Mock Payment mô phỏng kết quả nội bộ, nằm ngoài luồng thanh toán thật.

## 6. Published Local Demo và ZIP

`deploy/local/build.ps1` đóng gói Angular, Web API và `DemoPackages/demo-signal-path.zip` ngoài `wwwroot`. Package mẫu được kiểm tra ở Phase 11.3 có 504 bytes và SHA-256 `02476ACC37186A78986EA4D74CEB106288287940411C948C7786B5F330FEE0B6`. `run.ps1` và `smoke-test.ps1` có Verify mode dùng được trước khi có database. Demo mode yêu cầu catalog đúng tên, local Shared Memory, migration history khớp và `Jwt__SigningKey` cấp ngoài repo. Dùng cấu hình Windows Authentication và `Encrypt=True` ở mục 4 cho runtime. Các giá trị này do operator cấp cho Local Demo hosting. Kestrel phục vụ HTTPS trên loopback. Giữ JWT, password và token smoke trong phiên làm việc. [Phase 11.3](phase-11.3.md).

Sau khi API tạo Signal Path, dùng chính GameId trả về trong tiến trình chạy Demo.

```powershell
$gameId = [Guid]::Parse((Read-Host 'GameId cua Signal Path tu Admin API'))
if ($gameId -eq [Guid]::Empty) { throw 'Invalid GameId.' }
[Environment]::SetEnvironmentVariable("GameDownloads__Packages__$gameId", 'demo-signal-path.zip', 'Process')
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\local\run.ps1
```

Khởi động lại bằng cùng mapping sau khi đã tạo game qua phiên Demo chỉ dành cho chuẩn bị, rồi chạy `smoke-test.ps1` ở Demo mode và kiểm thử Chrome. Từ My Library tải qua `GET /api/v1/library/my/{gameId}/download`, đối chiếu tên và SHA-256. Kiểm tra tải bằng direct URL trả 404, refresh route hoạt động và dữ liệu vẫn tồn tại sau restart. Backup trước E2E để có mốc dữ liệu ban đầu, rồi backup lần nữa sau nếu cần giữ Orders và Ownership đã kiểm thử.

## 7. Backup, restore và xử lý lỗi

Sau phê duyệt, cấp `GDP_DEMO_BACKUP_DIRECTORY` là thư mục riêng hiện có trên ổ local cố định, ngoài repo và web root. SQL Server service account cần quyền ghi và đọc tại đó. Giới hạn ACL cho service account và operator có trách nhiệm. `.bak` chứa dữ liệu tài khoản và hashes, nên lưu tại nơi riêng với retention rõ ràng.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\database\Invoke-DemoDatabase.ps1 -Action Backup -Apply -ConfirmTarget GameDistributionPlatform_Demo -BackupDirectory $env:GDP_DEMO_BACKUP_DIRECTORY
```

Script xác minh schema, ghi full `COPY_ONLY` với `CHECKSUM`, tên file UTC và GUID. Sau đó script đọc header, chạy `RESTORE VERIFYONLY WITH CHECKSUM` và trả path, thời điểm backup và thời điểm xác minh. File phải ở thư mục đã được xác nhận, tên chưa tồn tại, và script dùng `NOINIT, NOFORMAT` để giữ backup media hiện có. [Backup SQL Server](https://learn.microsoft.com/en-us/sql/t-sql/statements/backup-transact-sql?view=sql-server-ver16), [hướng dẫn restore riêng](../deploy/database/restore-demo-guide.md).

| Triệu chứng | Kiểm tra |
|---|---|
| Create bị từ chối | Kiểm tra instance, quyền metadata, state của Development/Testing, `model` và trạng thái Demo hiện có. |
| Migrate thất bại hoặc mất kết nối | Kiểm tra trạng thái catalog và Verify trước khi quyết định chạy lại. Dừng nếu thấy schema bị lệch hoặc trạng thái khác dự kiến. |
| Verify lỗi hash hoặc history | Đối chiếu metadata với migration source và Testing, tìm index, constraint hoặc option bị lệch. |
| Bootstrap bị từ chối | Kiểm tra catalog, Windows Authentication, schema, kết nối và trạng thái tài khoản dành riêng. Xem error code của Identity nếu password không đạt policy. |
| Backup thất bại | Kiểm tra dung lượng, path local và ACL của SQL Server service account. Đánh dấu file của lần lỗi và chọn tên mới cho lần chạy được duyệt tiếp theo. |
| Runtime báo Demo Database BLOCKED | Kiểm tra `ConnectionStrings__LocalDemo`, mã hóa, Windows Authentication, catalog, history và app artifact. Verify mode vẫn dùng để kiểm tra hosting. |

## 8. Điều kiện nghiệm thu Step 11.4.2

Xác nhận lại allowlist catalog và quyền access. Theo thứ tự, tạo Demo, áp dụng migrations, Verify, chạy bootstrap, tạo catalog dữ liệu giả, lấy GameId và bật mapping, backup và kiểm tra file. Tiếp đó xác minh trên published app bằng Chrome với Admin và hai User, gồm login, Store/Search/Filter, Checkout, Mock Payment Success, Free Claim, My Library, tải ZIP có Ownership, chặn tài khoản khác, kiểm tra Admin và restart. Cuối cùng lặp lại audit metadata Development/Testing và ghi kết quả, path backup, RPO/RTO thực tế của rehearsal khi có phê duyệt.

Step 11.4.1 dùng ScriptDom SQL Server 2022 để parse bốn SQL scripts sau khi mở rộng SQLCMD includes và thay variables mẫu, kiểm tra body migration khớp EF output và PowerShell dry run. Kiểm thử bootstrap dùng SQLite in-memory. Kết quả live migration, backup, restore và Functional Demo E2E cần được ghi nhận riêng qua thao tác thực tế đã duyệt.

## Step 11.4.2 — Kết quả thực thi ngày 05/12/2026

### Database và dữ liệu mẫu

Trước khi tạo, Development và Testing đang ONLINE, Demo và RestoreCheck chưa tồn tại. Kết nối audit dùng Windows Authentication qua Shared Memory, encryption TRUE. Kestrel đã có certificate localhost được trust. SQL Server certificate chain chưa được trust nên phiên local dùng `-TrustLocalCertificate` và `TrustServerCertificate=True` với Shared Memory và encryption bắt buộc. Ổ `C:` còn khoảng 41,3 GB trước khi tạo. ACL DATA và Backup được xác minh cho `NT SERVICE\MSSQLSERVER`.

Demo đã được tạo ONLINE, compatibility 160, SIMPLE, RCSI OFF, AUTO_CLOSE OFF và ban đầu có 0 user objects. Runner áp dụng hai migrations EF Core 10.0.15. Verify cho kết quả fingerprint `B3230D3EF759A0281B15435ABEEAAD07C5DA6EDBBA0AC53AD1904C0999A28021` và khớp Testing. Kiểm tra trực tiếp thấy `EmailIndex` unique với filter `[NormalizedEmail] IS NOT NULL`, hai unique indexes trên Payment theo OrderId và AttemptNumber hoặc IdempotencyKey, và unique Ownership theo UserId và GameId. SQL Server cảnh báo hai composite clustered primary keys của Identity trên `AspNetUserLogins` và `AspNetUserTokens` có độ dài khai báo tối đa vượt 900 bytes. Demo dùng luồng email/password với Identity và JWT.

Bootstrap thực thi qua CLI với console ẩn mật khẩu. Rerun xác nhận Admin hiện có. SQL xác minh một Admin active có PasswordHash, hai roles và tám active categories. Admin API tạo và Publish catalog dưới đây, sau đó xác minh Search và Filter. Buyer và Visitor đăng ký qua API, có GUID khác nhau và role User, login được và nhận 403 khi gọi Admin API.

| Game | GameId thực tế | Giá |
|---|---|---|
| Signal Path | `bdbf754a-391c-4597-a31f-1a91809ef5e7` | 80.000 VND, giảm 25% còn 60.000 VND |
| Orbit Courier | `34780164-d164-46c5-bd1c-43bc0239530e` | 0 VND |
| Mosaic Ruins | `e471f86b-ccbc-47d1-8dc3-78a83578952e` | 35.000 VND |

### Backup và Restore

Backup file `GameDistributionPlatform_Demo_20261205T004540Z_FCCBFDC5-E855-41E5-9EDF-FB92D1D6B7DD.bak` được tạo lúc khoảng 07:45:40 giờ Việt Nam tại `C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\Backup`, ngoài repository và web root. File có 5.230.592 bytes, SHA-256 `C4815EFE5FC2FCD9630312979F139042148C8E09E9C99D342CD71E0CB1181E28`. Header khớp Demo, full `COPY_ONLY`, checksum bật và position 1. `RESTORE VERIFYONLY WITH CHECKSUM` báo backup set hợp lệ.

Restore đã hoàn thành sang `GameDistributionPlatform_Demo_RestoreCheck` bằng `WITH MOVE` tới hai file mới mang tên catalog đích. Catalog ONLINE ở compatibility 160 và SIMPLE. `DBCC CHECKDB`, migration history và fingerprint đều pass. Inventory khớp thời điểm backup gồm 3 Users, 3 Games, 8 Categories, 0 Orders, 0 Payments và 0 Ownership. Thời gian từ lúc bắt đầu restore tới khi hoàn tất xác minh SQL là khoảng 100 giây, chưa gồm thời gian khôi phục môi trường chạy ứng dụng. Login trên RestoreCheck là **NOT EXECUTED** vì allowlist hiện tại của bản publish chỉ nhận catalog Demo. RestoreCheck được giữ lại để review. Bản backup này lưu mốc trước checkout nên các giao dịch được tạo sau đó nằm ngoài mốc phục hồi của file này. [Quy trình khôi phục](../deploy/database/restore-demo-guide.md).

### Khởi động lại bản Demo đã kiểm tra

Bản release `20261205T003810Z-1d1677d7` ở `artifacts/local-demo/20261205T003810Z-1d1677d7/app`. Angular và API dùng chung `https://localhost:7443`, listeners được xác minh chỉ trên `::1` và `127.0.0.1`. Chạy trong PowerShell của Windows account đã vận hành Demo. Signing key và mật khẩu riêng của ba tài khoản giả lập nằm ở `%LOCALAPPDATA%\GameDistributionPlatform-Phase1142`, được bảo vệ bằng ACL riêng và Windows DPAPI theo user. Ví dụ sau chỉ tải signing key vào tiến trình, giữ nguyên chính sách HTTPS và ánh xạ ZIP bằng GameId đã tạo.

```powershell
$secretDir = Join-Path $env:LOCALAPPDATA 'GameDistributionPlatform-Phase1142'
$signingKey = ConvertTo-SecureString (Get-Content -Raw -LiteralPath (Join-Path $secretDir 'Jwt.dpapi'))
$env:Jwt__SigningKey = [PSCredential]::new('LocalDemo', $signingKey).GetNetworkCredential().Password
$env:ConnectionStrings__LocalDemo = 'Server=lpc:LAPTOP-UI1V2NBG;Initial Catalog=GameDistributionPlatform_Demo;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
${env:GameDownloads__Packages__bdbf754a-391c-4597-a31f-1a91809ef5e7} = 'demo-signal-path.zip'
try {
    powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\local\run.ps1 -AppPath .\artifacts\local-demo\20261205T003810Z-1d1677d7\app -Port 7443
} finally {
    Remove-Item -LiteralPath 'Env:Jwt__SigningKey', 'Env:ConnectionStrings__LocalDemo', 'Env:GameDownloads__Packages__bdbf754a-391c-4597-a31f-1a91809ef5e7'
}
```

### Published Chrome E2E

Chrome `158.0.8127.89` chạy các kịch bản trên cùng bản publish. Nhóm checkout và nhóm Visitor/Admin dùng các phiên trình duyệt riêng, còn restart dùng một tiến trình Kestrel mới với cùng artifact và database.

| Kịch bản | Kết quả |
|---|---|
| Store | PASS. Store Home hiển thị game đã Published. Search tìm đúng Mosaic Ruins, lọc Strategy tìm đúng Signal Path, Game Detail mở đúng GameId. |
| Authentication | PASS. Buyer login, JWT dùng được với `/api/v1/auth/me`, xem Profile, logout xóa session, login lại thành công. |
| Checkout và Mock Payment | PASS. Signal Path giá 80.000 VND giảm 25% còn 60.000 VND. Order Paid và replay cho cùng kết quả. SQL xác nhận đúng một Payment thành công, attempt 1, server idempotency key khớp và một Ownership cho game. |
| My Library và Free Claim | PASS. Signal Path xuất hiện trong Library, liên kết từ Store dùng đúng GameId và refresh giữ chi tiết. Orbit Courier được claim với order 0 VND và không có Payment. Visitor nhận 404 với Library Detail và khi đọc hoặc thanh toán đơn của Buyer. |
| Secure Download | PASS. Chrome tải `demo-signal-path.zip` qua API 200, đọc được hai entries và khớp SHA-256 `02476ACC37186A78986EA4D74CEB106288287940411C948C7786B5F330FEE0B6`. Visitor nhận 404, guest nhận 401, URL static nhận 404. |
| Admin | PASS. Admin mở Dashboard, Games, Categories, Orders, Users. User nhận 403 và RoleGuard chuyển đến Access Denied, guest nhận 401 tại Admin API. |
| Restart và persistence | PASS. Smoke script chạy trên tiến trình mới. Buyer đăng nhập lại, đọc cùng order và hai game đã sở hữu. SQL đối chiếu trước/sau khớp order IDs, payment và ownership IDs. |
| Browser security | PASS. Protected Route giữ returnUrl nội bộ, Back/Forward và refresh hoạt động. Khi đổi tài khoản, Chrome chỉ thấy Library của tài khoản hiện tại. Login rate limiting trả 429 kèm Retry-After, ProblemDetails và no-store. Browser chạy trên cùng HTTPS origin và không phát sinh mixed content. |

Inventory Demo sau restart gồm 3 Users, 2 Roles, 8 active Categories, 3 Published Games, 2 Orders trạng thái Paid, 1 Mock Payment và 2 Ownership. Published process và Chrome được dừng sau kiểm thử. Khi trình diễn, chạy lại lệnh ở mục trên và dùng tài khoản giả lập tương ứng. Nếu nhận 429 trong khi demo, chờ theo Retry-After rồi tiếp tục.

### Regression và kiểm tra an toàn cuối

| Suite | Passed |
|---|---:|
| Infrastructure | 119 |
| WebApi Integration | 190 |
| Angular Vitest | 124 |
| SQL Server Live | 15 |
| **Tổng** | **448** |

.NET Release Build, Angular Production Build và TypeScript app/spec checks đều pass. Bước đóng gói có cảnh báo `NU1900` vì sandbox không truy cập được nguồn advisories của NuGet. Regression Release Build chạy offline với NuGet audit tắt cho tiến trình build và báo 0 errors. Các tests Live dùng riêng fixture hiện có trên Testing. Preflight và hậu kiểm đều xác nhận 15 bảng nghiệp vụ Testing trống.

Audit trước/sau đối chiếu 41 dòng metadata và số lượng bản ghi tổng hợp của Development và Testing. Cả hai catalog vẫn ONLINE, migration history, fingerprint và số dòng theo bảng đều khớp baseline. Demo và RestoreCheck ONLINE. Các dữ liệu phát sinh từ Chrome chỉ được ghi vào Demo. Git staging trống và `git diff --check` pass. Bản publish, Chrome evidence và trình điều phối kiểm thử nằm trong `artifacts/` đã ignore. SQL backup và các file DPAPI ở ngoài repo.
