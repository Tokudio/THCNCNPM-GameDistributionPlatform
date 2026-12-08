:ON ERROR EXIT
-- Apply to a new Demo database, using Invoke-DemoDatabase.ps1 after approval.
SET NOCOUNT ON;
SET IMPLICIT_TRANSACTIONS OFF;
SET XACT_ABORT ON;
SET LOCK_TIMEOUT 5000;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;

IF N'$(ApprovedDemoTarget)' COLLATE Latin1_General_100_BIN2 <> N'GameDistributionPlatform_Demo'
   OR DB_NAME() COLLATE Latin1_General_100_BIN2 <> N'GameDistributionPlatform_Demo'
   OR ISNULL(CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')), N'') COLLATE Latin1_General_100_CI_AS <> N'LAPTOP-UI1V2NBG'
   OR ISNULL(CONVERT(nvarchar(40),CONNECTIONPROPERTY('net_transport')), N'') <> N'Shared memory'
   OR ISNULL(CONVERT(nvarchar(40),CONNECTIONPROPERTY('auth_scheme')), N'') NOT IN (N'NTLM',N'KERBEROS')
   OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(),N'DATABASE',N'VIEW DEFINITION'),0) <> 1
   OR ISNULL(SCHEMA_NAME(),N'') COLLATE Latin1_General_100_BIN2 <> N'dbo'
   OR @@TRANCOUNT <> 0
    THROW 50153, N'Demo migration refused: check the approved target, session and dbo default schema.', 1;

IF NOT EXISTS (
    SELECT 1 FROM sys.databases
    WHERE database_id = DB_ID() AND state = 0 AND is_read_only = 0 AND compatibility_level = 160
      AND collation_name = N'SQL_Latin1_General_CP1_CI_AS' AND recovery_model_desc = N'SIMPLE'
      AND is_read_committed_snapshot_on = 0 AND is_auto_close_on = 0
)
    THROW 50154, N'Demo database options differ from the approved baseline.', 1;

BEGIN TRANSACTION;
DECLARE @lockResult int;
EXEC @lockResult = sys.sp_getapplock
    @Resource = N'GameDistributionPlatform.Demo.Preparation', @LockMode = N'Exclusive',
    @LockOwner = N'Transaction', @LockTimeout = 5000;
IF @lockResult < 0
    THROW 50155, N'Could not acquire the Demo preparation lock.', 1;

IF EXISTS (SELECT 1 FROM sys.objects WHERE is_ms_shipped = 0)
    THROW 50156, N'Demo is not empty. Run Verify and review the existing schema before continuing.', 1;
GO

-- BEGIN GENERATED EF CORE SQL
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

CREATE TABLE [AspNetRoles] (
    [Id] uniqueidentifier NOT NULL,
    [Name] nvarchar(256) NULL,
    [NormalizedName] nvarchar(256) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [AspNetUsers] (
    [Id] uniqueidentifier NOT NULL,
    [DisplayName] nvarchar(100) NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UserName] nvarchar(256) NULL,
    [NormalizedUserName] nvarchar(256) NULL,
    [Email] nvarchar(256) NULL,
    [NormalizedEmail] nvarchar(256) NULL,
    [EmailConfirmed] bit NOT NULL,
    [PasswordHash] nvarchar(max) NULL,
    [SecurityStamp] nvarchar(max) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL,
    [PhoneNumber] nvarchar(max) NULL,
    [PhoneNumberConfirmed] bit NOT NULL,
    [TwoFactorEnabled] bit NOT NULL,
    [LockoutEnd] datetimeoffset NULL,
    [LockoutEnabled] bit NOT NULL,
    [AccessFailedCount] int NOT NULL,
    CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [Categories] (
    [Id] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Slug] nvarchar(150) NOT NULL,
    [Description] nvarchar(1000) NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_Categories] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [Games] (
    [Id] uniqueidentifier NOT NULL,
    [Title] nvarchar(200) NOT NULL,
    [Slug] nvarchar(200) NOT NULL,
    [Description] nvarchar(max) NOT NULL,
    [Price] decimal(18,2) NOT NULL,
    [Currency] nvarchar(3) NOT NULL,
    [DiscountPercent] int NOT NULL,
    [CoverImageUrl] nvarchar(500) NULL,
    [BannerImageUrl] nvarchar(500) NULL,
    [TrailerUrl] nvarchar(500) NULL,
    [DemoDownloadUrl] nvarchar(1000) NULL,
    [Status] int NOT NULL,
    [Publisher] nvarchar(100) NULL,
    [Developer] nvarchar(100) NULL,
    [ReleaseDate] datetime2 NULL,
    [MinimumRequirements] nvarchar(max) NULL,
    [RecommendedRequirements] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_Games] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Game_DiscountPercent] CHECK ([DiscountPercent] >= 0 AND [DiscountPercent] <= 100),
    CONSTRAINT [CK_Game_Price] CHECK ([Price] >= 0)
);
GO

