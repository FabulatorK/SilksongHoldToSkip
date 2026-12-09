# Makes the Thunderstore package of the version in thunderstore\manifest.json: releases\<name>-<version>.zip.
# The package takes manifest.json and icon.png from thunderstore\, and README.md, CHANGELOG.md and LICENSE from the root.
# The DLL goes in plugins\, as in the Stitchwork package.
# Run it with Windows PowerShell 5.1 or later. The current folder does not matter.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$packageFiles = Join-Path $root 'thunderstore'
$project = Join-Path $root 'SilksongHoldToSkip.csproj'
$manifest = Get-Content (Join-Path $packageFiles 'manifest.json') -Raw | ConvertFrom-Json
$version = $manifest.version_number

# The three places of the version must agree: a mod manager reads the manifest, BepInEx reads the plugin.
[xml]$xml = Get-Content $project
$projectVersion = ($xml.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
$codeVersion = (Select-String -Path (Join-Path $root 'Plugin.cs') -Pattern 'Version = "([^"]+)"').Matches[0].Groups[1].Value
if ($version -ne $projectVersion -or $version -ne $codeVersion) {
    throw "The versions differ: manifest.json $version, project file $projectVersion, Plugin.cs $codeVersion."
}

# Thunderstore refuses a longer description and an icon of another size.
if ($manifest.description.Length -gt 250) {
    throw "The description has $($manifest.description.Length) characters. The limit is 250."
}
$icon = [IO.File]::ReadAllBytes((Join-Path $packageFiles 'icon.png'))
$width = [BitConverter]::ToInt32($icon[19..16], 0)
$height = [BitConverter]::ToInt32($icon[23..20], 0)
if ($width -ne 256 -or $height -ne 256) {
    throw "icon.png is $width x $height. Thunderstore needs 256 x 256."
}

# No copy to a profile: the package build must not change an install.
& dotnet build $project -c Release -nologo -v:m -p:DeployProfile=none
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }

$name = "$($manifest.name)-$version"
$stage = Join-Path $root "releases\$name"
$zip = Join-Path $root "releases\$name.zip"
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
if (Test-Path $zip) { Remove-Item -Force $zip }
New-Item -ItemType Directory -Force $stage | Out-Null

foreach ($file in 'manifest.json', 'icon.png') {
    Copy-Item (Join-Path $packageFiles $file) $stage
}
foreach ($file in 'README.md', 'CHANGELOG.md', 'LICENSE') {
    Copy-Item (Join-Path $root $file) $stage
}
$plugins = New-Item -ItemType Directory -Force (Join-Path $stage 'plugins')
Copy-Item (Join-Path $root 'bin\Release\netstandard2.1\SilksongHoldToSkip.dll') $plugins

# Thunderstore reads manifest.json, icon.png and README.md at the root of the archive, and shows CHANGELOG.md
# on the package page only under that name. Thunderstore takes a .zip only: keep -tzip.
# Use 7-Zip, not Compress-Archive: Windows PowerShell 5.1 writes plugins\ with a backslash, which is not a folder
# in a zip file.
& 'C:\Program Files\7-Zip\7z.exe' a -tzip $zip (Join-Path $stage '*') | Out-Null
if ($LASTEXITCODE -ne 0) { throw '7-Zip failed.' }

$hash = (Get-FileHash (Join-Path $plugins 'SilksongHoldToSkip.dll')).Hash
Write-Host "Package: $zip"
Write-Host "DLL SHA-256: $hash"
