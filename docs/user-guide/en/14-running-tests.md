# 14. Running Tests

Tests are run from the **Test Execution** tab. Operators normally work with development mode switched off, so they see only the toolbar, the step list and the result bar.

![Running a test](images/Testing_Tab_en.png)

## Execution controls

| Toolbar button | Shortcut | Action |
|----------------|----------|--------|
| **Execute single step** | `F3` | Runs only the selected step (see below). |
| **Start test execution of selected module** | `F4` | Runs only the steps of the selected module, even if the module is disabled. |
| **Start test execution from selected step** | `Shift+F4` | Runs the selected step's module, starting at the selected step. The run ends with the last step of the module, even if the module is disabled. |
| **Start continuous test execution** | `Ctrl+F5` | Runs the whole sequence in an endless loop until stopped or until an execution error occurs. |
| **Start test execution** (▶) | `F5` | Runs the whole sequence once. |
| **Continue test execution** | `Enter` | Visible during a run. Ends a step that is repeating (Pass/Fail-Action *Repeat*) and proceeds to the next step. |
| **Stop test execution** (■) | `Esc` | Cancels the running test. |

While a test runs, editing and project commands are disabled, and the module list and step list follow the current step. *Start test execution* and *Start continuous test execution* only execute enabled modules.

### How a test step is executed

Every step goes through the same stages:

1. **Comment dialog (optional)** — if *Show Comment* is enabled, the comment is shown and the operator must click **Continue**.
2. **Resolve values** — limits, nominal value and delay are calculated, including any `{Variable}` references.
3. **Switch relays** — matrix, stimulation and external stimulation relays are set to the step's configuration.
4. **Wait** — the step's delay elapses (a progress bar appears for delays over one second).
5. **Acquire** — the evaluation source produces a raw value; response processing may extract a number from it.
6. **Evaluate** — the value is compared against the lower and upper limit; the deviation from nominal is calculated.
7. **Decide** — the Pass-Action or Fail-Action determines what happens next (continue, repeat, jump, end, or show a comment).

Before the first step and after the last one, all relays are cleared.

### Differences between the start modes

| | Start test | Continuous | From selection | Module | Single step |
|---|:---:|:---:|:---:|:---:|:---:|
| Asks for serial number (if enabled) | ✔ | ✔ (once) | – | – | – |
| Automatic result export (if enabled) | ✔ | ✔ (every run) | – | – | – |
| Clears relays before and after | ✔ | ✔ | ✔ | ✔ | – |
| Follows Pass/Fail-Actions | ✔ | ✔ | ✔ | ✔ | – |
| Shows *Show Comment* dialog before the step | ✔ | ✔ | ✔ | ✔ | – |
| Updates the run counters | ✔ | ✔ | – | – | – |

**Start test execution of selected module** and **Start test execution from selected step** are meant for developing a single module. A *Jump To* to a step outside the module ends the run with an error.