CREATE TABLE [AspNetRoleClaims] (
    [Id] int NOT NULL IDENTITY,
    [RoleId] uniqueidentifier NOT NULL,
    [ClaimType] nvarchar(max) NULL,
    [ClaimValue] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [AspNetUserClaims] (
    [Id] int NOT NULL IDENTITY,
    [UserId] uniqueidentifier NOT NULL,
    [ClaimType] nvarchar(max) NULL,
    [ClaimValue] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [AspNetUserLogins] (
    [LoginProvider] nvarchar(450) NOT NULL,
    [ProviderKey] nvarchar(450) NOT NULL,
    [ProviderDisplayName] nvarchar(max) NULL,
    [UserId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
    CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [AspNetUserRoles] (
    [UserId] uniqueidentifier NOT NULL,
    [RoleId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
    CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [AspNetUserTokens] (
    [UserId] uniqueidentifier NOT NULL,
    [LoginProvider] nvarchar(450) NOT NULL,
    [Name] nvarchar(450) NOT NULL,
    [Value] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
    CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [Orders] (
    [Id] uniqueidentifier NOT NULL,
    [OrderCode] nvarchar(50) NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [TotalAmount] decimal(18,2) NOT NULL,
    [Currency] nvarchar(3) NOT NULL,
    [Status] int NOT NULL,
    [PaidAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_Orders] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Orders_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [GameCategories] (
    [GameId] uniqueidentifier NOT NULL,
    [CategoryId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_GameCategories] PRIMARY KEY ([GameId], [CategoryId]),
    CONSTRAINT [FK_GameCategories_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_GameCategories_Games_GameId] FOREIGN KEY ([GameId]) REFERENCES [Games] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [GameMedia] (
    [Id] uniqueidentifier NOT NULL,
    [GameId] uniqueidentifier NOT NULL,
    [MediaUrl] nvarchar(500) NOT NULL,
    [Type] int NOT NULL,
    [DisplayOrder] int NOT NULL DEFAULT 0,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_GameMedia] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_GameMedia_Games_GameId] FOREIGN KEY ([GameId]) REFERENCES [Games] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [OrderItems] (
    [Id] uniqueidentifier NOT NULL,
    [OrderId] uniqueidentifier NOT NULL,
    [GameId] uniqueidentifier NOT NULL,
    [GameTitle] nvarchar(200) NOT NULL,
    [UnitPrice] decimal(18,2) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_OrderItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_OrderItems_Games_GameId] FOREIGN KEY ([GameId]) REFERENCES [Games] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_OrderItems_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [Payments] (
    [Id] uniqueidentifier NOT NULL,
    [OrderId] uniqueidentifier NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [Currency] nvarchar(3) NOT NULL,
    [Status] int NOT NULL,
    [Method] int NOT NULL,
    [AttemptNumber] int NOT NULL,
    [IdempotencyKey] nvarchar(100) NOT NULL,
    [TransactionReference] nvarchar(100) NULL,
    [FailureReason] nvarchar(500) NULL,
    [CompletedAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_Payments] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Payment_Amount] CHECK ([Amount] >= 0),
    CONSTRAINT [CK_Payment_AttemptNumber] CHECK ([AttemptNumber] > 0),
    CONSTRAINT [FK_Payments_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [UserLibraries] (
    [Id] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [GameId] uniqueidentifier NOT NULL,
    [OrderItemId] uniqueidentifier NOT NULL,
    [AcquiredAt] datetime2 NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_UserLibraries] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_UserLibraries_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_UserLibraries_Games_GameId] FOREIGN KEY ([GameId]) REFERENCES [Games] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_UserLibraries_OrderItems_OrderItemId] FOREIGN KEY ([OrderItemId]) REFERENCES [OrderItems] ([Id]) ON DELETE NO ACTION
);
GO

CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
GO

CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL;
GO

CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
GO

CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
GO

CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
GO

CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
GO

CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL;
GO

CREATE UNIQUE INDEX [IX_Categories_Slug] ON [Categories] ([Slug]);
GO

CREATE INDEX [IX_GameCategories_CategoryId] ON [GameCategories] ([CategoryId]);
GO

CREATE INDEX [IX_GameMedia_GameId] ON [GameMedia] ([GameId]);
GO

CREATE UNIQUE INDEX [IX_Games_Slug] ON [Games] ([Slug]);
GO

CREATE INDEX [IX_OrderItems_GameId] ON [OrderItems] ([GameId]);
GO

CREATE UNIQUE INDEX [IX_OrderItems_OrderId_GameId] ON [OrderItems] ([OrderId], [GameId]);
GO

CREATE UNIQUE INDEX [IX_Orders_OrderCode] ON [Orders] ([OrderCode]);
GO

CREATE INDEX [IX_Orders_UserId] ON [Orders] ([UserId]);
GO

CREATE UNIQUE INDEX [IX_Payments_OrderId_AttemptNumber] ON [Payments] ([OrderId], [AttemptNumber]);
GO

CREATE UNIQUE INDEX [IX_Payments_OrderId_IdempotencyKey] ON [Payments] ([OrderId], [IdempotencyKey]);
GO

CREATE INDEX [IX_UserLibraries_GameId] ON [UserLibraries] ([GameId]);
GO

CREATE UNIQUE INDEX [IX_UserLibraries_OrderItemId] ON [UserLibraries] ([OrderItemId]);
GO

CREATE UNIQUE INDEX [IX_UserLibraries_UserId_GameId] ON [UserLibraries] ([UserId], [GameId]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261108032935_InitialCreate', N'10.0.15');
GO

DROP INDEX [EmailIndex] ON [AspNetUsers];
GO

CREATE UNIQUE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]) WHERE [NormalizedEmail] IS NOT NULL;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261114091110_AddUniqueIndexToNormalizedEmail', N'10.0.15');
GO
-- END GENERATED EF CORE SQL

:r verify-demo-schema.sql
GO

COMMIT TRANSACTION;
GO
