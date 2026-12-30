# 6. Configuration Tab

The **Configuration** tab holds the project-wide setup. Everything here is saved in the project file.

![Configuration tab](images/Configuration_Tab_en.png)

It is divided into five panels:

- [Channel Labels](#channel-labels)
- [Device Manager](#device-manager)
- [Runtime Variables](#runtime-variables)
- [Project Settings](#project-settings)
- [Board and Nets](#board-and-nets)

---

## Channel Labels

Give the relay channels of the test hardware meaningful names, such as `GND`, `VIN 12V` or `TP12 3V3`. There are three columns:

| Column | Channels |
|--------|----------|
| **Matrix Channels** | Measurement matrix channels, selectable as Matrix H / Matrix L in each step |
| **Stimulation Channels** | Stimulation relays |
| **Ext Stimulation Channels** | External stimulation relays |

The number of rows matches the connected test hardware (or the simulator). The names appear in the relay selectors of the step configuration (displayed as `<number> <name>`), which makes sequences far easier to read and review. Leave a field empty if the channel is unused.

With **Use net names as channel labels** turned on, every channel is named after the net on its test hardware pins instead (assigned under [Board and Nets](#board-and-nets)):

- MEAS channels get their net,
- stimulation channels the net on Out (or, if there is none, on In),
- external stimuli the net on H (or on L).

Only the last part of the net path is used (`/SENSE/VREF` becomes `VREF`). When the nets change, the labels change with them; a channel without a net has no label. While the option is on, the label fields cannot be edited. Your own labels stay in the project and come back as soon as the option is turned off.

> **Tip:** In the matrix selector you can type the channel number on the keyboard to jump to it.

---

## Device Manager

The Device Manager lists the external devices that steps can talk to: instruments such as multimeters and power supplies, or a DUT with its own serial/TCP interface.

- **+** (**Add new device**) creates a device named `New Device` with interface *Serial Port*.
- **−** (**Remove device**) deletes the selected device.
- Select a device in the table on the right to edit it on the left. A long resource string ends with "…" in the table; hover over it to see it in full.

Steps refer to devices by an internal ID, so renaming a device does not break the steps that use it. Removing a device does: those steps then fail with *"Target Device ID … not found."*

### Common fields

| Field | Description |
|-------|-------------|
| **Device Name** | Name shown in the step editors and in the test report. |
| **Include in Test Report** | Lists the device under *Used Test Equipment* in the PDF report. |
| **Identification Query** | Command sent when a report is generated, for example `*IDN?`. The answer (manufacturer, model, serial, firmware) is printed in the report. Only used if *Include in Test Report* is enabled. |
| **Interface** | `Serial Port`, `TCP/IP` or `VISA`. The remaining fields depend on this choice. |

### Serial Port

| Field | Default | Description |
|-------|---------|-------------|
| **Port** | – | COM port (Windows) or `/dev/tty…` (Linux). The list shows the ports found on this computer. |
| **Baud Rate** | 115200 | |
| **Data Bits** | 8 | |
| **Parity** | None | |
| **Stop Bits** | One | |
| **Handshake** | None | |
| **Termination Character** | NONE | Appended to every command sent: `NONE`, `LF`, `CR` or `CRLF`. |
| **Framing Mode** | Chunk | How the end of a response is detected (see below). |
| **Timeout (ms)** | 100 | Only for *Timeout Based* framing: the silence period that ends a response. |

**Framing modes**

| Mode | A response is complete when … |
|------|-------------------------------|
| **Chunk** | … any data has been received (the first received block is the answer). Fast, but long answers may be cut. |
| **LF Terminated** | … a line feed (`\n`) arrives. Best for SCPI instruments over serial. |
| **CRLF Terminated** | … a `\r\n` sequence arrives. |
| **Timeout Based** | … no further byte has arrived for the configured *Timeout (ms)*. Good for binary protocols without terminator. |

### TCP/IP (raw socket)

| Field | Default | Description |
|-------|---------|-------------|
| **IP-Address** | – | e.g. `192.168.20.2` |
| **Port** | 5025 | 5025 is the usual SCPI-RAW port. |
| **Timeout (ms)** | 2000 | Connection timeout. |
| **Termination Character** | LF | Appended to every command. A response is complete when it ends with this character, or when no further data arrives for 100 ms. |

### VISA (Windows, requires NI-VISA)

| Field | Default | Description |
|-------|---------|-------------|
| **Resource** | – | VISA resource string, e.g. `USB0::0x1AB1::0x0588::DM3R123456::INSTR` or `TCPIP0::192.168.1.10::inst0::INSTR`. The list shows all USB, GPIB, serial (ASRL) and TCPIP resources found by NI-VISA. |
| **Timeout (ms)** | 2000 | VISA I/O timeout. |
| **Termination Character** | LF | Ends the responses that are read, and is appended to every command that does not already end with it. |

> **Note:** With `NONE`, VISA commands are written exactly as entered. If your instrument then needs a terminator (typical for `::SOCKET` resources), append it explicitly, e.g. `MEAS:VOLT?{hex:0A}`. See [Commands, Variables & Expressions](10-commands-variables-expressions.md#encoding-blocks).

### Instrument profile

Instruments of different makers use different commands. An instrument profile tells ATLab which commands an instrument family understands; with it, a device can be used by [Multimeter](09-evaluation-sources.md#multimeter) and [Oscilloscope](09-evaluation-sources.md#oscilloscope) steps. The field **Instrument profile** lists the built-in profiles and your own, each with its kind:

| Choice | Effect |
|--------|--------|
| **None** | The device is no instrument (default). Script and Device Command steps can still use it. |
| A built-in profile, e.g. **Rigol DM858 / DM858E (Multimeter)** | Commands for this instrument family, shipped with ATLab. The copy button next to it copies the profile into your profile folder, where you can adapt it. |
| An own profile, e.g. **Rigol DM858 / DM858E (Multimeter, own)** | A profile from your profile folder. |
| **Profile file** | A JSON file anywhere, e.g. on a network drive shared by several test stations. Pick it with the folder button; until then the previous profile stays in use. Files inside the project folder are stored relatively, so the project can be moved together with them. |

Built-in profiles are in the `InstrumentProfiles` folder next to `ATLab.exe`, and every update replaces them. Your own profiles go in `%LOCALAPPDATA%\ATLab\InstrumentProfiles`; the folder button next to the list opens it. Every JSON file there is listed. If one has the same file name as a built-in profile, it replaces that profile for every device that uses it. The project stores only the file name, so on another PC the device uses the profile of the same name there. A name that PC does not have is listed as *not found*, and a file that cannot be read as *invalid*. Changes to a profile apply at the next step.

Multimeters work over every interface; oscilloscopes need TCP/IP or VISA, because they send the waveform as a binary block.

With an oscilloscope profile, **Probe attenuation** appears below the profile, one field per channel, e.g. `10` for a 10:1 probe. The scope is reset at the start of each run, so ATLab sets the probe attenuation itself at every scope step, for the measured channel and the trigger channel. Empty fields count as 1:1. If the profile has no probe commands, the attenuation stays as set on the scope.

#### Multimeter profiles

| Profile | Multimeters | Notes |
|---------|-------------|-------|
| **Keysight Truevolt 34460A / 34461A** | Keysight 34460A, 34461A | |
| **Keysight Truevolt 34465A / 34470A** | Keysight 34465A, 34470A | Adds the 1 µA, 10 µA and 1 GΩ ranges and thermocouples. |
| **Keithley DMM6500** | Keithley DMM6500 | Needs the SCPI command set (not TSP), set on the meter under *System > Settings*. |
| **Rohde & Schwarz HMC8012** | R&S HMC8012 | No period. Temperature only with PT100/PT500/PT1000. |
| **Rigol DM858 / DM858E** | Rigol DM858, DM858E | The 10 A range needs the DM858; the DM858E ends at 3 A. |
| **Rigol DM3058 / DM3058E** | Rigol DM3058, DM3058E | Rigol's own command set: ranges are sent as index. No temperature, capacitance with auto range only. |
| **Siglent SDM3065X / SDM3055** | Siglent SDM3065X, SDM3055 | |
| **Siglent SDM3045X** | Siglent SDM3045X | No auto zero, AC filter or gate time. |

The step editor only offers the functions, ranges and options of the selected meter's profile.

**Multimeter profile file**

```json
{
  "kind": "multimeter",
  "name": "Rigol DM858 / DM858E",
  "reset": [ "*RST", "*CLS" ],
  "errorQuery": "SYST:ERR?",
  "read": "READ?",
  "readTimeoutMs": 5000,
  "maps": {
    "tempSensor": { "PT100_4W": "FRTD,385", "TC_K": "TC,K" }
  },
  "functions": {
    "DC_VOLTAGE": {
      "configure": [ "CONF:VOLT:DC" ],
      "autoRange": [ "VOLT:DC:RANG:AUTO ON" ],
      "range": [ "VOLT:DC:RANG {range}" ],
      "ranges": [ 0.1, 1, 10, 100, 1000 ],
      "options": {
        "nplc": { "values": [ "0.4", "5", "20" ], "default": "20", "commands": [ "VOLT:DC:NPLC {value}" ] }
      }
    },
    "TEMPERATURE": {
      "configure": [ "CONF:TEMP {sensor|tempSensor}", "UNIT:TEMP C" ],
      "options": {
        "sensor": { "values": [ "PT100_4W", "TC_K" ], "default": "PT100_4W", "commands": [] }
      }
    }
  }
}
```

(shortened; the built-in profile contains all functions)

| Key | Description |
|-----|-------------|
| `kind` / `name` | `multimeter`, and the name shown in the Device Manager and the logs. |
| `reset` | Sent once per test run, at the first multimeter step, so every run starts from a known state. |
| `errorQuery` | Read after the setup until it reports code `0`. An error stops the step with the meter's message. Leave it empty to skip the check. |
| `read` / `readTimeoutMs` | Query that triggers one reading and returns it, and how long to wait for it. Long integration and gate times are added to the timeout. |
| `functions` | One entry per function the meter offers: `DC_VOLTAGE`, `AC_VOLTAGE`, `DC_CURRENT`, `AC_CURRENT`, `RESISTANCE`, `RESISTANCE_4W`, `FREQUENCY`, `PERIOD`, `CAPACITANCE`, `TEMPERATURE`, `DIODE`, `CONTINUITY`. |
| `configure` | Commands that select the function. |
| `autoRange` / `range` / `ranges` | Commands for auto range and for a fixed range (`{range}` is the range value), and the ranges offered in the step editor. Without `range` the function only measures with auto range. |
| `read` (in a function) | Replaces the profile's `read` for this function. |
| `options` | Further settings of the function, each with its `values`, a `default` and the `commands` that set it (`{value}`). `labels` gives display texts for values, `unit` formats numeric values (e.g. `s` for a gate time). The options `nplc`, `rate`, `inputImpedance`, `autoZero`, `acBandwidth`, `aperture` and `sensor` get translated names; values such as `ON`, `OFF`, `SLOW` or `PT100_4W` translated texts. An option can also be used as placeholder in the function's commands, e.g. `{sensor}`. |
| `maps` | Translates values into the meter's words, as with oscilloscopes: `{sensor\|tempSensor}` sends the entry of the map `tempSensor`. |

Commands are sent in this order: `configure`, the range, then the options. The setup is only sent when it differs from the previous multimeter step or when a Script or Device Command step has talked to the meter in between; otherwise the step only reads, which saves a lot of time in long sequences.

> **Note:** The built-in multimeter profiles were written from the programming manuals and only tested against a simulated meter; the DMM6500 and DM3058 profiles also without their full manuals. If your meter rejects a command, the [result details](08-building-test-sequences.md#result-details) of the failed step show which one; correct it in your own copy of the profile.

#### Oscilloscope profiles

Built-in oscilloscope profiles:

| Profile | Scopes | Notes |
|---------|--------|-------|
| **R&S RTB2000** | R&S RTB2000 (RTB22, RTB24) | Probably also RTM3000 and RTA4000, which share the command set. |
| **R&S RTC1000** | R&S RTC1002 | 2 channels. Sets the offset as vertical position (`CHAN:POS`, ±4 divisions), because the RTC1002 rejects `CHAN:OFFS`. Reads the samples of the whole record (`DMAX`), not the screen points. |
| **Keysight InfiniiVision X** | Keysight InfiniiVision 1000X (including EDUX1052A/G), 2000X, 3000T and 4000X | Reads the full record (`:WAV:POIN:MODE RAW`). |
| **Rigol DS1000Z / MSO1000Z** | Rigol DS1054Z, DS1104Z and related models | Reads the 1200 screen points. No external trigger input. |
| **Rigol DHO800 / DHO900 / DHO1000** | Rigol DHO804, DHO814, DHO914, DHO1074 and related models | Reads the screen points with 16-bit resolution. `EXT` only on models with an external trigger input. |
| **Tektronix TBS1000C / TBS2000B** | Tektronix TBS1000C and TBS2000B | Trigger slope **Both** is not available. No error check, as with the MSO series. |
| **Tektronix MSO 4/5/6 Series** | Tektronix MSO44/46, MSO54/56/58, MSO64 | The trigger `EXT` is the AUX input. The probe attenuation is set as external attenuation, on top of what the scope reads from a TekVPI probe: leave it at 1 for those probes. These scopes have no error queue that fits ATLab's check, so a rejected command is not reported; the step then fails with a missing trigger or wrong values. |

For a scope that is not built in, copy a built-in profile into your profile folder, rename the file and change its commands following the scope's programming manual. Siglent, Owon, Hantek, UNI-T and GW Instek scopes cannot be described yet: they send the waveform header as a binary block, put text in front of the data or use their own data format.

**Oscilloscope profile file**

```json
{
  "kind": "oscilloscope",
  "name": "R&S RTB2000",
  "channels": 4,
  "reset": [ "*RST", "*OPC?", "*CLS" ],
  "probe": [ "PROB{channel}:SET:ATT:MAN {probe}" ],
  "configure": [
    "CHAN{channel}:STAT ON",
    "CHAN{channel}:COUP {coupling}",
    "CHAN{channel}:SCAL {verticalScale}",
    "TIM:SCAL {timeScale}",
    "TRIG:A:SOUR {triggerSource}",
    "TRIG:A:LEV{triggerSource|levelIndex}:VAL {triggerLevel}"
  ],
  "maps": {
    "coupling": { "DC": "DCL", "AC": "ACL" },
    "levelIndex": { "CH1": "1", "CH2": "2", "CH3": "3", "CH4": "4", "EXT": "5" }
  },
  "errorQuery": "SYST:ERR?",
  "arm": [ "*CLS", "SING", "*OPC" ],
  "armDelayMs": 100,
  "complete": { "query": "*ESR?", "mask": 1 },
  "stop": [ "STOP" ],
  "fetch": {
    "setup": [ "FORM REAL,32", "FORM:BORD LSBF" ],
    "header": { "query": "CHAN{channel}:DATA:HEAD?", "xStart": 0, "xStop": 1, "points": 2 },
    "data": "CHAN{channel}:DATA?",
    "format": "float32",
    "byteOrder": "little"
  }
}
```

(shortened; the built-in profile contains all settings)

| Key | Description |
|-----|-------------|
| `kind` / `name` / `channels` | `oscilloscope`, the name shown in the Device Manager and the logs, and the number of input channels offered in the step editor. |
| `reset` | Sent once per test run before the first scope step, so settings made on the scope (bandwidth limit, invert, averaging…) cannot change the result. A command ending in `?`, e.g. `*OPC?`, is queried: ATLab waits for the answer, at most `resetTimeoutMs` (default 10000). |
| `probe` | Sets the probe attenuation of a channel, sent before `configure` for the measured channel and the trigger channel. `{probe}` is the attenuation from the Device Manager (`10` for 10:1), `{probeGain}` its inverse (`0.1`). Leave it out to keep the attenuation set on the scope; then leave out `reset` too, because a reset clears it. |
| `configure` | Commands that set up the scope for a step. |
| `maps` | Translates the step's values into the scope's words. `{coupling}` uses the map `coupling` if there is one, `{triggerSource\|levelIndex}` uses the map `levelIndex`. |
| `errorQuery` | Read after the setup and before the readout until it reports code `0`. An error stops the step with the scope's message. Leave it empty to skip the check. |
| `arm` / `armDelayMs` | Commands that start a single acquisition, and a wait afterwards so the scope is ready for the trigger. |
| `complete` | Polled until the acquisition is done: `query` with `mask` (bit test of the numeric answer; with `"inverted": true` done when the bits are clear, e.g. a run bit) or, with `"mask": 0`, `text` (the answer contains this text). `pollIntervalMs` sets the polling interval. |
| `stop` | Sent if no trigger comes. |
| `fetch` | Readout: `setup` commands, `header` query with the positions of its fields, `data` query (an IEEE 488.2 binary block) and the sample `format` (`float32`, `int8`, `uint8`, `int16`, `uint16`) with `byteOrder`. `header.separators` gives the characters between the fields (default `,`). Raw integer formats are scaled with the header fields `yIncrement`, `yOrigin` and `yReference`: (raw − yReference) × yIncrement + yOrigin, or with `"yOriginInCounts": true` (raw − yOrigin − yReference) × yIncrement. `timeoutMs` (default 20000) limits the readout of long records. |

Placeholders in commands: `{channel}`, `{coupling}`, `{verticalScale}`, `{verticalOffset}`, `{timeScale}`, `{timePosition}`, `{triggerSource}`, `{triggerSlope}`, `{triggerMode}`, `{triggerLevel}`, in `probe` also `{probe}` and `{probeGain}`. Numbers are written with a decimal point. `{-verticalOffset}`, `{-timePosition}` and `{-triggerLevel}` send the negated value, for scopes that count the other way. `{verticalPosition}` gives the offset as vertical position in divisions (−offset ÷ V/div), for scopes that only have a position setting.

> **Note:** The built-in profiles were written from the programming manuals and only tested against a simulated scope. Check the sign of offset and position on your scope. If your scope rejects a command, the [result details](08-building-test-sequences.md#result-details) of the failed step show which one; correct it in your own copy of the profile.

### Connection handling

ATLab opens the connection to a device the first time a step needs it and keeps it open for the rest of the run, also while other steps talk to other devices. It reconnects when the device configuration has changed, and it releases all devices at the end of each test run. Two devices on the same port or resource share it: opening one closes the other. TCP/IP devices with the same address but different ports each keep their own connection.

---

## Runtime Variables

Runtime variables are named values that live for the duration of a session. Use them to

- parametrise commands and limits (e.g. `{V_Supply}`),
- store a measured value from one step and reuse it in a later step,
- compute derived results with an **Expression** step.

| Column | Description |
|--------|-------------|
| **Variable Name** | Letters, digits and `_` only. Spaces are converted to `_`, other characters are removed automatically. Every name can be used only once; an empty or already used name goes back to the previous one. |
| **Initial Value** | The value the variable starts with. |

Add and remove variables with **+**/**−** or the context menu.

When you rename a variable, steps that use it under **Assign Result to Variable** follow the new name. References such as `{Name}` in commands, limits and expressions must be changed by hand; a step that still uses the old name stops the test with an execution error.

**Lifetime of values**

- When a project is opened, or when you edit the Runtime Variables table, all variables are reset to their initial values.
- A step with **Assign Result to Variable** overwrites the value during a run (see [Building Test Sequences](08-building-test-sequences.md#advanced-settings)).
- Values written during a run are **kept for the next run** until the project is reopened or the table is edited. If a sequence relies on a variable starting at its initial value every time, set it explicitly in an early step (for example an Expression step that assigns a constant).

How to reference variables is explained in [Commands, Variables & Expressions](10-commands-variables-expressions.md).

---

## Project Settings

### Test Execution Settings

| Setting | Description |
|---------|-------------|
| **Request Serial Number** | Before **Start test execution** and **Start continuous test execution**, the operator must enter a serial number. |
| **Save Test Result** | Exports results automatically after each completed run. Only available when *Request Serial Number* is enabled, because the serial number is part of the file name. |
| **Always / Passed Only** | Export after every run, or only after passed runs. |
| **Sort into Pass / Fail Subfolders** | Writes the files of passed runs to the subfolder `Pass` and of failed runs to `Fail` in the folder of each format (see [Folders](15-results-and-reports.md#folders)). |
| **Export Test Data (CSV)** | Writes a tab-separated data file. |
| **Export Result File for Evaluation (JSON)** | Writes the results together with run, project, DUT and equipment metadata for evaluation tools (see [JSON result file](15-results-and-reports.md#json-result-file)). |
| **Export Test Report (PDF)** | Writes a formatted test report. |
| **Include oscilloscope waveforms** | Below *Export Test Report (PDF)*: adds the waveform of every [Oscilloscope](09-evaluation-sources.md#oscilloscope) step to the report. On by default. |
| **Show failed steps on the board** | Below *Export Test Report (PDF)*: adds a picture of every failed step on the board to the report (see [Test report](15-results-and-reports.md#pdf-test-report)). Needs a board in the project. |
| **Board layers…** | What the board pictures in the report show, see [Board pictures in the report](#board-pictures-in-the-report). |
| **Add Results to Database (SQLite)** | Separate from the file exports: adds every run to one database file, regardless of **Sort into Pass / Fail Subfolders**. Click **…** below the checkbox to select an existing database or enter a name for a new one. Use a local file, not a network share (see [Result database](15-results-and-reports.md#result-database)). |
| **Output folder** | Appears below each enabled export format: the folder for the files of this format, e.g. the PDF reports on a network share and the JSON files in a folder for evaluation. Every enabled format needs a folder; several formats can use the same one. Click **…** to choose. Created if it does not exist. |

Details on the exported files: [Test Results & Reports](15-results-and-reports.md).

#### Board pictures in the report

**Board layers…** sets up the board pictures of failed steps in the PDF report:

- **View**: with **Automatic**, every step is shown from the side that holds most of the copper of its nets. **Top** or **Bottom** always shows that side.
- The layer list has two columns: layers ticked under **Top** appear in pictures of the top side, layers under **Bottom** in pictures of the bottom side. The arrows change the order (what is at the top of the list is drawn on top), the swatch changes the color and the slider the opacity. Layers on the far side of the board are drawn dashed.
- **Show all** / **Hide all**, **Default style** and **Default order** reset the list. **Save as default** uses these layers for new projects and projects without a choice of their own; **Load default** takes over the layers saved as default.

The choice is saved in the project. The nets of the steps are drawn in the colors of the [board view](14-running-tests.md#board-view).

### Control Devices

| Setting | Description |
|---------|-------------|
| **Enable Control Module** | Connects the USB control module (Start/Stop buttons with status LEDs). See [Running Tests](14-running-tests.md#control-module). |

### Serial Number Validation

When **Enable Serial Number Validation** is on, the **Start** button of the serial-number dialog is only enabled if the entered text matches all non-empty rules:

| Rule | Example | Matches |
|------|---------|---------|
| **Length** | `10` | exactly 10 characters (`0` or empty = any length) |
| **Starts With** | `PB-` | `PB-2026001` |
| **Ends With** | `-A` | `…-A` |
| **Contains** | `2026` | anything containing `2026` |

Checks are case-sensitive.

### General Settings

| Setting | Default | Description |
|---------|---------|-------------|
| **Default Tolerance (%)** | 10 | When you enter a nominal value, the lower and upper limits are set to nominal −/+ this percentage. Comma and point both work as decimal separator. |
| **Displayed Decimal Places** | 3 | Number of decimals shown for measured values. Trailing zeros are omitted. More decimals are shown where rounding would mislead: a value just outside a limit is not shown as the limit, and a small value not as `0`. |

---

## Board and Nets

This section holds the KiCad board of the device under test and the net on every pin of the test hardware's DUT connector. Both are used by the [board view](14-running-tests.md#board-view) of the Test Execution tab. Both are optional; a project without a board works as before.

| Element | Effect |
|---------|--------|
| **Board** | Folder button: choose the `.kicad_pcb` file (KiCad 6 or newer). Refresh button: read it again, e.g. after a change in KiCad. × button: remove the board from the project; the nets stay. |
| Status line | The loaded board with its number of footprints and nets, or why it could not be read. |
| **Import fixture…** | Takes over board, nets and probe positions from a fixture file of [ATLab Fixture Designer](17-fixture-designer.md) (`.atlabfix`). Every pin that a probe is wired to gets the net of the probe's pad. ATLab then asks whether the nets should also become the [channel labels](#channel-labels), following the same rules as **Use net names as channel labels**. While that option is on, ATLab does not ask. |
| **Clear nets** | Removes the nets and probes of all pins. |
| **Assigned only** | Lists only pins with a net. |
| Table | Every pin of J101 with its resource (e.g. pin `c7` is `MEAS 7`) and its net. Type the net or pick it from the suggestions, which list the nets of the board. A net the board does not have is marked *not on the board*; upper and lower case count. **Probes** shows the probes of an imported fixture on the pin. |

The board is stored with a path relative to the project file, together with a checksum of the file. If the board file changes later, e.g. a new revision with other nets, the status line and the board view say so. Check the nets of the pins, especially those marked *not on the board*, then click **Nets checked**; this makes the current file the new reference.
