# HolmiumOS

An experimental desktop operating system written in C# on top of [Cosmos](https://github.com). It ships with a custom GUI toolkit, built-in desktop apps, and a visual form designer.

## Screenshots

| Desktop | Applications |
|:---:|:---:|
| ![Desktop](Screenshots/desktop_main.png) | ![Applications](Screenshots/apps.png) |
| **Main Desktop** | **Built-in Applications** |

| File Manager | Holmium IDE |
|:---:|:---:|
| ![File Manager](Screenshots/filemanager.png) | ![Holmium IDE](Screenshots/ide.png) |
| **File Manager** | **Visual Form Designer** |

| Paint | Showcase |
|:---:|:---:|
| ![Paint](Screenshots/pant.png) | ![Showcase](Screenshots/showcase.png) |
| **Paint Application** | **GUI Showcase** |

## Features

- **Desktop & Window Manager:** Movable and resizable windows, a taskbar, app launcher, menus, and notifications in a dark theme.
- **GUI Framework:** Custom control library featuring anti-aliased/rounded rendering, nested layouts, input/focus routing, and surface caching.
- **Holmium IDE (WIP):** A visual form designer with a drag-and-drop Toolbox, live Properties inspector, a built-in H# guide, and a safe event-driven scripting preview. Projects are structured around `Main.hdf`, `Main.hmf`, and `Manifest.ini`.
- **Built-in Apps:** File manager, text editor, Paint (with PNG export), image viewer, calculator, calendar, clock/stopwatch, spreadsheet, task manager, and system settings.
- **Authorization:** A Polkit-inspired authorization API with an interactive prompt for privileged system actions.

## Repository Structure

- `HolmiumOS/` — Core OS, GUI framework, apps, and `.csproj` file.
- `HolmiumOS/IDE_NOTES.md` — Technical notes on the IDE project format, runtime limits, and APIs.
- `DOCS/AI_RULES.md` — Guidelines and conventions for adding new GUI controls.

## Build & Run

Make sure you have the Cosmos SDK and required .NET target installed. Navigate to the directory containing the `.csproj` file (`HolmiumOS/`) and run:

```bash
cosmos build
cosmos run
```

## License

Licensed under the [GNU General Public License v3.0 (GPLv3)](LICENSE).