# Phase 12.2.1 · Wishlist Backend và migration source

## Thiết kế đã duyệt

Wishlist lưu bookmark cá nhân bằng cặp `UserId` và `GameId` cùng thời điểm `AddedAt` UTC. User và Admin có thể lưu game Published, kể cả game miễn phí hoặc đã sở hữu. Giá lấy từ catalog hiện tại. Wishlist độc lập với Order, Payment, UserLibrary, License và quyền Download.

## Thay đổi source

| Layer | File mới |
| --- | --- |
| Domain | `Entities/UserWishlist.cs` |
| Application | `DTOs/WishlistDtos.cs`, `Interfaces/IUserWishlistService.cs` |
| Infrastructure | `Data/Configurations/UserWishlistConfiguration.cs`, `Services/UserWishlistService.cs` |
| WebApi | `Controllers/WishlistController.cs` |
| Migration | `20261208081356_AddUserWishlists.cs`, `20261208081356_AddUserWishlists.Designer.cs` |
| Tests | `Wishlist/UserWishlistServiceTests.cs` trong Infrastructure.Tests, `Wishlist/WishlistEndpointTests.cs` trong WebApi.Tests |

Ba file hiện có được cập nhật. `AppDbContext.cs` thêm `DbSet<UserWishlist>`, `AppDbContextModelSnapshot.cs` ghi nhận model mới và `Program.cs` đăng ký `IUserWishlistService` theo scope của request.

## Entity mapping

| Thành phần | SQL Server |
| --- | --- |
| Bảng | `dbo.UserWishlists` |
| Cột | `UserId uniqueidentifier NOT NULL`, `GameId uniqueidentifier NOT NULL`, `AddedAt datetime2(7) NOT NULL` |
| Primary key | `PK_UserWishlists (UserId, GameId)` |
| Foreign keys | `UserId → dbo.AspNetUsers(Id)`, `GameId → dbo.Games(Id)`. Cả hai cascade vào bảng Wishlist. |
| Index phân trang | `IX_UserWishlists_UserId_AddedAt_GameId (UserId ASC, AddedAt DESC, GameId ASC)` |
| Index theo game | `IX_UserWishlists_GameId (GameId)` hỗ trợ FK và xóa bookmark khi parent Game bị xóa. |

Fluent API đặt liên kết với `ApplicationUser` tại Infrastructure để Domain giữ các khóa kiểu `Guid`. Primary key đồng thời đảm bảo uniqueness. Service gán `DateTime.UtcNow` và gắn lại `DateTimeKind.Utc` khi đọc timestamp từ database vì `datetime2` lưu giá trị thời gian mà không lưu timezone.

## API contract

Các route có prefix `/api/v1/wishlist/my`.

| Method và route | Input | Kết quả |
| --- | --- | --- |
| `GET /` | `pageNumber` từ 1 đến 1.000.000, mặc định 1. `pageSize` từ 1 đến 50, mặc định 12. | `200 PageResponse<WishlistItemResponse>`. Trang vượt giới hạn trả items rỗng. |
| `GET /{gameId:guid}` | Game GUID | `200 WishlistMembershipResponse` hoặc `404 wishlist_item_not_found`. |
| `GET /status` | Query `gameIds` lặp lại, 1–50 giá trị trước deduplication. | `200 WishlistStatusResponse` với `savedGameIds` thuộc caller. |
| `POST /{gameId:guid}` | Game GUID | `201` kèm Location đến membership cho lần lưu mới, `200` cho replay, `404 wishlist_game_unavailable` cho game missing, Draft hoặc Archived. |
| `DELETE /{gameId:guid}` | Game GUID | `204` kể cả bookmark vắng mặt. |

`WishlistMembershipResponse` có `gameId` và `addedAt`. `WishlistItemResponse` có thêm `game` với đúng `title`, `coverImageUrl`, `price`, `currency` và `discountPercent`. `price` serialize thành string theo convention của Order DTOs. Draft và Archived trả `game: null`. Membership và status vẫn phản ánh bookmark đã lưu. Game Published trở lại dùng giá và summary hiện tại cùng `addedAt` ban đầu.

### Authentication và authorization

`WishlistController` dùng `[Authorize]` với JWT Bearer pipeline hiện có. UserId được lấy từ claim `sub` đã xác minh. Các truy vấn và thao tác ghi đều giới hạn theo caller, kể cả khi caller có role Admin. Guest, JWT invalid và inactive accounts trả `401`. `Guid.Empty`, batch thiếu hoặc sai và pagination sai trả `400 ProblemDetails`. Malformed route GUID trả `404` qua route constraint. API trả `Cache-Control: no-store`.

### Pagination và query

List và count dùng cùng bộ lọc `UserId` với `AsNoTracking`. List sắp xếp `AddedAt DESC, GameId ASC`, áp dụng `Skip/Take` tại database rồi left join với game Published. Projection giới hạn metadata theo contract. SQLite test xác nhận hai truy vấn cho list có dữ liệu và một truy vấn cho batch status. Batch lọc theo tập ID đã deduplicate và caller.

### Duplicate, race và remove

