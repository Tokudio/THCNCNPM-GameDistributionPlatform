# Domain Model và Database ERD

`AppDbContext` kế thừa `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`. Schema hiện có tám bảng nghiệp vụ, bảy bảng Identity và `__EFMigrationsHistory`. Các bảng bên dưới lấy tên từ migration và model snapshot. `GameCategory` dùng composite PK riêng. Các business entities còn lại kế thừa `BaseEntity` với `Id`, `CreatedAt` và `UpdatedAt`.

[AppDbContext](../backend/src/GameDistributionPlatform.Infrastructure/Data/AppDbContext.cs) · [Entity configurations](../backend/src/GameDistributionPlatform.Infrastructure/Data/Configurations) · [Model snapshot](../backend/src/GameDistributionPlatform.Infrastructure/Data/Migrations/AppDbContextModelSnapshot.cs).

## ERD nghiệp vụ

Sơ đồ ưu tiên cột nhận diện, FK và dữ liệu chính. Mỗi đầu `||` biểu thị bắt buộc một bản ghi. `o{` cho phép không có hoặc có nhiều bản ghi. `o|` cho phép không có hoặc có một bản ghi.

```mermaid
erDiagram
    AspNetUsers ||..o{ Orders : places
    AspNetUsers ||..o{ UserLibraries : owns
    Games ||--o{ GameCategories : links
    Categories ||--o{ GameCategories : classifies
    Games ||..o{ GameMedia : displays
    Orders ||..o{ OrderItems : contains
    Games ||..o{ OrderItems : purchased_as
    Orders ||..o{ Payments : records
    OrderItems ||..o| UserLibraries : grants
    Games ||..o{ UserLibraries : referenced_by

    AspNetUsers {
        uniqueidentifier Id PK
        nvarchar NormalizedEmail UK
        nvarchar DisplayName
        bit IsActive
    }
    Categories {
        uniqueidentifier Id PK
        nvarchar Name
        nvarchar Slug UK
        bit IsActive
    }
    Games {
        uniqueidentifier Id PK
        nvarchar Title
        nvarchar Slug UK
        decimal Price
        nvarchar Currency
        int DiscountPercent
        int Status
    }
    GameCategories {
        uniqueidentifier GameId PK, FK
        uniqueidentifier CategoryId PK, FK
    }
    GameMedia {
        uniqueidentifier Id PK
        uniqueidentifier GameId FK
        nvarchar MediaUrl
        int Type
        int DisplayOrder
    }
    Orders {
        uniqueidentifier Id PK
        uniqueidentifier UserId FK
        nvarchar OrderCode UK
        decimal TotalAmount
        nvarchar Currency
        int Status
        datetime2 PaidAt
    }
    OrderItems {
        uniqueidentifier Id PK
        uniqueidentifier OrderId FK
        uniqueidentifier GameId FK
        nvarchar GameTitle
        decimal UnitPrice
    }
    Payments {
        uniqueidentifier Id PK
        uniqueidentifier OrderId FK
        decimal Amount
        nvarchar Currency
        int Status
        int Method
        int AttemptNumber
        nvarchar IdempotencyKey
        datetime2 CompletedAt
    }
    UserLibraries {
        uniqueidentifier Id PK
        uniqueidentifier UserId FK
        uniqueidentifier GameId FK
        uniqueidentifier OrderItemId FK, UK
        datetime2 AcquiredAt
    }
```

## ERD Identity và migration history

```mermaid
erDiagram
    AspNetUsers ||--o{ AspNetUserRoles : assigned
    AspNetRoles ||--o{ AspNetUserRoles : includes
    AspNetRoles ||..o{ AspNetRoleClaims : has
    AspNetUsers ||..o{ AspNetUserClaims : has
    AspNetUsers ||..o{ AspNetUserLogins : links
    AspNetUsers ||--o{ AspNetUserTokens : stores

    AspNetUsers {
        uniqueidentifier Id PK
        nvarchar NormalizedUserName UK
        nvarchar NormalizedEmail UK
        nvarchar PasswordHash
        nvarchar DisplayName
        bit IsActive
        datetime2 CreatedAt
    }
    AspNetRoles {
        uniqueidentifier Id PK
        nvarchar Name
        nvarchar NormalizedName UK
    }
    AspNetUserRoles {
        uniqueidentifier UserId PK, FK
        uniqueidentifier RoleId PK, FK
    }
    AspNetRoleClaims {
        int Id PK
        uniqueidentifier RoleId FK
        nvarchar ClaimType
        nvarchar ClaimValue
    }
    AspNetUserClaims {
        int Id PK
        uniqueidentifier UserId FK
        nvarchar ClaimType
        nvarchar ClaimValue
    }
    AspNetUserLogins {
        nvarchar LoginProvider PK
        nvarchar ProviderKey PK
        uniqueidentifier UserId FK
    }
    AspNetUserTokens {
        uniqueidentifier UserId PK, FK
        nvarchar LoginProvider PK
        nvarchar Name PK
        nvarchar Value
    }
    __EFMigrationsHistory {
        nvarchar MigrationId PK
        nvarchar ProductVersion
    }
```

`__EFMigrationsHistory` do EF Core quản lý độc lập, không có FK với nghiệp vụ. `AspNetUserLogins` và `AspNetUserTokens` là cấu trúc chuẩn của Identity. JWT access token hiện tại được phát hành tại login, không lưu trong `AspNetUserTokens`. Source hiện tại chưa có bảng `LicenseKeys`.

