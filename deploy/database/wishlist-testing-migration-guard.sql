-- The runner binds @ApprovedUpBody and the two UTC window parameters.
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

IF ISNULL(DB_NAME(), N'') COLLATE Latin1_General_100_BIN2 <> N'GameDistributionPlatform_Test'
   OR DATALENGTH(DB_NAME()) <> DATALENGTH(N'GameDistributionPlatform_Test')
   OR ISNULL(CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')), N'') COLLATE Latin1_General_100_CI_AS <> N'LAPTOP-UI1V2NBG'
   OR ISNULL(@@SERVERNAME, N'') COLLATE Latin1_General_100_CI_AS <> N'LAPTOP-UI1V2NBG'
   OR ISNULL(CONVERT(nvarchar(40), CONNECTIONPROPERTY('net_transport')), N'') <> N'Shared memory'
   OR ISNULL(CONVERT(nvarchar(40), CONNECTIONPROPERTY('auth_scheme')), N'') NOT IN (N'NTLM', N'KERBEROS')
   OR ISNULL(SCHEMA_NAME(), N'') COLLATE Latin1_General_100_BIN2 <> N'dbo'
   OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'VIEW DEFINITION'), 0) <> 1
   OR @@TRANCOUNT <> 0 OR XACT_STATE() <> 0
    THROW 51200, N'Wishlist migration refused the database session.', 1;

IF NOT EXISTS (
    SELECT 1 FROM sys.databases
    WHERE database_id = DB_ID() AND state = 0 AND is_read_only = 0 AND compatibility_level = 160
      AND collation_name = N'SQL_Latin1_General_CP1_CI_AS' AND recovery_model_desc = N'SIMPLE'
      AND is_read_committed_snapshot_on = 0 AND is_auto_close_on = 0
)
    THROW 51201, N'Testing catalog options differ from the approved baseline.', 1;