Add kiểm tra Published, đọc bookmark hiện có, rồi insert nếu cặp khóa chưa tồn tại. Replay giữ nguyên timestamp gốc. Khi hai request cùng vượt qua bước đọc, composite PK quyết định insert nào thành công. Service nhận diện đúng entry insert và lỗi PK của Wishlist, detach entry bị lỗi rồi đọc lại cặp khóa. SQL Server được đối chiếu theo mã `2601` và `2627` cùng tên constraint. Nếu không đọc lại được bookmark, service ném lại lỗi gốc. FK failures và các lỗi database khác tiếp tục qua exception pipeline hiện có.

Remove dùng một `ExecuteDeleteAsync` lọc đúng `UserId/GameId` và hoạt động với mọi game status. Các thao tác EF nhận `CancellationToken`. Chính sách Published được kiểm tra tại thời điểm Add. Game có thể đổi status sau lần kiểm tra, và list áp dụng status tại thời điểm đọc.

## Migration source và SQL review

Migration ID là `20261208081356_AddUserWishlists`, tiếp sau `20261114091110_AddUniqueIndexToNormalizedEmail`. EF CLI 10.0.15 chạy bằng startup project riêng dưới `artifacts/phase1221/offline-ef`. Factory tạo SQL Server model với catalog giả và interceptor từ chối cả kết nối đồng bộ lẫn bất đồng bộ. EF CLI xác nhận dùng `OfflineFactory`, nên quá trình sinh migration không chạy WebApi startup seeding.

Migration Up chỉ tạo bảng, hai FK và hai index. Các FK trong DDL trỏ tường minh đến parent tables thuộc `dbo`. Down chỉ drop bảng Wishlist. Hai SQL script kèm thao tác thêm hoặc xóa đúng dòng EF migration history. Snapshot khớp model qua `ef migrations has-pending-model-changes`. Hai migration lịch sử giữ nguyên.

`TSql160Parser` xác nhận cú pháp của [Up](../artifacts/phase1221/wishlist-up.sql), [Down](../artifacts/phase1221/wishlist-down.sql) và [model DDL](../artifacts/phase1221/model-current.sql). Đọc đồ thị cascade offline của 16 bảng cho thấy mỗi parent gốc có tối đa một cascade path tới Wishlist. Đây là bước review theo lỗi SQL Server 1785. [Microsoft Learn · MSSQLSERVER_1785](https://learn.microsoft.com/en-us/sql/relational-databases/errors-events/mssqlserver-1785-database-engine-error)

## Tests và build

Chạy solution với .NET SDK 10.0.404 và cấu hình Release. NuGet restore và build thành công từ cache. `NU1900` ghi nhận sandbox chặn truy cập nguồn vulnerability data của NuGet.

| Suite | Kết quả | Case Wishlist mới |
| --- | ---: | ---: |
| Infrastructure | 136 passed | 17 |
| WebApi Integration | 221 passed | 24 |
| Tổng backend | 357 passed | 41 |
| SQL Server Live | NOT EXECUTED | — |
| Angular Vitest | NOT EXECUTED | — |

Test command dùng `--filter "Database!=SqlServer"` và `GDP_SQLSERVER_LIVE_TESTS=0`. Logging Windows Event Log được tắt bằng biến môi trường chỉ trong test process. Infrastructure tests bao gồm mapping, constraints, cascade, query scope, pagination, UTC và duplicate recovery. Race test dùng hai DbContext trên SQLite in-memory và chèn bookmark bằng context thứ hai giữa bước đọc và ghi để gây lỗi PK thật. WebApi tests chạy TestServer với JWT pipeline thật trên SQLite fixture, kiểm tra HTTP contract, isolation, no-store, Swagger và quyền Download.

## Database safety và Local Demo

- **Migration Source Created: YES**
- **Development Migration Applied: NO**
- **Testing Migration Applied: NO**
- **Demo Migration Applied: NO**
- **RestoreCheck Migration Applied: NO**

Trong bước này, EF chỉ sinh source và script offline. Tests dùng SQLite cô lập. Không mở kết nối SQL Server, chạy database update, thực thi SQL migration, seed SQL Server hay thao tác backup/restore. Artifact Phase 11 `20261205T021516Z-d4cdcb37` được xác minh bằng SHA-256 của 127 file trong manifest. `latest.txt` vẫn trỏ artifact này. Local Demo Phase 11 tiếp tục dùng artifact đã nghiệm thu với hai migration. Source Wishlist cần schema mới và `LocalDemoHosting` migration gate hiện có vẫn áp dụng.

## Giới hạn đã biết

- SQL Server 2022 Express chưa chạy DDL này. Offset pagination và cách SQL Server sắp xếp các GUID trùng timestamp áp dụng theo provider. Query plan và hành vi concurrency dưới tải SQL Server cần được xác minh trong Testing sau khi được duyệt.
- `NU1900` khiến lượt restore này thiếu dữ liệu vulnerability mới từ NuGet.

## Checklist cho Step 12.2.2

1. Review migration source và SQL Up/Down, sau đó phê duyệt riêng target SQL Server Testing.
2. Trên target đã duyệt, xác minh đúng catalog, baseline migration history và phương án backup/rollback. Down xóa bookmark trong bảng Wishlist.
3. Sau approval, áp dụng migration vào đúng target, đối chiếu history, cột, PK, FK và index.
4. Chạy smoke và SQL Server Live regression trên Testing đã migrate, gồm concurrent Add và xác minh quyền Download.
5. Review kết quả trước khi phê duyệt thao tác trên các catalog khác hoặc phát hành artifact Wishlist.
