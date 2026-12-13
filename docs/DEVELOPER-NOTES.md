# Developer notes

## Windows icon

The WPF window and the Windows executable use the same checked-in ICO. The adjacent SVG files are editable masters. Use the simplified master for sizes through 24 px.

Keep both 16 px and 32 px frames. A successful build does not prove that an icon is embedded in the shipped executable. Inspect the PE icon resources from the published executable and compare them to the ICO.

The Windows ZIP distributes the published EXE with the embedded icon; it does not have a separate launcher.
