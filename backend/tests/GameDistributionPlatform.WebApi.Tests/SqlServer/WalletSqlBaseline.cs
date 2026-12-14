using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.SqlServer;

internal static class WalletSqlBaseline
{
    public const string Server = "LAPTOP-UI1V2NBG";
    public const string Catalog = "GameDistributionPlatform_WalletSandbox";
    public const string RestoreCatalog = Catalog + "_RestoreCheck";
    public const string Migration = "20261211004923_EnforceSingleSucceededPaymentPerOrder";
    private const string SchemaHash = "0DB0A6D8AE5F656F91FBC9AF488A44D741D8AE5D5049257C9B6C237A0F14A3B9";
    private const string HistoryHash = "F11882EFF777A34633A5348DECFB8EDF4FFBC8A86472B888D39E29AE3AF4A555";
    private const string RestoreSchemaHash = "5D0EBFAB28418D1182F3BA3A4EC0C54DFE460F735BDD0EE15A029BA2CD2B619A";
    private const string RestoreHistoryHash = "A70895E1729F25310C2C70F853161F49AB6F7FC2EA4FFE34A3251744707ED646";
    private const string BackupHash = "929180B55E9B83CF01F62A6BE29781521B0582FD4AB4970A965E2CF28A343B7B";
    private const string DataPath = @"C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\DATA\";
    private const string BackupPath = @"C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\Backup\GDP.WalletSandbox.GateC.20261211T090129355Z.7278e754ea57425fa6ef39380c333514.bak";

    public static string ConnectionString(Guid runId, bool restore = false, string gate = "GateD") => new SqlConnectionStringBuilder
    {
        DataSource = "lpc:" + Server,
        InitialCatalog = restore ? RestoreCatalog : Catalog,
        IntegratedSecurity = true,
        Encrypt = SqlConnectionEncryptOption.Mandatory,
        TrustServerCertificate = true,
        ConnectTimeout = 5,
        ConnectRetryCount = 0,
        Pooling = false,
        ApplicationName = $"GDP.Wallet.{gate}.{runId:N}"
    }.ConnectionString;

    public static async Task<bool> VerifySession(SqlConnection connection, CancellationToken token, bool restore = false)
    {
        const string sql = """
            SELECT @@SERVERNAME, @@SERVICENAME, CONVERT(varchar(32),SERVERPROPERTY('ProductVersion')),
                DB_NAME(), CONVERT(int,DB_ID()), r.database_guid, USER_NAME(), SCHEMA_NAME(),
                CONVERT(varchar(32),CONNECTIONPROPERTY('net_transport')),
                CONVERT(varchar(8),CONNECTIONPROPERTY('auth_scheme')),
                d.state_desc,d.user_access_desc,d.is_read_only,d.recovery_model_desc,d.compatibility_level,
                d.is_auto_close_on,d.is_auto_shrink_on,d.is_read_committed_snapshot_on,
                d.snapshot_isolation_state_desc,d.collation_name,
                CONVERT(int,SESSIONPROPERTY('ANSI_NULLS')), CONVERT(int,SESSIONPROPERTY('ANSI_PADDING')),
                CONVERT(int,SESSIONPROPERTY('ANSI_WARNINGS')), CONVERT(int,SESSIONPROPERTY('ARITHABORT')),
                CONVERT(int,SESSIONPROPERTY('CONCAT_NULL_YIELDS_NULL')),
                CONVERT(int,SESSIONPROPERTY('QUOTED_IDENTIFIER')),
                CONVERT(int,SESSIONPROPERTY('NUMERIC_ROUNDABORT'))
            FROM sys.databases d JOIN sys.database_recovery_status r ON r.database_id=d.database_id
            WHERE d.database_id=DB_ID();
            """;
        await using var command = Command(connection, sql);
        await using var reader = await command.ExecuteReaderAsync(token);
        Assert.True(await reader.ReadAsync(token), "Gate D SQL session returned no identity.");
        Assert.Equal(Server, reader.GetString(0));
        Assert.Equal("MSSQLSERVER", reader.GetString(1));
        Assert.Equal("16.0.1000.6", reader.GetString(2));
        Assert.Equal(restore ? RestoreCatalog : Catalog, reader.GetString(3));
        Assert.Equal(restore ? 45 : 44, reader.GetInt32(4));
        Assert.Equal(Guid.Parse(restore ? "2839C1AD-9A64-4422-A013-8EC5AA9A3F3C" : "6A570BCC-EC63-4396-84A9-354AD52746A7"), reader.GetGuid(5));
        Assert.Equal("dbo", reader.GetString(6));
        Assert.Equal("dbo", reader.GetString(7));
        Assert.Equal("Shared memory", reader.GetString(8), ignoreCase: true);
        Assert.Equal("NTLM", reader.GetString(9));
        Assert.Equal("ONLINE", reader.GetString(10));
        Assert.Equal("MULTI_USER", reader.GetString(11));
        Assert.False(reader.GetBoolean(12));
        Assert.Equal("SIMPLE", reader.GetString(13));
        Assert.Equal((byte)160, reader.GetByte(14));
        Assert.False(reader.GetBoolean(15));
        Assert.False(reader.GetBoolean(16));
        Assert.True(reader.GetBoolean(17));
        Assert.Equal("OFF", reader.GetString(18));
        Assert.Equal("SQL_Latin1_General_CP1_CI_AS", reader.GetString(19));
        foreach (var i in new[] { 20, 21, 22, 24, 25 }) Assert.Equal(1, reader.GetInt32(i));
        Assert.Equal(0, reader.GetInt32(26));
        // ANSI_WARNINGS ON implies ARITHABORT ON at SQL Server compatibility level 90 or higher.
        return reader.GetInt32(23) == 1;
    }

