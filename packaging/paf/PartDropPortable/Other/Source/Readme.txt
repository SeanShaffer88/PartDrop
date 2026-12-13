PartDrop Portable — package source notes
=========================================

This folder holds the PortableApps.com Format package tree for
PartDrop. The release workflow stages the published app into
App\PartDrop, generates the launcher from
App\AppInfo\Launcher\PartDropPortable.ini, and builds the .paf.exe
with the shared DevTools build (packaging/build-paf.ps1 fetches the
shared tools at the commit pinned in packaging/portableapps.json).

PortableApps.comInstaller.bmp in this folder is the custom installer
sidebar banner (164x314). The shared build brands the installer copy
with it and with App\AppInfo\appicon.ico, which is the app icon.

The launcher is a build output. Do not commit a compiled
PartDropPortable.exe here or in the package root.
