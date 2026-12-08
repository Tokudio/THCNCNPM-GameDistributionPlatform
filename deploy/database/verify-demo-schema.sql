-- Chi doc metadata. Cung batch nay cung duoc chay truoc khi bootstrap.
SET NOCOUNT ON;

IF ISNULL(DB_NAME(),N'') COLLATE Latin1_General_100_BIN2 <> N'GameDistributionPlatform_Demo'
   OR ISNULL(CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')),N'') COLLATE Latin1_General_100_CI_AS <> N'LAPTOP-UI1V2NBG'
   OR ISNULL(CONVERT(nvarchar(40),CONNECTIONPROPERTY('net_transport')),N'') <> N'Shared memory'
   OR ISNULL(CONVERT(nvarchar(40),CONNECTIONPROPERTY('auth_scheme')),N'') NOT IN (N'NTLM',N'KERBEROS')
   OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(),N'DATABASE',N'VIEW DEFINITION'),0) <> 1
    THROW 50145, N'Demo schema verification refused: check the target and metadata permissions.', 1;

IF NOT EXISTS (
    SELECT 1 FROM sys.databases
    WHERE database_id = DB_ID() AND state = 0 AND is_read_only = 0 AND compatibility_level = 160
      AND collation_name = N'SQL_Latin1_General_CP1_CI_AS' AND recovery_model_desc = N'SIMPLE'
      AND is_read_committed_snapshot_on = 0 AND is_auto_close_on = 0
)
    THROW 50146, N'Demo database options differ from the approved baseline.', 1;

IF OBJECT_ID(N'dbo.__EFMigrationsHistory',N'U') IS NULL
    THROW 50147, N'Demo migration history is missing.', 1;

IF (SELECT COUNT(*) FROM dbo.__EFMigrationsHistory) <> 2
   OR NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory
      WHERE MigrationId = N'20261108032935_InitialCreate' AND ProductVersion = N'10.0.15')
   OR NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory
      WHERE MigrationId = N'20261114091110_AddUniqueIndexToNormalizedEmail' AND ProductVersion = N'10.0.15')
    THROW 50148, N'Demo migration history differs from the approved baseline.', 1;

-- BEGIN SCHEMA FINGERPRINT
-- Khong dua object IDs, file locations hoac user rows vao fingerprint de so sanh hai database.
DECLARE @SchemaPayload nvarchar(max) = (
    SELECT
      (SELECT s.name AS SchemaName, t.name AS TableName, t.temporal_type, t.is_memory_optimized
       FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id
       WHERE t.is_ms_shipped = 0
       ORDER BY s.name,t.name FOR JSON PATH) AS Tables,
      (SELECT s.name AS SchemaName, t.name AS TableName, c.column_id, c.name AS ColumnName,
              TYPE_NAME(c.user_type_id) AS DataType, c.max_length, c.precision, c.scale, c.is_nullable,
              c.collation_name, c.is_identity, d.definition AS DefaultDefinition, cc.definition AS ComputedDefinition,
              CONVERT(nvarchar(128),ic.seed_value) AS IdentitySeed, CONVERT(nvarchar(128),ic.increment_value) AS IdentityIncrement
       FROM sys.columns c JOIN sys.tables t ON c.object_id = t.object_id JOIN sys.schemas s ON s.schema_id = t.schema_id
       LEFT JOIN sys.default_constraints d ON c.default_object_id = d.object_id
       LEFT JOIN sys.computed_columns cc ON c.object_id = cc.object_id AND c.column_id = cc.column_id
       LEFT JOIN sys.identity_columns ic ON c.object_id = ic.object_id AND c.column_id = ic.column_id
       WHERE t.is_ms_shipped = 0
       ORDER BY s.name,t.name,c.column_id FOR JSON PATH) AS Columns,
      (SELECT s.name AS SchemaName, t.name AS TableName, i.name AS IndexName, i.type, i.is_primary_key,
              i.is_unique, i.is_unique_constraint, i.is_disabled, i.filter_definition, i.ignore_dup_key,
              c.name AS ColumnName, ic.key_ordinal, ic.is_descending_key, ic.is_included_column
       FROM sys.indexes i JOIN sys.tables t ON i.object_id = t.object_id JOIN sys.schemas s ON s.schema_id = t.schema_id
       JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
       JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
       WHERE t.is_ms_shipped = 0 AND i.index_id > 0
       ORDER BY s.name,t.name,i.name,ic.index_column_id FOR JSON PATH) AS IndexColumns,
      (SELECT ps.name AS ParentSchema, pt.name AS ParentTable, fk.name AS ForeignKeyName,
              rs.name AS ReferencedSchema, rt.name AS ReferencedTable, pc.name AS ParentColumn, rc.name AS ReferencedColumn,
              fk.delete_referential_action, fk.update_referential_action, fk.is_disabled, fk.is_not_trusted
       FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
       JOIN sys.tables pt ON fkc.parent_object_id = pt.object_id JOIN sys.schemas ps ON pt.schema_id = ps.schema_id
       JOIN sys.tables rt ON fkc.referenced_object_id = rt.object_id JOIN sys.schemas rs ON rt.schema_id = rs.schema_id
       JOIN sys.columns pc ON pt.object_id = pc.object_id AND fkc.parent_column_id = pc.column_id
       JOIN sys.columns rc ON rt.object_id = rc.object_id AND fkc.referenced_column_id = rc.column_id
       ORDER BY ps.name,pt.name,fk.name,fkc.constraint_column_id FOR JSON PATH) AS ForeignKeys,
      (SELECT s.name AS SchemaName, t.name AS TableName, k.name AS CheckName, k.definition, k.is_disabled, k.is_not_trusted
       FROM sys.check_constraints k JOIN sys.tables t ON k.parent_object_id = t.object_id
       JOIN sys.schemas s ON t.schema_id = s.schema_id
       ORDER BY s.name,t.name,k.name FOR JSON PATH) AS CheckConstraints,
      (SELECT s.name AS SchemaName, o.name AS ObjectName, o.type
       FROM sys.objects o JOIN sys.schemas s ON o.schema_id = s.schema_id
       WHERE o.is_ms_shipped = 0 AND o.type NOT IN ('U','D','PK','UQ','F','C')
       ORDER BY s.name,o.name,o.type FOR JSON PATH) AS OtherObjects
    FOR JSON PATH, WITHOUT_ARRAY_WRAPPER
);
DECLARE @SchemaFingerprint varchar(64) = CONVERT(varchar(64),HASHBYTES('SHA2_256',@SchemaPayload),2);
-- END SCHEMA FINGERPRINT

IF ISNULL(@SchemaFingerprint,'') <> 'B3230D3EF759A0281B15435ABEEAAD07C5DA6EDBBA0AC53AD1904C0999A28021'
    THROW 50149, N'Demo schema differs from the captured SQL Server Testing baseline. Review schema drift.', 1;

SELECT DB_NAME() AS DatabaseName, @SchemaFingerprint AS SchemaFingerprint;
