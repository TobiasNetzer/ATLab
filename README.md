# ATLab - Automated Testing Framework
![Build](https://github.com/TobiasNetzer/ATLab/actions/workflows/dotnet.yml/badge.svg)
![License](https://img.shields.io/github/license/TobiasNetzer/ATLab)
![GitHub release](https://img.shields.io/github/v/release/TobiasNetzer/ATLab)

ATLab builds and runs automated tests for electronic assemblies, such as functional and end-of-line tests. It connects the device under test through the [Test Interface Adapter](https://github.com/TobiasNetzer/TestInterfaceAdapter), remote-controls your test instruments and checks every measured value against its limits.

![ATLab in the dark and light theme](docs/Themes.png)

Every package contains three applications for **Windows and Linux**, in English and German:

| Application | Purpose |
|-------------|---------|
| **ATLab** | Build test sequences, run them and create reports |
| [**ATLab Analyzer**](#atlab-analyzer) | Evaluate the results of many test runs |
| [**ATLab Fixture Designer**](#atlab-fixture-designer) | Design bed-of-nails fixtures from KiCad boards |

**[User guide](docs/user-guide/en/README.md)** · **[Benutzerhandbuch (Deutsch)](docs/user-guide/de/README.md)** · **[Download](https://github.com/TobiasNetzer/ATLab/releases)** · **[Example projects](https://github.com/TobiasNetzer/ATLab-Examples)**

## Features

- **[Test sequences](docs/user-guide/en/08-building-test-sequences.md)** made of modules and steps, with limits, units, variables, expressions and pass/fail actions such as repeating a step or jumping to another one.
- **[Instrument control](docs/user-guide/en/06-configuration.md)** over serial port, TCP/IP and VISA (Windows only). Instrument profiles cover multimeters and oscilloscopes without scripting; [reusable scripts](docs/user-guide/en/07-scripting.md) handle everything else.
- **[Many sources for a measured value](docs/user-guide/en/09-evaluation-sources.md)**: instruments, the I²C and UART interfaces of the test hardware, boundary scan, external programs, files, calculations or the operator.
- **[Signal routing](docs/user-guide/en/04-test-hardware.md)** through the relay matrix and stimulation channels of the Test Interface Adapter, with a built-in self-test. A simulator replaces the hardware at your desk.
- **[Boundary scan](docs/user-guide/en/12-boundary-scan.md)** with a SEGGER J-Link or FTDI probe: read and drive pins, access I²C/SPI devices and find opens and shorts with an interconnect test.
- **[Board view](docs/user-guide/en/14-running-tests.md#board-view)** that shows on the KiCad board where a step connects and which nets failed.
- **[Debugging](docs/user-guide/en/14-running-tests.md)** with breakpoints, single steps and stop on failure, while relays and instruments keep their state.
- **Made for production**: a separate operator view, serial number entry with barcode scanner support and an optional USB control module with start/stop buttons.
- **[Results](docs/user-guide/en/15-results-and-reports.md)** as PDF reports, CSV and JSON files or in an SQLite database.
- **Plain JSON** project and script files, well suited for version control.

Example reports: [PDF](docs/Prototype-001_2026-10-18_18-50-00.pdf) · [CSV](docs/Prototype-001_2026-10-18_18-50-00.csv)

## ATLab Analyzer

Reads the JSON files or the database written by ATLab and shows yield, the steps that fail most often, histograms, trends and process capability (Cp, Cpk). Results can be filtered and exported as CSV.
→ [ATLab Analyzer in the user guide](docs/user-guide/en/16-analyzer.md)

![ATLab Analyzer, Steps tab](docs/user-guide/en/images/Analyzer_Steps_en.png)

## ATLab Fixture Designer

Designs a bed-of-nails fixture for the Test Interface Adapter directly from a KiCad board (KiCad 6 or newer). Place probes, pins and push rods, wire them to the test hardware and let the built-in checks find mistakes. The output is a PDF build sheet and DXF, SVG and STEP files of the plates, including STEP models for 3D printing.
→ [ATLab Fixture Designer in the user guide](docs/user-guide/en/17-fixture-designer.md)

![ATLab Fixture Designer](docs/user-guide/en/images/Designer_Overview_en.png)

## Installation

Download the latest version from the [releases page](https://github.com/TobiasNetzer/ATLab/releases):

| Asset | Platform |
|-------|----------|
| `ATLab-setup-<version>.exe` | Windows (64-bit), installer |
| `ATLab-win-<version>.zip` | Windows, portable |
| `ATLab-linux-<version>.tar.gz` | Linux, portable |

The [.NET 11 Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) (x64) is required. See the [installation chapter](docs/user-guide/en/02-installation.md) for Linux serial port permissions, NI-VISA and JTAG probe drivers.

## Building from Source

ATLab is built with .NET and Avalonia UI. You need the **.NET 11 SDK** or newer.

```bash
git clone https://github.com/TobiasNetzer/ATLab.git
cd ATLab
dotnet build -c Release
dotnet run --project src/ATLab
dotnet run --project src/ATLab.Analyzer
dotnet run --project src/ATLab.FixtureDesigner
```

Alternatively, open `ATLab.slnx` in JetBrains Rider, Visual Studio 2026 or VS Code with the C# Dev Kit.

The PDF version of the user guide is built with a script, see the [user guide](docs/user-guide/en/README.md#pdf-version).

### Test data for the Analyzer

A generator writes synthetic result files of a production line, to try out the Analyzer without real test data:

```bash
dotnet run --project tools/ATLab.TestDataGenerator -- --output test-results --runs 1500 --days 21 --sort-by-verdict
```

The same `--seed` always gives the same files; `--help` lists all options.

## License

ATLab is licensed under the [GNU GPL v3](LICENSE).
