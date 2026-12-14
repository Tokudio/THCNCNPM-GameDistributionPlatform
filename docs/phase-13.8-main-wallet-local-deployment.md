# Phase 13.8 – Wallet trên Main cho Local Development

Ngày 14/12/2026, múi giờ Asia/Saigon. Main đã có Wallet schema và đủ năm EF migrations. Luồng Wallet mô phỏng đã được kiểm thử trên Main bằng fixture riêng. Cấu hình dùng chung vẫn giữ `Wallet.Enabled=false`.

## A–F · Main preflight, backup và migrations

- Branch `main`, HEAD `a220ba1688d517e678fe1a3fe30e127cac493ae9`. Lúc bắt đầu có 33 modified paths, 88 untracked paths, staging trống và năm file `.vs` dirty.
- Main là `LAPTOP-UI1V2NBG`, default instance `MSSQLSERVER`, SQL Server 2022 Express, `GameDistributionPlatformDb`, DB ID `30`, GUID `CA3CDD46-1A97-4B70-ACBE-2B8FEDA584B3`. Kết nối với Windows Integrated Authentication qua Shared Memory, NTLM. Main `ONLINE`, `MULTI_USER`, `READ_WRITE`, `SIMPLE`, compatibility 160, RCSI ON, snapshot isolation OFF, `AUTO_CLOSE ON` và `AUTO_SHRINK OFF`. MDF và LDF mỗi file 8 MB trước migration, ổ C còn khoảng 28,5 GB.
- Preflight thấy đúng ba migrations đến Wishlist, 16 application tables và EF history trong `dbo`. Hai Orders Paid có hai Payments Succeeded, không có Order nào trùng Payment Succeeded. Checks DMV không thấy active writers. Mỗi DDL transaction khóa các bảng nghiệp vụ cũ và migration history trong khi xác minh lại fingerprint, dữ liệu và duplicate check.
- Full `COPY_ONLY` backup mới có `CHECKSUM`. `RESTORE HEADERONLY`, `RESTORE VERIFYONLY WITH CHECKSUM` và đối chiếu `msdb` đều đạt. BackupSetGUID `7036a2bd-440d-4f8f-a872-88e154c48e00`, dung lượng **7.393.280 bytes**, SHA-256 `42665A95A894B6C3141AC2F0C65C9CDC883D7215BE90EC463059C7FC8D5B02FB`. Đã tính lại hash sau smoke. Recovery evidence bao phủ tính đọc được và checksum của backup. Restore rehearsal cho backup Main này đang để lại ngoài phạm vi. [Microsoft Learn – RESTORE VERIFYONLY](https://learn.microsoft.com/en-us/sql/t-sql/statements/restore-statements-verifyonly-transact-sql)

```text
C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\Backup\GDP.Main.Phase138.20261214T004121106Z.60447dd724b9473eb7d8aee80b84dd42.bak
```

Hai script Up khớp SHA-256 Gate B2. Sáu fingerprints source của migrations, snapshot và offline factory cũng khớp. Mỗi migration có transaction riêng và kiểm tra canonical schema trước commit. Phiên DDL đặt các SET options cần thiết cho filtered index.

| Trạng thái | Schema SHA-256 | History SHA-256 |
| --- | --- | --- |
| Baseline Wishlist | `5130283E853D7553E79C5CDEECD9180DBF99F9E6B3A314C3ACF095C204F55890` | `8CF8CF75FBAAEF660832A097AFDF5C518CC50DB6A73EBBD9E932CDA5F85EF251` |
| `20261211004854_AddWalletFoundation` | `F8AF81F4AAE9CE240F483A691E7C8787DC64F7E19E63844E211285E9B95B22C8` | `099456972FF4938F2083ACEF5816FC47607FC9F7E047D2F227629282EE89F3A0` |
| `20261211004923_EnforceSingleSucceededPaymentPerOrder` | `32FF32CB123CAB0B5C652F0E2AE11C43030241F012EB3054ABCABA4431156309` | `9BC1AB7AD91D3868A6A33E8690A792AA4429A5CC63B16242C511790939B2D227` |

Bốn bảng `dbo.Wallets`, `dbo.WalletTopupRequests`, `dbo.WalletTransactions`, `dbo.WalletOperations` có PK, FK, CHECK, indexes, `decimal(18,2)` và Wallet RowVersion đúng schema đã review. `IX_Payments_OrderId_Succeeded` enabled, unique theo `OrderId` với filter `Status = 1`. Hai migration đầu của Main vẫn ghi EF Core `9.0.2`, ba migration sau ghi `10.0.15`. Canonical schema lúc hậu kiểm khớp sau migration, với migration history của Main được đối chiếu riêng.

## G–J · Feature Gate, proxy và WalletStore

- `LocalMainWalletHosting` yêu cầu opt-in `Wallet:LocalMainDevelopment`, môi trường Development trên Windows, Kestrel chỉ bind `127.0.0.1:5106`, địa chỉ socket cục bộ và từ xa đều là loopback, cùng Host loopback. Chế độ này từ chối Published Demo, forwarded headers và Kestrel endpoint config bổ sung. Startup xác minh Main trước khi nhận traffic và bỏ nhánh startup seeding trong chế độ này. Cấu hình mặc định và Demo giữ nguyên. [Microsoft Learn – Kestrel endpoints](https://learn.microsoft.com/aspnet/core/fundamentals/servers/kestrel/endpoints)
- Main phải khớp server, instance, database ID/GUID, catalog, Windows Integrated Authentication và Shared Memory. Wallet ON còn yêu cầu business limits đã cấu hình, Wallet schema, cả hai migrations, Payment index và SQL permissions. Testing, Demo, các RestoreCheck và system databases vẫn bị chặn. JWT, Admin authorization, ownership, atomic debit và idempotency giữ nguyên.
- `deploy/local/run-wallet-main.ps1` đặt environment variables theo process. Giới hạn mô phỏng dùng mức khuyến nghị hiện có từ 10.000 đến 5.000.000 VND mỗi top-up, 10.000.000 VND credit trong 24 giờ và balance tối đa 20.000.000 VND. Mỗi lượt bật launcher tạo một khóa JWT tạm trong memory, nên người dùng đăng nhập lại sau restart.
- Proxy mặc định đã có `/api/**` đến WebApi HTTPS cổng `7255`. Khi đo trực tiếp, WebApi cũ trả `401` cho `/api/v1/auth/me` và `404` body rỗng cho cả Wallet lẫn một route không tồn tại. Đây là response từ Kestrel cũ. Chế độ riêng dùng `proxy.wallet-main.conf.json` để chuyển `/api/**` qua `127.0.0.1:5106`. Main Wallet OFF trả `404 wallet_unavailable` với ProblemDetails và `no-store`. Main Wallet ON trả `200` sau JWT hợp lệ. Máy chủ phân biệt `401` khi JWT không hợp lệ và `503 wallet_not_ready` khi guard readiness không đạt. [Angular CLI – Development proxy](https://angular.dev/tools/cli/serve#proxying-to-a-backend-server)
- WalletStore bắt lỗi trong read stream và chỉ đọc lại khi activation/session, revision hoặc nút retry thay đổi. `switchMap` hủy lượt đọc theo session cũ và state chỉ hiển thị kết quả ticket hiện tại. Chrome quan sát một Summary GET trả 404 ban đầu, một GET sau khi bấm “Thử lại”, và không có GET lặp tự động. Giữ nguyên business source Angular.

## K–P · Main smoke và regression

RunId smoke thành công cho nghiệp vụ là `f8b986795ff1`. Hai account mang email `@example.test`, hai games có slug `wallet-main-f8b986795ff1-*`. Admin role được gán riêng cho account mới của run. Lượt đầu tạo thêm một Buyer fixture và dừng vì harness đọc nhầm response Register là JWT. Account của lượt đó được giữ lại và chưa có Order, Wallet hay quyền Admin.

| Kiểm tra | Kết quả |
| --- | --- |
| Mode OFF và Mock | Angular proxy nhận `404 wallet_unavailable`; Chrome xác nhận retry thủ công. Mock Order của fixture thành Paid và game có trong Library. |
| User Wallet | Summary GET 200. Chrome gửi top-up 50.000 VND và nhận Pending. Gửi thêm top-up 15.000 VND để kiểm tra phía Admin. Balance Pending vẫn 0. |
| Admin review | Buyer nhận 403 khi thử review. Admin phê duyệt 50.000 VND và từ chối 15.000 VND qua Chrome. Replay cùng key giữ đúng một Credit. |
| Wallet Checkout | Chrome xác nhận giá Order snapshot **20.000,50 VND**. Checkout báo thành công sau GET Order và Library Detail. Same-key POST và GET receipt trả cùng kết quả. Key mới nhận 409. |
| Đối soát Main | **50.000,00 − 20.000,50 = 29.999,50 VND**, gồm một Credit, một Debit, hai top-ups, năm operations, một Wallet Payment Succeeded và một Wallet Library grant. |
| Backend | Release build PASS, 0 warnings, 0 errors. Infrastructure **162/162** và WebApi **294/294**. Tổng **456/456**, gồm 20 tests cho Gate Main. Legacy SQL Live không chạy. |
| Frontend | TypeScript app/spec PASS. Angular production build PASS, initial bundle 321,68 kB. Cảnh báo CSS `game-catalog.scss` có trước, vượt budget 86 bytes. Vitest **231/231 PASS**. |

Harness Browser ban đầu đọc `innerText` với chữ hoa/thường cố định trong khi card Library dùng CSS `text-transform: uppercase`. Lỗi assertion xuất hiện sau khi API đã xác minh game thuộc Library và toàn bộ các kiểm tra giao dịch đã đạt. Lượt đọc riêng **PASS** với selector theo đúng `gameId` và Admin list có cả hai yêu cầu đã xử lý. Browser dùng phiên test JWT tạm cho hai fixture đã lưu và chỉ gửi GET trong lượt này.

Hậu kiểm cuối đọc Wallet Order `52051AE1-7314-4232-9B97-566CA1A53CF9`, Payment `7CE16612-D03A-4B3F-BB04-E659A7447200`, receipt `B41FD5B0-B7BF-47F9-BE47-1322C1BACBF2`, sequence 2 và đúng một ownership. Mock Order `EF26D1C6-15AC-4FEF-AAC0-A49D859E8BB1` có một ownership và không có Wallet ledger hoặc receipt.

## Q–U · Bảo toàn dữ liệu và giới hạn

| Bảng | Trước | Sau |
| --- | ---: | ---: |
| Users | 4 | 7 |
| Games | 1 | 3 |
| Orders | 2 | 4 |
| Payments | 2 | 4 |
| UserLibraries | 2 | 4 |
| Wishlists | 2 | 2 |

- Fingerprint từng record cũ của 16 application tables giữ nguyên. Orders và Payments chỉ tăng do một Mock Checkout và một Wallet Checkout của fixture. Sau smoke có 0 duplicate Payment Succeeded, 0 negative Balance, 0 chain gap hoặc sai Balance, 0 duplicate ownership và 0 Wallet Order thiếu Payment, receipt hoặc Library grant.
- Testing, Demo, Demo RestoreCheck, Wallet Sandbox và Wallet Sandbox RestoreCheck được kiểm tra read-only. Identity, metadata, file sizes/paths, history và counts theo phạm vi audit giữ nguyên. Record đối chứng Gate 13.7A vẫn thuộc Sandbox. Published Demo khớp **127/127 SHA-256**. Backup Main trước migration vẫn nguyên hash.
- Git staging trống, `git diff --check` đạt, 33 modified paths và 93 untracked paths. Năm file `.vs` vẫn dirty. Giữ nguyên các assets Phase 13 có sẵn. Source thay đổi gồm `Program.cs`, `WalletFeatureGate.cs`, `LocalMainWalletHosting.cs`, `LocalMainWalletGateTests.cs`, `WalletSqlTestHost.cs`, launcher và Angular proxy cho Main. Không commit hoặc push.
- Phạm vi đạt gồm Local Development, tiền mô phỏng và smoke giới hạn. Main stress, concurrency, fault-injection, failover, production security review và restore rehearsal không thực hiện trong Phase 13.8. Các process kiểm thử riêng đã được dừng. WebApi cũ trên cổng 7255 giữ nguyên.

## V · Khởi chạy Local Main Wallet

Backend từ root repository:

```powershell
Set-Location 'D:\Workspace\GameDistributionPlatform'
.\deploy\local\run-wallet-main.ps1
```

Frontend trong terminal thứ hai:

```powershell
Set-Location 'D:\Workspace\GameDistributionPlatform\frontend'
npm.cmd start
```

Mở `http://localhost:4200` và đăng nhập lại. Tạo yêu cầu từ **Ví của tôi**, dùng tài khoản Admin hiện có để xử lý, rồi chọn **Ví của tôi** ở bước xác nhận Checkout. Dừng backend bằng `Ctrl+C` để kết thúc chế độ. Dùng launcher với `-WalletOff` nếu muốn tiếp tục thử Mock trên Main với Wallet tắt. Cấu hình hiện hành dùng HTTP `localhost:5105` và HTTPS `localhost:7255`, đều chỉ phục vụ loopback.

Trong SSMS, chọn `GameDistributionPlatformDb` rồi chạy truy vấn chỉ đọc:

```sql
SELECT name
FROM sys.tables
WHERE schema_id = SCHEMA_ID('dbo')
  AND name IN ('Wallets', 'WalletTopupRequests', 'WalletTransactions', 'WalletOperations')
ORDER BY name;
```
