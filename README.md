# SFTP Viewer

A small Windows desktop app for browsing and managing files on an SFTP server. Built with .NET 8 WPF and [SSH.NET](https://github.com/sshnet/SSH.NET). This project was authored by Grok.

## Features

- Connect with host, port (default 22), username and password
- Host-key confirmation on first connect, showing the SHA-256 fingerprint (accepted keys are remembered for the session)
- Browse remote folders: double-click, Open, Enter, a `..` parent row, clickable breadcrumbs, Back/Forward, Up, Home, Refresh, and an editable path. Symbolic links that point at folders can be opened.
- File list with name, type, size, last modified (local time) and permissions
- Upload (multi-select or drag-and-drop), download, new folder, rename, and delete files or whole folders (recursive, with a confirmation prompt; symbolic links are removed without following them)
- Asynchronous operations so the UI stays responsive, with a status bar and busy indicator

## Download

Pre-built Windows binaries are on the [latest GitHub Release](https://github.com/dominicshaw/sftp-viewer/releases/latest):

- **[SftpViewer-win-x64.zip](https://github.com/dominicshaw/sftp-viewer/releases/latest/download/SftpViewer-win-x64.zip)** — self-contained; no .NET runtime install required
- **[SftpViewer-win-x64-framework-dependent.zip](https://github.com/dominicshaw/sftp-viewer/releases/latest/download/SftpViewer-win-x64-framework-dependent.zip)** — smaller; requires the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)

SHA-256 checksums are attached to each release as `SHA256SUMS.txt`. The `.exe` is unsigned, so Windows SmartScreen may prompt on first run.

## Requirements

- Windows 10 or later
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (or Visual Studio / JetBrains Rider with the .NET 8 workload and the Windows desktop components)

The project targets `net8.0-windows` and sets `EnableWindowsTargeting`, so you can also restore and compile-check it on a non-Windows machine. You still need Windows to run the app.

## Build and run

From this folder, in a terminal:

```bash
dotnet restore
dotnet build
dotnet run
```

Or open `SftpViewer.sln` in Visual Studio 2022+ or Rider and run the **SftpViewer** project (F5).

To publish a self-contained Windows build:

```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o ./publish
```

## Usage

1. Enter the host, port, username and password, then click **Connect**.
2. On first connect to a host, confirm the SHA-256 fingerprint before continuing.
3. Double-click a folder (or press Enter / click **Open**) to drill into it, or double-click a file to download it. Use **Back**/**Forward**, the breadcrumbs, **Up**, or the `..` row to move around.
4. Use the toolbar or the right-click menu to upload, download, create folders, rename or delete.

Passwords and host keys are not saved to disk. Disconnect or close the window to dispose the SFTP session.
