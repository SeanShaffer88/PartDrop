# Developer notes

## .NET target (0.2.0)

The app first used .NET 10. A check of the code found no .NET 10-only APIs. The app now uses .NET 8, a long-term support release. The extraction code sits in `src/PartDrop.Core`, a plain .NET 8 library. The WPF app, the unit tests, and the smoke tests all use that library. Tests for the core run on any system. The app still needs Windows.

Trap: a test project that references the WPF app cannot run without Windows. Reference the core library instead.

Trap: a large test entry made of zeros can fill temp storage when stored without compression. Compress large test entries. The true entry length still triggers the size checks.

## Windows icon

The WPF window and the Windows executable use the same checked-in ICO. The adjacent SVG files are editable masters. Use the simplified master for sizes through 24 px.

Keep both 16 px and 32 px frames. A successful build does not prove that an icon is embedded in the shipped executable. Inspect the PE icon resources from the published executable and compare them to the ICO.

The Windows ZIP distributes the published EXE with the embedded icon; it does not have a separate launcher.
