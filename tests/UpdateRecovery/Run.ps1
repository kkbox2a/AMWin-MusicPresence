#requires -Version 7.2
param([string]$Dotnet = 'dotnet')
$ErrorActionPreference = 'Stop'
$lab = [IO.Directory]::CreateTempSubdirectory('AMWin-rollback-').FullName
$exe = 'AMWin-MusicPresence.exe'
$previousScope = $env:AMWIN_TEST_SCOPE
$previousRoot = $env:DOTNET_ROOT_X64
$env:DOTNET_ROOT_X64 = Split-Path (Get-Command $Dotnet).Source
$public = Join-Path $lab 'fixture.txt'
$key = [Security.Cryptography.RSA]::Create(3072)
try {
    # One disposable test key, never written to disk or used in the desktop project.
    [IO.File]::WriteAllText($public, [Convert]::ToBase64String($key.ExportSubjectPublicKeyInfo()))
    foreach ($version in '8.0.0','8.0.1') {
        $out = "$lab\$version"
        & $Dotnet publish "$PSScriptRoot\UpdateRecovery.csproj" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true "-p:FixturePublicKey=$public" "-p:Version=$version" -o $out
        if ($LASTEXITCODE) { throw 'Fixture build failed' }
        $hash = (Get-FileHash "$out\$exe").Hash
        $message = [Text.Encoding]::UTF8.GetBytes("v$version`n$hash")
        $sig = $key.SignData($message, [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pss)
        [IO.File]::WriteAllBytes("$out\$exe.sig", $sig)
        "$hash  $exe" | Set-Content "$out\$exe.sha256" -Encoding ascii
    }
    $key.Dispose()
    foreach ($case in 'crash','normal','tampered','missing','changed','blocked','survive') {
        $env:AMWIN_TEST_SCOPE = [guid]::NewGuid().ToString('N')
        $dir = (New-Item -Type Directory "$lab\$case").FullName
        foreach ($file in $exe,"$exe.sig","$exe.sha256") { Copy-Item "$lab\8.0.0\$file" $dir }
        Copy-Item "$lab\8.0.1\$exe" "$dir\payload"
        Copy-Item "$lab\8.0.1\$exe.sig" "$dir\payload.sig"
        [IO.File]::WriteAllText("$dir\scenario", $case)
        $p = Start-Process "$dir\$exe" -WorkingDirectory $dir -WindowStyle Hidden -PassThru
        if (!$p.WaitForExit(30000) -or $p.ExitCode) { throw "$case parent failed" }
        for ($i=0; $i -lt 100; $i++) {
            if (!(Get-Process AMWin-MusicPresence -ErrorAction SilentlyContinue | Where-Object Path -eq "$dir\$exe")) { break }
            Start-Sleep -Milliseconds 100
        }
        if ($i -eq 100) { throw "$case child still running" }
        $log = Get-Content "$dir\events.txt" -Raw
        $restore = $case -eq 'crash'
        $expected = if ($restore) { '8.0.0' } else { '8.0.1' }
        if ($log -notmatch 'started v8\.0\.1\.0' -or
            (Test-Path "$dir\restored") -ne $restore -or
            ($log -match 'started v8\.0\.0\.0') -ne $restore -or
            ($case -eq 'survive' -and !(Test-Path "$dir\survived")) -or
            (Get-ChildItem "$dir\*.tmp")) { throw "$case lifecycle failed $log" }
        foreach ($file in $exe,"$exe.sha256","$exe.sig") {
            if ($case -eq 'changed' -and $file -eq "$exe.sig") { continue }
            if ((Get-FileHash "$dir\$file").Hash -ne (Get-FileHash "$lab\$expected\$file").Hash) {
                throw "$case $file mismatch $log"
            }
        }
        if ($case -ne 'blocked' -and (Test-Path "$dir\$exe.failed-update") -ne ($case -notin 'normal','survive')) {
            throw "$case incorrect retry policy"
        }
        Write-Output "PASS recovery $case"
    }
} finally {
    $key.Dispose()
    $env:AMWIN_TEST_SCOPE = $previousScope
    $env:DOTNET_ROOT_X64 = $previousRoot
    if ((Split-Path $lab -Leaf) -like 'AMWin-rollback-*' -and
        [IO.Path]::GetDirectoryName($lab) -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) {
        Remove-Item -LiteralPath $lab -Recurse -Force
    }
}