    public static async Task VerifyFingerprint(SqlConnection connection, CancellationToken token, bool restore = false)
    {
        const string history = """
            SELECT (SELECT MigrationId,ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId
            FOR JSON PATH,INCLUDE_NULL_VALUES) AS JsonData;
            """;
        Assert.Equal(restore ? RestoreSchemaHash : SchemaHash, Hash(await ReadString(connection, CanonicalSchema, token)));
        Assert.Equal(restore ? RestoreHistoryHash : HistoryHash, Hash(await ReadString(connection, history, token)));
        await using var files = Command(connection, "SELECT physical_name FROM sys.database_files ORDER BY file_id;");
        await using var reader = await files.ExecuteReaderAsync(token);
        var basename = restore ? RestoreCatalog : Catalog;
        foreach (var suffix in new[] { ".mdf", "_log.ldf" })
        {
            Assert.True(await reader.ReadAsync(token));
            Assert.Equal(DataPath + basename + suffix, reader.GetString(0), ignoreCase: true);
        }
        Assert.False(await reader.ReadAsync(token));
    }

    public static async Task VerifyRecovery(SqlConnection connection, Guid runId, CancellationToken token)
    {
        await using var backup = File.OpenRead(BackupPath);
        Assert.Equal(BackupHash, Convert.ToHexString(await SHA256.HashDataAsync(backup, token)));
        const string sql = """
            SELECT COUNT(*) FROM msdb.dbo.backupset b
            JOIN msdb.dbo.restorehistory r ON r.backup_set_id=b.backup_set_id
            WHERE b.backup_set_uuid='BBB1255C-20A2-40AE-9802-DC95D3928CDA'
              AND b.database_name=N'GameDistributionPlatform_WalletSandbox'
              AND b.database_guid='6A570BCC-EC63-4396-84A9-354AD52746A7'
              AND b.type='D' AND b.is_copy_only=1 AND b.has_backup_checksums=1 AND b.is_damaged=0
              AND r.destination_database_name=N'GameDistributionPlatform_WalletSandbox_RestoreCheck'
              AND r.restore_type='D' AND r.recovery=1 AND r.[replace]=0;
            """;
        await using var command = Command(connection, sql);
        Assert.Equal(1, await command.ExecuteScalarAsync(token));
        await using var restore = new SqlConnection(ConnectionString(runId, restore: true));
        await restore.OpenAsync(token);
        await VerifySession(restore, token, restore: true);
        await VerifyFingerprint(restore, token, restore: true);
    }

    public static SqlCommand Command(SqlConnection connection, string sql, SqlTransaction? transaction = null) =>
        new(sql, connection, transaction) { CommandTimeout = 8 };

