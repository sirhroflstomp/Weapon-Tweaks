# Builds both halves, installs them and makes a release zip in .\dist
param([string]$SptRoot = (Resolve-Path "$PSScriptRoot\..\..").Path)
$ErrorActionPreference = "Stop"
$name = "sirhroflstomp-WeaponTweaks"
$version = ([xml](Get-Content "$PSScriptRoot\Client\Client.csproj")).Project.PropertyGroup.Version
if (-not (Test-Path "$SptRoot\SPT_Runtime\user\mods")) { throw "SPT not found at $SptRoot" }
if (Get-Process EscapeFromTarkov, SPT.Server -ErrorAction SilentlyContinue) { throw "Close the game and the server first" }

dotnet build "$PSScriptRoot\Server\Server.csproj" -c Release
if ($LASTEXITCODE -ne 0) { throw "Server build failed" }
dotnet build "$PSScriptRoot\Client\Client.csproj" -c Release "-p:TarkovDir=$SptRoot\\"
if ($LASTEXITCODE -ne 0) { throw "Client build failed" }

$stage = "$PSScriptRoot\dist\stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$server = "$stage\SPT_Runtime\user\mods\$name"
$client = "$stage\BepInEx\plugins\$name"
New-Item -ItemType Directory -Force $server, $client | Out-Null
Copy-Item "$PSScriptRoot\Server\bin\Release\net10.0\$name.dll", "$PSScriptRoot\Server\config.json" $server
Copy-Item "$PSScriptRoot\Client\bin\Release\$name.dll" $client
Copy-Item "$PSScriptRoot\LICENSE" $server

# Compress-Archive writes backslashes into the zip, which not every program can extract
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zip = "$PSScriptRoot\dist\WeaponTweaks-$version.zip"
if (Test-Path $zip) { Remove-Item $zip }
$archive = [IO.Compression.ZipFile]::Open($zip, "Create")
foreach ($file in Get-ChildItem $stage -Recurse -File) {
    $entry = $file.FullName.Substring($stage.Length + 1).Replace("\", "/")
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entry) | Out-Null
}
$archive.Dispose()

# Keep an existing config.json so your choices survive a rebuild
$installed = "$SptRoot\SPT_Runtime\user\mods\$name"

# Keep the DLLs being replaced, outside the plugins folder
$backup = "$PSScriptRoot\backup\$(Get-Date -Format yyyyMMdd-HHmmss)"
foreach ($old in @{ server = "$installed\$name.dll"; client = "$SptRoot\BepInEx\plugins\$name\$name.dll" }.GetEnumerator()) {
    if (Test-Path $old.Value) {
        New-Item -ItemType Directory -Force "$backup\$($old.Key)" | Out-Null
        Copy-Item $old.Value "$backup\$($old.Key)"
    }
}

New-Item -ItemType Directory -Force $installed, "$SptRoot\BepInEx\plugins\$name" | Out-Null
Copy-Item "$server\$name.dll" $installed -Force
if (-not (Test-Path "$installed\config.json")) { Copy-Item "$server\config.json" $installed }
Copy-Item "$client\$name.dll" "$SptRoot\BepInEx\plugins\$name" -Force
Write-Host "Installed. Release zip: dist\WeaponTweaks-$version.zip"
