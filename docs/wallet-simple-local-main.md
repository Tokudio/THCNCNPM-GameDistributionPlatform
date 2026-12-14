# Wallet Demo trên Main bằng Run/F5

Ngày 14/12/2026, múi giờ Asia/Saigon. **Demo Instant Top-up đạt smoke test trên Main**. Người dùng đăng nhập, mở **Ví của tôi**, nhập số tiền và nhấn **Nạp tiền**. UI hiển thị kết quả sau phản hồi của Backend, rồi tải lại số dư thật từ API.

## Khởi động

Trong VS Code, mở thư mục `D:\Workspace\GameDistributionPlatform`, vào **Run and Debug**, chọn **Wallet Demo (Main)** rồi nhấn **F5**. Cấu hình build WebApi hiện tại, chạy Angular với proxy `wallet-demo` và mở trình duyệt khi Backend báo sẵn sàng. Mở [Ví của tôi](http://127.0.0.1:4200/wallet) và đăng nhập. Backend bind `127.0.0.1:5106`, Angular bind `127.0.0.1:4200`. [VS Code – C# debugger settings](https://code.visualstudio.com/docs/csharp/debugger-settings), [Angular CLI – dev-server proxy](https://angular.dev/tools/cli/serve#proxying-to-a-backend-server)

Trong Visual Studio, chọn `GameDistributionPlatform.WebApi` làm Startup Project, chọn profile **Wallet Demo (Main)** rồi nhấn **F5**. Chạy Angular bằng script `npm start -- --configuration wallet-demo` từ thư mục `frontend`. Cả hai IDE dùng cùng `Properties/launchSettings.json`.

Cấu hình trước đây cần một PowerShell launcher để đưa các biến Wallet và connection string vào process, rồi cần chọn proxy riêng. Profile hiện gói các thiết lập Backend, còn VS Code chạy Angular và chọn proxy trong cùng thao tác F5. Nếu chưa có JWT signing key trong local configuration, Backend tạo key ngẫu nhiên cho process. Lần khởi động dùng key tạm mới yêu cầu đăng nhập lại.

Để tắt phiên Demo, nhấn **Shift+F5** hoặc **Stop Debugging**. Nếu Angular còn chạy trong terminal của VS Code, dùng **Tasks: Terminate Task** và chọn **Wallet Demo: Angular**. Có thể đặt `Wallet__DemoInstantTopup=false` riêng trong profile để vẫn dùng Wallet trên Main với quy trình xét duyệt hiện có. `Wallet.Enabled=false` tiếp tục là mặc định trong cấu hình dùng chung.

## Endpoint và cách Credit được ghi nhận

- `GET /api/v1/wallet/my` trả khả năng `demoInstantTopupAvailable` khi phiên chạy thỏa Developer profile, Wallet gate và kiểm tra loopback. `/wallet` hiện số dư, ô nhập, nút nạp và thông báo trong chế độ này. Trang lịch sử, luồng gửi yêu cầu Pending và các màn hình Admin vẫn có source và API hiện có. Demo UI không gửi request lấy lịch sử.
- `POST /api/v1/wallet/my/demo-topup` nhận `amount` dạng chuỗi số nguyên dương bằng VND và `Idempotency-Key` UUID v4. UserId lấy từ JWT và account phải Active. Fields như UserId, balance hoặc status do client chèn bị từ chối. Profile giới hạn 10.000–5.000.000 VND mỗi lần, 10.000.000 VND Credit mỗi 24 giờ và balance tối đa 20.000.000 VND. Wallet Frozen bị từ chối.
- Ràng buộc SQL yêu cầu mỗi Credit liên kết một `WalletTopupRequest` và mỗi request Approved có reviewer hợp lệ trong `AspNetUsers`. Demo ghi reviewer **Wallet Demo System**, một định danh audit có `IsActive=false`, không email, không password và không role. Request của User có receipt `demo_topup_credited`. Quyết định hệ thống riêng có outcome `demo_topup_auto_approved` và liên kết Ledger. Admin Review thường vẫn giữ yêu cầu role Admin, kiểm tra ownership và chống tự duyệt.
- Fingerprint của Demo phân biệt với request nạp chờ duyệt. Retry cùng actor, key và payload trả receipt gốc. Khi chưa rõ kết quả, UI cho tra receipt tại `GET /api/v1/wallet/my/operations/create-topup` hoặc gửi lại cùng key. Coordinator lưu reviewer hoặc Wallet mới nếu cần, quyết định, balance, sequence, Ledger và receipts trong cùng SQL transaction. Writer dùng lại conditional SQL UPDATE có parameter với balance guard và tạo Ledger bằng dữ liệu SQL OUTPUT. [Microsoft Learn – EF Core transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions)

## Feature Gate và DB bảo toàn

- Demo cần opt-in riêng, `Development`, Main Development mode và Kestrel chỉ bind loopback. Backend kiểm tra cả địa chỉ local và remote của socket, Main server `LAPTOP-UI1V2NBG`, `MSSQLSERVER`, SQL Shared Memory qua Windows Authentication, DB ID `30`, GUID `CA3CDD46-1A97-4B70-ACBE-2B8FEDA584B3`, migration history, Wallet schema và SQL permissions. Kiểm tra Host bổ sung cho socket check. Forwarded-header mode bị từ chối. Production với cờ Demo bị chặn ở startup, và kết nối qua IPv4 ngoài loopback thực tế bị từ chối.
- Main giữ đủ năm migrations và bốn bảng Wallet. Schema SHA-256 `32FF32CB123CAB0B5C652F0E2AE11C43030241F012EB3054ABCABA4431156309` và history SHA-256 `9BC1AB7AD91D3868A6A33E8690A792AA4429A5CC63B16242C511790939B2D227` khớp trước/sau. Backup Phase 13.8 hiện có khớp SHA-256 `42665A95A894B6C3141AC2F0C65C9CDC883D7215BE90EC463059C7FC8D5B02FB` và BackupSetGUID `7036a2bd-440d-4f8f-a872-88e154c48e00` đã lưu trong `msdb`.
- Hậu kiểm giữ nguyên mọi record đã có trong cả 20 application tables. Protected catalogs, gồm Wallet Sandbox và các RestoreCheck, khớp snapshot đã lấy. Published Demo khớp 127/127 SHA-256. Scope triển khai chỉ thêm fixture và audit record trong Main, không chạy migration hoặc schema change.

| Bản ghi Main | Trước smoke | Sau smoke |
| --- | ---: | ---: |
| Users, gồm hai User fixture và một system audit identity mới | 7 | 10 |
| Wallets | 1 | 2 |
| Top-up requests | 2 | 3 |
| Wallet ledger entries | 2 | 3 |
| Wallet operations | 5 | 7 |
| Orders, Payments, UserLibraries | 4 mỗi bảng | 4 mỗi bảng |
| Wishlists | 1 | 1 |

## Kiểm thử

- Smoke Chrome và HTTP qua Angular proxy, RunId `10c3152fddf5`. Hai User fixture có email `@example.test`. Đăng nhập và GET Wallet thành công. Nạp 50.000 VND, số dư lên đúng 50.000 VND, sequence 1, Ledger đúng một Credit và có đúng một receipt của User. Replay trả cùng receipt. User khác nhận lỗi khi chèn UserId đích và không đọc được receipt của chủ ví. Số âm và số 0 bị từ chối. Chrome quan sát đúng hai Summary GET, khi mở trang và sau Credit.
- Tắt rồi khởi động lại bằng đúng `Wallet Demo (Main)`, đăng nhập lại và xác nhận 50.000 VND còn nguyên, một Credit. Đối soát toàn Main có 0 Wallet mismatch và 0 Order trùng Payment Succeeded. Smoke chạy trực tiếp launch profile và cấu hình Angular của F5. Hai mẫu readiness trong VS Code khớp output thực, còn thao tác nhấn F5 trong IDE chưa được chạy tự động.
- .NET Release Build **PASS**, 0 warnings và 0 errors. Backend offline **463/463 PASS**, gồm Infrastructure 162 và WebApi 301. TypeScript app/spec và Angular production build **PASS**. Vitest **233/233 PASS**. Cảnh báo budget SCSS `game-catalog` có từ trước, vượt 86 bytes.

## Files tạo và sửa

| Phạm vi | Files |
| --- | --- |
| Launch | `.vscode/launch.json`, `.vscode/tasks.json`, `Properties/launchSettings.json`, `frontend/angular.json` |
| Backend | `Program.cs`, `WalletFeatureGate.cs`, `WalletController.cs`, `WalletTopupService.cs`, `WalletOperationService.cs`, `WalletRequestFingerprint.cs`, `WalletDtos.cs`, `IWalletService.cs` |
| Angular | `my-wallet.ts`, `my-wallet.html`, `my-wallet.scss`, `wallet.models.ts`, `wallet-api.service.ts`, `wallet-store.ts`, `wallet-feedback.html` |
| Tests và tài liệu | `WalletDemoTopupTests.cs`, `wallet.spec.ts`, báo cáo này |

Đây là số dư mô phỏng dành cho Local Development. Database giữ lại fixture để audit. Ba luồng nạp chờ duyệt, Mock Payment và Wallet Checkout hiện tại tiếp tục dùng các tính năng đã triển khai. Git staging trống. Không commit hoặc push.
