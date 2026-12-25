# ATLab - Automated Testing Framework
![Build](https://github.com/TobiasNetzer/ATLab/actions/workflows/dotnet.yml/badge.svg)
![License](https://img.shields.io/github/license/TobiasNetzer/ATLab)
![GitHub release](https://img.shields.io/github/v/release/TobiasNetzer/ATLab)

![image](https://github.com/TobiasNetzer/ATLab/releases/download/assets-v1/Example.gif)

ATLab is a cross‑platform automated testing framework for interfacing with hardware through the [Test Interface Adapter](https://github.com/TobiasNetzer/TestInterfaceAdapter) and controlling external test instruments through remote control interfaces.
Built with **Avalonia UI** and **.NET**, it offers a modern environment for developing and running automated test sequences.

An example project developed with ATLab can be found [here](https://github.com/TobiasNetzer/ATLab-Examples).

## 📖 User Guide

A complete user guide covering installation, project setup, scripting, building and running test sequences, reports and troubleshooting is available in English and German:

- **English:** [docs/user-guide/en](docs/user-guide/en/README.md)
- **Deutsch:** [docs/user-guide/de](docs/user-guide/de/README.md)

The guide is also shipped as a PDF with every release package (in the `docs` folder next to the program) and can be opened from within ATLab with the book button in the status bar or `F1`.

## Features

**Test sequences** · [Building Test Sequences](docs/user-guide/en/08-building-test-sequences.md)

-   Organize a sequence into **modules** (e.g. power supply, programming, LED test) that can be enabled individually or run on their own.
-   Each step routes the relay matrix and stimulation channels, waits for an optional delay and acquires a value that is checked against **limits with units and SI prefixes**.
-   **Pass/Fail actions**: continue, repeat the step, jump to another step, end the test or show a message to the operator.
-   **Variables and expressions**: runtime and system variables (serial number, user, date…), encoding blocks for binary data and arithmetic expressions in commands and limits.
-   **Response processing**: cut values out of text or binary answers with skip/length, match rules and numeric extraction.

Where a step's value comes from ([Evaluation Sources](docs/user-guide/en/09-evaluation-sources.md)):

| Source | Value |
|--------|-------|
| **Multimeter** | One reading of a multimeter, set up from its instrument profile |
| **Oscilloscope** | A measurement (e.g. frequency, rise time, amplitude, envelope against a reference waveform) that ATLab calculates from a captured waveform |
| **Script** / **Device Command** | Answer of an external instrument or DUT |
| **Interface Command** | Data read from the DUT through the I²C or UART interface of the test hardware |
| **External Program** | Exit code or output of a local program |
| **User Confirmation** / **User Input** | The operator's pass/fail judgement or an entered value |
| **Expression** | A calculation from runtime variables |
| **File** | A number read from a file |
| **Boundary Scan** / **Boundary Scan Bus** | Pin levels, or I²C/SPI data accessed through boundary scan pins |
| **Boundary Scan Interconnect Test** | Number of opens, shorts and stuck nets between the boundary scan pins of the board |

**Instruments and scripting** · [Configuration](docs/user-guide/en/06-configuration.md) · [Scripting](docs/user-guide/en/07-scripting.md)

-   Remote-control instruments and DUTs over **Serial Port (VCOM/RS232)**, **TCP/IP (raw socket)** and **VISA** (NI-VISA, Windows only).
-   **Device Manager** for all instruments of a project; their identification can be listed in the test report.
-   **Instrument profiles** describe the commands of a multimeter or oscilloscope family, so Multimeter and Oscilloscope steps work without scripts. Built-in profiles ship with ATLab; copy one to adapt it or write your own.
-   **Scripts**: reusable multi-command scripts with variables (e.g. `{Range}`), stored in a script folder shared across projects.
-   **Response checks**: every command of a script can check its answer with its own mask and limits, e.g. that an instrument reports no error.
-   **Script Runner**: run a script directly on an instrument and see every response and check result while writing it.

**Test Interface Adapter** · [Test Hardware](docs/user-guide/en/04-test-hardware.md)

-   Relay matrix to route signals to instruments, stimulation and external stimulation channels, and isolated I²C/UART interfaces to the DUT.
-   Built-in relay matrix self-test and an external probe to find the matrix channel of a net.
-   **ATLab Fixture Designer**: design bed-of-nails fixtures for the test hardware from KiCad boards, with checks, a PDF build sheet and DXF/SVG/STEP files of the plates ([ATLab Fixture Designer](docs/user-guide/en/17-fixture-designer.md)).

**Boundary scan** · [Boundary Scan Tab](docs/user-guide/en/12-boundary-scan.md)

-   Read and drive pins of JTAG chips through a **SEGGER J-Link** or **FTDI MPSSE** probe, based on the chips' BSDL files.
-   Detect the scan chain, view pins on a package drawing, and talk to I²C/SPI devices or pin groups through boundary scan pins.
-   **Interconnect test** based on the KiCad nets: every pin that can drive a net drives it in turn, finding opens, shorts, stuck nets and defective drivers; nets joined by a series resistor can be tested as one.

**Running tests** · [Running Tests](docs/user-guide/en/14-running-tests.md)

-   Run the full sequence, continuously, from a selected step, a single module or a single step; **debug mode** steps through a run and pauses at **breakpoints** or after a failed step, with relays and instruments kept in their state.
-   **Development mode** for editing and an operator view for production, optionally protected by a password.
-   **Serial number entry** with validation rules (barcode scanners supported), operator dialogs with images, and an optional USB **control module** with start/stop buttons.
-   **Simulator**: build and try sequences without the test hardware.

**Board view** · [Board view](docs/user-guide/en/14-running-tests.md#board-view) · [Board and Nets](docs/user-guide/en/06-configuration.md#board-and-nets)

-   Below the step list, the **KiCad board** of the device shows where the selected step connects: H and L of the measurement bus, stimulation relays, external stimuli, interfaces and boundary scan pins, with whole nets highlighted.
-   Follows a running test and keeps the nets of **failed steps** marked; a **coverage** view shows which nets the project tests at all. Failed steps can also be drawn in the PDF report.
-   Nets of the test hardware pins are imported from a fixture of ATLab Fixture Designer or assigned by hand.

**Scope view** · [Scope view](docs/user-guide/en/14-running-tests.md#scope-view)

-   For an oscilloscope step, the waveform with the levels of its measurement, the envelope band and the points outside it; zoom and pan with the mouse.
-   In development mode, **teach** the waveform of a good unit as the reference waveform of an envelope.

**Results and documentation** · [Test Results & Reports](docs/user-guide/en/15-results-and-reports.md) · [Documentation Tab](docs/user-guide/en/13-documentation-tab.md)

-   Automatic **CSV** data files, **PDF** test reports and **JSON** result files with run metadata, including the used test equipment.
-   Optional **SQLite** database that collects the results of all runs.
-   Project documentation with notes, images, attachments and information about the device under test.

**Application**

-   Runs on **Windows and Linux**.
-   Projects and scripts are plain **JSON** files, well suited for version control.
-   **English and German**, **light and dark theme**, set in the settings dialog.
-   The user guide is built in: press `F1` to open it.

![image](docs/Themes.png)

## Installation

Download the latest version from the [releases page](https://github.com/TobiasNetzer/ATLab/releases):

| Asset | Platform | Notes |
|-------|----------|-------|
| `ATLab-setup-<version>.exe` | Windows (64-bit) | Installer with Start-menu entry and `.atlab` file association |
| `ATLab-win-<version>.zip` | Windows | Portable build, no installation |
| `ATLab-linux-<version>.tar.gz` | Linux | Portable build |

All packages include ATLab Analyzer in the subfolder `Analyzer` and ATLab Fixture Designer in the subfolder
`FixtureDesigner`; the installer adds both to the Start menu.

*Required:* the [.NET 11 Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) (x64); the installer points to
the download page if it is missing.

*Optional:* NI-VISA runtime for VISA-based instruments (**currently Windows only**).

See the [Installation chapter](docs/user-guide/en/02-installation.md) for details, including Linux serial port permissions.

## Building from Source

Prerequisite: **.NET 11.0 SDK** (or newer).

```bash
git clone https://github.com/TobiasNetzer/ATLab.git
cd ATLab
dotnet restore
dotnet build -c Release
dotnet run --project src/ATLab/ATLab.csproj
dotnet run --project src/ATLab.Analyzer/ATLab.Analyzer.csproj   # ATLab Analyzer
dotnet run --project src/ATLab.FixtureDesigner/ATLab.FixtureDesigner.csproj   # ATLab Fixture Designer
```

Alternatively, open `ATLab.sln` in **JetBrains Rider**, **Visual Studio 2022**, or **VS Code** (with C# Dev Kit).

To build the user guide PDFs yourself:

```bash
pip install -r scripts/requirements-docs.txt
python -m playwright install chromium
python scripts/build_user_guide_pdf.py --lang en   # or --lang de
```

## Overview

### Configuration
Add and configure external test instruments (Serial, TCP/IP, VISA), project settings, custom channel names and runtime variables.
→ [Configuration Tab](docs/user-guide/en/06-configuration.md)

![image](docs/user-guide/en/images/Configuration_Tab_en.png)

### Scripting
Create reusable multi-command instrument scripts with variables (e.g. `{Range}`), stored in a script folder shared across projects. Commands can check their responses with their own mask and limits, and the Script Runner next to the editor runs a script on an instrument to test it.
→ [Scripting Tab](docs/user-guide/en/07-scripting.md)

![image](docs/user-guide/en/images/Scripting_Tab_en.png)

### Test Execution
Build the test sequence, configure limits, evaluation sources, response processing and relay routing per step, then run, single-step or debug it.
→ [Building Test Sequences](docs/user-guide/en/08-building-test-sequences.md) · [Running Tests](docs/user-guide/en/14-running-tests.md)

![image](docs/user-guide/en/images/Testing_Tab_en.png)

Depending on the project settings, a test report and a data file are generated automatically when the test completes:
- Example Prototype-001_2026-10-18_18-50-00: [PDF report](docs/Prototype-001_2026-10-18_18-50-00.pdf) · [CSV data](docs/Prototype-001_2026-10-18_18-50-00.csv)
- Example Prototype-002_2026-10-18_18-50-52: [PDF report](docs/Prototype-002_2026-10-18_18-50-52.pdf) · [CSV data](docs/Prototype-002_2026-10-18_18-50-52.csv)

### Documentation
Keep notes, images, attachments and DUT information directly within the project.
→ [Documentation Tab](docs/user-guide/en/13-documentation-tab.md)

![image](docs/user-guide/en/images/Documentation_Tab_en.png)

### Boundary Scan
Connect a SEGGER J-Link or FTDI JTAG probe, detect the scan chain, import BSDL files, watch and drive the pins of the chips on the board, and set up I²C, SPI and pin group buses for test steps.
→ [Boundary Scan Tab](docs/user-guide/en/12-boundary-scan.md)

![image](docs/user-guide/en/images/Boundary_Scan_Tab_en.png)

### Test Hardware
View information about the attached Test Interface Adapter, its channels and interfaces, and run the relay matrix self-test.
→ [Test Hardware Tab](docs/user-guide/en/04-test-hardware.md)

![image](docs/user-guide/en/images/Hardware_Tab_en.png)

## ATLab Analyzer

`src/ATLab.Analyzer` is a separate desktop app that evaluates the test results written by ATLab, as JSON files or SQLite database.
It reads them through the shared `ATLab.Results` and `ATLab.Results.Database` libraries, so it always uses the same
formats as ATLab.

![image](docs/user-guide/en/images/Analyzer_Steps_en.png)

- **Import:** open single files or a whole folder (subfolders included), drag & drop, or pass paths on the command line.
  Other JSON files and databases in the folder are skipped and listed. A run that is in both a JSON file and a
  database is counted once.
- **Filter:** search by serial number, project, device or operator, by result, project and date range, hide simulator
  runs, or keep only the latest run per device.
- **Overview:** number of runs, passed/failed, yield, first pass and final yield per serial number, mean test time,
  and the steps that fail most often.
- **Steps:** statistics of every step across all runs (fail rate, mean, standard deviation, min/max, Cp, Cpk), with a
  histogram (normal curve, limits, adjustable bins) and a trend chart (limits, mean, ±3σ band) of the selected step.
  Steps are matched by their stable step ID, so renaming or renumbering a step does not split its history.
- **Runs:** all runs with their metadata and the step results of the selected run.
- **Export:** tab separated CSV with numbers in decimal point format, like ATLab's CSV: step statistics, run list,
  one step across all runs, all steps of one run (same columns as ATLab's CSV), and all values as one row per run.
- **Language and theme:** English or German and light or dark mode, switchable in the toolbar and remembered. On the
  first start the analyzer takes over the language and theme of ATLab.

To try the analyzer without real test data, generate synthetic result files:

```bash
dotnet run --project tools/ATLab.TestDataGenerator -- --output test-results --runs 1500 --days 21 --sort-by-verdict
```

The generator simulates a production line with two projects over working days, including retests of failed devices,
continuous runs on a golden sample, simulator runs, drift, tightened limits, a renamed step, two fixtures with
different offsets, units with and without braces, and Timeout/NACK failures. The same `--seed` always gives the same
files; `--help` lists all options.

## ATLab Fixture Designer

`src/ATLab.FixtureDesigner` is a separate desktop app that designs bed-of-nails fixtures for the Test Interface Adapter
from KiCad boards.
→ [ATLab Fixture Designer](docs/user-guide/en/17-fixture-designer.md)

![image](docs/user-guide/en/images/Designer_Overview_en.png)

- **KiCad import:** reads `.kicad_pcb` files of KiCad 6 and newer directly (footprints, pads with nets, solder mask
  openings, courtyards, board outline, unplated holes and all layers), no export step needed. The board view shows
  copper, silkscreen, fab, courtyard and user layers, each switchable.
- **Probes:** add probes from the top, the bottom or both sides with a double-click on the board or in the pad list;
  the bottom view is mirrored, as the plates below the board see it. Filter the pads by test points, net or footprint.
- **Wiring:** assign every probe to a pin of the DUT connector of the test hardware (MEAS, STIM, EXT STIM, SENSE,
  programming pass-through, RS485/I²C/UART), or let free MEAS channels be assigned automatically.
- **Mechanics:** tooling pins that snap into board holes, pre-centering pins that snap to the board edge, support pins
  and push rods, placed with a click and dragged into place.
- **Types:** your own libraries of probe types (min. pad, diameter, drill, opening, height, spacing, clearance) and part
  types for the pins and push rods, edited next to a sketch of their dimensions.
- **Checks:** shorts between nets on one pin, pads without copper or covered by solder mask on the probed side, probe
  spacing, pad size and component clearance, pins that miss their hole, overlap the board or hit a component, unwired
  probes, partly wired interfaces and stimulus channels, and pads that moved or changed their net since the last save.
- **Plates:** bottom probe plate, moving plate, top probe plate (only with probes from above) and pressure plate, with
  openings for the probes and push rods (merged when too close), a board that lies upside down, and outlines from the
  board, a fixed size, a DXF/SVG drawing or a KiCad layer, with frame holes and cut-outs.
- **Build sheet:** PDF with bill of materials, probes by type, pins and push rods, wiring table, and assembly and wiring
  drawings of every side with selectable board layers.
- **Manufacturing files:** DXF and SVG drawings (one layer per kind of hole) and STEP models of the plates, each
  seen from the side facing the board, plus STEP models for 3D printing with the pins and push rods modeled onto their
  plates.
- **Fixture file:** `.atlabfix`, plain JSON like ATLab's project files. The board is referenced by path and checksum,
  probes by footprint reference and pad number, so a new board revision keeps the probes on their pads.

The pinout of the test hardware (`src/ATLab.FixtureDesigner/Fixture/ctia-0xA101.pinout.json`) is generated from the KiCad board of
the [Test Interface Adapter](https://github.com/TobiasNetzer/TestInterfaceAdapter).

## License

ATLab is licensed under the [GNU GPL v3](LICENSE).
