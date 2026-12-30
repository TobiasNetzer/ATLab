# 5. Working with Projects

A **project** is stored in a single **project file** with the extension `.atlab`. It contains everything that belongs to one test:

- the test steps and their full configuration,
- the devices from the Device Manager,
- runtime variables and their initial values,
- custom names for matrix, stimulation and external stimulation channels,
- the project settings (tolerance, serial number, export options …),
- the documentation (texts, image and attachment paths),
- the Device Under Test information used in reports,
- the boundary scan setup: probe settings, scan chain, BSDL file paths, user labels and buses,
- the path of the script folder.

Scripts themselves are **not** stored in the project; they live as separate files in the script folder (see [Scripting](07-scripting.md)).

## Project commands

The project buttons are the first four icons in the Test Execution toolbar.

| Button | Shortcut | Action |
|--------|----------|--------|
| **New project** | `Ctrl+N` | Starts an empty, untitled project. |
| **Open project** | `Ctrl+O` | Opens an existing `.atlab` project file. The current project stays open if you cancel or the file cannot be opened. |
| **Save project** | `Ctrl+S` | Saves to the current project file. For an untitled project this behaves like *Save project as*. |
| **Save project as** | `Ctrl+Shift+S` | Saves under a new name. The current name is suggested, `Untitled.atlab` for a new project. |
| **Close project** | `Ctrl+W` | Closes the project and returns to the welcome screen. Unsaved changes are asked about first. The next start also shows the welcome screen. |

Project commands are disabled while a test is running.

If a project cannot be saved, for example because the file is write-protected or in use by another program, a message shows the reason and the project stays open with its changes. Use *Save project as* to save it somewhere else. The old file is only replaced once the new one is completely written, so an interrupted save does not damage it.

## Unsaved changes

Any edit marks the project as modified and adds `*` to the window title. If you create a new project, open or close a project, or close ATLab while there are unsaved changes, a dialog asks **"The project has unsaved changes. Save them?"**:

| Button | Effect |
|--------|--------|
| **Save** | Saves the project, then continues. An untitled project asks for a file name first; canceling that dialog cancels the whole action. |
| **Don't save** | Discards the changes and continues. |
| **Cancel** | Goes back to the project. |

Running a test does not mark the project as modified.

## Which project opens at start-up

1. If ATLab was started with a file path as its first argument (for example by double-clicking an `.atlab` file on Windows), that file is opened. A relative path starts at the current folder.
2. Otherwise the last opened or saved project is reopened.
3. If neither exists or the file cannot be opened, ATLab shows a welcome screen with **New project** and **Open project**. Until a project is open, only the *Test Execution* and *About* tabs are shown.

```bash
ATLab.exe "D:\Tests\PowerBoard.atlab"
```

While a project file is read, for example from a network share, a dialog shows **Opening project…** with its file name.

## Relative paths

When a project is saved, any referenced file **inside the project folder (or a sub-folder)** is stored with a relative path. This applies to:

- the script folder,
- documentation images and attachments,
- message-box images of test steps,
- file paths of **File** evaluation steps,
- BSDL files of the boundary scan chain,
- the KiCad board and the imported fixture file (see [Board and Nets](06-configuration.md#board-and-nets)),
- the **output folders** of the test result exports.

Paths outside the project folder are stored as absolute paths.

*Save project as* in another folder does not copy the referenced files: the project keeps using them at their old location.

Relative paths always use `/` as separator, so a project can be saved on Windows and opened on Linux (and vice versa). Absolute paths are not portable between operating systems — a path like `D:\Results` cannot be resolved on Linux.

**Recommendation:** keep a project together with its scripts, images and attachments in one folder, for example:

```
PowerBoard/
├── PowerBoard.atlab
├── Scripts/            ← script folder
├── Images/
└── Attachments/
```

The whole folder can then be copied to another test station or committed to version control and still work.

## Target test hardware

Every project is developed for one kind of test hardware, its *target test hardware*. The test hardware reports a **device ID** and a device name when ATLab connects to it; the Test Interface Adapter reports `0xA101` and *compact Test Interface Adapter*. A new project takes the device ID of the connected test hardware, and it is saved in the project file.

A project can only be opened when the connected test hardware reports the same device ID. Otherwise ATLab refuses to open it with the message *"The project '…' was developed for the test hardware …, but … is connected."*, so a project cannot run on hardware it was not made for.

The **simulator** reports the device ID of the hardware it simulates and is checked the same way: in simulator mode, projects for the Test Interface Adapter can be opened and edited at a desk.

## Hardware compatibility check

When you open a project, ATLab also checks whether the connected test hardware has enough channels for it. If the project uses matrix, stimulation or external stimulation channels that the test hardware does not have, a warning lists them, for example:

```
Connected test hardware is missing required channels:

- Matrix channels (available: 16/24)

All unavailable channels will be permanently lost upon saving!
```

Steps that refer to a missing matrix channel fail with *"Matrix Channel is not available."* when executed. Do not save such a project unless you really want to drop those channel assignments — open it on the correct hardware (or in the simulator, which provides 32/16/4 channels) instead.

## File format

Project files are human-readable, indented JSON. This makes them well suited to version control: changes to individual steps show up as small, readable diffs. Editing the file by hand is possible but not recommended; always keep a backup.

Selections such as the evaluation source are stored by name (e.g. `"SCRIPT"`).

The test steps are stored per module (`Modules` → `TestSteps`). Each module and each test step has a permanent internal ID. *Jump To* targets refer to the step ID, so jumps keep working when steps are moved or renumbered.

The file contains a `FormatId`, which identifies it as an ATLab project file, a `FormatVersion` and the `TargetTestHardwareId` (the device ID in hexadecimal, e.g. `0xA101`, see [Target test hardware](#target-test-hardware)). Files without a valid `FormatId` or `TargetTestHardwareId` and files with a different `FormatVersion` are rejected.
