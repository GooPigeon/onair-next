param([switch]$SelfContained, [switch]$UiTests, [switch]$LiveTests)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
Push-Location $repoRoot
try {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    New-Item -ItemType Directory -Force artifacts | Out-Null
    dotnet build OnAirNext.sln -c Release -m:1 -p:UseSharedCompilation=false
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    $testArgs = @('tests/OnAirNext.Tests/bin/Release/net10.0/OnAirNext.Tests.dll')
    if ($LiveTests) { $testArgs += '--live' }
    & dotnet @testArgs | Tee-Object artifacts/core-tests.txt
    if ($LASTEXITCODE -ne 0) { throw 'Core tests failed.' }
    if ($UiTests) {
        $uiPath = Join-Path $repoRoot 'artifacts/ui'
        $process = Start-Process -FilePath 'src/OnAirNext.App/bin/Release/net10.0-windows/OnAirNext.exe' -ArgumentList @('--smoke-test', ('"' + $uiPath + '"')) -PassThru -Wait -WindowStyle Hidden
        if ($process.ExitCode -ne 0) { throw 'UI tests failed; see smoke-results/failure.txt.' }
        Get-Content (Join-Path $uiPath 'ui-smoke.txt')
    }
    $publishArgs = @('publish', 'src/OnAirNext.App', '-c', 'Release', '-r', 'win-x64', '-m:1', '-p:UseSharedCompilation=false', '-p:DebugType=None', '-o', 'artifacts/win-x64')
    if ($SelfContained) { $publishArgs += @('--self-contained', 'true', '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true') }
    else { $publishArgs += @('--self-contained', 'false') }
    & dotnet @publishArgs
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    Copy-Item LICENSE,README.md,THIRD-PARTY-NOTICES.md artifacts/win-x64
    if ($SelfContained) {
        # Keep the original notices from the exact runtime packs resolved by restore.
        $assets = Get-Content 'src/OnAirNext.App/obj/project.assets.json' -Raw | ConvertFrom-Json -AsHashtable
        $copied = 0
        $runtimePacks = @($assets.project.frameworks.Values | ForEach-Object { $_.downloadDependencies })
        foreach ($package in $runtimePacks) {
            if ($package.name -notmatch '^Microsoft\.(NETCore|WindowsDesktop)\.App\.Runtime\.win-x64$') { continue }
            $runtimeVersion = ($package.version -split ',')[0].TrimStart('[').Trim()
            $relativePath = $package.name.ToLowerInvariant() + '/' + $runtimeVersion
            foreach ($packageRoot in $assets.packageFolders.Keys) {
                $packagePath = Join-Path $packageRoot $relativePath
                if (-not (Test-Path -LiteralPath $packagePath)) { continue }
                $noticeFolder = Join-Path 'artifacts/win-x64/licenses' ($package.name + '_' + $runtimeVersion)
                New-Item -ItemType Directory -Force $noticeFolder | Out-Null
                foreach ($noticeFile in (Get-ChildItem -LiteralPath $packagePath -File | Where-Object Name -Match '^(LICENSE|THIRD.PARTY)')) { Copy-Item -LiteralPath $noticeFile.FullName -Destination $noticeFolder; $copied++ }
            }
        }
        if ($copied -lt 3) { throw 'Runtime redistribution notices are incomplete.' }
    }
    $flavor = if ($SelfContained) { 'standalone' } else { 'framework-dependent' }
    $archive = "artifacts/OnAirNext-0.3.0-win-x64-$flavor.zip"
    Compress-Archive -Path artifacts/win-x64/* -DestinationPath $archive -Force
    $hash = (Get-FileHash $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $(Split-Path $archive -Leaf)" | Set-Content "$archive.sha256" -Encoding ascii
    Write-Host "Build ready: $archive"
} finally { Pop-Location }
