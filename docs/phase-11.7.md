# Phase 11.7 — Graduation Demo, Final Regression và Release Readiness

Ngày kiểm tra **05/12/2026**, giờ Việt Nam. Bằng chứng local nằm trong `artifacts/phase117/`, đã được Git ignore.

## A. Executive Summary

**Local Graduation Demo — READY với artifact đã xác minh. Technical Documentation — COMPLETE.** Published Smoke và Chrome read-only pass. Regression **455/455**, bằng baseline Phase 11.5. Local CI lint pass. **Remote CI — NOT EXECUTED, PENDING VERIFICATION**. **Public Production — NOT READY / NOT EXECUTED.** Build toolchain npm có advisories critical/high cần review riêng trước khi duyệt release công khai.

## B. Git Baseline

- Branch `main`. HEAD và local remote-tracking ref `origin/main` cùng ở `dae618b29b4b9b0d3e816c0c3d242205c0bd2ca9`. Năm commit từ mới đến cũ là `dae618b`, `2abd092`, `a9fa3cc`, `994dd45`, `1a33124`. Không fetch nên local remote-tracking ref chỉ chứng minh baseline local.
- Đầu Phase 11.7 có **53 paths**, gồm 15 tracked modified và 38 untracked, staging trống. Tracked diff ban đầu có 261 dòng thêm, 90 dòng xóa, cộng bốn binary `.vs`. Sau khi thêm bốn docs, working tree có **57 paths**, 15 modified và 42 untracked.
- Đã chạy `git branch --show-current`, `git status --short --untracked-files=all`, `git log -5 --oneline`, `git diff --stat` và `git diff --check`. Git báo chuyển đổi LF/CRLF theo cấu hình working copy. Diff whitespace check vẫn pass. Các file mới được kiểm tra whitespace và links riêng.
- Quét mẫu credential trên 325 file text của Git và working tree. Một kết quả là chuỗi giả lập trong `ProblemDetailsTests` dùng để kiểm tra lỗi 500 không lộ dữ liệu. Browser bundle safety check pass.

| Nhóm | Đề xuất với release commit sau phê duyệt |
|---|---|
| Phase 11.2, WebApi Security | Source `Program.cs`, `appsettings.json`, `DeploymentSecurity.cs`, `AuthService.cs`, hai file Exceptions. Fixtures, `DeploymentHttpTests.cs`, `DeploymentStartupTests.cs`, `LibraryEndpointTests.cs` và báo cáo tương ứng. |
| Phase 11.3, Local Publish | `.gitignore` cho `/artifacts/`, WebApi project file, `LocalDemoHosting.cs`, `LocalDemoHostingTests.cs`, ba script `deploy/local/*.ps1` và báo cáo. |
| Phase 11.4, Demo DB | `deploy/database/` gồm script có target guards, SQL đã review, DemoBootstrap, hướng dẫn và `DemoBootstrapTests.cs` cùng Infrastructure test project file. |
| Phase 11.5, CI và Health | `.github/workflows/ci.yml`, bundle scanner, `HealthEndpoints.cs`, `HealthEndpointTests.cs`, cùng cập nhật smoke, Program, fixture và tài liệu. |
| Phase 11.6–11.7 | README đã cập nhật từ Phase 11.6, tài liệu kỹ thuật và bốn file chuẩn bị bảo vệ. |
| Tracked binaries | Giữ ZIP mẫu đã tracked trong `DemoPackages`, checksum khớp bản publish. Loại toàn bộ `backend/.vs/` khỏi release commit dự kiến. Có sáu file `.vs` đang tracked, bốn file đã dirty từ trước và SHA-256 của chúng khớp trước/sau Phase 11.7. |
| Dữ liệu local | Để ngoài staging các outputs `artifacts/`, `bin/`, `obj/`, `dist/`, `node_modules/`, scratch scripts, Chrome profiles, TRX, logs, database/backup, cert private keys, `.env` và DPAPI. |

## C. Release Inventory