IF @WindowStartUtc IS NULL OR @WindowEndUtc IS NULL
   OR SYSUTCDATETIME() < @WindowStartUtc OR SYSUTCDATETIME() >= @WindowEndUtc
    THROW 51202, N'The approved exclusive Testing window is not active.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @LockResult int;
    EXEC @LockResult = sys.sp_getapplock
        @Resource = N'GameDistributionPlatform.WishlistTestingMigration',
        @DbPrincipal = N'public', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 5000;
    IF @LockResult IS NULL OR @LockResult NOT IN (0, 1)
        THROW 51203, N'Could not acquire the Wishlist migration lock.', 1;

    IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NULL
       OR EXISTS (SELECT 1 FROM sys.objects WHERE name = N'UserWishlists')
       OR EXISTS (SELECT 1 FROM sys.triggers WHERE is_ms_shipped = 0)
        THROW 51204, N'Migration history is missing, or a Wishlist object or trigger already exists.', 1;

    IF (SELECT COUNT_BIG(*) FROM dbo.__EFMigrationsHistory WITH (TABLOCKX, HOLDLOCK)) <> 2
       OR NOT EXISTS (
           SELECT 1 FROM dbo.__EFMigrationsHistory
           WHERE MigrationId COLLATE Latin1_General_100_BIN2 = N'20261108032935_InitialCreate' AND ProductVersion = N'10.0.15'
       )
       OR NOT EXISTS (
           SELECT 1 FROM dbo.__EFMigrationsHistory
           WHERE MigrationId COLLATE Latin1_General_100_BIN2 = N'20261114091110_AddUniqueIndexToNormalizedEmail' AND ProductVersion = N'10.0.15'
       )
        THROW 51205, N'Testing migration history differs from the approved baseline.', 1;

    IF OBJECT_ID(N'dbo.AspNetUsers', N'U') IS NULL OR OBJECT_ID(N'dbo.Games', N'U') IS NULL
       OR 2 <> (
           SELECT COUNT(*)
           FROM sys.indexes AS i
           JOIN sys.index_columns AS ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
           JOIN sys.columns AS c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
           WHERE i.object_id IN (OBJECT_ID(N'dbo.AspNetUsers'), OBJECT_ID(N'dbo.Games'))
             AND i.is_primary_key = 1 AND i.is_disabled = 0 AND ic.key_ordinal > 0
             AND ic.key_ordinal = 1 AND c.name = N'Id' AND TYPE_NAME(c.user_type_id) = N'uniqueidentifier'
             AND c.is_nullable = 0
       )
        THROW 51206, N'Wishlist parent tables or parent keys are missing.', 1;

    -- INCLUDE APPROVED SCHEMA FINGERPRINT
    IF ISNULL(@SchemaFingerprint, '') <> 'B3230D3EF759A0281B15435ABEEAAD07C5DA6EDBBA0AC53AD1904C0999A28021'
        THROW 51207, N'Testing schema fingerprint differs from the approved baseline.', 1;

    IF EXISTS (
        SELECT 1 FROM (
            SELECT COUNT_BIG(*) AS [RowCount] FROM dbo.AspNetRoleClaims WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.AspNetRoles WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.AspNetUserClaims WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.AspNetUserLogins WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.AspNetUserRoles WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.AspNetUsers WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.AspNetUserTokens WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.Categories WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.GameCategories WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.GameMedia WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.Games WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.OrderItems WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.Orders WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.Payments WITH (TABLOCK, HOLDLOCK)
            UNION ALL SELECT COUNT_BIG(*) FROM dbo.UserLibraries WITH (TABLOCK, HOLDLOCK)
        ) AS counts
        WHERE [RowCount] <> 0
    )
        THROW 51208, N'Testing business or Identity data differs from the approved empty baseline.', 1;

    IF SYSUTCDATETIME() >= @WindowEndUtc
        THROW 51202, N'The approved exclusive Testing window expired before DDL.', 1;

    EXEC sys.sp_executesql @ApprovedUpBody;
    IF XACT_STATE() <> 1 OR @@TRANCOUNT <> 1
        THROW 51209, N'The Wishlist transaction is not in the expected committable state.', 1;

    DECLARE @WishlistObject int = OBJECT_ID(N'dbo.UserWishlists', N'U');
    IF @WishlistObject IS NULL
       OR (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0) <> 17
       OR (SELECT COUNT(*) FROM sys.key_constraints WHERE type = 'PK' AND is_ms_shipped = 0) <> 17
       OR (SELECT COUNT(*) FROM sys.foreign_keys WHERE is_disabled = 0 AND is_not_trusted = 0) <> 18
       OR (SELECT COUNT(*) FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id
           WHERE t.is_ms_shipped = 0 AND i.index_id > 0 AND i.is_primary_key = 0 AND i.is_disabled = 0) <> 22
       OR (SELECT COUNT(*) FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id
           WHERE t.is_ms_shipped = 0 AND i.index_id > 0 AND i.is_primary_key = 0 AND i.is_disabled = 0 AND i.is_unique = 1) <> 11
       OR (SELECT COUNT(*) FROM dbo.__EFMigrationsHistory) <> 3
       OR NOT EXISTS (
           SELECT 1 FROM dbo.__EFMigrationsHistory
           WHERE MigrationId COLLATE Latin1_General_100_BIN2 = N'20261208081356_AddUserWishlists' AND ProductVersion = N'10.0.15'
       )
        THROW 51210, N'Post-migration catalog counts or history do not match expectations.', 1;

    IF (SELECT COUNT(*) FROM sys.columns WHERE object_id = @WishlistObject) <> 3
       OR EXISTS (
           SELECT * FROM (VALUES (N'UserId', N'uniqueidentifier', 0), (N'GameId', N'uniqueidentifier', 0),
                                 (N'AddedAt', N'datetime2', 7)) AS expected(ColumnName, DataType, Scale)
           EXCEPT
           SELECT c.name, TYPE_NAME(c.user_type_id), c.scale FROM sys.columns c
           WHERE c.object_id = @WishlistObject AND c.is_nullable = 0 AND c.is_identity = 0
       )
        THROW 51211, N'Wishlist columns do not match expectations.', 1;

    IF (SELECT COUNT(*) FROM sys.foreign_keys WHERE parent_object_id = @WishlistObject) <> 2
       OR EXISTS (
           SELECT * FROM (VALUES (N'FK_UserWishlists_AspNetUsers_UserId', OBJECT_ID(N'dbo.AspNetUsers'), N'UserId'),
                                 (N'FK_UserWishlists_Games_GameId', OBJECT_ID(N'dbo.Games'), N'GameId'))
                AS expected(FkName, ReferencedObject, WishlistColumn)
           EXCEPT
           SELECT fk.name, fk.referenced_object_id, COL_NAME(@WishlistObject, fkc.parent_column_id)
           FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
           WHERE fk.parent_object_id = @WishlistObject AND fk.delete_referential_action = 1
             AND fk.update_referential_action = 0 AND fk.is_disabled = 0 AND fk.is_not_trusted = 0
             AND COL_NAME(fk.referenced_object_id, fkc.referenced_column_id) = N'Id'
       )
        THROW 51212, N'Wishlist foreign keys do not match expectations.', 1;

    IF (SELECT COUNT(*) FROM sys.indexes WHERE object_id = @WishlistObject AND index_id > 0) <> 3
       OR (SELECT COUNT(*) FROM sys.index_columns
           WHERE object_id = @WishlistObject AND (key_ordinal > 0 OR is_included_column = 1)) <> 6
       OR EXISTS (
           SELECT * FROM (VALUES
               (N'PK_UserWishlists', 1, 1, N'UserId', 1, 0), (N'PK_UserWishlists', 1, 1, N'GameId', 2, 0),
               (N'IX_UserWishlists_GameId', 0, 0, N'GameId', 1, 0),
               (N'IX_UserWishlists_UserId_AddedAt_GameId', 0, 0, N'UserId', 1, 0),
               (N'IX_UserWishlists_UserId_AddedAt_GameId', 0, 0, N'AddedAt', 2, 1),
               (N'IX_UserWishlists_UserId_AddedAt_GameId', 0, 0, N'GameId', 3, 0))
               AS expected(IndexName, IsPK, IsUnique, ColumnName, KeyOrdinal, IsDescending)
           EXCEPT
           SELECT i.name, i.is_primary_key, i.is_unique, COL_NAME(@WishlistObject, ic.column_id),
                  ic.key_ordinal, ic.is_descending_key
           FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
           WHERE i.object_id = @WishlistObject AND i.is_disabled = 0 AND i.has_filter = 0 AND ic.is_included_column = 0
       )
        THROW 51213, N'Wishlist primary key or supporting index definitions differ.', 1;

    IF SYSUTCDATETIME() >= @WindowEndUtc
        THROW 51202, N'The approved exclusive Testing window expired before commit.', 1;

    COMMIT TRANSACTION;
    IF XACT_STATE() <> 0 OR @@TRANCOUNT <> 0
        THROW 51214, N'Wishlist commit was not confirmed.', 1;

    SELECT N'APPLIED 20261208081356_AddUserWishlists';
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
