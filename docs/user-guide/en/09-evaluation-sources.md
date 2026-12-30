# 9. Evaluation Sources

The **Evaluate** field of a step decides where its measured value comes from. Every source ultimately produces one number, which is then compared with the step's limits.

| Source | Produces | Editor panel | Response Processing |
|--------|----------|--------------|:---:|
| [None](#none) | no value, always passes | – | – |
| [Multimeter](#multimeter) | one reading of a multimeter | Multimeter | – |
| [Oscilloscope](#oscilloscope) | measurement calculated from a captured waveform | Oscilloscope | – |
| [Device Command](#device-command) | answer of a single command | Device Command | ✔ |
| [Script](#script) | answer of the script's *Evaluate* command | Script Configuration | ✔ |
| [Interface Command](#interface-command) | data read via the I²C/UART of the test hardware | Interface Command | ✔ |
| [Boundary Scan](#boundary-scan) | number of pins that do not have the expected level | Boundary Scan | – |
| [Boundary Scan Bus](#boundary-scan-bus) | data read from an I²C/SPI device or pin group emulated via boundary scan | Boundary Scan Bus | ✔ |
| [Boundary Scan Interconnect Test](#boundary-scan-interconnect-test) | number of faults in the connections between boundary scan pins | – | – |
| [User Confirmation](#user-confirmation) | `1` (Passed) or `0` (Failed) | – (uses Comment) | – |
| [User Input](#user-input) | number entered by the operator | – (uses Comment) | ✔ |
| [Expression](#expression) | result of a calculation | Expression | – |
| [File](#file) | number read from a file | File Path | ✔ |
| [External Program](#external-program) | process exit code or program output | External Program | ✔ (output only) |

## Special results

| Shown as | Meaning | Verdict |
|----------|---------|---------|
| *(empty)* with ✔ | Source **None** | Pass |
| `Timeout` | The instrument/interface did not answer within the timeout, or an oscilloscope did not trigger. The Fail-Action applies and the test continues. | Fail |
| `NACK` | An I²C device did not acknowledge (Interface or Boundary Scan Bus source). The Fail-Action applies and the test continues. | Fail |
| `No signal` | The oscilloscope's waveform has nothing to measure, e.g. no edges for a frequency. The Fail-Action applies and the test continues. | Fail |
| `Overflow` | Value ≥ 9.9 × 10³⁷ (the SCPI overload value, e.g. a DMM out of range) | Fail |
| *(empty)* with ✘ and an error in the event log | The step could not be executed (device not found, connection failed, parse error …). **The test stops** with status *Test Execution Failed*. | Fail |

A response that cannot be converted to a number — for example `OK` or `+1.23E+00 VDC` — is an execution error. Use [Response Processing](11-response-processing.md) to turn such answers into a number. Both `.` and `,` are accepted as decimal separator (`4,5` is 4.5); thousands separators are not supported.

---

## None

The step only switches relays, waits for its delay and optionally shows its comment. It always passes and shows no measured value. Typical uses: configuration steps, delays, operator instructions, connecting a stimulus before the next measurement.

## Multimeter

Takes one reading with a multimeter from the Device Manager. The device needs an [instrument profile](06-configuration.md#instrument-profile) of the kind multimeter; the connection can be serial, TCP/IP or VISA. For anything the editor does not offer, use a [Script](#script) step with the meter's own commands.

| Field | Description |
|-------|-------------|
| **Target Device** | Multimeter from the Device Manager. Only devices with a multimeter profile are listed. |
| **Function** | What is measured, e.g. DC voltage, resistance (4-wire) or temperature. Only the functions of the selected meter are offered. When the function changes, the step's unit is set to the function's unit (`V`, `A`, `Ω`, `Hz`, `s`, `F` or `°C`) if it is empty or one of these units. |
| **Range** | **Auto** or a fixed range of the meter. A fixed range is faster and avoids range switching during the measurement. After a change of function the range is Auto again. |
| Options | Depending on meter and function, e.g. **Integration (NPLC)**, **Input impedance**, **Auto zero**, **AC filter**, **Gate time**, **Measurement rate** or **Sensor** for temperature. A higher NPLC suppresses mains noise better but takes longer. |

**Order within the step**

1. Before the relays switch, the meter is put into the step's function, range and options. So it never measures in the wrong function, e.g. still in current mode, when the relays connect the signal.
2. The relays switch and the step delay runs.
3. One reading is taken and compared with the limits. An overload (`9.9E37`) shows as `Overflow`.

At the first multimeter step of a run, ATLab resets the meter with the profile's reset commands (`*RST` in the built-in profiles), so a run never depends on what was set on the meter before. If the meter does not answer in time or a step fails to read it, ATLab resets it again at the next multimeter step, so a late answer is not taken as the next result. The setup is only sent again when it changes; consecutive steps with the same setup only read.

The relay matrix switches the two measurement lines. For **Resistance (4-wire)**, route the sense lines through the STIM relays.

If the step fails, the [result details](08-building-test-sequences.md#result-details) list the commands sent to the meter and its answers.

## Oscilloscope

Captures a waveform with an oscilloscope from the Device Manager and calculates one measurement from it. The scope is only set up, armed and read out; ATLab calculates the measurement itself, so every scope gives the same result for the same waveform. The device needs an [instrument profile](06-configuration.md#instrument-profile) of the kind oscilloscope and a TCP/IP or VISA connection.

| Field | Description |
|-------|-------------|
| **Target Device** | Oscilloscope from the Device Manager. Only devices with an oscilloscope profile are listed. |
| **Evaluate previous capture** | Evaluates the waveform of the last scope step again instead of capturing a new one. This way several measurements (e.g. frequency, rise time and amplitude) come from one capture, one step each. The capture settings are then hidden. A run always starts without a previous capture. If the last scope step got no waveform, e.g. because of a missing trigger, this step shows `No signal`. |
| **Channel** / **Coupling** | Input channel and its coupling (DC or AC). |
| **V/div** / **Offset** | Vertical scale and offset in volts, e.g. `500m` or `1.2`. |
| **Time/div** / **Position** | Time base in seconds per division, e.g. `200u`, and the horizontal position (offset of the trigger point). |
| **Trigger** / **Slope** / **Level** | Edge trigger: source (channel or `EXT`), edge (Rising, Falling, Both) and level in volts. |
| **Mode** | **Normal** waits for the trigger. **Auto** also captures without one, e.g. for a DC level. |
| **Trigger timeout** | How long the step waits for the trigger, e.g. `5`. Without a trigger the step shows `Timeout`, and the scope is stopped. |
| **Arm scope** | **Before the stimulus**: the scope is set up and armed before the step switches its relays, so it captures what the stimulus causes, e.g. a power-up ramp. **After stimulus and delay**: the relays switch, the step delay runs, then the scope is armed, e.g. for a signal that is already running. |
| **Measurement** | What is calculated, see below. When the measurement changes, the step's unit is set to the measurement's unit (`V`, `s`, `Hz` or `%`) if it is empty or one of these units. |

ATLab resets the scope at the first scope step of each run, so no setting made on the scope can change the result. Set the probe attenuation per channel in the [Device Manager](06-configuration.md#instrument-profile); V/div, offset and trigger level are entered as voltages at the probe tip.

**Measurements**

| Measurement | Result |
|-------------|--------|
| **Maximum** / **Minimum** / **Peak-peak** | Highest value, lowest value and their difference |
| **Mean** / **RMS** | Mean value and true RMS value (including DC) of all samples |
| **Top** / **Base** / **Amplitude** | High and low level of a pulse signal and their difference. The levels are the most frequent values in the upper and lower half of the waveform, so overshoot and ringing do not count. For a signal without flat levels (sine, triangle) they are the maximum and minimum. |
| **Frequency** / **Period** | Mean over all complete periods in the record |
| **Rise time** / **Fall time** | 10 % to 90 % of the amplitude (between base and top), mean over all complete edges |
| **Positive pulse width** / **Negative pulse width** | Time between the 50 % crossings, mean over all complete pulses |
| **Duty cycle** | Positive pulse width divided by the period, in % |
| **Positive overshoot** / **Negative overshoot** | How far maximum or minimum go past top or base, in % of the amplitude |
| **Envelope (reference waveform)** | Number of points outside the tolerance band around the reference waveform, see below |

Edges cross the 50 % level. Noise around the level does not count as an extra edge: the signal has to pass 50 % ± 10 % of the amplitude. If the record does not contain enough edges for the measurement, the step shows `No signal`. The same happens for a flat signal: below 0.2 divisions peak-to-peak, ATLab treats the waveform as noise. For small signals, choose a finer **V/div**. Set the time base so that at least two periods are visible.

Two things can distort the result without a message:

- **Signal off the screen:** the scope cuts off everything outside its vertical range, so the maximum, for example, reads too low. Choose **V/div** and **Offset** so that the whole signal fits, including overshoot.
- **High spikes:** a spike much higher than the signal itself shifts top and base, and with them all measurements that use these levels.

A missing trigger or signal is what a faulty board does, so it is a test result and not an error: neither goes to the event log, and the run continues with the Fail-Action. The [result details](08-building-test-sequences.md#result-details) give the reason. For a missing trigger, they also list the commands sent to the scope.

**Envelope**

The envelope compares the waveform with a reference waveform taken from a good unit:

1. Select the measurement **Envelope (reference waveform)** and run the step on a good unit. Its waveform appears in the [scope view](14-running-tests.md#scope-view).
2. Click **Teach** in the scope view (development mode). The waveform becomes the reference waveform of the step and is saved with the project.
3. Set **Tolerance ±V** and **Tolerance ±t**. The band at each point spans the reference waveform within ± t, widened by ± V. A time tolerance keeps steep edges from failing because of trigger jitter.
4. Set both limits to `0` (no point may leave the band), or allow a few points.

Points outside the band are marked in red in the scope view. If the record is longer or shorter than the reference waveform, the points only one of them has count as outside, so teach again after changing the time base. A difference of one sample at each end is allowed, because the trigger point can lie between two samples. **Clear** in the step editor removes the reference waveform.

If the step fails, the [result details](08-building-test-sequences.md#result-details) list the commands sent to the scope and its answers, e.g. an error the scope reported after the setup.

## Device Command

Sends one command to a device — handy for quick, one-off queries without creating a script.

| Field | Description |
|-------|-------------|
| **Target Device** | Device from the Device Manager. |
| **Command** | Command text, e.g. `MEAS:VOLT:DC?`. Supports variables, encodings and expressions. |
| **Expect Response** | On: send and read the answer, which becomes the measured value. Off: just send; measured value is `0`. |
| **Timeout (ms)** | Maximum wait for the answer. |

## Script

Runs a script from the [script folder](07-scripting.md) on a device.

**Script Configuration panel**

| Field | Description |
|-------|-------------|
| **Target Device** | Device from the Device Manager, shown as `Name (resource)`. The × button clears it. |
| **Script** | Script from the script folder. Hover over an entry to see its description. The × button clears it. |
| **Variable / Value** | The script's variables with this step's values. When a script is first selected, its default values are copied in; edit them per step. |

Execution: all commands of the script are sent in order; the answer of the command marked **Evaluate** becomes the measured value. Commands with a [response check](07-scripting.md#response-checks) check their own answers; if one fails, the step fails even when the measured value is within the limits. Script variables are substituted first, then runtime variables, encodings and expressions are processed.

If the script later gains new variables, they are added to the step with their default values when the step is opened; variables removed from the script are dropped from the step.

## Interface Command

Communicates with the DUT through the Test Interface Adapter's isolated interfaces.

| Field | I²C | UART |
|-------|:---:|:---:|
| **Interface Type** | `I2C` | `UART` |
| **Address 0-127** | 7-bit slave address. Enter it as a decimal number or with `0x` prefix, e.g. `80` or `0x50`. | – |
| **Speed Mode** | 100 kHz, 400 kHz, 1 MHz | – |
| **Baud Rate / Data Bits / Parity / Stop Bits** | – | serial parameters (data bits 7 or 8) |
| **Termination** | – | appended to the command: NONE, LF, CR, CRLF |
| **Command** | bytes to write | bytes to send |
| **Read Bytes** | number of bytes to read (0–255) | number of bytes expected back (0–255) |
| **Timeout (ms)** | transaction timeout | transaction timeout |

The command is usually written with encoding blocks, e.g. `{hex:0A 1F}` to send the two bytes 0x0A 0x1F (see [chapter 10](10-commands-variables-expressions.md#encoding-blocks)).

**I²C behaviour**

- With a command and **Read Bytes** = 0: the bytes are written; the result is `1` if the slave acknowledged, `NACK` otherwise.
- With **Read Bytes** > 0: after the optional write, the given number of bytes is read. The received bytes go through response processing; a NACK on write or read gives `NACK`.
- Without response processing, the received bytes are interpreted as ASCII text. For binary registers, enable response processing with e.g. `{byte:2}`.
- A NACK is shown in the [result details](08-building-test-sequences.md#result-details) (*I²C write failed: NACK received.*) and written to the event log as a warning once the step has finished. A step that repeats on fail until the DUT answers stays quiet while it repeats and only warns if the last attempt was still not acknowledged.

**UART behaviour**

- The command (plus termination) is sent and **Read Bytes** bytes are awaited. If fewer arrive, the step shows it in the [result details](08-building-test-sequences.md#result-details) and logs it as a warning once the step has finished.
- With **Read Bytes** = 0, the measured value is `0`.

The interface must be available on the connected test hardware (see the Test Hardware tab); otherwise the step fails with *"Interface not available"*. RS485 is listed but not yet supported for test steps.

## Boundary Scan

Drives and checks pins of boundary-scan chips. The chain, the BSDL files and the user labels are set up on the [Boundary Scan tab](12-boundary-scan.md).

**Boundary Scan panel**

| Field | Description |
|-------|-------------|
| **Pin actions** / **Turn boundary scan off** | Mode of the step, see below. |
| Action table | One row per pin: **Device**, **Pin** (port and user label) and **Action**. Double-click an action to change it. |
| Add row | Choose device, pin and action, then click **+**. A pin is driven and checked at most once per step; adding it again replaces the existing action. JTAG and power pins cannot be selected. |
| **−** button | Removes the selected action. |
| Import button | **Take over from the Boundary Scan tab**: every output you changed from its safe value on the tab becomes a drive action, every pin with a user label and a read level becomes an expect action. |
| **Verify driven pins** | Also reads back every pin driven to `0` or `1` and counts a different level as mismatch, see below. |
| **Settle time (ms)** | Wait time between driving the outputs and reading the inputs. |

| Action | Effect |
|--------|--------|
| **Drive 0** / **Drive 1** | Drives the pin low or high. |
| **Drive Z** | Disables the output (only for pins whose output can be switched off). |
| **Expect 0** / **Expect 1** | Reads the pin and checks its level. |

**Execution**

1. All drive actions are applied. Chips with driven pins are switched to EXTEST, chips that are only read to SAMPLE.
2. After the settle time, all expect actions are read — and with **Verify driven pins** also the driven pins.
3. The measured value is the **number of mismatches**. Set the limits to `0 … 0`: the step passes when every pin has the expected level.

A step with drive actions only produces no value and always passes, like the source *None* — unless **Verify driven pins** is enabled. Pins that a step does not list keep their state from the previous steps.

For a failed step, the [result details](08-building-test-sequences.md#result-details) show which pins did not match, e.g. `U3 IO(5) (FAULT_N): expected 0, read 1`. When the step is finished and has failed, the mismatches are written to the event log once, e.g. *Module 'LED', step 3: U3 IO(5) (FAULT_N): expected 0, read 1*. A step that repeats until a condition is met — for example until the operator presses a button — logs nothing while it repeats, and nothing at all if it passes in the end.

**Verify driven pins** reads back each pin with *Drive 0* or *Drive 1* through its own input cell. A different level is reported as e.g. `U1 PB3 (LED_RED): driven 1, read 0`. This finds shorts to GND, VCC or another driver and broken output drivers. It does not find an open connection further along the net, because the driving pin still reads its own level — check the receiving pin with an expect action for that. Pins without input cell and *Drive Z* are not checked; an expect action for the same pin takes precedence over the read-back.

The probe is connected and the chain is checked at the first boundary scan step of the run. A chain that does not match the project, a device without BSDL file or a pin that cannot be driven or read is an execution error and stops the test.

**Turn boundary scan off** returns all chips to normal operation and releases the probe. Use it before steps that need the chips running normally or need the probe themselves, e.g. programming via the same J-Link with an [External Program](#external-program) step. A later boundary scan step reconnects automatically. See also [Boundary scan during test execution](12-boundary-scan.md#boundary-scan-during-test-execution).

Example — check that an LED is driven and its sense line follows:

| Step | Pin actions | Limits |
|------|-------------|--------|
| *LED on* | `U1 PB3 (LED_RED)`: Drive 1 · `U2 PA0 (LED_SENSE)`: Expect 1 | `0 … 0` |
| *LED off* | `U1 PB3 (LED_RED)`: Drive 0 · `U2 PA0 (LED_SENSE)`: Expect 0 | `0 … 0` |
| *Release for programming* | Turn boundary scan off | – |

## Boundary Scan Bus

Runs one transaction on a bus emulated through boundary scan pins: an I²C or SPI device, or a pin group. The buses are set up on the [Boundary Scan tab](12-boundary-scan.md#buses-view); the step works like an [Interface Command](#interface-command).

**Boundary Scan Bus panel**

| Field | Description |
|-------|-------------|
| **Bus** | Bus from the Boundary Scan tab, shown as `Name (Type)`. |
| **Address 0-127** | I²C only: 7-bit target address. Enter it as a decimal number or with `0x` prefix, e.g. `80` or `0x50`. |
| **Command** | Bytes to write, usually as encoding block, e.g. `{hex:10}`. Supports variables and expressions (see [chapter 10](10-commands-variables-expressions.md)). |
| **Read Bytes** | Number of bytes to read afterwards. |

| Bus type | Transaction |
|----------|-------------|
| **I²C** | Start, address + write, command bytes; then, if bytes are to be read, repeated start, address + read and the bytes; stop. A command followed by a read is a typical register read. |
| **SPI** | Chip select becomes active, the command bytes are sent, then **Read Bytes** bytes are clocked in while `0x00` is sent; chip select is released. |
| **Pin Group** | A command drives its value onto bit 0 … n (first byte = bits 0–7). A read releases the pins and reads their levels. |

**Result**

- With **Read Bytes** = 0: `1` when the transaction completed (I²C: acknowledged), `NACK` on an I²C NACK.
- With **Read Bytes** > 0: the received bytes go through [response processing](11-response-processing.md). Without response processing they are interpreted as ASCII text, so enable it for binary data, e.g. `{byte:2}` for a 16-bit register. A NACK gives `NACK`.
- On a NACK, the [result details](08-building-test-sequences.md#result-details) explain it, e.g. *No ACK from 0x51 for address 0x51 (write).* The explanation is written to the event log as a warning once the step has finished. A step can repeat on fail until a device answers without a warning on every repetition; it only warns if the last attempt was still not acknowledged.

Examples:

| Purpose | Bus | Address | Command | Read Bytes | Mask |
|---------|-----|---------|---------|-----------|------|
| Read 16-bit register 0x10 of an I²C device | I²C | `0x48` | `{hex:10}` | `2` | `{byte:2}` |
| Write two bytes to an EEPROM at address 0x00 | I²C | `0x50` | `{hex:00 12 34}` | `0` | – |
| Read the JEDEC ID of an SPI flash | SPI | – | `{hex:9F}` | `3` | `{byte:3}` |
| Read a 4-bit board ID strap | Pin Group | – | – | `1` | `{byte:1}` |

All signal changes of a transaction are sent to the probe in one transfer. I²C clock stretching is not supported; see [Speed and limitations](12-boundary-scan.md#speed-and-limitations).

## Boundary Scan Interconnect Test

Runs the interconnect test of the nets set up in the [Interconnect view](12-boundary-scan.md#interconnect-view) of the Boundary Scan tab. The step has no settings of its own.

- **Result:** the number of faults (opens, shorts, stuck nets). Set both limits to `0`. The [result details](08-building-test-sequences.md#result-details) list every fault, e.g. *Open on net /SDA: U5 pin 4 (SDA) does not see U3 pin 12 (PA3).*; a passed test shows how many nets were driven and checked.
- The step **fails without testing** if the project has no board, if no net is set to Drive, Expect 1 or Expect 0, or if the set-up has a problem shown in the Interconnect view (e.g. a pin that would drive against another output).
- The board view highlights the tested nets.

## User Confirmation

Shows the step's **Comment** in a dialog titled *Waiting for User Confirmation* with the buttons **Passed** and **Failed**. Clicking **Passed** yields `1`, **Failed** yields `0`. Set all limits to `1` so that only *Passed* passes.

An image added with the image button next to *Show Comment* (Advanced Settings) is shown in the dialog. With the [control module](14-running-tests.md#control-module) enabled, the green button answers *Passed* and the red one *Failed*.

## User Input

Asks the operator to enter a value — for example a reading from an analog gauge, a value from a handheld instrument, or a number printed on the DUT. Shows the step's **Comment** in a dialog titled *Waiting for User Input* with a text box and the buttons **Continue** and **Cancel**. The cursor is placed in the text box, so the operator can start typing right away.

- The entered value is the measured value and is compared with the limits like any other measurement.
- Both `.` and `,` are accepted as decimal separator (`1.5` and `1,5` both give 1.5). Thousands separators and SI prefixes (`k`, `m` …) are not supported — enter a plain number such as `4700` or `4.7e3`.
- With [Response Processing](11-response-processing.md) enabled, the entered text is processed like a device answer before it is converted, e.g. to extract the number from a scanned label such as `R=4.7`.
- Text that cannot be converted to a number is an execution error and stops the test.
- **Cancel** stops the test.

An image added with the image button next to *Show Comment* (Advanced Settings) is shown in the dialog. With the [control module](14-running-tests.md#control-module) enabled, the green button acts as **Continue** and the red one as **Cancel**.

## Expression

Calculates a value. The **Expression** field may contain numbers, runtime variables and operators, for example:

```text
{V_In} / {I_In}
({V_Out} - {V_Ref}) * 1000
0x3F & {Status}
```

The supported operators are listed in [chapter 10](10-commands-variables-expressions.md#expressions). Combined with *Assign Result to Variable*, expression steps can compute derived values, counters or flags. An expression that cannot be evaluated is an execution error. A division by zero gives `Overflow`.

To convert only the value a step measures itself, e.g. a shunt voltage into a current, use [Apply Expression](08-building-test-sequences.md#apply-expression) in that step instead.

## File

Reads a file and extracts a number from its content.

| Field | Description |
|-------|-------------|
| **File Path** | Path to the file. Use the browse button to pick it. Paths inside the project folder are stored relatively. |

Without response processing, the entire file content must be a number (e.g. a file containing `3.274`). Both `.` and `,` are accepted as decimal separator (`3,274` is also 3.274); thousands separators are not supported. With response processing you can cut a fixed-position value out of a larger file with **Skip**/**Length**, or simply check that the file contains a given text (see [Response Processing](11-response-processing.md)). A typical pattern is an External Program step that runs an external tool which writes its result into a file, followed by a File step that evaluates it.

## External Program

Runs a program on the test PC. By default the **exit code** is the measured value — `0` normally means success, so set the limits to `0 … 0`. With **Evaluate Output** the program's output is the measured value instead.

| Field | Description |
|-------|-------------|
| **Command** | Command line. May contain `{Variable}` references. The first word (or a `"quoted path"`) is the program, the rest are its arguments. |
| **Evaluate Output** | Off: the exit code is the measured value. On: the program runs without a window, its standard output is evaluated like a device response (with [Response Processing](11-response-processing.md) if configured) and must yield a number. A non-zero exit code fails the step; the error message contains the program's error output. |

The command is executed exactly as entered — there is no shell in between. To use shell features such as pipes, redirection, built-in commands (`dir`, `echo`, `type`) or batch files, call the shell yourself:

- **Windows:** `cmd /c <command>` runs the command and closes the window; `cmd /k <command>` keeps the window open — the step then waits until the operator closes it, and the exit code is that of `cmd`, not of your command.
- **Linux:** `bash -c "<command>"`. Use double quotes for arguments that contain spaces; single quotes are not supported. No terminal window is opened on Linux.

> **Terminal windows on Linux:** you can start any terminal emulator yourself, e.g. `gnome-terminal -- bash -c "./flash.sh; exec bash"`. The step then receives the exit code of the **terminal emulator**, not of your command: `gnome-terminal` and `ptyxis` return `0` immediately, before the command has even finished; `xterm` waits but usually returns `0` regardless of the result. If you need a visible window *and* a reliable result, let the command write its exit code to a file and evaluate it with a following [File](#file) step:
>
> ```text
> gnome-terminal --wait -- bash -c "./flash.sh; echo $? > exit.txt"
> ```
>
> `--wait` makes `gnome-terminal` block until the command has finished. Note that `{...}` is interpreted as an ATLab variable reference, so avoid bash syntax like `${VAR}` in the command.

The working directory is the project folder, so you can call scripts stored next to the project with relative paths. While the step waits, the status panel shows *Waiting for external application…*. Stopping the test run terminates the program and everything it started.

Examples:

```text
python flash_firmware.py --port COM7 --sn {SerialNo}
"C:\Program Files\SEGGER\JLink\JLink.exe" -CommanderScript program.jlink
cmd /c program_board.bat {SerialNo}
cmd /c type result.txt | findstr Voltage
```

The last example only makes sense with **Evaluate Output** and a response mask that cuts the number out of the matching line.
