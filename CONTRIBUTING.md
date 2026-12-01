# Contributing

Thanks for helping improve Auto Big Picture.

## Workflow

1. Fork the repository and create a branch for your change.
2. Keep changes focused; open a separate pull request per issue.
3. Build and test with the pinned .NET 10 SDK:

   ```powershell
   dotnet build AutoBigPicture.sln -c Release
   dotnet test AutoBigPicture.sln -c Release --no-build
   dotnet format AutoBigPicture.sln --verify-no-changes --no-restore
   ```

4. Test on Windows 10 or 11 with a real controller when changing device detection, scheduling, or window placement.
5. Open a pull request describing what changed, why, and how you verified it.

## Maintainer release workflow

1. Add user-facing changes under `## [Unreleased]` in [CHANGELOG.md](CHANGELOG.md) as they land.
2. Pick the next SemVer version: patch for bug fixes, minor for backward-compatible features, major for breaking behavior or configuration changes.
3. Update `<Version>` in `Directory.Build.props`, move the notes to `## [x.y.z] - YYYY-MM-DD`, and commit `chore: release vX.Y.Z`.
4. Tag and push with `git tag -a vX.Y.Z -m "vX.Y.Z"` and `git push origin vX.Y.Z`.
5. Verify locally with `dotnet build AutoBigPicture.sln -c Release`, `dotnet test AutoBigPicture.sln -c Release --no-build`, and `dotnet publish src/AutoBigPicture/AutoBigPicture.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o artifact`; CI repeats the build, tests, and format check on pushes to `main`/`master`, `v*` tags, and pull requests.
6. Create a GitHub Release for the tag, attach `artifact\AutoBigPicture.exe` and `artifact\SHA256SUMS.txt`, and paste the changelog section. If you rename the executable to `AutoBigPicture-vX.Y.Z-win-x64.exe`, regenerate `SHA256SUMS.txt` for the renamed file before attaching it.
7. Reopen `## [Unreleased]` for the next cycle.

## Code style

- Follow the existing C# conventions in the repository.
- `Nullable` and analyzers are enabled, and warnings are errors in the app project; keep the build clean.
- Do not add comments unless the reason for a non-obvious Windows API detail is genuinely needed.

## Issues

Use the bug report or feature request templates. For bugs, include Windows version, app version, relevant redacted config, and a redacted log excerpt. Device interface paths can contain unique instance IDs.

Never paste personal paths, license keys, or credentials into an issue.

## Security

Do not open a public issue for a security vulnerability. Follow [SECURITY.md](SECURITY.md).
