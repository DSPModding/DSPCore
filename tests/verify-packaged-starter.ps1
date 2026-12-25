# Compile actual ZIP contents without inheriting repository build properties.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$paths = ([xml](Get-Content -Raw -Encoding UTF8 (Join-Path $root 'DefaultPath.props'))).Project.PropertyGroup
$version = (Get-Content -Raw -Encoding UTF8 (Join-Path $root 'manifest.json') | ConvertFrom-Json).version_number
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead("$root/artifacts/thunderstore/DSPModding-DSPCore-$version.zip")
$temp = [IO.Path]::Combine($root, '.codex', 'tmp', [Guid]::NewGuid().ToString('N'))
try {
    [void][IO.Directory]::CreateDirectory("$temp/Starter")
    foreach ($name in 'DSPCore.dll','DSPCore.xml') {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry("plugins/DSPCore/$name"), "$temp/$name")
    }
    $templates = 'plugins/DSPCore/Developer/Templates'
    foreach ($name in 'Starter.csproj','Plugin.cs') {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry("$templates/Starter/$name"), "$temp/Starter/$name")
    }
    [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry("$templates/Vanilla/en-US/Vanilla.cs"), "$temp/Starter/Vanilla.cs")
    & dotnet build "$temp/Starter/Starter.csproj" -c Release -p:ImportDirectoryBuildProps=false -p:ImportDirectoryBuildTargets=false "-p:ProfileDir=$($paths.ProfileDir)" "-p:DSPGameDir=$($paths.DSPGameDir)" "-p:DSPCoreDir=$temp"
    if ($LASTEXITCODE) { throw 'Packaged starter failed to build' }
    $dlls = @(Get-ChildItem -Path "$temp/Starter/bin/Release" -Filter '*.dll' -File -Recurse)
    if ($dlls.Count -ne 1 -or $dlls[0].FullName -ne (Join-Path $temp 'Starter\bin\Release\Starter.dll')) {
        throw "Expected only bin/Release/Starter.dll, found $($dlls.FullName -join ', ')"
    }
    [void][IO.Directory]::CreateDirectory("$temp/Resource/Locale")
    foreach ($name in 'Resource.csproj','Locale/zh-CN.json','Locale/en-US.json') {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry("$templates/Resource/$name"), "$temp/Resource/$name")
    }
    & dotnet build "$temp/Resource/Resource.csproj" -c Release -p:ImportDirectoryBuildProps=false -p:ImportDirectoryBuildTargets=false
    if ($LASTEXITCODE) { throw 'Packaged resource project failed to build' }
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$temp/Resource/bin/Release/Starter.Resource.dll"))
    foreach ($lang in 'zh-CN','en-US') {
        if ($assembly.GetManifestResourceNames() -cnotcontains "Starter.Locale.$lang.json") { throw "Missing embedded $lang table" }
    }
    Write-Output "[PASS] Packaged resource assembly with both locales"
    Write-Output "[PASS] DSPCore $version packaged starter with vanilla IDs"
} finally {
    $zip.Dispose()
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
}
