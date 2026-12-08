# Final Checklist và phương án phục hồi Demo

Dùng tại buổi Final Review và trước khi trình bày. **PASS** có bằng chứng trực tiếp trong phạm vi ghi ở dòng tương ứng. **FAIL** là kiểm tra đã chạy và không đạt. **BLOCKED** cần điều kiện tiên quyết. **NOT EXECUTED** là thao tác chưa chạy. **NOT VERIFIED** là kết quả thiếu bằng chứng.

## Source và Application

| Hạng mục | Trạng thái | Bằng chứng hoặc việc cần duyệt |
|---|---|---|
| Branch, Commit, Git Status | PASS | `main`, HEAD `dae618b`, đối chiếu `origin/main` local và working tree. |
| Uncommitted Changes và Diff | PASS | Diff Phase 11.2–11.7 được rà soát. Release build lấy source hiện có trên disk. Loại user-specific binaries khỏi commit dự kiến. [Git inventory](phase-11.7.md#b-git-baseline). |
| Secrets Check | PASS | Quét nội dung text hiện tại và browser output. Xác nhận signing key và Demo credentials được cấp ngoài repo. |
| Backend Build và Publish | PASS | `.NET Release`, framework-dependent. |
| Angular Build và TypeScript | PASS | Production Build, TypeScript app/spec, browser bundle safety check. |
| Authentication | PASS | Chrome dùng Buyer, Visitor và Admin, JWT `/auth/me`, Profile, logout. |
| Store | PASS | Chrome Store, search Mosaic Ruins, filter Strategy, Signal Path Detail. |
| Checkout Result | PASS | Chrome đọc Order và mở **Payment successful** và **Game claimed** từ hai giao dịch đã lưu. |
| Checkout Writes trên Demo Phase 11.7 | NOT EXECUTED | Historical PASS cho Checkout/Mock Payment/Free Claim. Suite tự động Phase 11.7 chạy mới trên fixtures riêng. [Phase 11.4.2](phase-11.4.md#published-chrome-e2e). |
| Library và Download | PASS | Chrome Owned Detail theo GameId, refresh, Download Info, ZIP SHA-256. Guest 401, Visitor 404, static URL 404. |
| Admin | PASS | Chrome xem Dashboard, Games, Categories, Orders và Users. User 403 và gặp RoleGuard. |
| Admin Writes trên Demo Phase 11.7 | NOT EXECUTED | Các màn hình Demo dùng để xem dữ liệu. Step này không gọi API tạo Game hoặc đổi trạng thái user. |

## Infrastructure và Testing

| Hạng mục | Trạng thái | Bằng chứng |
|---|---|---|
| SQL Server, migrations và Demo data | PASS | Demo ONLINE, hai migrations. Schema, constraints và dữ liệu tổng hợp khớp trước/sau. |
| Local Demo, HTTPS và same origin | PASS | Kestrel trên `::1` và `127.0.0.1`. Chrome dùng certificate localhost đã trust. |
| Health Checks | PASS | Verify `200/503`, Demo `200/200` theo thứ tự Live/Ready. Health no-store, unknown Health/API 404 và không trả SPA HTML. |
| Infrastructure | PASS | 119 tests. |
| WebApi | PASS | 197 tests ở lượt hoàn tất, Event Log được cấu hình riêng cho process kiểm thử Windows. |
| Angular Vitest | PASS | 124 tests. |
| SQL Server Live | PASS | 15 tests, fixture trên Testing và dọn 15 bảng nghiệp vụ về trống. |
| Published Smoke | PASS | Verify + Demo. User 403 được xác minh ở Chrome. |
| Browser E2E read-only | PASS | Chrome, refresh, Back/Forward, RoleGuard, Guest Redirect, 401/403/404, no mixed content và no-store. [Báo cáo kết quả](phase-11.7.md#l-published-functional-verification). |

## Delivery

| Tài liệu | Trạng thái |
|---|---|
| [README](../README.md) · [Architecture](architecture.md) · [ERD](database.md) | PASS |
| [API Reference](api.md) · [Security](security.md) · [Checkout](checkout-payment.md) · [Library/Download](library-download.md) | PASS |
| [Deployment Guide](deployment.md) · [Testing Guide](testing.md) · [User Guide](user-guide.md) | PASS |
| [Graduation Demo](graduation-demo.md) · [Defense Q&A](defense-questions.md) · [Phase 11.7](phase-11.7.md) | PASS |

## Operations và Release

| Hạng mục | Trạng thái | Bằng chứng hoặc việc cần duyệt |
|---|---|---|
| Backup hiện có | PASS | Tệp còn tồn tại, size và SHA-256 khớp, metadata full COPY_ONLY, checksum. |
| Restore riêng | PASS | Bằng chứng rehearsal Phase 11.4.2, RestoreCheck ONLINE và `msdb` có lịch sử tương ứng. |
| Restore mới hoặc ứng dụng login trên RestoreCheck | NOT EXECUTED | Catalog rehearsal dành cho kiểm tra SQL, ngoài allowlist Local Demo. |
| Final Demo Checkpoint Backup | NOT EXECUTED | Cần phê duyệt riêng cho checkpoint sau Checkout. |
| Demo Credentials Handling | PASS | Dùng tài khoản Demo sẵn có từ ACL/DPAPI theo Windows user. Báo cáo chỉ lưu bằng chứng kết quả. |
| Restart Instructions và Demo Recovery Plan | PASS | Đã khởi động và dừng bản publish qua run script. Các bước phục hồi bên dưới dùng artifact và cấu hình đã xác minh. |
| Final Diff Review | PASS | `git diff --check` và kiểm tra bổ sung các file mới. |
| Commit Approval | NOT EXECUTED | Chủ dự án review danh sách file rồi duyệt commit. |
| Push Approval | NOT EXECUTED | Chủ dự án xác minh commit được duyệt rồi duyệt push riêng. |
| Local Workflow Validation | PASS | `actionlint` 1.7.12, kiểm tra jobs, runtime, quyền và đầu ra. |
| Remote CI | NOT EXECUTED | Sau push được duyệt, mở GitHub Actions và đối chiếu SHA của workflow run. Xác nhận cả Backend và Frontend jobs thành công. |
| NuGet và npm production dependency audit | PASS | NuGet restore mới với audit toàn bộ graph không có cảnh báo advisory. `npm audit --omit=dev` trả 0. |
| npm build toolchain audit | FAIL | 14 mục theo mức độ của npm, gồm `cross-spawn` critical và `tar` high trong nhánh Angular CLI. Cần review thay đổi dependencies riêng. [Security Review](phase-11.7.md#r-security-review). |
| Local Release Artifact | PASS | Artifact riêng `20261205T021516Z-d4cdcb37`, bin và gói ZIP có SHA-256 ghi trong Release Inventory. |
| Public Production Readiness | BLOCKED | Cần release gate cho database riêng và các phụ thuộc vận hành. [Giới hạn Production](phase-11.7.md#s-production-readiness-limitations). |
| Public Production Deployment | NOT EXECUTED | Triển khai công khai là quyết định riêng sau các release gates. |

Sau Final Review, chủ dự án chọn đúng tập source, workflow, tests, scripts và docs của Phase 11 rồi mới commit. Xem `git diff --cached` và danh sách staged, sau đó xin duyệt push. Khi Remote CI thành công, ghi lại URL run và commit SHA. Nếu cần xử lý sáu file `backend/.vs` còn tracked, đưa việc bỏ tracking vào một commit riêng sau phê duyệt.

## Khởi động lại Demo

Dùng Windows user đã thiết lập Demo và một cửa sổ PowerShell riêng tại repo root. Kiểm tra tên artifact và giữ cổng localhost đã chọn trong toàn bộ buổi demo. Kiểm tra certificate bằng `dotnet dev-certs https --check --trust`. Tiến trình run chỉ mở HTTPS loopback.

```powershell
$demoPort = 7467
$demoApp = '.\artifacts\local-demo\20261205T021516Z-d4cdcb37\app'
$demoSecrets = Join-Path $env:LOCALAPPDATA 'GameDistributionPlatform-Phase1142'
$demoSigningKey = ConvertTo-SecureString (Get-Content -Raw -LiteralPath (Join-Path $demoSecrets 'Jwt.dpapi'))
$env:Jwt__SigningKey = [PSCredential]::new('LocalDemo', $demoSigningKey).GetNetworkCredential().Password
$env:ConnectionStrings__LocalDemo = 'Server=lpc:LAPTOP-UI1V2NBG;Initial Catalog=GameDistributionPlatform_Demo;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
${env:GameDownloads__Packages__bdbf754a-391c-4597-a31f-1a91809ef5e7} = 'demo-signal-path.zip'
try {
    powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\local\run.ps1 -AppPath $demoApp -Port $demoPort
} finally {
    Remove-Item -LiteralPath 'Env:Jwt__SigningKey', 'Env:ConnectionStrings__LocalDemo', 'Env:GameDownloads__Packages__bdbf754a-391c-4597-a31f-1a91809ef5e7'
}
```

Trong terminal thứ hai, dùng `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\local\smoke-test.ps1 -Port 7467`. Với smoke mặc định, kiểm tra User 403 thực hiện qua Browser hoặc test HTTP đã cấu hình token trong process. Khi không có cấu hình SQL Demo, có thể chạy `-VerifyOnly` ở cả run và smoke để chứng minh hosting và dùng tài liệu làm phương án trình bày dữ liệu. Dừng đúng tiến trình Demo bằng **Ctrl+C** sau buổi trình bày.

[Run script](../deploy/local/run.ps1) · [Runbook và cấu hình local](phase-11.4.md#khởi-động-lại-bản-demo-đã-kiểm-tra).

## Demo Recovery Plan

| Triệu chứng | Kiểm tra và phục hồi an toàn |
|---|---|
| 1. Kestrel dừng ngay | Kiểm tra path `app`, marker `local-demo.release`, DLL, `wwwroot/index.html`, .NET runtime và lỗi startup. Khởi động lại bằng artifact đã xác minh. |
| 2. HTTPS Certificate lỗi | Chạy `dotnet dev-certs https --check --trust` và dùng `https://localhost`. Nếu certificate cần cấp/trust lại, dành thao tác đó cho operator được duyệt. Trong lúc chờ, dùng tài liệu trình bày. |
| 3. Port đang được sử dụng | Xác định listener bằng `Get-NetTCPConnection -State Listen -LocalPort 7467`. Dừng đúng tiến trình Demo của mình hoặc chọn cổng loopback khác cho cả run, smoke và Chrome. |
| 4. SQL Server không kết nối | Kiểm tra service đang chạy, kết nối Windows Shared Memory đúng catalog Demo, encryption và quyền. Đối chiếu `ONLINE` và migration history bằng truy vấn chỉ đọc. Dùng Verify Mode nếu cần minh họa hosting. |
| 5. JWT Configuration thiếu | Nạp lại `Jwt__SigningKey` qua nguồn DPAPI theo Windows user và khởi động lại. Đăng nhập lại nếu origin hoặc key trong tiến trình thay đổi. |
| 6. Admin không đăng nhập được | Xác nhận tài khoản Demo, phiên đã logout, dữ liệu role Admin active, và chờ `Retry-After` nếu có 429. Dùng tài liệu Admin khi tài khoản chưa truy cập được. |
| 7. Store trống | Kiểm tra `/health/ready`, `GET /api/v1/games?pageSize=1`, bỏ search/filter và xem tổng hợp Published từ catalog Demo. Dùng kết quả Phase 11.4.2 nếu dữ liệu đã thiếu và cần phục hồi có duyệt. |
| 8. Order đã tồn tại | Mở kết quả hoặc Admin Order Detail. Với Pending Order, dùng đúng Order đang có. Với Owned Game, chuyển sang Library. |
| 9. ZIP thiếu | Đối chiếu `DemoPackages/demo-signal-path.zip`, SHA-256, mapping GameId, Download Info và tài khoản Buyer. Chọn artifact đã xác minh hoặc trình bày bảng response. |
| 10. Chrome giữ session cũ | Log out nếu phiên còn dùng được hoặc mở cửa sổ riêng tư mới vào đúng origin. Đăng nhập lại đúng role. |
| 11. Readiness 503 | Xác nhận Mode. Verify trả 503 theo thiết kế. Với Demo, kiểm SQL connectivity và startup log theo trace, sau đó kiểm lại Live/Ready. |
| 12. Refresh trả 404 | Xác nhận URL là Angular route thật, dùng `/library/<GameId>` đối với chi tiết Library và URL `/checkout/<OrderId>/result` đối với kết quả. Nếu API trả HTML, kiểm tra đúng artifact và route handling. |

Nếu mất dữ liệu, giữ nguyên các catalog và file backup. Xác minh hash và thời điểm backup rồi dùng quy trình phục hồi sang catalog riêng sau phê duyệt. RestoreCheck hiện là mốc trước Checkout, phù hợp để chứng minh schema và integrity. Lịch sử Order, Payment và Ownership sau mốc này cần checkpoint mới do operator được duyệt tạo. [Restore guide](../deploy/database/restore-demo-guide.md) · [Bằng chứng phục hồi](phase-11.4.md#backup-và-restore).