| Thuộc tính | Giá trị |
|---|---|
| Release ID | `20261205T021516Z-d4cdcb37` |
| Source | Working tree trên `main` tại HEAD `dae618b29b4b9b0d3e816c0c3d242205c0bd2ca9` với thay đổi Phase 11 chưa commit |
| Artifact | `artifacts/local-demo/20261205T021516Z-d4cdcb37/app` |
| Thời gian build | 05/12/2026, 09:15 ICT, release ID sinh lúc 02:15:16 UTC |
| Build toolchain | .NET SDK 10.0.404, Node 22.16.0, npm 11.21.1, Angular Core 21.2.25, Angular CLI 21.2.29 |
| Runtime | Framework-dependent `net10.0`. Host đã dùng .NET/ASP.NET Core 10.0.15. EF Core 10.0.15 |
| SHA-256 WebApi DLL | `3AA9CDBCF51FD330DD03285D7F4B4E3BD9A389E6686E24E7CF7B2F9DE27EBF9D` |
| SHA-256 Demo ZIP | `02476ACC37186A78986EA4D74CEB106288287940411C948C7786B5F330FEE0B6` |
| SHA-256 manifest | `C82C78418AE05042954D461D654464B98FA632C55C1602F9352A089A0ECD100F` cho `artifacts/phase117/release.sha256`. Manifest liệt kê SHA-256 của 127 tệp trong thư mục artifact. |

Script build cập nhật con trỏ ignored `latest.txt`. Release Phase 11.4.2 `20261205T003810Z-1d1677d7` và Phase 11.5 `20261205T011852Z-2a4ed1ae` ở thư mục riêng. Khi rehearsal, dùng `-AppPath` để chọn bản đã kiểm tra. [Build](../deploy/local/build.ps1) · [Run](../deploy/local/run.ps1) · [Smoke](../deploy/local/smoke-test.ps1).

## D. Application Readiness

Release Publish và Angular Production Build pass. Kestrel chỉ listen `::1` và `127.0.0.1` tại `https://localhost:7467`. Angular, hashed assets và API dùng chung origin. Refresh route SPA trả index. Route API/Health thiếu và URL static ZIP trả 404 ngoài SPA. Bundle check pass, ZIP vật lý nằm ngoài `wwwroot`. Hai host Verify và Demo đã dừng sau kiểm tra. [LocalDemoHosting.cs](../backend/src/GameDistributionPlatform.WebApi/Hosting/LocalDemoHosting.cs) · [HealthEndpoints.cs](../backend/src/GameDistributionPlatform.WebApi/Hosting/HealthEndpoints.cs) · [Program.cs](../backend/src/GameDistributionPlatform.WebApi/Program.cs).

## E. Demo Database State

`GameDistributionPlatform_Demo` ONLINE, compatibility 160, SIMPLE. SQL audit dùng Windows Authentication qua Shared Memory với encryption bắt buộc. Hai migrations `20261108032935_InitialCreate` và `20261114091110_AddUniqueIndexToNormalizedEmail` đều ghi EF Core 10.0.15. Fingerprint schema `B3230D3EF759A0281B15435ABEEAAD07C5DA6EDBBA0AC53AD1904C0999A28021`. Audit thấy **16 bảng** gồm EF history, **16 FK enabled/trusted**, **11 unique indexes ngoài PK**, **4 CHECK constraints enabled/trusted**.

| Dữ liệu | Đã xác minh |
|---|---|
| Users / Roles | 3 active Users, gồm 1 Admin và 2 User |
| Categories / Games | 8 active categories, 3 Published games, 6 GameCategories, 0 GameMedia |
| Signal Path | Giá 80.000 VND, giảm 25%. Order Paid 60.000 VND, một Mock Payment Succeeded và một Ownership |
| Orbit Courier | Giá 0 VND. Order Paid 0 VND, không phát sinh Payment và có một Ownership |
| Mosaic Ruins | Giá 35.000 VND, không có Order hoặc Ownership trong inventory hiện tại |
| Tổng | 2 Orders Paid, 2 OrderItems, 1 Mock Payment, 2 UserLibraries |

## F. Backup & Recovery

