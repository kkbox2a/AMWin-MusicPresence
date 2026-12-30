# OTA signing transition

Build with PowerShell 7 and .NET 10 on Windows x64. Use a clean output directory.
The two builds share desktop state and the Chrome extension ID.

|Build|Self verification and signature repair|List, download and install|
|---|---|---|
|Before v1.11.5|Original repository, K1|Original repository, K1|
|v1.11.5 via ./BuildReleases.ps1 -Bridge|Original repository, K1|AMWin-MusicPresence-Releases, K2|
|v1.12.0 via ./BuildReleases.ps1|AMWin-MusicPresence-Releases, K2|AMWin-MusicPresence-Releases, K2|

The old client takes the highest parseable version on the first releases page including prereleases. Keep the original repository's v1.11.5 assets available indefinitely. Freeze that release feed after the bridge. Continue development on the original source repository. Do not repurpose its historical tags or put a K2-only update there.

Use separate release approvals and verify the exact signed files before each upload. For K2, the local PowerShell provider receives -Action Sign -PublicFile PATH -Exe PATH -Tag TAG and must produce the detached .sig file. Keep secrets, backups and local credentials outside the repository. RSA-3072 PSS SHA-256 signs UTF-8 of the canonical tag, LF and uppercase binary SHA-256. Always run --verify against the staged binary. The K1 signature covers only the bridge. Publish the new channel first, with a permanent link to the exact source commit and corresponding GPL source. Check anonymous asset retrieval and signed upgrade selection before exposing the bridge. Keep the old signer available for emergency bridge fixes.

Run the offline checks from the repository root with the official v1.11.3 and signed v1.12.0 asset directories as arguments. Tests shadow the HTTP handler only in a standalone test assembly. They never start the desktop client, install an update or use private keys.

~~~powershell
foreach ($role in 'true','false') {
    dotnet build tests/OtaTransition -c Release "-p:OtaBridge=$role" -o "artifacts/probe-$role"
    if ($LASTEXITCODE) { throw 'Probe build failed' }
    & "./artifacts/probe-$role/AMWin-MusicPresence.exe" $OldDirectory $NewDirectory
    if ($LASTEXITCODE) { throw 'Probe failed' }
}
~~~

After K1 signing, test the real signed bridge, missing and stale sidecar repair, the actual GitHub asset redirect, per-user preferences, restart and Chrome reports in an isolated Windows session. A cancelled staged update does not prove post-launch health. Do not publish if these checks fail.

## Latest-only public EXE policy

Direct users to https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/latest/download/AMWin-MusicPresence.exe. Keep the filename stable. For each future K2 release, verify the new Latest link, public hashes, signatures and automatic upgrade before retiring superseded K2 EXE assets. Keep only the latest K2 executable available for manual download. Keep the matching signature available for OTA and preserve version-specific signatures and corresponding source for installed clients. Do not remove the K1 bridge from the frozen original feed. This policy does not affect local rollback copies or Git tags.
