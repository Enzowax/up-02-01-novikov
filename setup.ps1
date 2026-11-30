param(
    [ValidateSet('bikes','toys','materials','all')]
    [string]$Variant = 'all',
    [string]$Server = '(localdb)\UP0201',
    [string]$DatabaseSuffix = ''
)
$ErrorActionPreference = 'Stop'
if ($DatabaseSuffix -notmatch '^[A-Za-z0-9_]{0,32}$') { throw 'Use letters, digits and underscores for DatabaseSuffix.' }
if ($Server -eq '(localdb)\UP0201') {
    if (-not ((& sqllocaldb info) -contains 'UP0201')) { & sqllocaldb create UP0201 }
    & sqllocaldb start UP0201
    if ($LASTEXITCODE) { throw 'Could not start LocalDB UP0201.' }
}
$variants = if ($Variant -eq 'all') { 'bikes','toys','materials' } else { $Variant }
foreach ($key in $variants) {
    $database = 'UP0201_' + $key + $DatabaseSuffix
    $create = "IF DB_ID(N'$database') IS NULL CREATE DATABASE [$database];"
    & sqlcmd -S $Server -E -b -Q $create
    if ($LASTEXITCODE) { throw "Could not create $database." }
    $schema = Join-Path $PSScriptRoot 'db/schema.sql'
    $seed = Join-Path $PSScriptRoot "$key/db/seed.sql"
    $inputFile = Join-Path ([IO.Path]::GetTempPath()) ("up0201-" + [guid]::NewGuid() + ".sql")
    try {
        $content = "IF OBJECT_ID(N'dbo.Products') IS NOT NULL THROW 50003, 'Database is already initialized.', 1;\nBEGIN TRANSACTION;\n"
        $content = $content.Replace('\n', [Environment]::NewLine)
        $content += [IO.File]::ReadAllText($schema) + [IO.File]::ReadAllText($seed) + "COMMIT;" + [Environment]::NewLine
        [IO.File]::WriteAllText($inputFile,$content,[Text.UTF8Encoding]::new($true))
        & sqlcmd -S $Server -E -b -f 65001 -d $database -i $inputFile
        if ($LASTEXITCODE) { throw "Could not initialize $database." }
    } finally {
        Remove-Item -LiteralPath $inputFile
    }
}
