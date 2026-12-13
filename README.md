# PartDrop

Drop a file. Find one useful piece. Drag out the original bytes.

PartDrop is a Windows 11 x64 desktop app inspired by CtxDrop and File Juicer. Its first working milestone handles PowerPoint presentations: it reads the Open XML ZIP package, maps embedded images to slide numbers, and exports only the image you choose.

## What works

- Drop or choose a .pptx file and inspect its slide count and embedded images.
- See the slide or slides that reference each image. Unreferenced media is labeled separately.
- Drag one row to Explorer or an editor, or use Save selected for keyboard-friendly export.
- Extract the ZIP entry bytes without recompressing the image. PartDrop checks SHA-256 before presenting the output.
- Keep the source presentation unchanged. Parsing and export stay on your PC; PartDrop makes no network requests.
- Ignore external relationships and never fetch linked images. Macro parts are rejected. PartDrop does not open the presentation in PowerPoint.

PartDrop accepts supported image parts under ppt/media: PNG, JPEG, GIF, BMP, TIFF, EMF, WMF, and SVG. It skips other media types. Safety limits reject packages with more than 20,000 entries, images above 100 MB, or more than 1 GB of image data. A part that grows to more than 10 MB and expands to more than 100 times its stored size stops the inspection. Media parts with a parent path segment are skipped.

## Install

Get the files from the latest GitHub release. `SHA256SUMS.txt` lists the hash of each file.

- `PartDrop-v<version>-x64-Setup.exe` installs PartDrop for your user account. It adds Start Menu and Desktop shortcuts. Remove it from Windows Settings or with the uninstaller in the install folder.
- `PartDropPortable_<version>.paf.exe` is a PortableApps.com Format package. Run it and pick a folder. It needs no install and keeps its files in that folder.

## Build and run

Requirements: Windows 11 x64 and the .NET 8 SDK. PartDrop uses .NET 8, a long-term support release. The extraction code lives in a core library that does not need Windows. The app uses no .NET 10-only APIs, so .NET 8 covers the full feature set.

From a terminal in this repository:

    dotnet build PartDrop.sln -c Release
    dotnet run --project src/PartDrop/PartDrop.csproj
    dotnet test tests/PartDrop.Tests/PartDrop.Tests.csproj -c Release
    dotnet run --project tests/PartDrop.SmokeTests/PartDrop.SmokeTests.csproj -c Release

Unit tests cover extractor validation, safe export file names, and the package expansion guard. The dependency-free regression checks cover slide mapping, unreferenced media, external-target handling, byte-exact save and drag payloads, SHA-256 verification, source immutability, and macro rejection. CI checks format, builds with Roslyn analyzers on, and runs both test sets. A version tag builds the self-contained Windows x64 app, packs the NSIS installer and the PortableApps.com package, writes SHA256SUMS.txt, and publishes a GitHub release with those three files.

See CONTRIBUTING.md to help with the project.

## Next formats

Saved email (.msg/.eml) and video tracks are not implemented yet. The video milestone will list only audio and subtitle tracks that exist. No subtitle action will appear when a file has no subtitle track.

## License

MIT. See LICENSE.
