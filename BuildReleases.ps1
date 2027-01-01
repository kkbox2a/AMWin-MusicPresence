# PowerShell 7 on Windows. The signing key is never part of the checkout.
param([string]$Dotnet = 'dotnet', [switch]$Sign, [switch]$Bridge, [string]$KeyTool)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'AMWin-RichPresence'
$version = ([xml](Get-Content "$project/AMWin-RichPresence.csproj" -Raw)).Project.PropertyGroup.Version | ForEach-Object { if ($_ -is [string] -and !$Bridge) { $_ } elseif ($Bridge -and $_ -is [xml.xmlelement]) { $_.InnerText } }
if (@($version).Count -ne 1 -or $version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid project version' }
$out = Join-Path $PSScriptRoot "artifacts/v$version"
if (Test-Path "$out/AMWin-MusicPresence.exe.sig") { throw 'Use a fresh output directory; refusing to replace signed artifacts' }
# Gate desktop releases on real child-process recovery using isolated, disposable fixtures.
if (!$Bridge) { & "$PSScriptRoot/tests/UpdateRecovery/Run.ps1" -Dotnet $Dotnet }
& $Dotnet publish $project "-p:OtaBridge=$($Bridge.IsPresent)" -c Release -r win-x64 --self-contained true -o $out -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None
if ($LASTEXITCODE) { throw 'Publish failed' }
$file = Join-Path $out 'AMWin-MusicPresence.exe'
function Assert-Checks([string[]]$Options, [int]$Expected=0) {
    $test = Start-Process -WindowStyle Hidden -FilePath $file -ArgumentList $Options -PassThru -Wait
    if ($test.ExitCode -ne $Expected) { throw "Failed $Options with $($test.ExitCode)" }
}
Assert-Checks @('--test')
Assert-Checks @('--ui-test')
Assert-Checks @('--shutdown-test')
if ((Get-Item $file).VersionInfo.FileVersion -cne "$version.0") { throw 'File version mismatch' }
$hash = (Get-FileHash $file -Algorithm SHA256).Hash
"$hash  AMWin-MusicPresence.exe" | Set-Content "$file.sha256" -Encoding ascii
if ($Sign) {
    $tag = 'v' + ([Version](Get-Item $file).VersionInfo.FileVersion).ToString(3)
    if (!$Bridge) {
        if (!$KeyTool) { throw 'Supply the local, independently reviewed K2 signing tool' }
        & $KeyTool -Action Sign -PublicFile "$project/UpdateKey.txt" -Exe $file -Tag $tag
    } else {
        if ($tag -cne 'v1.11.5') { throw 'Only the transition release may use K1' }
        $key = [Security.Cryptography.CngKey]::Open('AMWin-MusicPresence-release-v1')
        $rsa = [Security.Cryptography.RSACng]::new($key)
        try {
            if ([Convert]::ToBase64String($rsa.ExportSubjectPublicKeyInfo()) -ne (Get-Content "$project/ReleaseKey.txt" -Raw).Trim()) { throw 'Wrong key' }
            $data = [Text.Encoding]::UTF8.GetBytes($tag + [char]10 + $hash)
            $sig = $rsa.SignData($data, [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pss)
            [IO.File]::WriteAllBytes("$file.sig",$sig)
        } finally { $rsa.Dispose(); $key.Dispose() }
    }
    Assert-Checks @('--verify',$tag)
    Assert-Checks @('--verify','v0.0.0') 11
}
Write-Output "Checks passed. SHA256 $hash"
