:ON ERROR EXIT
-- Chi chay qua Invoke-DemoDatabase.ps1 sau khi Phase 11.4.2 duoc phe duyet.
SET NOCOUNT ON;
SET IMPLICIT_TRANSACTIONS OFF;

IF N'$(ApprovedDemoTarget)' COLLATE Latin1_General_100_BIN2 <> N'GameDistributionPlatform_Demo'
   OR DB_NAME() COLLATE Latin1_General_100_BIN2 <> N'master'
   OR ISNULL(CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')), N'') COLLATE Latin1_General_100_CI_AS <> N'LAPTOP-UI1V2NBG'
   OR ISNULL(CONVERT(nvarchar(40),CONNECTIONPROPERTY('net_transport')), N'') <> N'Shared memory'
   OR ISNULL(CONVERT(nvarchar(40),CONNECTIONPROPERTY('auth_scheme')), N'') NOT IN (N'NTLM', N'KERBEROS')
   OR @@TRANCOUNT <> 0
    THROW 50140, N'Demo database creation refused: check approval, SQL Server and connection.', 1;

IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = N'GameDistributionPlatformDb' AND state = 0)
   OR NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = N'GameDistributionPlatform_Test' AND state = 0)
    THROW 50141, N'Development/Testing baseline was not recognized. Review the instance before continuing.', 1;

IF DB_ID(N'GameDistributionPlatform_Demo') IS NOT NULL
    THROW 50142, N'Demo already exists. Inspect the existing database before continuing.', 1;

IF ISNULL(HAS_PERMS_BY_NAME(N'model',N'DATABASE',N'VIEW DEFINITION'),0) <> 1
   OR EXISTS (SELECT 1 FROM model.sys.objects WHERE is_ms_shipped = 0)
    THROW 50143, N'Cannot certify that model contains no user objects. Review the database template.', 1;
GO

-- SQL Server creates the files in the instance's already configured locations.
CREATE DATABASE [GameDistributionPlatform_Demo] COLLATE SQL_Latin1_General_CP1_CI_AS;
GO

ALTER DATABASE [GameDistributionPlatform_Demo] SET COMPATIBILITY_LEVEL = 160;
ALTER DATABASE [GameDistributionPlatform_Demo] SET RECOVERY SIMPLE;
ALTER DATABASE [GameDistributionPlatform_Demo] SET AUTO_CLOSE OFF;
ALTER DATABASE [GameDistributionPlatform_Demo] SET READ_COMMITTED_SNAPSHOT OFF;

IF NOT EXISTS (
    SELECT 1 FROM sys.databases
    WHERE name COLLATE Latin1_General_100_BIN2 = N'GameDistributionPlatform_Demo'
      AND state = 0 AND recovery_model_desc = N'SIMPLE' AND compatibility_level = 160
      AND collation_name = N'SQL_Latin1_General_CP1_CI_AS'
      AND is_read_committed_snapshot_on = 0 AND is_auto_close_on = 0
)
    THROW 50144, N'Demo was not verified. Inspect the database, and do not recreate it blindly.', 1;

SELECT name, state_desc, compatibility_level, recovery_model_desc, collation_name, is_read_committed_snapshot_on
FROM sys.databases
WHERE name COLLATE Latin1_General_100_BIN2 = N'GameDistributionPlatform_Demo';
