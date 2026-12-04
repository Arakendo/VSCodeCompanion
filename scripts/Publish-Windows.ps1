param([string]$Version = '0.7.12', [switch]$PackageExisting)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+(-[a-zA-Z0-9.-]+)?$') { throw 'Invalid release version.' }
$repo = Split-Path $PSScriptRoot -Parent
$name = "VSCodeCompanion-$Version-win-x64"
$output = Join-Path $repo "artifacts/$name"
$archive = "$output.zip"
if (Test-Path -LiteralPath $archive) { throw "Archive already exists: $archive" }
Push-Location $repo
try {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_CLI_HOME = Join-Path $repo '.local/dotnet'
    if (!$PackageExisting) {
        if (Test-Path -LiteralPath $output) { throw "Publish folder already exists: $output" }
        dotnet restore VSCodeCompanion.slnx --locked-mode --configfile NuGet.Config --packages .local/packages
        if ($LASTEXITCODE) { throw 'Restore failed.' }
        dotnet build VSCodeCompanion.slnx -c Release --no-restore
        if ($LASTEXITCODE) { throw 'Build failed.' }
        dotnet test VSCodeCompanion.slnx -c Release --no-build --no-restore
        if ($LASTEXITCODE) { throw 'Tests failed.' }
        dotnet publish src/VSCodeCompanion.App -p:PublishProfile=WindowsX64 "-p:Version=$Version" --no-restore -o $output
        if ($LASTEXITCODE) { throw 'Publish failed.' }
    }
    if (!(Test-Path -LiteralPath (Join-Path $output 'coreclr.dll'))) { throw 'Self-contained runtime is missing.' }
    Copy-Item -LiteralPath README.md, DESIGN.md, RELEASE-NOTES.md -Destination $output
    $notices = Join-Path $output 'licenses'
    New-Item -ItemType Directory -Path $notices -Force | Out-Null
    Copy-Item -LiteralPath 'src/VSCodeCompanion.App/Assets/lucide/LICENSE' -Destination (Join-Path $notices 'Lucide-ISC.txt')
    foreach ($asset in @('index.html', 'viewer.js', 'viewer.css', 'Monaco-LICENSE.txt', 'Monaco-ThirdPartyNotices.txt')) {
        if (!(Test-Path -LiteralPath (Join-Path $output "WebAssets/$asset"))) { throw "Missing Monaco asset: $asset" }
    }
    Copy-Item -LiteralPath (Join-Path $output 'WebAssets/Monaco-LICENSE.txt'), (Join-Path $output 'WebAssets/Monaco-ThirdPartyNotices.txt') -Destination $notices
    $assets = Get-Content src/VSCodeCompanion.App/obj/project.assets.json -Raw | ConvertFrom-Json
    $packageRoot = $assets.packageFolders.PSObject.Properties.Name | Select-Object -First 1
    $packages = @($assets.libraries.PSObject.Properties | Where-Object { $_.Value.type -eq 'package' } | ForEach-Object { $_.Value.path })
    $runtime = Get-Content (Join-Path $output 'VSCodeCompanion.App.runtimeconfig.json') -Raw | ConvertFrom-Json
    foreach ($framework in $runtime.runtimeOptions.includedFrameworks) {
        $packages += "$($framework.name.ToLowerInvariant()).runtime.win-x64/$($framework.version)"
    }
    $inventory = @('# Third-party dependencies', '', 'Generated from restored NuGet metadata. Includes build-time and cross-platform packages; not every listed package is shipped as a runtime binary.', '', '| Package | License | Copyright / authors |', '|---|---|---|')
    $monacoVersion = (Get-Content (Join-Path $output 'WebAssets/version.txt') -Raw).Trim()
    $inventory += "| monaco-editor/$monacoVersion | MIT; bundled third-party notices in licenses | Microsoft Corporation |"
    foreach ($package in ($packages | Sort-Object -Unique)) {
        $folder = Join-Path $packageRoot $package
        $spec = Get-ChildItem -LiteralPath $folder -Filter '*.nuspec' | Select-Object -First 1
        if (!$spec) { throw "Missing package metadata: $package" }
        [xml]$xml = Get-Content -LiteralPath $spec.FullName
        $metadata = $xml.package.metadata
        $credit = "$($metadata.copyright) $($metadata.authors)".Replace('|', '\|')
        $inventory += "| $package | $($metadata.license.InnerText) | $credit |"
        $destination = Join-Path $notices ($package.Replace('/', '-'))
        New-Item -ItemType Directory -Path $destination -Force | Out-Null
        Copy-Item -LiteralPath $spec.FullName -Destination $destination
        foreach ($file in (Get-ChildItem -LiteralPath $folder -File -Recurse | Where-Object { $_.Name -match '(?i)license|notice|copying' })) {
            $relative = $file.FullName.Substring($folder.Length).TrimStart('\', '/').Replace('\', '_').Replace('/', '_')
            Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $destination $relative)
        }
    }
    $inventory | Set-Content -LiteralPath (Join-Path $output 'THIRD-PARTY.md') -Encoding utf8
    Copy-Item -LiteralPath 'scripts/MIT.txt' -Destination (Join-Path $notices 'MIT.txt')
    Copy-Item -LiteralPath 'scripts/Apache-2.0.txt' -Destination (Join-Path $notices 'Apache-2.0.txt')
    Compress-Archive -LiteralPath $output -DestinationPath $archive -CompressionLevel Optimal
    $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $name.zip" | Set-Content -LiteralPath "$archive.sha256" -Encoding ascii
    Write-Output "Created $archive"
    Write-Output "SHA256 $hash"
}
finally { Pop-Location }
