# 18. Troubleshooting

## The event log

Most problems are explained by a message in the **event log**. Open it with the info button at the left end of the status bar. Messages are listed newest first. Messages that reach the **Log Level** of the [settings](03-getting-started.md#settings) are also appended to the log file:

- Windows: `%LOCALAPPDATA%\ATLab\events.log`
- Linux: `~/.local/share/ATLab/events.log`

The file grows over time; you can delete it while ATLab is closed. Error messages in the step context start with *"Error in module '\<name\>', step \<n\>: …"*.

## Start-up and hardware

| Symptom | Cause / solution |
|---------|------------------|
| The Test Hardware Selector appears every time | The test hardware was not found on the last-used port. Check the USB cable, select the right port and click **Connect**. |
| `Failed to connect to COMx` | Port is in use by another program, or (Linux) missing permission — add your user to the `dialout` group. |
| `Initialization failed: …` | A device answered on the port but it is not a Test Interface Adapter, or its firmware does not respond. Check the port and power-cycle the adapter. |
| ATLab connects automatically, but I want the simulator | Unplug the test hardware before starting ATLab, then choose **Simulator**. |
| Status bar shows *No test hardware connected* | ATLab runs in simulator mode; relays and interfaces are not really switched. Restart with the test hardware connected. |

## Opening projects

| Symptom | Cause / solution |
|---------|------------------|
| Warning *Connected test hardware is missing required channels* | The project was made for test hardware with more channels. Don't save; open it with the right hardware or the simulator. |
| Scripts are missing in the script selector | The project's script folder does not exist on this computer. ATLab then creates an empty folder at that location (or falls back to the default folder) and logs a message. Point it to the right folder on the Scripting tab (**Change script folder**) and save the project. The steps keep their script and variable values meanwhile. Keeping the script folder inside the project folder avoids this. |
| *The project '…' was developed for the test hardware …, but … is connected.* (or *… but … is active.* in simulator mode) | The project targets a different test hardware, identified by its device ID (see [Target test hardware](05-projects.md#target-test-hardware)). Connect that hardware, or use its simulator. |
| *Image not found* / *File not found* | Referenced files were moved. Keep images and attachments in the project folder so relative paths work. |

## Instruments

| Symptom | Cause / solution |
|---------|------------------|
| Step shows `Timeout` | No (complete) answer within the timeout. Check the command (does it really return something?), increase **Timeout (ms)**, check the termination/framing settings. For serial devices with SCPI, use **LF Terminated** framing. |
| *Target Device ID … not found* | The step refers to a device that was deleted. Select a device again in the step. |
| *Device is required.* / *Script and Device are required.* | No target device (or script) selected in the step. |
| *TCP connection error* / *Connection timed out.* | Wrong IP address/port, instrument not on the network, firewall. Port 5025 is the usual SCPI socket port. |
| *VISA error: …* | NI-VISA not installed, wrong resource string, or instrument not visible in NI MAX. VISA is Windows-only. |
| *Failed to convert result '…'* | The answer is not a plain number. Enable [Response Processing](11-response-processing.md) to extract the value. |
| *Response too short: …* | The answer has fewer bytes than **Skip** + **Length** of the response processing. Check the answer under *Received Sequence*: a truncated answer points to the framing or timeout; otherwise correct Skip/Length. |
| *Numeric extraction … failed …* | The processed part is not in the expected format (e.g. a prefix left over, or too few bytes for `{byte:N}`). Adjust Skip/Length so that only the number remains, or put a match rule for the label in front of the extraction, e.g. `"Result=" {float}`. See [Response Processing](11-response-processing.md#reading-a-number-after-a-label). |
| *Invalid mask …* | The message names the part of the mask that was not understood, e.g. text without quotes or bytes separated by spaces. See [Mask syntax](11-response-processing.md#mask-syntax). |
| Answers are truncated | Serial **Chunk** framing returned early; the rest of the answer is discarded before the next command. Switch to **LF Terminated**, **CRLF Terminated** or **Timeout Based**. |
| Answers belong to the previous command | The device answers slower than the step's **Timeout (ms)**, and the late answer arrived after the next command was sent. Late answers that arrive *before* the next command are discarded automatically. Increase **Timeout (ms)** for the slow command. |
| Instrument ignores commands over VISA socket | Append a terminator explicitly, e.g. `{hex:0A}`. |

## Test steps

| Symptom | Cause / solution |
|---------|------------------|
| *Matrix Channel is not available.* | The step uses a matrix channel that the connected test hardware does not have. |
| *Interface not available* | The test hardware has no I²C/UART interface, or RS485 was selected (not supported for steps). |
| Step shows `NACK`, *I²C write failed: NACK received.* | Wrong address (7-bit, 0–127), DUT not powered, missing pull-ups, or wrong speed mode. |
| *Variable '…' does not exist.* | The step uses a variable that is not in the Runtime Variables table, e.g. after it was renamed or deleted, or because of a typing error. Correct the name in the step or add the variable. |
| *Failed to evaluate expression* | Syntax error (e.g. missing operand or parenthesis), an unsupported character such as `<`, or a variable that holds text instead of a number (e.g. `Timeout` or `NACK`; the message then names the variable). |
| *The applied expression … does not use the measured value* | The expression under [Apply Expression](08-building-test-sequences.md#apply-expression) must contain `{sys.Value}`. |
| *Failed to resolve lower limit …* (or upper limit, nominal value, delay) | A limit, nominal value or delay uses a variable that does not give a number, e.g. *Variable 'Reg' holds 'NACK', which is not a number.* Handle the failed step that wrote the variable with its Fail-Action. *The calculation divides by zero.* means that the divisor is 0. |
| *Unknown block …*, *… cannot be calculated*, *… is not ASCII …* | The command contains a typing error, a variable without a number or a special character. Nothing was sent; see [chapter 10](10-commands-variables-expressions.md#encoding-blocks). |
| Limits changed after entering the nominal value | Intended: limits are recalculated from the **Default Tolerance**. Enter the nominal first, then the limits. |
| Delay is much longer than expected | The delay is in **seconds**. Use `500ms` for half a second. |
| *Lower limit is greater than upper limit* | Fix the limits, typically when they are calculated from variables. |
| *Step … tries to jump to a step that does not exist or belongs to a disabled module* | The *Jump To* target was deleted, or its module is disabled (or not part of the run when only one module is executed, e.g. when starting from the selected step). Choose a new target or enable the module. |
| A runtime variable has an unexpected start value | Values assigned in a run persist into the next run. Reset the variable in an early step if needed. |
| External program fails with *The system cannot find the file specified* | The command is not run through a shell. Built-in commands (`dir`, `echo`, …), pipes and batch files need `cmd /c` (Windows) or `bash -c "…"` (Linux) in front. |
| Script step fails although its measured value is within the limits | A [response check](07-scripting.md#response-checks) of the script failed. Double-click the step to see in its [result details](08-building-test-sequences.md#result-details) which command failed and what it received; the same text is in the event log. Try the script in the [Script Runner](07-scripting.md#script-runner) to see every response. |

## Boundary scan

| Symptom | Cause / solution |
|---------|------------------|
| *The SEGGER J-Link library was not found* / *The FTDI D2XX library was not found* | Install the probe software (see [Installation](02-installation.md#optional-jtag-probe-drivers)) or copy the library into the ATLab program folder as shown in the message. No restart is needed. |
| *The installed J-Link DLL is not supported* / *The installed FTDI driver is not supported* | The file found is not a suitable probe library, e.g. a 32-bit DLL or a different file with the same name. Replace it with the library from the current vendor software. |
| *Could not open FTDI device* | The channel is used by another program or by the operating system's serial driver. Close the other program; on Linux unload `ftdi_sio`. |
| *TDO is stuck high* / *TDO is stuck low* | No chain answers: check the JTAG cable, the target power and the probe's target voltage reference. On FTDI adapters with buffers, set **ADBUS Value**/**ADBUS Direction** so the buffers are enabled. |
| Chain detection fails or gives changing results | Lower **TCK Frequency (kHz)**, shorten the cable, check TCK signal quality. |
| *Found … device(s), the project expects …* | Another board, an assembly variant, or a chip that is missing from the chain. The configuration is kept. If the board is right and the project is outdated, use **Adopt detected chain**. |
| *Device … instruction length unknown* | A chip has no BSDL file and its instruction length cannot be calculated. Assign the BSDL file or enter **Instruction Length** by hand. |
| *Instruction register is … bits, the devices add up to … bits* | The instruction lengths of the chips do not add up to the detected total. Check that each BSDL file belongs to the right chip in the right chain position. |
| IDCODE shown in red | The chip's IDCODE does not match its BSDL file — wrong file, different chip variant, or chips swapped in the chain. |
| Step fails with *Boundary scan chain: …* | The board in the fixture does not have the chain the project was set up for (wrong board, chip not powered, chain broken). The message names the difference, like the status line on the Boundary Scan tab. |
| *The scan chain does not respond as expected* | The chain was fine at first but is not any more: a chip lost its supply or was reset, or the JTAG connection is interrupted. Check whether a relay of the step switches the supply, and check the contacts of the fixture. The next step with boundary scan connects again. |
| *… share an output enable* | The chip switches these pins together, so one cannot be driven while the other is released. Drive both or use another pin. |
| *… cannot be driven* / *cannot be read* / *cannot be switched to Z* | The pin's boundary cell does not support the action, e.g. an input-only pin or an output without control cell. |
| Driven output does not show up on another pin | Other drivers on the net (chip in normal operation, pull resistors), or the pins are not connected. Put all chips on the net into EXTEST or SAMPLE and check the schematic. |
| *SCL is held low* | An I²C target stretches the clock (not supported), or SCL is shorted or has no pull-up. |
| *SDA is held low before the start* | SDA is shorted to GND, has no pull-up, or a device is stuck in an interrupted transfer. Switch its supply off and on. |
| *No ACK from 0x… for address …* | Wrong I²C address, device not powered, missing pull-ups on SCL/SDA, or SCL/SDA swapped in the bus setup. |
| Programming tool cannot open the J-Link | The test still holds the probe. Remove the pins and the test mode in the **Boundary Scan** panel of the **External Program** step; without them the step releases the probe. After single steps, press **Stop**. |

## Results and reports

| Symptom | Cause / solution |
|---------|------------------|
| No files are exported | Check that **Request Serial Number**, **Save Test Result** and at least one export format are enabled, every enabled format has an **output folder**, the run was started with **Start test execution**, and it ended as passed or failed (not canceled). With *Passed Only*, failed runs are not exported. |
| CSV opens in a single column | The file is tab-separated. Choose *Tab* as delimiter when importing. |
| Report generation is slow | A device marked *Include in Test Report* does not answer its identification query. Switch it on or untick the option. |
| Device shows `-` under Test Equipment | No identification query configured, or no answer. |

## ATLab Analyzer

| Symptom | Cause / solution |
|---------|------------------|
| ATLab or the Analyzer does not start after installation | The **.NET 11 Runtime** (x64) is missing. Install it from <https://dotnet.microsoft.com/download/dotnet/11.0>. |
| Files are reported as skipped | Click **… file(s) skipped** for the reason. Common: other JSON files in the folder (*Not an ATLab test result file*), databases of other programs (*not an ATLab result database*), damaged files, or files of a newer ATLab version (*Format version … is newer than the supported version*) — update the Analyzer. |
| No runs appear | Check that ATLab saves results for evaluation (**Export Result File for Evaluation (JSON)** or **Add Results to Database (SQLite)**), and reset the filters with the funnel button. |
| Histogram and trend show *No measured values* | The step produces no numeric value (e.g. a communication check) or only Timeout/NACK/No signal/Pin mismatch results. Its pass/fail counts are still in the table. |
| Cp and Cpk are empty | The step has fewer than two values, no spread, or equal lower and upper limits (a pass/fail check). |

## ATLab Fixture Designer

| Symptom | Cause / solution |
|---------|------------------|
| *… was saved by KiCad 5 or older* | Open the board in a current KiCad version and save it again. |
| *Board not found* when opening a fixture | The board file was moved or renamed. Select it at its new location; save the fixture to remember the new path. |
| A probe is reported as *no longer exists on the board* | The footprint was renamed or deleted in KiCad. Remove the probe and add it on the new pad. |
| *Covered by solder mask* | The pad has no solder mask opening on the side of the probe. Open the mask in KiCad (e.g. add `F.Mask`/`B.Mask` to the pad) or probe from the other side. |
| Pads appear on the wrong side | In the **Bottom** view the board is mirrored, as seen from below. Switch to **Top** to compare with KiCad. |
| **Export…** reports that the plates cannot be made | Holes overlap, are too close to the plate edge or a cut-out, or lie across the edge of a pocket. The Checks tab lists the problems. Fix the spacing of the probes, their types or the pins (see Checks), or enlarge the plate outline. |
| The plates above the board look mirrored in the CAM software | Intended: every plate file shows its plate from the side facing the board, the top probe plate and the pressure plate therefore from below. Mirror them in the CAM software if they are machined from the other side. |
| A tooling pin does not stay where it is placed | Tooling pins snap into the nearest hole of the board. Click on or next to a hole; without a hole nearby the pin is not placed. |
| Exporting as **3D print (STEP)** reports that no part is marked for it | On the Mechanics tab, tick **Include in 3D printing** for the type of at least one placed pin or push rod. |
| The outline from a DXF or SVG file is not used | Only closed contours count. The line below the outline settings names what was not used, e.g. lines that belong to no closed shape or lines that cross each other. Close the contour in the CAD program and split crossing lines at the crossing. |
| Many *on or near component* warnings | The clearance of the probe type is larger than the room on the board. Check the value against the probe data sheet, or move the test points in KiCad. |

## Control module

| Symptom | Cause / solution |
|---------|------------------|
| *No control module connected.* | Module not plugged in when the option was enabled. Plug it in and toggle **Enable Control Module** off and on. |
| *Lost connection to control module.* | The module was unplugged. Reconnect and toggle the option. |

## Resetting personal settings

Window position, theme, language, the *Simulation only* setting, the development mode password, last port and last project are stored in `settings.json` (see [File locations](19-reference.md#file-locations)). Close ATLab and delete the file to return to defaults; this also removes the development mode password. Projects and scripts are not affected.

If `settings.json` is damaged, ATLab starts with the defaults, notes this in the event log and keeps the damaged file as `settings.damaged.json` in the same folder.

If only the development mode password is forgotten, set `IsDevelopmentModePasswordEnabled` to `false` in `settings.json` instead (see [settings.json](19-reference.md#settingsjson)).