**Execute single step** is meant for development: it switches the step's relays and boundary scan pins, waits, acquires and evaluates the value, and shows the result — nothing else. The relays **stay in the step's state** afterwards. Use it to tune masks, limits and delays. Ignored steps are not executed. Boundary scan pins also stay driven; the next single step or **Stop** (`Esc`) releases them (see [Boundary scan during test execution](12-boundary-scan.md#boundary-scan-during-test-execution)).

## Serial number entry

If **Request Serial Number** is enabled in the project settings, the **Enter Serial Number** dialog appears when you press *Start test execution* or *Start continuous test execution*. A barcode scanner that acts as a keyboard can be used.

- **Start** begins the test. It is only enabled when the input is not empty and — if validation is enabled — satisfies the validation rules.
- **Cancel** aborts the start.

The serial number appears in the result bar's **Serial Number** field, in the file names of exported results and in the PDF report.

## Operator dialogs

During a run, ATLab may show dialogs:

| Dialog | Title | Buttons | Effect |
|--------|-------|---------|--------|
| Show Comment (before step) | *User Information* | **Continue** / **Cancel** | Cancel stops the test. |
| Pass/Fail-Action *Show Comment* | *User Information* | **Continue** / **Cancel** | Optionally shows the measured value. Cancel stops the test. |
| User Confirmation step | *Waiting for User Confirmation* | **Passed** / **Failed** | Result `1` or `0`. |
| User Input step | *Waiting for User Input* | **Continue** / **Cancel** | The entered number is the result. Cancel stops the test. |

Dialogs may contain an image. Closing a dialog without choosing a button counts as **Cancel** (or **Failed** for a user confirmation).

## The result bar

Below the step list:

| Element | Description |
|---------|-------------|
| Status banner | **Running Test** with a progress bar, then **Test Passed** (green), **Test Failed** (red), **Test Canceled** or **Test Execution Failed**. |
| **Test Duration** | Elapsed time of the run. |
| **Failed Steps** | Number of failed steps in this run. Highlighted in red when greater than zero. |
| **Failed Steps (All Loops)** | Only shown after a continuous run was started: failed steps of all loops of that continuous run. Reset when the next continuous run starts, hidden when another kind of run starts. Highlighted in red when greater than zero. |
| **Passed Tests** | Passed runs / total runs since the project was opened, with percentage. Only *Start test execution* and *Start continuous test execution* are counted. Useful for continuous runs. |
| **Operator** | Operating-system user name; also printed as *Operator* in the report. |
| **Device Under Test** | Device name, revision, variant and part number from the [Documentation tab](13-documentation-tab.md#device-under-test), or `-`. Hover for the individual fields. |
| **Serial Number** | Serial number of the current run, or `-`. Hover to see a long serial number in full. |

If the window is narrow, *Device Under Test* and *Serial Number* are shortened with "…".

### Final verdict

| Status | When |
|--------|------|
| **Test Passed** | The run completed and no step failed. |
| **Test Failed** | The run completed and at least one step failed (including timeouts and overflows). |
| **Test Canceled** | The run was stopped by the operator (Stop button, `Esc`, control module, or *Cancel* in a dialog). |
| **Test Execution Failed** | A step could not be executed at all (e.g. device unreachable, unparsable answer). The run is aborted. |

Results are only exported for **Passed** and **Failed** runs.

## Navigating failed steps

After a run, two buttons to the right of the execution controls jump between the failed steps:

| Button | Shortcut | Function |
|--------|----------|----------|
| **Go to previous failed test step** (outlined arrow up with bar) | `Shift+F8` | Selects the closest failed step before the selected step. |
| **Go to next failed test step** (outlined arrow down with bar) | `F8` | Selects the closest failed step after the selected step. If no step is selected, it selects the first failed step. |

The search covers all modules in their order and switches the module list to the module of the found step. A button is only enabled if there is a failed step in its direction, so both are disabled when no executed step has failed. Both are disabled while a test is running. They are also available with development mode switched off.

## Measurement panel

The magnifier button (**Show measurement panel**) toggles a large display between the step list and the result bar. It shows the selected step's lower limit, measured value and upper limit on a scale — readable from a distance and handy when adjusting a potentiometer with a repeating step.

## Board view

The board button (**Show board view**) in the toolbar shows the KiCad board of the device under test below the step list (as in the picture at the top of this chapter). It shows **where the selected step connects to the board**, and operators see it too. It needs a board in the project and the nets on the test hardware pins (see [Board and nets](06-configuration.md#board-and-nets)).

For the selected step, the view highlights whole nets – pads, tracks and vias – in the color of their role. The rest of the board is dimmed. The default colors are:

| Color | Role |
|-------|------|
| Red | **H** side of the measurement bus (matrix channel of Matrix H) |
| Blue | **L** side of the measurement bus (matrix channel of Matrix L) |
| Green | Closed stimulation relays (their In and Out pin) |
| Orange | Switched external stimuli (H and L) |
| Purple | Interface of an **Interface Command** step (I²C, UART or RS485 lines, including VREF and GND) |
| Cyan | Pins of the **Boundary Scan** panel and of a **Boundary Scan Bus** step on the outlined chip; the tested nets of a **Boundary Scan Interconnect Test** step |

Above the board there is one button per role (**MEAS H**, **MEAS L**, **STIM**, **EXT STIM**, **Interface**, **Boundary Scan**, **Failed**). Click the name to hide the role from the board, the legend and the coverage. Click the colored dot to change the color, from the palette or as `#RRGGBB`; **Default** restores the original color. The same colors are used for the board pictures in the PDF report.

Below the buttons, the legend lists every connection with its test hardware resource and net, e.g. `H MEAS 4 +3V3`; *no net assigned* marks a channel without a net, *not on the board* a net the board does not have, e.g. because it was renamed in KiCad. Zones (planes, pours) are not highlighted by default, since a GND plane, for example, would cover most of the board. **Planes** shows them faintly filled. Probes from an imported fixture are shown on their pads.

**During a test** the view follows the running step. Steps that **failed** stay marked: their nets are outlined dashed in red until the next run starts or another project is opened. After the run, the board therefore shows where the problems are. The title of a failed step is shown in red.

| Control | Effect |
|---------|--------|
| **Top / Bottom** | Board seen from the top, or from below (mirrored, as the probe plate sees it) |
| **Planes** | Also highlight the zones of the nets. Off by default; the setting is remembered and also applies to the board pictures in the PDF report. |
| **Coverage** | Instead of the selected step, show all nets that the steps of the project reach, with their number. Ignored steps do not count. |
| Frame button | Show the whole board (also `F` or a double-click beside the board) |
| Layers button | KiCad layers shown: copper, silkscreen, fab, courtyard, user layers, top pads, bottom pads and holes. Click a layer's color swatch to change its color; **Default colors** restores KiCad's colors. |
| Mouse wheel / drag | Zoom / pan |
| Click on a pad | Select the pad; all pads of its net are outlined |

Drag the splitter between step list and board to change how the height is shared. Step list, board and module list each have a minimum size. Visibility, height, side, planes, shown roles, colors and layers are remembered for the user.

If the board file has changed since the nets were assigned, the view says so. In development mode, **Nets checked** makes the current file the new reference.

## Scope view

When the selected step is an [Oscilloscope](09-evaluation-sources.md#oscilloscope) step, the scope view appears below the step list. If the board view is shown as well, both share the space side by side; drag the splitter between them to change the widths.

The view shows the captured waveform of the step with the time and voltage axes. The title names the step, in red if it failed; next to it are the measurement and its result. The levels the measurement uses (e.g. top, base, 10 % and 90 % for a rise time) are drawn as dashed lines. For an envelope, the band appears in green, the reference waveform as a dashed line and the points outside the band in red. A dotted vertical line marks the trigger point. Steps that evaluate the previous capture show that capture.

Before the step has run, the view shows the empty diagram of the scope screen the step sets up: 10 divisions of time around the horizontal position and 8 divisions of volts around the offset. It follows changes in the step editor right away.

| Control | Effect |
|---------|--------|
| Mouse wheel | Zoom the time axis at the pointer |
| `Ctrl` + mouse wheel | Zoom the voltage axis |
| Drag with the left mouse button | Zoom to the dragged rectangle; a flat or narrow rectangle zooms only the time or voltage axis |
| Drag with the right or middle mouse button | Pan |
| Double-click / frame button | Show the whole waveform |
| Color dot | Choose the waveform color. It is remembered for the user, separately for the light and the dark theme. |
| Pointer | A vertical line with time and voltage at the pointer |
| **Teach** | Development mode, envelope only: makes the shown waveform the reference waveform of the step |

The waveform is kept until the step runs again or the next test starts; it is not saved with the project.

## Debugging

With debug mode on, a run pauses at breakpoints and, if **Stop on failure** is on, after a failed step. While it is paused, relays, boundary-scan pins and instruments keep their state, so you can measure on the board. The result bar shows **Paused** or **Paused after failure**.

The debug buttons are to the right of the failed step buttons:

| Button | Shortcut | Function |
|--------|----------|----------|
| **Enable debug mode** (bug icon) | `F9` | Switches breakpoints and stop on failure on. |
| **Stop on failure** (octagon with pause bars) | | The run pauses **after a failed step**, before it ends or jumps. Only available with debug mode on. |
| **Continue to next breakpoint** (triangle with bar) | `F5` | Continues the paused run up to the next pause. |
| **Advance single step** (curved arrow with dot) | `F10` | Executes the step the run is paused at and pauses again before the next one. |

Both toggles can also be switched during a run: switch debug mode off and press `F5` to let the rest run through. Stop the run at any time with `Esc`. Outside development mode no run pauses.

To walk through a sequence from the start, set a breakpoint on its first step and continue with `F10`.

### Breakpoints

A breakpoint pauses the run before its step. Set it with **Toggle breakpoint** in the context menu of the step list or with `Ctrl+B`; the step number then shows a red dot, faded while debug mode is off. With several steps selected, all of them get a breakpoint, or lose it if all had one. **Remove all breakpoints** clears them in all modules.

Breakpoints belong to the session: they are not saved with the project.

### Stop on failure

The step's final result counts: a result inverted by its Fail-Action is no failure, and a step that repeats pauses only after its last attempt. Execution errors pause as well. A Fail-Action with a comment dialog shows the dialog first.

With `F5` or `F10` the run goes on as the Fail-Action says, e.g. it ends and releases the hardware. After an execution error the run always ends.

## Control module

The control module is a USB HID device with two illuminated buttons. Enable it in the project settings (**Enable Control Module**).

| Situation | Left (green) button | Right (red) button |
|-----------|--------------------|--------------------|
| Idle | Start test (like `F5`) | Stop test |
| During a repeating step | Continue (like `Enter`) | Stop test |
| Serial number dialog | Start (if input is valid) | Cancel |
| User Confirmation dialog | **Passed** | **Failed** |
| User Input dialog | **Continue** | **Cancel** |
| Comment dialog | **Continue** | **Cancel** |

The module's status LEDs show the test state: idle, running, passed, failed and canceled. If the module is not found when the setting is enabled, the message *"No control module connected."* is logged.

## Stopping a test safely

When a test ends — normally, by failure, or when stopped — ATLab returns all boundary scan chips to normal operation, clears all relays of the Test Interface Adapter and closes the connection to the instruments. With **Execute single step** the relays are left as set by the step; run a full test or switch to a step without relays to clear them.
