param([string]$Server = '(localdb)\UP0201')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$env:SQLCMDPASSWORD = $null
foreach ($variant in 'bikes','toys','materials') {
    $database = "UP0201_$variant"
    $recovered = $database + '_recovery_' + [guid]::NewGuid().ToString('N').Substring(0,8)
    $folder = Join-Path $root "$variant/docs"
    $backup = (Join-Path $folder 'user.bak').Replace("'","''")
    $log = Join-Path $folder 'РКБД Новиков.txt'
    $temp = Join-Path ([IO.Path]::GetTempPath()) ($recovered + '.sql')
    $sql = @"
SET NOCOUNT ON;
SELECT CAST(SERVERPROPERTY('ProductVersion') AS varchar(30)) AS SQL_Server_version;
BACKUP DATABASE [$database] TO DISK = N'$backup' WITH INIT, COPY_ONLY, CHECKSUM;
RESTORE VERIFYONLY FROM DISK = N'$backup' WITH CHECKSUM;
DECLARE @data nvarchar(500), @log nvarchar(500);
SELECT @data=name FROM sys.master_files WHERE database_id=DB_ID('$database') AND type=0;
SELECT @log=name FROM sys.master_files WHERE database_id=DB_ID('$database') AND type=1;
DECLARE @dir nvarchar(1000)=CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(1000));
DECLARE @ldir nvarchar(1000)=CAST(SERVERPROPERTY('InstanceDefaultLogPath') AS nvarchar(1000));
SET @dir += N'$recovered.mdf';
SET @ldir += N'$recovered.ldf';
RESTORE DATABASE [$recovered] FROM DISK=N'$backup' WITH CHECKSUM, MOVE @data TO @dir, MOVE @log TO @ldir;
GO
DBCC CHECKDB ([$recovered]) WITH NO_INFOMSGS;
GO
USE [$recovered];
GO
IF (SELECT COUNT(*) FROM sys.foreign_keys WHERE is_disabled=0 AND is_not_trusted=0) <> 10
    THROW 50011, 'Unexpected foreign key count.', 1;
SELECT DB_NAME() AS Restored_database, COUNT(*) AS Trusted_foreign_keys FROM sys.foreign_keys;
SELECT (SELECT COUNT(*) FROM dbo.Products) AS Products, (SELECT COUNT(*) FROM dbo.Users) AS Users,
 (SELECT COUNT(*) FROM dbo.Orders) AS Orders, (SELECT COUNT(*) FROM dbo.OrderItems) AS OrderItems,
 (SELECT COUNT(*) FROM dbo.PickupPoints) AS PickupPoints;
"@
    foreach ($table in 'Roles','Users','Categories','Manufacturers','Suppliers','Units','Products','PickupPoints','OrderStatuses','Orders','OrderItems') {
        $sql += @"

IF EXISTS(SELECT * FROM dbo.[$table] EXCEPT SELECT * FROM [$database].dbo.[$table])
 OR EXISTS(SELECT * FROM [$database].dbo.[$table] EXCEPT SELECT * FROM dbo.[$table])
 THROW 50012, 'Data differs in $table.', 1;
"@
    }
    $sql += @"

PRINT 'PASS: DBCC CHECKDB and bidirectional EXCEPT for all 11 restored tables.';
USE master;
DROP DATABASE [$recovered];
"@
    try {
        [IO.File]::WriteAllText($temp,$sql,[Text.UTF8Encoding]::new($true))
        & sqlcmd -S $Server -E -b -f 65001 -W -i $temp -o $log
        if ($LASTEXITCODE) { Get-Content $log; throw "Backup or restore failed for $database." }
    } finally {
        Remove-Item -LiteralPath $temp
    }
}
