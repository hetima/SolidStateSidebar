<h1>Solid State Sidebar</h1>

A simple sidebar for Windows desktop that displays hardware diagnostic information.

This is currently under development.


### Features
- Monitors CPU, RAM, GPU, network, and logical drives
- Window monitor to list and select preferred application windows
- AI usage monitor for Claude, Codex and Gemini plans (detects which ones you use)
- Allows for lots of customization.


### Install

Download from the <a href="https://github.com/hetima/SolidStateSidebar/releases">releases page</a>.

Or Install via Scoop

```
scoop bucket add hetima https://github.com/hetima/scoop-bucket
scoop install hetima/SolidStateSidebar

#launch
SolidStateSidebar

#update
scoop update hetima/SolidStateSidebar
```


This application does not include an installer. Simply extract and place it in any folder of your choice. The recommended location is:

```
C:\Users\YOURNAME\AppData\Local\Programs\SolidStateSidebar
```

The .NET 10 Desktop Runtime is required to run this application. If it is not installed, install it from [here](https://dotnet.microsoft.com/download/dotnet/10.0) or run the following command:

```
winget install Microsoft.DotNet.DesktopRuntime.10
```

[PawnIO](https://pawnio.eu/) is required to retrieve all hardware information. Install from official site or run the following command:

```
winget install namazso.PawnIO
```

The AI Usage monitor shows each service it finds on your PC: Claude (signed in with Claude Code), Codex (signed in with Codex CLI) and Gemini. Gemini shows your Google Antigravity quota and needs the [Antigravity CLI](https://antigravity.google/docs/getting-started/) (`agy` 1.5.22 or later), signed in with your Google account.

You can create your own icon themes. Just place a set of SVG files in the `C:\Users\<YOURNAME>\AppData\Local\SolidStateSidebar\IconThemes` folder. Please refer to the `Default` folder there for the file names.

### Supported OS

- Windows 10?/11

### License

GNU General Public License v3.0


### Info

Written in C#, .NET 10, WPF, built with Visual Studio 2026.

This software is based on [SidebarDiagnostics](https://github.com/ArcadeRenegade/SidebarDiagnostics)

Data provided by [Libre Hardware Monitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor).

![Screenshot](https://raw.githubusercontent.com/hetima/SolidStateSidebar/main/assets/sss01.jpg)

![Screenshot](https://raw.githubusercontent.com/hetima/SolidStateSidebar/main/assets/sss02.jpg)

![Screenshot](https://raw.githubusercontent.com/hetima/SolidStateSidebar/main/assets/sss03.jpg)