Backup `GameDistributionPlatform_Demo_20261205T004540Z_FCCBFDC5-E855-41E5-9EDF-FB92D1D6B7DD.bak` còn tồn tại ngoài repo, dưới thư mục backup của SQL Server. Kích thước **5.230.592 bytes**, SHA-256 `C4815EFE5FC2FCD9630312979F139042148C8E09E9C99D342CD71E0CB1181E28`. Metadata hiện tại khớp backup set `8E2C71E7-4560-49BF-8406-F3E0D196EFB8`, full COPY_ONLY, checksum, position 1, không đánh dấu damaged. `msdb` xác nhận restore vào `GameDistributionPlatform_Demo_RestoreCheck` ngày 05/12/2026. Catalog này vẫn ONLINE. Phase 11.4.2 đã chạy `RESTORE VERIFYONLY WITH CHECKSUM` và `DBCC CHECKDB`. Từ restore tới xác minh SQL mất khoảng 100 giây.

Backup chụp **trước Checkout**. RestoreCheck có **0 Orders, 0 Payments, 0 Ownership**. Restore lần mới, app login tới RestoreCheck và Final Demo Checkpoint Backup đều **NOT EXECUTED**. Đề xuất một checkpoint sau Checkout theo quy trình backup có phê duyệt riêng. [Bằng chứng Phase 11.4.2](phase-11.4.md#backup-và-restore) · [Demo Recovery Plan](final-checklist.md#demo-recovery-plan).

## G. Graduation Demo Script

Kịch bản 12 phút gồm mở đầu, Public Store, Authentication, Checkout Result, My Library, Secure Download, Admin và kết luận. Có thao tác UI, lời nói, kỳ vọng và dự phòng ở mỗi phần. Kịch bản chính đọc hai giao dịch có sẵn. Chủ dự án có thể chọn thao tác ghi vào Demo sau phê duyệt riêng. [Kịch bản bảo vệ](graduation-demo.md).

## H. Architecture Explanation

WebApi là composition root. Domain giữ entity và enum. Application chứa contracts, DTO và OrderPricing. Infrastructure thực hiện các contracts qua EF Core, Identity, JWT và storage. Angular là HTTP client cùng origin trên Local Demo. Đã đối chiếu project references, runtime pipeline, Angular routes và roles với tài liệu Phase 11.6. [Kiến trúc](architecture.md).

## I. ERD Explanation

Đọc ERD theo `Game → OrderItem → Order → Payment`, rồi `OrderItem → UserLibrary`. Identity GUID nối `AspNetUsers` với Orders và UserLibraries. FK bảo vệ tham chiếu. Unique index `(UserId, GameId)` tránh cấp quyền trùng. Hai unique index Payment giữ tính duy nhất của attempt và idempotency key. Các bảng, migrations và quan hệ được đối chiếu với SQL metadata của Demo ở mục E. [Database ERD](database.md).

## J. API & Security Explanation

API ngăn Guest bằng 401, từ chối User ở Admin API bằng 403 và ẩn tài nguyên ngoài Ownership bằng 404. Checkout lưu giá server-side và cấp Ownership atomically khi thanh toán mô phỏng thành công hoặc Free Claim. Tải ZIP yêu cầu JWT và Ownership, kiểm tra lại khi stream dù Download Info đã trả sẵn sàng. DTO số tiền được ghi thành JSON string để giữ giá trị decimal. [API Reference](api.md) · [Security](security.md) · [Checkout](checkout-payment.md) · [Library và Download](library-download.md).

## K. Defense Questions

45 câu hỏi và trả lời tiếng Việt, chia bảy nhóm từ tổng quan đến Demo/Production. Các câu hỏi implementation dẫn nguồn và minh họa bằng luồng hiện có. [Câu hỏi bảo vệ](defense-questions.md).

## L. Published Functional Verification

| Phạm vi | Kết quả Phase 11.7 |
|---|---|
| Verify smoke | PASS. Live 200, Ready 503, Catalog 503 ProblemDetails. SPA, assets và JWT challenge hoạt động. |
| Demo smoke | PASS. Live/Ready 200, Catalog 200 JSON, unknown API/Health 404, guest endpoints 401, ZIP static 404. User 403 được thử trong Chrome. |
| Store và Authentication | Chrome 158.0.8127.89. Search Mosaic Ruins, Strategy → Signal Path, Guest redirect, login Buyer, Visitor và Admin, JWT `/auth/me` và Profile pass. |
| Checkout và My Library | Đọc hai Order sẵn có, xác minh giá và quyền sở hữu, mở **Payment successful** và **Game claimed**. **View in My Library** dùng đúng GameId. Library Detail refresh pass. |
| Secure Download | Download Info và ZIP 200 cho Buyer. ZIP tải khớp bytes và SHA-256 của artifact. Guest 401, Visitor 404, static 404. |
| Admin và Browser | Dashboard, Games, Categories, Orders, Users pass ở role Admin. Visitor gặp Angular RoleGuard và API 403. Back/Forward, refresh, logout, no mixed content và protected API no-store pass. Các response được quan sát qua HTTPS, không thấy response bảo vệ được dùng lại từ disk cache, prefetch hay Service Worker. |
| Demo write scenarios | Create Order, Mock Payment và Free Claim là historical Published E2E Phase 11.4.2. Phase 11.7 chỉ đọc giao dịch. Browser verifier chỉ cho phép API reads và Login. Create Game và Disable User cũng không được thực thi trong Final Smoke. |

Chrome verifier lần đầu so sánh số tiền với JavaScript number, trong khi DTO trả JSON string. Đã điều chỉnh verifier ignored theo contract và chạy lại đến PASS. Application và tests checked-in không thay đổi. [Historical E2E](phase-11.4.md#published-chrome-e2e) · [Order DTOs](../backend/src/GameDistributionPlatform.Application/DTOs/OrderDtos.cs).

## M–P. Automated Regression

| Mục | Môi trường | Passed | Baseline |
|---|---|---:|---:|
| M. Infrastructure | xUnit, Release, filter `Database!=SqlServer` | 119 | 119 |
| N. WebApi Integration | xUnit/TestServer, Release, SQLite, filter `Database!=SqlServer` | 197 | 197 |
| O. Angular | Vitest 4.1.12, 8 test files | 124 | 124 |
| P. SQL Server Live | Gated fixture, `Database=SqlServer`, catalog Testing riêng | 15 | 15 |
| **Tổng** | **0 failed, 0 skipped ở lượt hoàn tất** | **455** | **455** |

TypeScript app/spec pass. Lượt WebApi đầu có 50 failures vì Windows sandbox không cho ghi `.NET Runtime` Event Log. Chạy lại đủ 197 tests với `Logging__EventLog__LogLevel__Default=None` cho tiến trình test và không đổi cấu hình Windows. Lượt build/publish thành công với cảnh báo `NU1900` do sandbox không lấy được advisories. Fresh restore trong output ignored riêng với `NuGetAudit=true`, `NuGetAuditMode=all` hoàn tất không có cảnh báo advisory. SQL Server Live preflight/hậu kiểm xác nhận Testing có 15 bảng nghiệp vụ trống và dùng đúng local instance. [Testing Guide](testing.md).

## Q. CI Workflow Status

**LOCAL WORKFLOW VALIDATION — PASS. REMOTE CI — NOT EXECUTED.** `actionlint` 1.7.12 pass. Workflow push/PR vào `main` và manual dispatch, hai jobs Ubuntu 24.04 độc lập, pin action theo full SHA, quyền `contents: read`, checkout không giữ credentials. Backend dùng .NET 10 GA, restore/build/test SQLite, loại SQL Live. Frontend dùng Node 22, npm 11.21.1, `npm ci`, type checks, production build, bundle safety check và Vitest. TRX chỉ chạy local trên runner và summary lấy số đếm. Workflow không có upload artifacts hoặc Production CD. Sau commit/push được duyệt mới xác minh runner GitHub thực tế. [CI workflow](../.github/workflows/ci.yml) · [CI review Phase 11.5](phase-11.5.md).

## R. Security Review

| Control | Bằng chứng và giới hạn |
|---|---|
| JWT, roles, ownership | Xác minh signature/issuer/audience/lifetime, lấy user và roles hiện hành từ DB. Chrome và integration tests xác nhận 401/403/404. Browser logout dọn session. Token vẫn có lifetime riêng, MVP chưa có refresh token hoặc revocation store. |
| Rate Limiting và logs | Login/register dùng fixed window theo IP, lỗi có ProblemDetails. Regression kiểm tra quota và phản hồi. Runtime production lọc EF/JWT provider logs. Lỗi ứng dụng ghi status, loại lỗi và trace ID. |
| Mock Payment và ZIP | Checkout writes và Demo mapping bị tắt ngoài Development/Testing hoặc ở Verify. ZIP nằm ngoài web root, access qua endpoint có Ownership. |
| Headers và health | API no-store, nosniff, DENY, no-referrer. Health no-store, body tối giản và readiness chỉ probe connectivity. Public CSP và giới hạn truy cập probe tại ingress cần kiểm thực tế. |
| HTTPS, AllowedHosts và reverse proxy | Published App chỉ HTTPS loopback, Host localhost. Ngoài Development/Testing dùng Host allowlist cụ thể, proxy allowlist và HTTPS policy. Public ingress/TLS/HSTS thực tế chưa xác minh. |
| Startup Seeder | Development/Testing thường có seeder. Local Demo chỉ xác minh kết nối và applied migrations, Verify không seed. Startup Staging/Production từ chối cấu hình BootstrapAdmin có giá trị. |
| Dependency audit | Fresh NuGet restore toàn graph không báo advisory. `npm audit --omit=dev` trả 0. Full `npm audit` trả **14 mục dependency**, 12 moderate, 1 high, 1 critical. Hai mục nổi bật là `cross-spawn@7.0.6` và `tar@7.5.22` trong nhánh dev Angular CLI 21.2.29. `cross-spawn` có advisory ảnh hưởng Windows build tooling. Hai package vắng trong graph `npm ls --omit=dev`, Kestrel chạy browser assets đã build. Ghi nhận rủi ro build/CI và mở review dependency riêng, tránh áp dụng tự động `npm audit fix --force`. |

[DeploymentSecurity.cs](../backend/src/GameDistributionPlatform.WebApi/Security/DeploymentSecurity.cs) · [AuthRateLimiting.cs](../backend/src/GameDistributionPlatform.WebApi/Security/AuthRateLimiting.cs) · [cross-spawn advisory](https://github.com/advisories/GHSA-ghv9-86vm-4v8m) · [tar advisory](https://github.com/advisories/GHSA-25mm-r35j-6hgm).

### Đề xuất riêng cho Production Database Guard

`Program.cs` gọi `DeploymentSecurity.ValidateConfiguration` ngoài Development/Testing. Hàm yêu cầu server và catalog cụ thể, encryption và certificate validation, rồi chặn tên Development và Testing theo so sánh không phân biệt hoa thường. `GameDistributionPlatform_Demo` và `GameDistributionPlatform_Demo_RestoreCheck` chưa thuộc nhóm chặn. Nếu operator cấu hình nhầm `DefaultConnection` trỏ vào một trong hai catalog, SQL Server truy cập được, certificate hợp lệ và service identity có quyền, validator có thể cho ứng dụng khởi động với dữ liệu Demo. LocalDemoHosting có guard khác, chỉ nhận Demo chính xác trong Development qua Shared Memory. Ngoại lệ trust certificate của lần test local không thỏa điều kiện Production.

- Giữ guard Local Demo. Trong một security fix được duyệt riêng, thêm hai catalog Demo vào nhóm tên cấm ngoài Development/Testing, dùng tên catalog đã trim và `OrdinalIgnoreCase`. Áp dụng thêm kiểm soát vận hành bằng catalog allowlist theo môi trường và DB principal chỉ có quyền ở catalog đã duyệt.
- Files dự kiến `Security/DeploymentSecurity.cs` và `Security/DeploymentStartupTests.cs`. Thêm test cho Demo và RestoreCheck ở Staging và Production, gồm tên khác case/có khoảng trắng, giữ case catalog hợp lệ. Chạy lại `LocalDemoHostingTests` và Published Verify/Demo read-only. Phần security fix chỉ thay source/startup test sau phê duyệt.
- Tránh cấu hình nhầm ngay khi review bằng cách đối chiếu tên catalog đích và quyền DB principal của Staging/Production trước khi khởi động. Phase 11.7 chỉ xác nhận từ source và fixtures, chưa khởi động Production trỏ vào các catalog được bảo vệ.

[Production validator](../backend/src/GameDistributionPlatform.WebApi/Security/DeploymentSecurity.cs) · [Startup tests](../backend/tests/GameDistributionPlatform.WebApi.Tests/Security/DeploymentStartupTests.cs) · [Local Demo guard](../backend/src/GameDistributionPlatform.WebApi/Hosting/LocalDemoHosting.cs).

## S. Production Readiness Limitations

Public hosting, trusted ingress, TLS certificate, secrets provider, public CSP, backup/restore operations và external monitoring chưa được xác minh cho Production. Real Payment, Production Game Storage và Production Admin Bootstrap riêng chưa hoàn tất. Bổ sung review riêng cho package advisories và catalog validator. Remote CI chưa có evidence runner. [Final Checklist](final-checklist.md).

## T. Documentation Checklist

Kiểm tra lại bộ Phase 11.6 xác nhận 11 Markdown, 146 relative links, 31 controller actions, 4 cặp HTTP method/route Health, 16 bảng và 16 quan hệ FK trong ERD, 21 Angular routes và 24 UI labels. Bốn tài liệu Phase 11.7 có 142 relative links, 8 phần Demo, 45 câu hỏi, và một PowerShell snippet qua kiểm tra cú pháp. [Delivery checklist](final-checklist.md#delivery).

## U. Files Created

- [graduation-demo.md](graduation-demo.md)
- [defense-questions.md](defense-questions.md)
- [final-checklist.md](final-checklist.md)
- [phase-11.7.md](phase-11.7.md)

## V. Files Modified

Phase 11.7 chỉ thêm bốn Markdown trong release diff. Runtime source, workflow, checked-in scripts, tests, lockfiles và schema giữ nguyên. Build, scratch verifiers và evidence mới ở thư mục ignored.

## W. Git Safety

Staging trống, HEAD giữ nguyên và bốn binary `.vs` đã dirty có hash khớp ban đầu. Không stage, commit, push, reset, clean, stash hay merge. Xử lý tracking `.vs` nếu được duyệt bằng commit riêng.

## X. Database Safety

So sánh metadata và số dòng trước/sau ở Development, Testing, Demo và RestoreCheck khớp. Inventory riêng Demo có roles, Published games, price, discount, Order/Payment và Ownership khớp. SQL Live ghi dữ liệu tạm trong fixture Testing rồi cleanup đúng bản ghi fixture. Không chạy migration, reset, seed, backup mới hay restore mới trong Step 11.7. Read-only audit không select `PasswordHash` hoặc xuất credentials, JWT.

## Y. Remaining Issues

1. npm build toolchain có advisories cần phê duyệt review dependencies và chạy lại build/tests/audit.
2. Production catalog guard cần chặn Demo và RestoreCheck theo đề xuất riêng.
3. Backup hiện tại thiếu giao dịch sau Checkout do mốc snapshot. Cần quyết định checkpoint sau Checkout.
4. Remote CI và Public Production cần bằng chứng riêng. Với Checkout, mapping HTTP cho SQL lock timeout 1222 vẫn là điểm mở từ Phase 11.6.

## Z. Final Approval Recommendation

Duyệt Local Graduation Demo với release đã xác minh và bộ tài liệu. Duyệt riêng danh sách file cho release commit và bước push để xác minh Remote CI. Hoãn phê duyệt Public Production cho tới khi hoàn thành production gates, advisory review và kiểm thử trên môi trường đích.

## AA. Chuẩn bị bảo vệ

Chạy lại lệnh trong [Khởi động lại Demo](final-checklist.md#khởi-động-lại-demo), kiểm Live/Ready và mở đúng browser origin. Luyện một lượt theo [Graduation Demo](graduation-demo.md), chuẩn bị sẵn hai Order Result, giữ màn hình đăng nhập và secrets ngoài bản ghi. Dùng [Architecture](architecture.md), [ERD](database.md), [API](api.md) và [45 câu hỏi](defense-questions.md) để luyện phần giải thích. Khi môi trường lỗi, làm theo [Recovery Plan](final-checklist.md#demo-recovery-plan). Dừng ở Final Approval của chủ dự án.
