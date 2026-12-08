:ON ERROR EXIT
-- Chi chay qua Invoke-DemoDatabase.ps1. Thu muc backup da duoc operator duyet.
IF N'$(ApprovedDemoTarget)' COLLATE Latin1_General_100_BIN2 <> N'GameDistributionPlatform_Demo'
    THROW 50150, N'Backup requires explicit confirmation of the Demo target.', 1;
GO

:r verify-demo-schema.sql
GO

DECLARE @directory nvarchar(260) = N'$(DemoBackupDirectory)';
IF LEN(@directory) < 4 OR SUBSTRING(@directory,2,2) <> N':\'
    THROW 50151, N'Provide an approved absolute local backup directory.', 1;

DECLARE @now datetime2(0) = SYSUTCDATETIME();
DECLARE @file nvarchar(4000) = @directory + N'\GameDistributionPlatform_Demo_' +
    CONVERT(char(8),@now,112) + N'T' + REPLACE(CONVERT(char(8),@now,108),':','') +
    N'Z_' + CONVERT(nvarchar(36),NEWID()) + N'.bak';

IF NOT EXISTS (SELECT 1 FROM sys.dm_os_file_exists(@file)
               WHERE file_exists = 0 AND file_is_a_directory = 0 AND parent_directory_exists = 1)
    THROW 50152, N'Backup destination already exists or cannot be verified by SQL Server.', 1;

BACKUP DATABASE [GameDistributionPlatform_Demo] TO DISK = @file
    WITH COPY_ONLY, CHECKSUM, NOINIT, NOFORMAT;
RESTORE HEADERONLY FROM DISK = @file;
RESTORE VERIFYONLY FROM DISK = @file WITH CHECKSUM;

SELECT @file AS BackupFileOnSqlServer, @now AS BackupStartedUtc, SYSUTCDATETIME() AS VerifiedUtc;
