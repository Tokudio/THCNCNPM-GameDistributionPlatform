# My Library và Secure Download

`UserLibraries` lưu một quyền sở hữu duy nhất theo `(UserId, GameId)` và tham chiếu OrderItem đã cấp quyền. Mock Payment Success và Free Claim đều ghi Ownership qua `OrderService`. Library dùng UserId từ JWT để truy vấn. Game đã Archived vẫn có thể xuất hiện và tải được nếu user còn Ownership và gói tải vẫn sẵn sàng. Store Detail và Owned Detail cùng dùng GUID của game. Nút **View in My Library** đi tới `/library/:gameId`.

## Download Info và File Response

Angular tải Owned Detail và gọi `download-info` để biết có thể hiển thị nút **Tải game** hay không. Khi user bấm nút, Angular gọi `download` với Bearer token và nhận blob. UI lưu file theo tên từ Download Info và thu hồi object URL sau khi dùng. Backend kiểm tra lại Ownership ở cả hai request.

```mermaid
sequenceDiagram
    actor user as User
    participant spa as Angular Library
    participant api as LibraryController
    participant auth as JWT và Identity
    participant sql as SQL Server
    participant storage as Private DemoPackages
    user->>spa: Mở Owned Game Detail
    spa->>api: GET download-info với gameId
    api->>auth: Xác minh JWT và user active
    auth->>sql: Đọc tài khoản và roles hiện tại
    api->>sql: Kiểm tra Ownership theo UserId và GameId
    api->>storage: Thử mở ZIP đã ánh xạ
    storage-->>api: Có gói hợp lệ hoặc unavailable
    api-->>spa: 200 với trạng thái sẵn sàng
    alt Có ZIP và người dùng chọn Tải game
        spa->>api: GET download với Bearer
        api->>auth: Xác minh lại phiên
        api->>sql: Kiểm tra lại Ownership
        api->>storage: Mở stream ZIP private
        storage-->>api: Stream và tên file
        api-->>spa: 200 application/zip và attachment
        spa-->>user: Lưu blob với tên file
    end
```

Sơ đồ minh họa đường đi của Owned Game. Các response khi thiếu phiên hoặc gói không sẵn sàng được mô tả bên dưới.

| Tình huống | Kết quả |
|---|---|
| Guest hoặc phiên không hợp lệ | API bảo vệ trả `401`. Frontend yêu cầu Sign in. |
| User đã đăng nhập nhưng chưa sở hữu | Owned Detail, Download Info và Download trả `404` với `library_game_not_found`. |
| User đã sở hữu và ZIP hợp lệ | Download Info trả `200` với tên và kích thước. Download trả `200`, `application/zip` và `Content-Disposition: attachment`. API dùng `Cache-Control: no-store` và `X-Content-Type-Options: nosniff`. |
| User đã sở hữu, ZIP thiếu hoặc không hợp lệ | Download Info trả `200` với `isDownloadAvailable=false`. Download trả `404` với `game_package_unavailable`. |
| Truy cập đường dẫn static tới Demo ZIP | Local Published Demo giữ gói ngoài `wwwroot`, static host không công bố gói. |

## Private Storage và giới hạn

`LocalGamePackageStorage` ánh xạ GUID game sang basename ZIP từ `GameDownloads:Packages`. Tên file phải có đuôi `.zip`, ký tự ASCII giới hạn và không có path segments. Storage từ chối reparse points ở thư mục hoặc file, file rỗng hoặc lớn hơn **8 MiB**, cùng ZIP mà `ZipArchive` không đọc được hoặc không có entries. Probe chỉ kiểm tra khả năng mở archive. Nó không giải nén hay quét nội dung file. Stream được mở ở chế độ read-only.

Mapping chỉ được đưa vào qua cấu hình Development/Testing và Local Demo Mode phù hợp. Staging/Production khởi tạo mapping rỗng. `DemoDownloadUrl` trong model không tham gia luồng tải. Phân phối thương mại qua object storage hoặc CDN là phần triển khai riêng.

[LibraryController](../backend/src/GameDistributionPlatform.WebApi/Controllers/LibraryController.cs) · [UserLibraryService backend](../backend/src/GameDistributionPlatform.Infrastructure/Services/UserLibraryService.cs) · [GameDownloadService](../backend/src/GameDistributionPlatform.Infrastructure/Services/GameDownloadService.cs) · [Private storage](../backend/src/GameDistributionPlatform.Infrastructure/Storage/LocalGamePackageStorage.cs) · [Library Game Detail](../frontend/src/app/features/library/library-game-detail/library-game-detail.ts) · [Mapping và E2E](phase-11.4.md).
