param([switch]$Live, [string]$BannerPath)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$localSdk = Join-Path $env:LOCALAPPDATA 'CozyCraftBuild\dotnet'
if (Test-Path -LiteralPath "$localSdk\dotnet.exe") {
    $env:DOTNET_ROOT = $localSdk
    $env:PATH = "$localSdk;$env:PATH"
}
function Invoke-CozyDotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet exited with $LASTEXITCODE" }
}
function Initialize-CozyDependencies {
    # These are build dependencies specified on the authors' CurseForge file pages.
    # Build inputs for private testing only. No API credentials are used here.
    $deps = Join-Path $env:LOCALAPPDATA 'CozyCraftBuild\dependencies'
    $env:CozyDependencies = $deps
    New-Item -ItemType Directory -Force -Path $deps | Out-Null
    $catalog = Get-Content -LiteralPath 'catalog\manifest.json' -Raw | ConvertFrom-Json
    $items = @($catalog.components | Where-Object policy -eq 'bundled')
    if ($items.Count -ne 3) { throw 'Expected three reviewed dependencies.' }
    foreach ($item in $items) {
        if ($item.coordinate -notin @('curse.maven:weather-glass-1757481:9613436',
                                     'curse.maven:cinematic-interactions-1743441:9220070',
                                     'curse.maven:hold-my-items-iris-crash-fix-1869941:10247669')) {
            throw 'Unreviewed build dependency.'
        }
        $group,$artifact,$version = $item.coordinate.Split(':')
        $name = "$artifact-$version.jar"
        $target = Join-Path $deps $name
        if (-not (Test-Path -LiteralPath $target)) {
            $url = "https://cursemaven.com/curse/maven/$artifact/$version/$name"
            $temp = "$target.$([guid]::NewGuid().ToString('N')).tmp"
            try {
                & curl.exe --fail --silent --show-error --proto '=https' --max-time 60 --max-filesize $item.size --user-agent 'CozyCraftBuild/0.3.0' --output $temp $url
                if ($LASTEXITCODE -ne 0 -or (Get-Item -LiteralPath $temp).Length -ne $item.size -or
                    (Get-FileHash -LiteralPath $temp -Algorithm SHA512).Hash -ne $item.sha512) {
                    throw "Build dependency verification failed for $name"
                }
                Move-Item -LiteralPath $temp -Destination $target
            } finally {
                if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
            }
        }
        if ((Get-Item -LiteralPath $target).Length -ne $item.size -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA512).Hash -ne $item.sha512) {
            throw "Incorrect build input at $target. Restore the exact file from $($item.url)."
        }
        Write-Output "Verified build dependency $name"
    }
}
Initialize-CozyDependencies
$outputDirectory = 'artifacts'
& "$PSScriptRoot\tools\Build-CampfireIcon.ps1"
$banner = Join-Path $PSScriptRoot 'src\CozyCraft.Setup\reim1_oldGrowth.jpg'
if (-not $BannerPath -and -not (Test-Path -LiteralPath $banner)) {
    $BannerPath = Join-Path ([Environment]::GetFolderPath('Desktop')) 'reim1_oldGrowth.jpg'
}
if ($BannerPath) {
    if (-not (Test-Path -LiteralPath $BannerPath -PathType Leaf)) { throw 'Supply a private JPEG using -BannerPath.' }
    if ((Resolve-Path -LiteralPath $BannerPath).Path -ne $banner) { Copy-Item -LiteralPath $BannerPath -Destination $banner }
}
Invoke-CozyDotnet build CozyCraftInstaller.slnx -c Release
Invoke-CozyDotnet run -c Release --no-build --project tests/CozyCraft.Tests
Invoke-CozyDotnet publish src/CozyCraft.Setup -r win-x64 --self-contained true -c Release -o $outputDirectory
$exe = Join-Path (Join-Path $PSScriptRoot $outputDirectory) 'CozyCraftSetup.exe'
$test = '--verify-bundle'
$result = Start-Process -FilePath $exe -ArgumentList $test -WindowStyle Hidden -Wait -PassThru
if ($result.ExitCode -ne 0) { throw "Published executable failed $test. Run the tests with --live for details." }
Write-Output "PASS published CozyCraftSetup.exe $test"
if ($Live) {
    $result = Start-Process -FilePath $exe -ArgumentList '--test-install-with-betas' -WindowStyle Hidden -Wait -PassThru
    if ($result.ExitCode -ne 0) { throw 'Published executable failed live verification. Use the test project with --live for details.' }
    Write-Output 'PASS published CozyCraftSetup.exe isolated live installation'
}
$sha = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant()
"$sha  CozyCraftSetup.exe" | Set-Content -LiteralPath "$exe.sha256" -Encoding ASCII
Write-Output "SHA-256 $sha"
