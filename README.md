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

PartDrop accepts supported image parts under ppt/media: PNG, JPEG, GIF, BMP, TIFF, EMF, WMF, and SVG. It skips other media types. Safety limits reject packages with more than 20,000 entries, images above 100 MB, or more than 1 GB of image data.

## Build and run

Requirements: Windows 11 x64 and the .NET 10 SDK.

From a terminal in this repository:

    dotnet build PartDrop.sln -c Release
    dotnet run --project src/PartDrop/PartDrop.csproj
    dotnet run --project tests/PartDrop.SmokeTests/PartDrop.SmokeTests.csproj -c Release

The dependency-free regression checks cover slide mapping, unreferenced media, external-target handling, byte-exact save and drag payloads, SHA-256 verification, source immutability, and macro rejection. A Windows CI workflow builds the app and runs these checks. A version tag builds a self-contained Windows x64 ZIP, computes its SHA-256, and publishes a GitHub release.

## Next formats

Saved email (.msg/.eml) and video tracks are not implemented yet. The video milestone will list only audio and subtitle tracks that exist. No subtitle action will appear when a file has no subtitle track.

## License

MIT. See LICENSE.