    private static async Task<string> ReadString(SqlConnection connection, string sql, CancellationToken token)
    {
        await using var command = Command(connection, sql);
        return Assert.IsType<string>(await command.ExecuteScalarAsync(token));
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    // Gate B1/B2 canonical metadata query. Keep its ORDER BY and JSON property order stable.
    private const string CanonicalSchema = """
        SELECT (
         SELECT
          JSON_QUERY((SELECT DISTINCT s.name AS schema_name FROM sys.schemas s JOIN sys.tables t ON t.schema_id=s.schema_id
           WHERE t.is_ms_shipped=0 ORDER BY schema_name FOR JSON PATH,INCLUDE_NULL_VALUES)) AS [schemas],
          JSON_QUERY((SELECT SCHEMA_NAME(t.schema_id) AS schema_name,t.name AS table_name,t.temporal_type_desc,t.is_memory_optimized
           FROM sys.tables t WHERE t.is_ms_shipped=0 ORDER BY schema_name,table_name FOR JSON PATH,INCLUDE_NULL_VALUES)) AS [tables],
          JSON_QUERY((SELECT SCHEMA_NAME(t.schema_id) AS schema_name,t.name AS table_name,c.column_id AS ordinal,c.name AS column_name,
            SCHEMA_NAME(ty.schema_id) AS type_schema,ty.name AS type_name,c.max_length,c.precision,c.scale,c.is_nullable,c.collation_name,
            c.is_identity,c.is_computed,c.is_rowguidcol,dc.definition AS default_definition,cc.definition AS computed_definition,
            cc.is_persisted,CONVERT(nvarchar(128),ic.seed_value) AS identity_seed,CONVERT(nvarchar(128),ic.increment_value) AS identity_increment
           FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id JOIN sys.types ty ON ty.user_type_id=c.user_type_id
           LEFT JOIN sys.default_constraints dc ON dc.object_id=c.default_object_id
           LEFT JOIN sys.computed_columns cc ON cc.object_id=c.object_id AND cc.column_id=c.column_id
           LEFT JOIN sys.identity_columns ic ON ic.object_id=c.object_id AND ic.column_id=c.column_id
           WHERE t.is_ms_shipped=0 ORDER BY schema_name,table_name,ordinal FOR JSON PATH,INCLUDE_NULL_VALUES)) AS [columns],
          JSON_QUERY((SELECT SCHEMA_NAME(t.schema_id) AS schema_name,t.name AS table_name,k.name AS key_name,k.type_desc,i.name AS index_name
           FROM sys.tables t JOIN sys.key_constraints k ON k.parent_object_id=t.object_id
           JOIN sys.indexes i ON i.object_id=k.parent_object_id AND i.index_id=k.unique_index_id
           WHERE t.is_ms_shipped=0 ORDER BY schema_name,table_name,key_name FOR JSON PATH,INCLUDE_NULL_VALUES)) AS [keys],
          JSON_QUERY((SELECT SCHEMA_NAME(t.schema_id) AS schema_name,t.name AS table_name,f.name AS constraint_name,
            fc.constraint_column_id AS ordinal,COL_NAME(fc.parent_object_id,fc.parent_column_id) AS column_name,
            OBJECT_SCHEMA_NAME(f.referenced_object_id) AS ref_schema,OBJECT_NAME(f.referenced_object_id) AS ref_table,
            COL_NAME(fc.referenced_object_id,fc.referenced_column_id) AS ref_column,
            f.delete_referential_action_desc,f.update_referential_action_desc,f.is_disabled,f.is_not_trusted,f.is_not_for_replication
           FROM sys.tables t JOIN sys.foreign_keys f ON f.parent_object_id=t.object_id
           JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=f.object_id
           WHERE t.is_ms_shipped=0 ORDER BY schema_name,table_name,constraint_name,ordinal FOR JSON PATH,INCLUDE_NULL_VALUES)) AS [foreign_keys],
          JSON_QUERY((SELECT SCHEMA_NAME(t.schema_id) AS schema_name,t.name AS table_name,k.name AS constraint_name,
            COL_NAME(t.object_id,k.parent_column_id) AS column_name,k.definition,k.is_disabled,k.is_not_trusted,k.is_not_for_replication
           FROM sys.tables t JOIN sys.check_constraints k ON k.parent_object_id=t.object_id
           WHERE t.is_ms_shipped=0 ORDER BY schema_name,table_name,constraint_name FOR JSON PATH,INCLUDE_NULL_VALUES)) AS [checks],
          JSON_QUERY((SELECT SCHEMA_NAME(t.schema_id) AS schema_name,t.name AS table_name,i.name AS index_name,i.type_desc,
            i.is_primary_key,i.is_unique,i.is_unique_constraint,i.is_disabled,i.ignore_dup_key,i.has_filter,i.filter_definition
           FROM sys.tables t JOIN sys.indexes i ON i.object_id=t.object_id
           WHERE t.is_ms_shipped=0 AND i.index_id>0 AND i.is_hypothetical=0
           ORDER BY schema_name,table_name,index_name FOR JSON PATH,INCLUDE_NULL_VALUES)) AS [indexes],
          JSON_QUERY((SELECT SCHEMA_NAME(t.schema_id) AS schema_name,t.name AS table_name,i.name AS index_name,c.name AS column_name,
            ic.index_column_id AS ordinal,ic.key_ordinal,ic.is_descending_key,ic.is_included_column,ic.partition_ordinal
           FROM sys.tables t JOIN sys.indexes i ON i.object_id=t.object_id
           JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
           LEFT JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
           WHERE t.is_ms_shipped=0 AND i.index_id>0 AND i.is_hypothetical=0
           ORDER BY schema_name,table_name,index_name,ordinal FOR JSON PATH,INCLUDE_NULL_VALUES)) AS [index_columns],
          JSON_QUERY((SELECT MigrationId,ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId
           FOR JSON PATH, INCLUDE_NULL_VALUES)) AS [migration_history]
         FOR JSON PATH,WITHOUT_ARRAY_WRAPPER,INCLUDE_NULL_VALUES) AS JsonData;
        """;
}
