# HolmiumOS

An experimental desktop operating system written in C# on top of [Cosmos](https://github.com/CosmosOS/Cosmos). It ships with a custom GUI toolkit, built-in desktop apps, a Unix-like shell, an ELF64 loader, and its own package manager.

🎥 **[Check out the demo video](https://github.com/sametbilir33/HolmiumOS/blob/master/Screenshots/video.mp4)**

## Screenshots

| Desktop | Applications |
|:---:|:---:|
| ![Desktop](Screenshots/desktop_main.png) | ![Applications](Screenshots/apps.png) |

| File Manager | Paint |
|:---:|:---:|
| ![File Manager](Screenshots/filemanager.png) | ![Paint](Screenshots/pant.png) |

| Showcase |
|:---:|
| ![Showcase](Screenshots/showcase.png) |

## Features

- **Desktop & Window Manager:** Movable, resizable, and snappable windows, a taskbar, app launcher, menus, and notifications in a dark theme.
- **GUI Framework:** Custom control library featuring anti-aliased/rounded rendering, nested layouts, input/focus routing, and surface caching.
- **Built-in Apps:** Web browser, terminal, file manager, text editor, Paint (with PNG export), image viewer, calculator, calendar, clock/stopwatch, spreadsheet, task manager, disk manager, network tools, log viewer, settings, MineClone (a 3D Minecraft-style game), and a number guessing game.
- **Web Browser:** A lightweight built-in browser with history navigation and basic HTML, CSS, and JavaScript support.
- **Terminal & Shell:** A built-in terminal with pipes, here-documents, environment variables, and a broad set of Unix-like file, text, user, network, and system commands.
- **ELF64 Loader:** Runs self-contained x86-64 position-independent (`ET_DYN`) ELF binaries.
- **Package Manager (`hpm`, WIP):** Searches, installs, upgrades, and removes packages from HTTP repositories.
- **Installer:** A guided graphical installer that sets up HolmiumOS on a disk for UEFI systems.
- **Authorization:** A Polkit-inspired authorization API with an interactive prompt for privileged system actions.

## Build & Run

Make sure you have the Cosmos SDK and required .NET target installed. Navigate to the directory containing the `.csproj` file (`HolmiumOS/`) and run:

```bash
cosmos build
cosmos run
```

## License

Licensed under the [GNU General Public License v3.0 (GPLv3)](LICENSE).