# 8. Building Test Sequences

Test sequences are built on the **Test Execution** tab with **development mode** enabled (wrench button at the right end of the toolbar). In development mode the configuration panels appear to the right of the step list.

![Test Execution tab in development mode](images/Testing_Tab_en.png)

## Modules

A project is divided into **modules**, e.g. *Power Supply*, *Programming* or *LED Test*. Each module has its own list of test steps. The **Modules** panel to the left of the step list shows all modules of the project; click a module to show its steps.

| Element | Meaning |
|---------|---------|
| Checkbox | Includes the module in test execution. Disabled modules are shown dimmed and are skipped completely. |
| Spinner / ✔ / ✘ | A spinning icon while the module is running, otherwise the result of the module after a run (✘ if any executed step failed). |

In development mode the panel offers buttons to **add**, **remove**, **move up / down** and **duplicate** modules, plus fields for the selected module's **name** and **description** (the description is shown as tooltip in the list). A project always contains at least one module. Enabling or disabling modules is only possible in development mode.

Modules are executed in list order, and the steps of all enabled modules form one continuous sequence. Step numbers start at 1 in every module.

To move steps to another module, cut them, select the target module and paste them.

## The step list

| Column | Content |
|--------|---------|
| **No.** | Step number. The coloured stripe on the left shows the step's *Accent Color*. |
| **Name** | Step name. |
| **Lower Limit / Nominal Value / Upper Limit** | Limits, formatted with the step's unit and SI prefix (e.g. `10,8V`, `1,3mA`). |
| **Measured Value** | Result of the last run; green when passed, red when failed. Can also show `Timeout`, `NACK`, `No signal`, `Pin mismatch` or `Overflow`. Some steps have [result details](#result-details), e.g. the pins that did not match or an I²C NACK. |
| **Deviation** | Deviation from the nominal value in percent. |
| **Result** | ✔ or ✘ after the step has been executed. An ⓘ next to it marks a step with result details. |

Ignored steps are shown dimmed. Columns can be resized and reordered; the list cannot be sorted. If the columns don't fit, e.g. on small displays, the list scrolls horizontally. Editing is disabled while a test runs.

### Result details

Some steps report more than their measured value: the pins of a boundary scan check that did not match, an I²C NACK, a failed response check of a script, the faults of an interconnect test or the value before a [conversion](#apply-expression). Such a step shows an ⓘ in the **Result** column.

**Double-click** the step to open **Result details**. The dialog lists all messages of the step's last run; you can select the text, and **Copy** puts all of it on the clipboard. In development mode the context menu entry **Show result details** opens the same dialog. While a test runs, the dialog cannot be opened.

The details are also written to the event log and to the [test results](15-results-and-reports.md). If the value before a conversion is the only detail, it is not logged.

### Selecting several steps

Use `Ctrl`+click and `Shift`+click to select multiple steps. The configuration panel shows the step you clicked last. **Any change you make there is applied to all selected steps** — a quick way to set the same unit, delay, device or relay state for a whole block of steps.

Only the field you change is applied. Ticking one relay, for example, switches that relay in every selected step and leaves the other relays of each step as they are.

## Editing commands

| Toolbar button | Context menu | Shortcut | Action |
|----------------|--------------|----------|--------|
| **Add a new test step** (`+`) | Add | `Insert` | Inserts a new step after the selection (or at the end). |
| **Remove selected test steps** (`−`) | Remove | `Delete` | Deletes the selected steps. |
| **Move selected test step up / down** (↑ / ↓) | Move Up / Move Down | | Moves the selected step by one position within its module. Disabled when the step is already first (up) or last (down). |
| **Duplicate selected test steps** | Duplicate | `Ctrl+D` | Inserts copies directly after the selection. |
| **Cut selected test steps** | Cut | `Ctrl+X` | Removes the steps and keeps them for pasting. |
| **Copy selected test steps** | Copy | `Ctrl+C` | Copies the steps. |
| **Paste test steps** | Paste | `Ctrl+V` | Inserts the copied/cut steps after the selection. |
| | Toggle breakpoint | `Ctrl+B` | Sets or removes a [breakpoint](14-running-tests.md#breakpoints) on the selected steps. |
| | Remove all breakpoints | | Removes the breakpoints in all modules. |
| | Show result details | double-click | Shows the [result details](#result-details) of the selected step. |

Steps are renumbered automatically within their module. Copies get new internal IDs, so *Jump To* targets in copied steps still point to the original steps. When a whole module is duplicated, jumps between steps inside that module are redirected to the copied steps.

---

## Test Step Configuration

The top panel on the right edits the basic properties of the selected step. If no step is selected, e.g. in an empty module, all panels are disabled and show default values. Panels can be collapsed with the arrow in their header; ATLab remembers which panels are open.

### Name, limits and unit

| Field | Description |
|-------|-------------|
| **Name** | Free text, shown in the list and in reports. |
| **Lower Limit** | Smallest value that passes. |
| **Nominal** | Expected value; used for the deviation. |
| **Upper Limit** | Largest value that passes. |
| **Unit** | Unit symbol such as `V`, `A`, `Ohm`, `Hz`. Used for display and when parsing entered values. |

A step **passes** when `Lower Limit ≤ measured value ≤ Upper Limit`. Value and limits are compared with 15 significant digits, so tiny floating-point errors (e.g. `0.1 + 0.2` giving `0.30000000000000004`) do not turn a value that equals a limit into a failure. The **deviation** is `(measured − nominal) / nominal × 100 %`; if the nominal is 0, there is no deviation and the field stays empty.

**Entering values**

- SI prefixes are understood: `p` (10⁻¹²), `n` (10⁻⁹), `u` or `µ` (10⁻⁶), `m` (10⁻³), `k` (10³), `M` (10⁶), `G` (10⁹). Examples with unit `V`: `3.3`, `3.3V`, `500mV`, `0.5`.
- An SI prefix takes priority over a unit in the wrong case: with unit `N`, `5n` means 5 nN, and with unit `K`, `5k` means 5000 K.
- Both `.` and `,` are accepted as decimal separator.
- If an entry is not a number, the field returns to its previous value. An empty field counts as `0`.
- When you enter a **Nominal** value, the lower and upper limits are recalculated from the project's **Default Tolerance**, also when it was a variable before (e.g. nominal `12` with 10 % → `10.8` … `13.2`). Enter the nominal value first, then adjust the limits.
- A literal lower limit cannot be greater than the nominal value, and a literal upper limit cannot be less than it; ATLab corrects such entries.
- To check for an exact value, set all three to the same number (e.g. `1` for a user confirmation or a match).

**Display of units**

Values are displayed with an automatic SI prefix (`0.0013 A` → `1,3mA`). If you put the unit in braces, e.g. `{°C}` or `{rpm}`, the prefix scaling is disabled and the value is shown with the unit text.

**Variables in limits**

Limits, nominal value and delay can reference runtime variables, e.g. `{V_Ref}` or an expression such as `{expr:{V_Ref}*1.05}`. They are resolved each time the step runs. Automatic tolerance calculation is skipped when any of the three values contains a variable. See [chapter 10](10-commands-variables-expressions.md).

### Delay

Wait time between switching the relays (and setting the [boundary scan pins](#boundary-scan-pins)) and acquiring the value, for settling. The value is in **seconds** unless you give a prefix: `0.5`, `500ms`, `2`, `2s`. Delays longer than one second show a progress bar labelled *Waiting…*.

### Evaluate

Selects the [evaluation source](09-evaluation-sources.md): **None**, **Multimeter**, **Oscilloscope**, **Script**, **Device Command**, **Interface Command**, **External Program**, **User Confirmation**, **User Input**, **Expression**, **File**, **Boundary Scan Bus** or **Boundary Scan Interconnect Test**. The matching editor panel appears below.

### Comment

Text for the operator. It is shown in a dialog when *Show Comment* is enabled, when the pass/fail action is *Show Comment*, and as the question for *User Confirmation* and *User Input* steps. The comment may contain `{Variable}` references, which are replaced by their current value.

---

## Advanced Settings

Click **Advanced Settings** to expand.

| Setting | Description |
|---------|-------------|
| **Ignore Step** | The step is skipped during execution and omitted from exports. Useful for temporarily disabling a step. |
| **Exclude from Export** | The step runs and counts for pass/fail, but is not written to CSV, PDF, JSON or the database (e.g. setup steps). |
| **Accent Color** | Colour of the stripe next to the step number. Use it to group steps visually. |
| **Show Comment** | Before the step executes, the comment is shown in a dialog with **Continue** / **Cancel**. Cancel aborts the test. Use the image button next to it to add a picture (PNG, JPG, BMP, GIF, WEBP) to the dialog — e.g. a photo showing where to connect a probe. For *User Confirmation* and *User Input* steps the checkbox is disabled, because their dialog already shows the comment; the image is shown in that dialog. |
| **Apply Expression** | Expression that converts the measured value before it is evaluated, e.g. a shunt voltage into a current. See [Apply Expression](#apply-expression). |
| **Assign Result to Variable** | After execution, the measured value is written to the selected runtime variable. For a [User Input](09-evaluation-sources.md#user-input) step, **Assign Text as Entered** writes the entered text instead. `Timeout`, `NACK`, `No signal`, `Pin mismatch` and `Overflow` are written as text; using such a variable in a calculation or limit stops the test (see [chapter 10](10-commands-variables-expressions.md#variables)). |

### Apply Expression

Converts the measured value within the same step, without a separate *Expression* step. `{sys.Value}` stands for the value the step has measured; runtime variables and all [operators](10-commands-variables-expressions.md#expressions) can be used as well.

**Example – current through a 0.1 Ω shunt:**

| Setting | Value |
|---------|-------|
| Evaluate | Multimeter, DC voltage |
| Apply Expression | `{sys.Value} / 0.1` |
| Unit | `A` |
| Limits | in ampere, e.g. `0.09` … `0.11` |

- Limits, deviation, display, export and *Assign Result to Variable* use the converted value. The [result details](#result-details) show the value before the conversion.
- Enter the unit of the converted value yourself. Selecting another multimeter function or oscilloscope measurement sets the unit to match that measurement again.
- `Timeout`, `NACK`, `No signal`, `Pin mismatch` and `Overflow` are not converted. A division by zero gives `Overflow`.
- An invalid expression, or one without `{sys.Value}`, is an execution error and ends the test.
- The field is not available for *None* and *Expression* steps. Use an [Expression](09-evaluation-sources.md#expression) step to calculate with the results of several steps.

### Pass-Action and Fail-Action

After evaluation, ATLab applies the **Pass-Action** if the value is within limits, otherwise the **Fail-Action**. Each action offers:

| Option | Effect |
|--------|--------|
| **Continue** | Go to the next step (default). |
| **Repeat** | Execute the same step again. Useful for "wait until" loops, e.g. repeat on fail until a voltage has settled. |
| **End Test** | Stop the sequence after this step. The run is evaluated normally. |
| **Jump To** | Continue with the step selected in the drop-down (forwards or backwards). The target can be in any module; the drop-down lists steps as *Module / No.: Name*; hover an entry to see the full text. |
| **Show Comment** | Show the comment in a dialog, then continue with the next step. With **Include Result**, the dialog also shows the measured value and its pass/fail state. **Cancel** aborts the test. |
| **Invert Result** | Flips the step's verdict *after* the action has been chosen. In the Fail-Action this means "a value outside the limits counts as pass"; in the Pass-Action, "a value inside the limits counts as fail". |

Notes:

- A repeating step can be ended manually with the **Continue test execution** button in the toolbar (or `Enter`). The sequence then proceeds with the next step.
- Without a delay, repeated steps run as fast as possible (with a minimal pause to keep the UI responsive). Add a delay to limit the polling rate.
- Jumping to a deleted or ignored step, or to a step in a disabled module, logs an error, marks the step as failed and ends the test.
- Each repetition overwrites the previous result; only the final one counts. This also applies to attempts that end with `Timeout`, `NACK`, `No signal` or `Pin mismatch`.
- An execution error (e.g. a device that cannot be reached) ends the test without applying the Fail-Action, so it is never inverted into a pass.

**Example – wait for a supply to come up (max. ~10 s):**

| Step | Evaluate | Limits | Delay | Fail-Action |
|------|----------|--------|-------|-------------|
| 5 *Wait for 3V3* | Script *Query DC Voltage* | 3.2 … 3.4 V | 0.5 s | Repeat |

Combine with a counter variable and a jump if you need a hard timeout.

---

## Relay routing

Three panels set the Test Interface Adapter's relays **for the selected step**. When a step starts, exactly this configuration is applied; when the test ends (or is stopped), all relays are cleared.

### Matrix Channels

| Control | Description |
|---------|-------------|
| **Matrix H** | Channel connected to the high side of the measurement bus. |
| **Matrix L** | Channel connected to the low side. |
| Swap button | **Swap channels** — exchanges H and L. |
| Probe button | **Enable external probe** — routes the external probe instead of a matrix channel. |

Choose **Off** to leave a side unconnected. The list shows channel numbers with their custom names. If a step refers to a channel that the connected test hardware does not have, the step fails with *"Matrix Channel is not available."*

### Stimulation Channels / External Stimulation Channels

One checkbox per relay. Tick the relays that must be closed during this step. Channel names from the Configuration tab are shown next to the numbers.

> **Tip:** To keep a stimulus (e.g. supply voltage) active over many steps, select all those steps and enable the relay once — the change is applied to the whole selection.

## Boundary scan pins

If the project has a [boundary scan chain](12-boundary-scan.md), every step has a **Boundary Scan** panel below the relays, whatever its evaluation source. It drives and checks pins of the chips on the board, for example to switch on an LED and measure its current in the same step.

The pins **belong to the step, like the relays**: a step drives exactly the pins it lists, nothing is carried over from earlier steps. A pin with the same setting in consecutive steps stays driven without interruption.

| Field | Description |
|-------|-------------|
| **Test mode** | One button per chip, see [Test mode](#test-mode). |
| Action table | One row per pin: **Device**, **Pin** (port and user label) and **Action**. Double-click an action to change it. |
| Add row | Choose device, pin and action, then click **+**. A pin is driven and checked at most once per step; adding it again replaces the existing action. JTAG and power pins cannot be selected. |
| **−** button | Removes the selected action. |
| **Verify driven pins** | Also reads back every pin driven to `0` or `1`, see [Pin check](#pin-check). On by default. |
| **Settle time (ms)** | Wait time between setting and checking the pins. |

| Action | Effect |
|--------|--------|
| **Drive 0** / **Drive 1** | Drives the pin low or high. An open-drain output cannot drive high: with *Drive 1* it releases the pin to its pull-up. |
| **Drive Z** | Disables the output (only for pins whose output can be switched off). |
| **Expect 0** / **Expect 1** | Reads the pin and checks its level. |

Some chips switch several pins with one shared output enable. If a step drives one of them and sets another to *Drive Z*, the panel shows the conflict in red and the step is not executed.

### Test mode

A chip either runs its firmware or is in **test mode**, where the boundary register controls its pins (EXTEST). By default all chips run normally, so functional tests need no setting.

- As soon as a step drives a pin of a chip, the chip is in test mode. Its button is on and locked. All pins the step does not list are at the **safe values** of the BSDL file, which usually means that the outputs are switched off.
- Click the button to hold a chip in test mode without driving a pin, e.g. to measure on a net while the firmware must not drive it.
- An *Expect* action alone does not hold the chip: the level is read while the firmware runs. Switch the button on if the level should be read in test mode.
- A chip that is in test mode in consecutive steps stays there without interruption. A step without test mode lets it run again.

> **Note:** Whether the firmware continues, restarts or needs a reset after test mode depends on the chip. If a functional test follows, plan a reset or a delay if necessary.

### Order within a step

1. Pins and chips that the step no longer needs are released.
2. The relays switch.
3. The pins are set.
4. After the **settle time**, the pins are checked.
5. The step's **Delay** runs, then the value is measured.

The chain must have its supply when the pins are set. If a relay switches the supply on, do that in an earlier step with a delay that is long enough.

### Pin check

The step checks all *Expect* actions and, with **Verify driven pins**, all pins with *Drive 0* or *Drive 1*. If a level is wrong, the step fails with the result `Pin mismatch` and nothing is measured. The [Fail-Action](#pass-action-and-fail-action) applies, so a step can repeat until a pin has the expected level, e.g. until the operator presses a button.

The [result details](#result-details) show the pins, e.g. `U3 IO(5) (FAULT_N): expected 0, read 1` or `U1 PB3 (LED_RED): driven 1, read 0`. They are written to the event log once, when the step has finally failed.

To check pins without measuring anything, choose the evaluation source **None**: the step passes if all pins match.

**Verify driven pins** finds shorts to GND, VCC or another driver and broken output drivers. It does not find an open connection further along the net, because the driving pin still reads its own level. For that, check the receiving pin with an expect action. Pins without input cell and *Drive Z* are not checked; an expect action for the same pin takes precedence.

Example — check an LED driver, measure the LED current, then test the running firmware:

| Step | Evaluate | Boundary Scan panel |
|------|----------|---------------------|
| *LED sense* | None | `U1 PB3 (LED_RED)`: Drive 1 · `U2 PA0 (LED_SENSE)`: Expect 1 |
| *LED current* | Multimeter | `U1 PB3 (LED_RED)`: Drive 1 |
| *Firmware version* | Interface Command | *(empty)*: the chips run normally |