## Relationships, constraints và invariants

| Quy tắc | Nơi thực thi |
|---|---|
| **Many-to-many** | `GameCategories` nối Games với Categories. Composite PK `(GameId, CategoryId)` ngăn gán trùng. `AspNetUserRoles` nối Users với Roles theo cùng nguyên tắc. |
| **One-to-many** | Game có thể có nhiều Media. User có thể có nhiều Orders. Order có thể có nhiều Items và Payments theo schema. Checkout hiện tạo đúng một item và tối đa một Mock Payment cho mỗi order. |
| **One-to-zero-or-one** | `UserLibraries.OrderItemId` là FK bắt buộc và unique. Một OrderItem có thể chưa cấp Ownership hoặc đã cấp một bản ghi. |
| **Unique Ownership** | `IX_UserLibraries_UserId_GameId` ngăn một User sở hữu trùng một Game. Cấp quyền gắn với order item đã ghi nhận. |
| **Payment Idempotency** | Hai unique indexes trên `(OrderId, AttemptNumber)` và `(OrderId, IdempotencyKey)`. `OrderService` điều phối replay theo khóa server và outcome. |
| **Email và Identity** | `EmailIndex` unique khi `NormalizedEmail IS NOT NULL`. `UserNameIndex` và `RoleNameIndex` cũng unique, có filter loại NULL. Identity bật `RequireUniqueEmail`. |
| **Catalog và Order identifiers** | Unique slug trên `Games` và `Categories`, unique `Orders.OrderCode`, unique `(OrderId, GameId)` trên `OrderItems`. |
| **CHECK** | `CK_Game_Price` và `CK_Payment_Amount` yêu cầu giá trị ≥ 0. `CK_Game_DiscountPercent` giới hạn 0–100. `CK_Payment_AttemptNumber` yêu cầu số lần thử > 0. |
| **Required / optional** | FK nghiệp vụ và GUID PK bắt buộc. `Price`, `UnitPrice`, `TotalAmount` và `Amount` là `decimal(18,2)`. `PaidAt`, `CompletedAt`, `UpdatedAt` và các URL/artwork hoặc metadata tùy chọn nhận NULL. `PasswordHash` là cột nullable của Identity. |
| **Delete Behavior** | Cascade cho links Game–Category, Game–GameMedia và các bảng con Identity. FK giữ lịch sử Orders, OrderItems, Payments và UserLibraries dùng `Restrict` trong EF, triển khai SQL Server theo `NO ACTION`. Category service từ chối xóa category mặc định hoặc đang được gán, trước khi cascade có thể xóa links. |

`DemoDownloadUrl` là cột nullable của `Games` trong schema. Secure Download sử dụng mapping theo `GameId` và kho ZIP private. Các trạng thái `GameStatus` gồm `Draft=0`, `Published=1`, `Archived=2`. `OrderStatus` gồm `Pending=0`, `Paid=1`, `Cancelled=2`. `PaymentStatus` gồm `Pending=0`, `Succeeded=1`, `Failed=2`. `PaymentMethod` có giá trị `Mock=0` và `VnPay=1` trong enum. Checkout hiện phát sinh `Mock`.

[InitialCreate](../backend/src/GameDistributionPlatform.Infrastructure/Data/Migrations/20261108032935_InitialCreate.cs) · [OrderService](../backend/src/GameDistributionPlatform.Infrastructure/Services/OrderService.cs) · [CategoryService](../backend/src/GameDistributionPlatform.Infrastructure/Services/CategoryService.cs).

## Migrations và Data Safety

1. `20261108032935_InitialCreate` tạo các bảng Identity, Catalog, Order, Payment và Library.
2. `20261114091110_AddUniqueIndexToNormalizedEmail` thay `EmailIndex` bằng unique filtered index. Khi review một database có sẵn, kiểm tra dữ liệu trùng và schema trước khi áp dụng thay đổi.
3. Runbook Demo chuẩn bị SQL đã review cho catalog trống, xác nhận đích, áp dụng migrations trong một transaction, kiểm tra history và schema fingerprint trước commit. Backup và restore rehearsal là bước vận hành riêng.

| Catalog | Vai trò |
|---|---|
| `GameDistributionPlatformDb` | Development. Startup thường cần schema đã được chuẩn bị trước. |
| `GameDistributionPlatform_Test` | SQL Server Live Test fixture. Fixture kiểm tra catalog, schema, history và bảng nghiệp vụ trống, giữ khóa suite và dọn dữ liệu do suite tạo. |
| `GameDistributionPlatform_Demo` | Local Published Demo. Bootstrap và dữ liệu mẫu chạy có chủ đích. |
| `GameDistributionPlatform_Demo_RestoreCheck` | Restore rehearsal cô lập. Lưu snapshot trước Checkout được chứng minh ở Phase 11.4.2. |

[Email migration](../backend/src/GameDistributionPlatform.Infrastructure/Data/Migrations/20261114091110_AddUniqueIndexToNormalizedEmail.cs) · [Demo schema verifier](../deploy/database/verify-demo-schema.sql) · [Backup và restore](phase-11.4.md) · [SQL Server Live Tests](testing.md).
