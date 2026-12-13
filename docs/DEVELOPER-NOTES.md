# Developer notes

## .NET target (0.2.0)

The app first used .NET 10. A check of the code found no .NET 10-only APIs. The app now uses .NET 8, a long-term support release. The extraction code sits in `src/PartDrop.Core`, a plain .NET 8 library. The WPF app, the unit tests, and the smoke tests all use that library. Tests for the core run on any system. The app still needs Windows.

Trap: a test project that references the WPF app cannot run without Windows. Reference the core library instead.

Trap: a large test entry made of zeros can fill temp storage when stored without compression. Compress large test entries. The true entry length still triggers the size checks.

## Windows icon

The WPF window and the Windows executable use the same checked-in ICO. The adjacent SVG files are editable masters. Use the simplified master for sizes through 24 px.

Keep both 16 px and 32 px frames. A successful build does not prove that an icon is embedded in the shipped executable. Inspect the PE icon resources from the published executable and compare them to the ICO.

## Release packaging (0.2.1)

The release shape is Setup.exe + .paf.exe + SHA256SUMS.txt. The plain ZIP leg is gone.

The Setup installer is NSIS (`installer/PartDrop.nsi`). It installs the full self-contained publish folder per-user. The workflow finds makensis on the runner, installs NSIS with Chocolatey as a fallback, and passes the version, payload folder, and output file as defines. The output name comes from the workflow, not from the script default.

The portable package uses the shared DevTools build. `packaging/build-paf.ps1` is a thin wrapper only: it fetches `build-paf.ps1`, `check-package.py`, and `tools-manifest.json` from DevTools at the commit pinned in `packaging/portableapps.json` and holds each file to its recorded size and SHA-256. It does the same for the PortableApps.com Installer 3.9.26 and Launcher 2.2.9 packages. It stages `packaging/paf/PartDropPortable` in a temp folder, stamps the release version into the staged appinfo.ini, and invokes the shared build. Do not fork the shared build into this repo.

PAF facts for this app: PackageVersion is the 4-part form (0.2.2.0). DisplayVersion is the 3-part form (0.2.2) and names the output file: `PartDropPortable_0.2.2.paf.exe`. `App\AppInfo\appicon.ico` is a byte copy of the app icon, so the installer icon and the launcher icon match the app icon. The custom banner is `Other\Source\PortableApps.comInstaller.bmp` (164x314, the app navy with the app art and name). The shared build brands a temp copy of the installer in the builder slot; never brand the package tree.

Trap (bit 0.2.1, fixed 0.2.2): the installer wizard deletes tree-side bitmaps before it compiles (DevTools portableapps docs/21 trap 1, docs/24 class 1). The wrapper passed no `-Banner`, so the shared build used the banner inside the staged tree. The wizard deleted that file during the build. The read-back check then failed with `--banner file not found` on a good package. Fix: the wrapper copies the banner to the staging folder, outside the package tree, and passes that copy with `-Banner`. The in-tree copy stays in place for the preflight. Do not weaken the read-back check to work around this.

The app writes no registry keys and no settings files. Its only write outside user-chosen exports is the temp export folder `%TEMP%\PartDrop`. The launcher INI therefore carries temp cleanup (`CleanTemp` plus a `DirectoriesCleanupIfEmpty` entry for that folder) and no registry sections. `installer.ini` keeps `Data` on upgrade (`RemoveDataDirectory=false`).

Trap: the release-mode preflight gates on `help.html`, `appicon.ico`, and the 16 px and 32 px icon PNGs in the tree. A missing piece does not fail the wizard fast; it can hang an unattended build. Run `check-package.py --release` on the tree before any build.

Trap: the wizard appends a language name to the output file for a single-language build. The shared build renames it to `<AppID>_<DisplayVersion>.paf.exe`. Downstream steps must use that name.
