# OTA signing transition and release maintenance

For installation and update settings, see the [user guide](README.md). For a manual install, use the [latest release](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/latest). The [original repository](https://github.com/kkbox2a/AMWin-MusicPresence) hosts the source, issues and [changelog](CHANGELOG.md).

## Update routes

| Installed version | Verify the installed EXE and recover its signature | Find and verify the next update |
|---|---|---|
| Before v1.11.5 | Original repository, K1 (where supported) | Original repository, K1 |
| [v1.11.5 bridge](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.11.5) | Original repository, K1 | Release repository, K2 |
| v1.12.0 and later | Release repository, K2 | Release repository, K2 |

The bridge and regular builds share desktop settings and the Chrome extension ID. After the bridge restarts, it uses the existing update preferences. For example, an older client can update to v1.11.5 and then directly to [v1.12.1](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/tag/v1.12.1) (Chrome extension 1.1.13). Installing v1.12.0 first is unnecessary.

- **Keep the original release feed frozen.** Older clients select the highest parseable version on the first page, including prereleases. Retain the signed v1.11.5 EXE, signature, checksum, source and historical tags indefinitely. Never publish K2 updates on this feed.
- **Publish subsequent releases in [AMWin-MusicPresence-Releases](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases).** From v1.11.5 onward, the updater selects the highest non-draft tag on the first API page matching `vMAJOR.MINOR.PATCH` with numeric components, at least v1.12.0 and newer than the running client. A numeric prerelease can be selected even when GitHub marks another release as Latest. A suffix such as `-beta` fails the tag check. Keep unfinished builds in draft.
- **Manual downloads follow GitHub Latest.** Verify both the Latest links and the version selected by OTA before retiring any EXE.

## Startup recovery from v1.12.3 onward

The outgoing client owns the recovery window. An older updater cannot monitor its first upgrade to v1.12.3. Keep the original bridge and all historical signatures available. Before replacement, the client verifies both the staged update and the running version, fetching a missing or stale local signature from its own release feed when needed.

After releasing the desktop mutex, the outgoing process watches its specific successor for 12 seconds. A nonzero exit triggers a local failed-version marker and a verified rollback attempt. A normal exit or a process still running at the deadline ends observation. Automatic checks skip the recorded version and lower versions. A higher version remains eligible. A confirmed manual retry still requires normal signature verification.

Run `./tests/UpdateRecovery/Run.ps1` with PowerShell 7 on Windows x64. Regular release builds run it automatically. The test project uses an in-memory disposable signing key and a simulated release feed. Its test binaries and key material must stay outside the release assets.

## Routine K2 releases

1. Pin the reviewed source commit. Check the regular version in [the project file](AMWin-RichPresence/AMWin-RichPresence.csproj), the [Chrome manifest](Chrome/manifest.json) and the changelog. Use Windows x64, PowerShell 7, .NET 10 and a clean output directory. [BuildReleases.ps1](BuildReleases.ps1) reads the project version. Omit `-Bridge` for every routine release.
2. With signing approval, use `./BuildReleases.ps1 -Sign -KeyTool $KeyTool` with the reviewed local K2 provider. It receives `-Action Sign -PublicFile PATH -Exe PATH -Tag TAG` and writes the detached `.sig`. Keep credentials, keys and backups outside the repository. The RSA-3072 PSS/SHA-256 signature covers the UTF-8 bytes of the canonical tag, LF and uppercase hexadecimal SHA-256 of the EXE.
3. Verify the exact staged EXE with `--verify` and its intended tag. Check rejection of a wrong tag. Preserve those exact bytes through publication. Stage `AMWin-MusicPresence.exe`, `AMWin-MusicPresence.exe.sig`, `AMWin-MusicPresence.exe.sha256` and the corresponding GPL source archive. Link the exact original source commit in the release notes.
4. In an isolated Windows session, check signature recovery with missing and stale sidecars, update selection, restart, retained user preferences and Chrome version reports. Test both the bridge and a previous K2 installation. A cancelled update cannot establish post-restart health. Stop if a check fails.
5. After release approval and publication, verify anonymous access through the actual GitHub redirects, compare downloaded hashes and signatures to the staged files and confirm the signed upgrade from both routes. Check the [EXE](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/latest/download/AMWin-MusicPresence.exe), [signature](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/latest/download/AMWin-MusicPresence.exe.sig) and [checksum](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/latest/download/AMWin-MusicPresence.exe.sha256) resolve to the same release.
6. Only after those checks pass, retire superseded K2 EXE assets. Keep the latest K2 EXE and the permanent K1 bridge EXE. Preserve historical signatures for installed clients, checksums, source, release records, tags and local rollback copies.

## Historical transition and offline tests

The one-time rollout published v1.12.0 on K2 before exposing the K1 bridge. Both used [the same source commit](https://github.com/kkbox2a/AMWin-MusicPresence/commit/e5134837ac3b9336ee2c4e2c5554bb548d56801a) with distinct build settings. The `-Bridge` switch selects v1.11.5. Keep the original signer available for separately approved emergencies. Never rebuild or replace the published bridge as part of a routine release.

The [offline probe](tests/OtaTransition/Program.cs) pins historical inputs. Set `$OldDirectory` to the archived official v1.11.3 folder and `$NewDirectory` to the archived signed v1.12.0 folder. Each must contain the original EXE and matching `.exe.sig`. Those historical EXEs are no longer public release assets. If an archive is unavailable, record the probe as blocked. Substituting the latest build would invalidate the test.

Run from the repository root with clean probe output directories. The standalone test assembly simulates HTTP requests without starting the desktop app, installing updates or using private keys. A passing probe covers the historical transition only.

~~~powershell
foreach ($role in 'true','false') {
    dotnet build tests/OtaTransition -c Release "-p:OtaBridge=$role" -o "artifacts/probe-$role"
    if ($LASTEXITCODE) { throw 'Probe build failed' }
    & "./artifacts/probe-$role/AMWin-MusicPresence.exe" $OldDirectory $NewDirectory
    if ($LASTEXITCODE) { throw 'Probe failed' }
}
~~~
