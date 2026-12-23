# HolmiumOS

An experimental desktop operating system written in C# on top of [Cosmos](https://github.com). It ships with a custom GUI toolkit and built-in desktop apps.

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

- **Desktop & Window Manager:** Movable and resizable windows, a taskbar, app launcher, menus, and notifications in a dark theme.
- **GUI Framework:** Custom control library featuring anti-aliased/rounded rendering, nested layouts, input/focus routing, and surface caching.
- **Built-in Apps:** File manager, text editor, Paint (with PNG export), image viewer, calculator, calendar, clock/stopwatch, spreadsheet, task manager, and system settings.
- **Installer:** Installs the live ISO to a UEFI FAT32 system partition, copies the boot files, and configures keyboard layout and user accounts.
- **Authorization:** A Polkit-inspired authorization API with an interactive prompt for privileged system actions.

## Build & Run

Make sure you have the Cosmos SDK and required .NET target installed. Navigate to the directory containing the `.csproj` file (`HolmiumOS/`) and run:

```bash
cosmos build
cosmos run
```

## License

Licensed under the [GNU General Public License v3.0 (GPLv3)](LICENSE).