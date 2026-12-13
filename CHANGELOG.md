# Changelog

## 0.2.1

- Each release now ships an installer and a portable package. The plain ZIP file is gone.
- The installer is `PartDrop-v0.2.1-x64-Setup.exe`. It installs for one user. It adds Start Menu and Desktop shortcuts and a full uninstaller.
- The portable package is `PartDropPortable_0.2.1.paf.exe`. It uses the PortableApps.com Format. It needs no install.
- `SHA256SUMS.txt` lists the hash of each file.
- The app did not change in this release.

## 0.2.0

- The app now uses .NET 8. .NET 8 is a long-term support release.
- A new core library holds the extraction code. The app and the tests share the same code.
- New unit tests cover file checks, safe file names, and package safety.
- The build now checks code style and format. CI runs the same checks.
- PartDrop now stops a package part that expands far beyond its stored size.
- PartDrop now skips media parts with a parent path segment.
- A contributing guide and issue forms are now in the repository.

## 0.1.0

- First release. The app lists images in a .pptx file by slide.
- You can drag one image out or save it. The source file stays unchanged.
