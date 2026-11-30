[xml]$model = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Trade.edmx'))
foreach ($pair in @(@('ConceptualModels','csdl'), @('StorageModels','ssdl'), @('Mappings','msl'))) {
    $element = $model.SelectSingleNode("//*[local-name()='Runtime']/*[local-name()='$($pair[0])']/*")
    if ($null -eq $element) { throw "Missing EDMX section $($pair[0])." }
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot ("Trade." + $pair[1])), $element.OuterXml + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
}
