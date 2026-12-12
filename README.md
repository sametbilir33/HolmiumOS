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

## Installing to disk

Boot the ISO in UEFI mode, open the app launcher, and start **Kurulum**. The installer defaults to GPT (recommended) and also offers MBR for compatibility. Both layouts create a FAT32 EFI System Partition, copy the ISO contents, and create root and normal user accounts. The installer erases the entire selected disk; review the disk and partition-table choice carefully before confirming.

The installer supports UEFI and FAT32 only; it does not install a BIOS bootloader. MBR is limited to about 2 TiB on 512-byte-sector disks; GPT is the recommended option for larger disks and modern UEFI systems. After installation, remove the ISO and select the disk in the firmware boot menu. If it is not listed automatically, use the firmware's **Boot from EFI file** option and select `EFI/BOOT/BOOTX64.EFI`.

## License

Licensed under the [GNU General Public License v3.0 (GPLv3)](LICENSE).