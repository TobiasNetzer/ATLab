# 17. ATLab Fixture Designer

ATLab Fixture Designer designs a bed-of-nails fixture for the Test Interface Adapter from the KiCad board of the device under test. You choose which pads get a probe, from which side and with which kind of probe, and wire every probe to a pin of the test hardware. You also place the tooling pins, pre-centering pins, support pins and push rods. The Fixture Designer checks the design for mistakes such as shorts between nets, probes that are too close together or pins that hit a component. It creates a build sheet for whoever builds the fixture and writes the drawings and 3D models of the plates. It is a separate program that is installed together with ATLab; it reads KiCad boards and never changes them.

![ATLab Fixture Designer](images/Designer_Overview_en.png)

## Requirements

- A KiCad board file (`.kicad_pcb`) saved by **KiCad 6 or newer**. Boards of KiCad 5 or older must be opened and saved again in a current KiCad version.
- The fixture is designed for the **compact Test Interface Adapter** (device ID `0xA101`) and its DUT connector J101 (DIN 41612, 3×32).

Start the Fixture Designer from the Start menu (**ATLab Fixture Designer**) or from the `FixtureDesigner` subfolder of the program folder (`ATLab.FixtureDesigner.exe`, on Linux `ATLab.FixtureDesigner`). The installer associates `.atlabfix` files with it, so a double-click on a fixture file opens it.

## Starting a fixture

Without an open fixture, the Fixture Designer shows a welcome screen with **New from board…** and **Open…**.

| Action | How |
|--------|-----|
| New fixture | **New from board…** or `Ctrl+N`, then select the `.kicad_pcb` file |
| Open a fixture | **Open…** or `Ctrl+O`, then select an `.atlabfix` file (a `.kicad_pcb` file starts a new fixture) |
| Drag & drop | Drop a fixture or board file onto the window |
| Command line | `ATLab.FixtureDesigner.exe <file>` opens the fixture or board at start |

A new fixture takes its name, device name and revision from the title block of the board. They can be changed on the **General** tab.

## Working order

The tabs on the right follow the order of the work:

| Tab | What you do there |
|-----|-------------------|
| [General](#general-tab) | Name, device, author and notes; the layers of the build sheet drawings |
| [Pads](#pads-tab) | Find the pads to probe |
| [Probes](#probes-tab) | The probes with their probe type and position; the probe types |
| [Wiring](#wiring-tab) | Connections of every probe, components between board and test hardware, and additional wiring |
| [Test Hardware](#test-hardware-tab) | The pins of J101 with their probes and nets |
| [Mechanics](#mechanics-tab) | Tooling pins, pre-centering pins, support pins and push rods |
| [Checks](#checks) | The problems found in the design |
| [Manufacturing](#manufacturing-tab) | Plates, heights and plate outlines. The manufacturing files are written with [Export](#export) in the top bar. |

## The board view

The left side shows the board with its outline, pads and holes. The legend above the board lists what is drawn: probes, tooling pins, pre-centering pins, support pins, push rods, the openings in the plates and, on a line of their own, the outlines of all plates (dashed, each plate in its color as in the build sheet; where plates share an outline, their colors alternate). Pads of the top side are orange, pads of the bottom side blue; the side that is not viewed is drawn faint. On the Wiring tab, the [connection picker](#connection-picker) is shown beside the board.

| Option | Meaning |
|--------|---------|
| **Bottom** | The board seen from below, **mirrored**, as the plates under the board see it. This is the usual view for a bed of nails. |
| **Top** | The board seen from the top, as in KiCad. |

**Layers** opens the list of the board's KiCad layers: copper with tracks, vias and zones, silkscreen, solder mask, paste, fabrication, courtyard and the user layers, plus the top pads, bottom pads and holes. Tick the layers to show; **Show all** / **Hide all** switch all of them. Click a layer's color swatch to give it another color; **Default colors** restores KiCad's colors. Choice and colors are remembered for all boards. Pads, holes and both silkscreens are shown by default.

| Action | Effect |
|--------|--------|
| Mouse wheel | Zoom around the pointer |
| Drag | Pan; dragging a pin or push rod moves it |
| Click on a pad | Select the pad; all pads of its net are outlined. If the pad has a probe, the probe is selected too. |
| Double-click on a pad | Add a probe on the pad, or remove it. The probe comes from the viewed side; a pad without copper on that side gets its probe from the other side. |
| Click on the board in place mode | Place a part of the kind chosen on the [Mechanics](#mechanics-tab) tab |
| `Delete` | Remove the selected probe or part |
| `Esc` | End place mode or setting the end of a wire; otherwise clear the selection |
| Double-click beside the board, `F` or the frame button | Show the whole board |

Point at a pad to see its reference, net, type and size and the probes on it, or at a hole to see its diameter and the tooling pin in it. Probes of the viewed side are filled circles with their number (**P1**, **P2** …); probes from the other side are dashed. Tooling pins are numbered **T1**, **T2** …, pre-centering pins **C1** …, support pins **S1** … and push rods **R1** …. A red probe or part has an error, an orange one a warning (see [Checks](#checks)).

## General tab

Name, device, revision, author and notes of the fixture, as printed on the build sheet, plus the test hardware, the fixture file and the board file.

**Board layers…** chooses what the drawings of the [build sheet](#build-sheet) show of the board. There are four columns, one per kind of drawing: **Assembly | top**, **Assembly | bottom**, **Wiring | top** and **Wiring | bottom**. Tick a layer in a column to draw it there. The arrows change the order (the top of the list is drawn on top), the swatch the color, and the slider the opacity. Layers of the far side of the board are drawn dashed, as if seen through the board.

| Button | Effect |
|--------|--------|
| **Show all** / **Hide all** | Switch all layers in all columns |
| **Default style** | Default colors and opacity |
| **Default order** | Default drawing order |
| **Save as default** | Uses these layers for new fixtures and fixtures without a choice of their own |
| **Load default** | Takes over the layers saved as default |

By default, the assembly drawings show the pads, holes, silkscreen and courtyard of their side, and the wiring drawings show the pads, holes and silkscreen of their side.

## Pads tab

The list of all pads of the board, to find the pads to probe.

| Filter | Effect |
|--------|--------|
| Search | Reference, pad (`TP3.1`), net or footprint containing the text. `*` and `?` are wildcards (`TP*`), several terms must all match (`J1 GND`). The pads found are highlighted on the board. |
| **Test points only** | Pads of test point footprints: library name contains *TestPoint*, or the reference is `TP` followed by a number. On by default if the board has test points. |
| **With net only** | Hides pads without a net |

The column **Reachable** shows from which side a probe can touch the pad: copper on that side that is not covered by solder mask. **Add probe from bottom** / **Add probe from top** add a probe on the selected pad, provided the pad has copper on that side and no probe yet; a double-click on a row does the same as a double-click on the board. **Remove** takes the probes off the selected pad, from both sides.

**Probe all listed from bottom** / **Probe all listed from top** add a probe to every pad the list currently shows, so a search such as `TP*` together with the filters places all test points in one step. The same rules apply: pads that already have a probe, from either side, are skipped, as are pads without copper on that side. The status bar reports how many probes were added and how many pads were skipped.

## Probes tab

The probes of the fixture with their pad, net, side, probe type and position. The position is in millimeters from the **origin**: the drill/place file origin of the board if it is set in KiCad, otherwise the bottom left corner of the board outline, as the board lies in the fixture. X points right and Y up, **as seen from the top**, also for probes from the bottom.

- **Type**: the [probe type](#probe-types); new probes get the **Type for new probes**.
- **Note**: free text for the build sheet, e.g. "long stroke".

| Button | Effect |
|--------|--------|
| **Renumber** | Numbers the probes by side (top first), then row by row from the top left, as they are found on the drawing. The list is then sorted by the new numbers. |
| **Remove** | Removes the selected probe. |

### Probe types

A probe type describes a kind of spring probe with its receptacle; take its dimensions from the data sheet of your probes. All sizes are in millimeters. The **Types** list below the probes shows the types of the fixture with their names, manufacturers, part numbers and notes. Select a type to edit its dimensions above the list. The sketch beside the fields shows where each dimension is, with the letters beside the fields.

| Sketch | Field | Meaning |
|--------|-------|---------|
| | **Name** | E.g. the series |
| | **Manufacturer**, **Part number** | Of the probe, for the bill of materials |
| | **Receptacle mfr.**, **Receptacle part no.** | Of its receptacle, which has its own line in the bill of materials |
| A | **Probe Ø** | Diameter of the probe. For reference only. |
| B | **Drill Ø** | Hole for the receptacle in the probe plate |
| C | **Opening Ø** | Hole the probe comes through in the moving plate; 0 = the drill diameter |
| D | **Height** | How far the uncompressed probe stands out of the plate towards the board, for the [heights](#heights) |
| E | **Min. pad** | Smallest pad the tip hits reliably |
| F | **Spacing** | Smallest distance between the centers of two probes of one plate |
| G | **Clearance** | Smallest distance from the center of the probe to the courtyard of another component of its side |
| H | **Full travel** | How far the probe can be compressed at most |
| I | **Recommended travel** | How far the closed fixture should compress it: the working travel in the data sheet |
| | **Note** | Free text |

| Button | Effect |
|--------|--------|
| **Add type** | A new type with the values of the selected one |
| **From library** | Adds a type of your probe library, or updates the fixture's copy of it. The trash icon beside a type deletes it from the library; fixtures that contain it keep their copy |
| **Save to library** | Stores the selected type in your probe library, for other fixtures |
| **Use for all probes** | Gives every probe of the fixture the selected type |
| **Remove** | Removes the type; its probes get the default type, or none if it was the last type |

The fixture file contains its own copy of the types, so it is complete on its own and does not change when the library changes. A new fixture starts without types: add the ones you use with **From library** or **Add type**. The first type becomes the **Type for new probes**, and probes you set before get it as well. The library starts with three examples (100, 75 and 50 mil). These numbers name the probe size by its center-to-center pitch, which is the **Spacing** of the type; they are neither the diameter nor the clearance. The values of the examples are typical but do not come from a particular manufacturer – check them against the data sheet of your probes. Once you no longer need the examples, delete them from the library.

## Wiring tab

![ATLab Fixture Designer, Wiring tab](images/Designer_Wiring_en.png)

The list at the top wires every probe to the test hardware; selecting a probe here also selects it on the board and on the Probes tab.

- **Connections**: everything the probe is wired to directly, e.g. `c7 · MEAS 7, R1.1`: pins of J101 with the resource behind them, component terminals and other probes. A probe can have any number of connections; they are set with the [connection picker](#connection-picker).
- **Note**: free text on the connections of the probe, printed in the wiring table of the build sheet.

| Button | Effect |
|--------|--------|
| **Assign MEAS channels** | Wires every probe without a connection to a matrix channel: a probe on a net that is already on a MEAS channel, directly or through a wire, gets the same channel, the others the next free channel. MEAS 1 stays free, as it is usually reserved. |
| **Disconnect** | Removes all connections of the selected probe, including wires that end at it. |

Several probes on the same net may share a pin; they are simply wired in parallel.

### Connection picker

On the Wiring tab, the panel beside the board shows everything a probe can be connected to as tiles: the pins of J101 grouped by resource (MEAS, STIM, I²C …), the component terminals and the other probes. The top line names the probe or the end of a wire that is being connected.

1. Select a probe in the list or on the board.
2. Click a tile to connect the probe to it.
3. The next probe without a connection is selected automatically. If the probe was already connected, it stays selected.

To connect a probe to several points, e.g. GND to five pins, hold **Ctrl** while clicking the tiles: the probe then stays selected. To add to a probe that is already connected, select it and click the further tiles. A click on a blue tile removes that connection.

- Tiles in use are filled, the current connections are blue. Pointing at a tile shows its pin, what is wired to it and its net.
- **Same net** offers the pins that other probes of the same net are wired to, or their component terminals if they have no pin.
- The **search** finds pins, resources, components, probes and nets, e.g. `c7`, `meas 7` or `sda`. **Enter** takes the marked match, **Ctrl+Enter** does the same and stays on the probe.
- **Free only** hides the tiles in use. A click on the title of a group collapses it.

### Components and wires

Sometimes something sits between the board and the test hardware, e.g. a series resistor, a relay or a connector to another device. The **Wiring** tab describes it. The components only belong to the wiring and get no place on a plate.

**Components**: **Add component** adds a line with the designator `?` and the terminals `1, 2`. Enter the designator (R1, K1, U1 …), a description (e.g. the value) and the terminals, separated by commas. **Manufacturer** and **Part number** are optional and appear in the bill of materials. Terminals can have any name, e.g. `A1, A2, COM, NC, NO` for a relay or `VIN, VOUT, GND` for a module. If you rename a terminal, its wires follow. If you remove one, its wires stay on it and the [checks](#checks) report them.

**Wires**: wires that are not a connection of a probe, e.g. from a component to a pin. Each end is a pin of J101, a component terminal or a probe. **Add wire** adds a wire; pick both ends one after the other in the connection picker. To change an end, click it in the list and then the new tile; **Esc** cancels. Examples:

| From | To | Meaning |
|------|----|---------|
| R1.2 | c7 | Series resistor to MEAS 7; its other terminal R1.1 is a connection of probe P3 |
| R1.2 | K1.COM | Series resistor to a relay contact |

A component does **not** connect its terminals to each other. In the example, c7 is therefore not on the net of P3: the pin gets no net of the board, ATLab shows no net for it, and the short check does not look through R1. A net is only passed on by wires: through the connections of the probes, also from probe to probe, and through the wires.

## Test Hardware tab

The pins of J101 lead to these resources of the Test Interface Adapter (see [Test Hardware Tab](04-test-hardware.md)):

| Resource | Pins | Use |
|----------|------|-----|
| **MEAS 1 … 32** | c1 … c32 | Matrix channels. Each can be switched to the H or L side of the measurement bus in a test step, so one channel per net is enough. |
| **STIM 1 … 16 In / Out** | b1 … b32 | The two contacts of a stimulation relay |
| **EXT STIM 1 … 4 H / L** | a3 … a10 | Outputs of the external stimulus relays (inputs on the interface connector) |
| **SENSE H / L** | a1, a2 | Sense lines of the measurement bus |
| **PROG 1 … 10** | a11 … a20 | 1:1 pass-through to the programming connector |
| **RS485**, **I²C**, **UART** | a21 … a32 | Isolated interfaces with signals, VREF and GND |

The tab lists every pin with its resource, signal, net and what is connected to it (probes, component terminals, other pins), and shows how many pins and matrix channels are used.

## Mechanics tab

Besides the probes, a fixture needs pins that position and hold the board:

| Part | Plate | Purpose |
|------|-------|---------|
| **Tooling pin** (T) | Moving plate | Stands in a hole of the board, plated or not, and positions the board exactly |
| **Pre-centering pin** (C) | Moving plate | Stands beside the board edge and centers the board roughly while it is put in |
| **Support pin** (S) | Moving plate | The board rests on it, so it does not bend under the probes |
| **Push rod** (R) | Pressure plate | Presses the board down onto the probes |

Click the button of a kind (**Tooling pin**, **Pre-centering pin**, **Support pin**, **Push rod**) and click on the board to place it; each click places another one until you press `Esc` or click the button again. While you place parts, **Type to place** beside the buttons selects the type the next click places; every kind keeps its last choice until you open another fixture. The type of a placed part can be changed in the list. Drag a part to move it, or type its **X** and **Y** in the list.

- A **tooling pin** goes into a hole: click on or next to a hole of the board, and the pin snaps into it. When dragged, it snaps into the nearest hole, or back into its hole if there is none nearby.
- A **pre-centering pin** snaps beside the board edge, the **Edge gap** of its type away from it, so the board drops in freely.
- **Support pins** and **push rods** stay where they are placed.

The board file does not contain component heights. If you use push rods with a thicker body, enter the height of the **Tallest component** on the side they press on. The checks then know whether the body passes over the components: the **Thin end length** of the push rod must be longer. Check the value when you change **Board upside down**, because the push rods then press on the other side.

### Part types

The **Types** list below the parts works like the probe types: **Add type**, **From library**, **Save to library** and **Remove**. Every type has a **Kind**; a part can only get a type of its kind. A new fixture has no part types either; parts placed before there is a type of their kind get the first one you add. If you change the kind of a type, its parts get another type of their own kind, or none if there is none. All sizes are in millimeters.

Name, kind, manufacturer, part number and note are set in the list. Select a type to edit the rest above the list, where only the fields that apply to it are shown. The sketch beside the fields follows the type as you change it and shows where each dimension is, with the letters beside the fields.

| Sketch | Field | For | Meaning |
|--------|-------|-----|---------|
| | **Name** | All | E.g. the size |
| | **Manufacturer**, **Part number** | All | For the bill of materials |
| | **Kind** | All | Tooling pin, pre-centering pin, support pin or push rod |
| A | **Ø at the board** | All | Diameter where it touches the board |
| B | **Body Ø** | Push rods | Thicker body behind the thin end, so that only the part close to the board is thin; 0 = none |
| B | **Shoulder Ø** | Tooling pins | Shoulder the board rests on; 0 = none |
| E | **Thin end length** | Push rods with a body | From the tip to the body |
| E | **Pin length above shoulder** | Tooling pins with a shoulder | From the tip to the shoulder |
| F | **Step chamfer width** | Push rods with a body | Chamfer in the corner between thin end and body, measured across the rod. It is required, as a sharp corner is where a printed rod breaks. |
| J | **Step chamfer length** | Push rods with a body | The same chamfer along the rod; 0 = as long as it is wide (45°) |
| D | **Height** | All | Total height out of the plate towards the board |
| C | **Drill Ø** | All | Hole for it in its plate. May stay 0 for a type that is 3D printed. |
| | **Opening Ø** | Push rods | Hole in the top probe plate that the push rod passes through; 0 = the drill diameter |
| H | **Edge gap** | Pre-centering pins | Gap between pin and board edge |
| | **Clearance** | All | Smallest distance from its edge to a component of its side |
| | **Tip** | All | **Flat**, **Chamfered** or **Round** (a half sphere) |
| G | **Tip chamfer width** | Chamfered tips | Chamfer measured across the pin |
| K | **Tip chamfer length** | Chamfered tips | The same chamfer along the pin; 0 = as long as it is wide (45°) |
| | **Note** | All | Free text |
| | **Include in 3D printing** | All | The [export for 3D printing](#export-for-3d-printing) models the part onto its plate |

The shoulder of a tooling pin has no chamfer, so that the board can lie flat on it. On such a pin the board rests at **Height** minus **Pin length above shoulder**, on a support pin at its **Height**.

Body, shoulder, step and tip shape the part in the 3D print export and are used by the checks. The other manufacturing files only need the drill diameter.

## Checks

The checks run after every change. The **Checks** tab lists the results, the status bar shows the number of errors and warnings; click a result to select its probe or part.

| Severity | Check |
|----------|-------|
| Error | **Short:** the wiring joins probes on different nets, on one pin or through wires. |
| Error | A component has **no designator**, or two components have the **same designator**. |
| Error | A probe or wire goes to a **terminal the component does not have** (e.g. after the terminals were edited). |
| Error | The pad has **no copper** on the side of the probe, or is **covered by solder mask** there. |
| Error | The pad **no longer exists** on the board, e.g. after a board change. |
| Error | Two probes on the **same pad** from the same side. |
| Error | Two probes of one plate are **closer** than the spacing of their probe types. |
| Error | A tooling pin is **not in a hole**, or **does not fit** into it. |
| Error | The shoulder of a tooling pin is **not wider than the board hole**, so the board cannot rest on it. |
| Error | The opening of a probe in the moving plate **overlaps the hole of a tooling pin**. |
| Error | A pre-centering pin **overlaps the board**. |
| Error | A support pin or push rod is **not under the board**, or **touches a component**. |
| Error | A probe type has **no drill diameter**. |
| Error | The type of a part has **no drill diameter**, unless it is marked for 3D printing. |
| Error | A **plate cannot be made**: holes overlap, or a hole is too close to the plate edge or a cut-out, or lies across the edge of a pocket. The result names the plate. |
| Error | The **shape of a part type is not possible**: the body or shoulder is not wider than the part at the board, the thin end is not shorter than the height, the step chamfer is missing or too big, or the tip does not fit. |
| Error | A type marked for 3D printing has **no diameter or height**. |
| Error | A push rod of a type marked for 3D printing has **no opening** in the top probe plate. |
| Warning | A probe is **not wired**: it has no connection and no wire. |
| Warning | A component or some of its **terminals are not wired**, or it has no terminals. |
| Warning | A wire does **not have both ends**, or leads back to where it starts. |
| Warning | A probe or part has **no type**. |
| Warning | The pad is **smaller** than the minimum pad of the probe type. |
| Warning | A probe lies **on or near another component** of its side: closer to its courtyard than the clearance of the probe type. The footprint of the probed pad itself does not count. |
| Warning | A part is **closer to a component** than the clearance of its type. |
| Warning | The **body** of a push rod reaches over a component, and the **Tallest component** is not entered or not lower than the thin end is long. |
| Warning | The **shoulder** of a tooling pin reaches into a component, so the board may not lie flat on it. |
| Warning | A **plate cannot be made for 3D printing**, e.g. a printed part stands in a pocket. The regular plate files are not affected. |
| Warning | The opening of a push rod in the top probe plate is **narrower than its body**, so only the thin end fits through. |
| Warning | The board **would lie crooked**: the shoulders of the tooling pins and the support pins carry it at different heights. Only checked if a tooling pin has a shoulder. |
| Warning | A pre-centering pin is not the **edge gap** of its type away from the board edge. |
| Warning | The pad has **no net**. |
| Warning | One net is on **several MEAS channels**. |
| Warning | An **interface** is only partly wired: an isolated interface needs all its lines from the device, including VREF and GND. |
| Warning | An **external stimulus** has only its H or only its L line wired. |
| Warning | The **net** or the **position** of a pad changed since the fixture was saved, or since the probe was added. |
| Error | The closed fixture leaves a probe **without contact**, or compresses it by more than its **full travel**. |
| Error | The moving plate is **not farther** from the bottom probe plate when open than when closed, or the closed fixture leaves **no room for the board**. |
| Warning | The closed fixture compresses a probe by over 20 % more or less than its **recommended travel**, or the recommended travel of a type is larger than its full travel. |
| Error | A push rod **hits a pre-centering pin or tooling pin** when the fixture closes: they overlap seen from above, and the pin stands out above the board. The body of a rod only hits pins that stand at least as high above the board as the thin end is long. |
| Warning | A probe from below **touches the board in the open fixture**. |
| Warning | A push rod is more than 0.1 mm **too short or too long** for the distance between pressure plate and board. |
| Warning | A push rod and a pre-centering pin or tooling pin **overlap seen from above**, but the height of the pin or of the board is not known. |
| Warning | A pre-centering pin or tooling pin is **too high** for the distance between the moving plate and the plate above it. |
| Warning | The **tallest component** of a side does not fit between the board and the plate it faces. |
| Note | The **heights** are not fully checked because something is not entered. The note names it. |
| Note | A **stimulation channel** has only one of its contacts wired: the other must be wired inside the fixture, e.g. to a supply. |
| Note | The board file changed since the fixture was saved. |

## Manufacturing tab

### Plates

A bed-of-nails fixture consists of several plates. From the bottom up:

| Plate | Contents |
|-------|----------|
| **Bottom probe plate** | The receptacles of the probes from below |
| **Moving plate** | The board lies on it. Holes for the tooling, pre-centering and support pins, and openings the probes from below come through. |
| **Top probe plate** | The receptacles of the probes from above, and openings the push rods come through. Only needed with probes from above. |
| **Pressure plate** | The push rods, and the receptacles of the probes from above when both share one plate |

The list shows every plate with its size and contents (probe holes, openings, pin and rod holes, frame holes, cut-outs, pockets). Enter the **Thickness** of every plate for the STEP files and the [heights](#heights). **Part number** and **Note** (e.g. the material) are optional and appear in the bill of materials. Openings that overlap or leave less than 0.2 mm of material between them are merged into one opening; the list shows how many.

**Board upside down** is for a board that lies in the fixture with its top side down. Then the probes on the top side go into the bottom probe plate, the pins touch the top side and the push rods the bottom side.

**Board rotation** turns the board in the fixture, counterclockwise as seen from the top. Enter any angle or use the buttons for quarter turns, which turn the board as shown in the current view. Probes, pins and push rods turn with the board. Plates with a fixed size or an outline from a DXF or SVG file keep their orientation, **Board outline + margin** encloses the turned board, and an outline on a board layer turns with the board. The coordinates in the lists and the plate files are those of the turned board. Texts on the board turn with it. Select **Keep texts upright** to flip those that would end up upside down.

**Top probes and push rods in one plate** is for a fixture whose pressure plate also holds the probes from above. It then has no top probe plate and no openings for the push rods; the probes from above get their receptacles in the pressure plate, and the wiring drawing of the build sheet shows the pressure plate. Without probes from above the setting makes no difference.

Problems that prevent making a plate are listed on the [Checks](#checks) tab. The plate files are not written until they are fixed.

### Heights

The heights decide whether the probes make contact: the closed fixture has to compress them by the right amount, and the open fixture has to keep them clear of the board, so that it can be put onto the tooling pins first. Enter the distances between the facing sides of the plates, in millimeters:

| Between | Open | Closed |
|---------|------|--------|
| **Bottom probe plate – moving plate** | ✓ | ✓ |
| **Moving plate – top probe plate** | | With a top probe plate |
| **Top probe plate – pressure plate** | | With a top probe plate |
| **Moving plate – pressure plate** | | Without a top probe plate |

The plates above the board have no open distance, as they are lifted off the board. An empty field means that the distance is not known; 0 is a valid distance.

The rest comes from what is already entered:

- The **thickness** of the plates, and the thickness of the board from the KiCad file.
- The height at which the **board rests** on the moving plate: the height of the support pins or of the shoulders of the tooling pins. At least one of them must be placed.
- The **Height**, **Full travel** and **Recommended travel** of the [probe types](#probe-types), and the **Height** of the push rods, pre-centering pins and tooling pins.

**Tallest component facing the moving plate** is optional. With it, the checks know whether the components on that side fit between board and moving plate.

The side view shows the plates, the board, a push rod and one probe per type (up to three from each side), open and closed. The heights are to scale, the widths are not. Below it are the height of the board and the travel of every probe type. The [checks](#checks) report what does not fit, and a note names what is still missing. Cut-outs and pockets of the plates are not taken into account.

### Outline

All plates share one outline unless **Own outline** is ticked for a plate. If there are own outlines, **Edit outline of** selects which outline the settings below change: the shared one or that of a particular plate.

| Plate outline | Meaning |
|---------------|---------|
| **Board outline + margin** | The board outline enlarged by the **Plate margin** |
| **Fixed size** | A rectangle of **Width** × **Height** |
| **DXF file** / **SVG file** | The outline from a drawing, e.g. of the fixture housing. **Choose…** selects the file, the refresh button reads it again. |
| **Board layer** | The outline drawn on a layer of the board in KiCad, e.g. `User.1`, `Dwgs.User` or `Margin` |

A fixed size and an outline from a file or layer are centered on the board; **Offset X** / **Offset Y** move them from there.

A drawing is read like this:

- The lines may meet anywhere at their ends, also three or more at one point. Lines drawn twice count once.
- The outer border of the drawing becomes the plate outline.
- Every closed area inside it becomes a **shape**: round ones become **frame holes** (e.g. for the screws of the plate), the others **cut-outs**. A shape may share edges with the outline, e.g. a pocket open to the plate edge that is drawn with the edge across its mouth, and it may lie in another shape.
- Lines that belong to no shape inside the outline (open lines, shapes outside it) are kept and exported on their own layer.
- Arcs stay arcs.

Lines that cross each other between their ends are not split; the status line warns about them. Split them at the crossing in the CAD program.

DXF files may use lines, arcs, circles, polylines, ellipses and splines. The unit is read from the file; if it has none, millimeters are used. SVG files may use paths and all basic shapes. Below the settings, a line shows the size of the plate and the number of circles and cut-outs – or what could not be used.

The outermost closed line is the plate outline; for a round plate, that is the circle around everything else. Shapes inside it become round holes only if they are really circles, all others become cut-outs. Splines and ellipses are followed in short straight segments.

#### Shapes and pockets

Every shape of an imported outline is listed under **Shapes**. By default a shape is milled through the plate. Tick **Pocket** for a shape that is milled only to a **Depth**, and choose the side it is milled from: the **Board side** faces the board, the **Far side** faces away from it. The board view shades pockets; clicking a shape in the list highlights it there.

The depth is part of the outline, so plates that share the outline share their pockets. A pocket at least as deep as a plate is thick goes through that plate. Reading the file again keeps the depths of shapes that have not changed. Pockets can be set only for an outline from a DXF or SVG file.

## Export

**Export…** (`Ctrl+E`) in the top bar writes the manufacturing files into a folder. Tick the plates to write and choose the **Format**; the format is remembered for the next start.

| Format | Content |
|--------|---------|
| **Drawing (DXF)** | DXF R12 for CAM and CAD, in millimeters. Only what is machined: the plate outline as one closed polyline, the holes as circles on one layer per kind (`PLATE_OUTLINE`, `PROBE_HOLES`, `PROBE_OPENINGS`, `TOOLING_PIN_HOLES`, `PRE_CENTERING_PINS`, `SUPPORT_PINS`, `PUSH_RODS`, `PUSH_ROD_OPENINGS`, `FRAME_HOLES`, `CUTOUTS`), so each can get its tool. Pockets are on `POCKETS`; their depth is set in CAM. Lines of an imported drawing that belong to no shape are on `OTHER_GEOMETRY`. |
| **Drawing (SVG)** | The same as SVG, e.g. for laser cutters and Inkscape: one group (Inkscape layer) per kind, hairlines without fill |
| **3D model (STEP)** | The plate as a solid with its thickness, holes, cut-outs and pockets, side facing the board at Z = 0 |
| **3D print (STEP)** | The plate as a solid with the marked parts modeled onto it, see [Export for 3D printing](#export-for-3d-printing) |

The files are named `<fixture> - <plate>`, e.g. `Power board - moving plate.dxf`. Every file shows its plate **as seen from the side facing the board**: the plates below the board from above, the plates above the board from below, i.e. mirrored left to right. The coordinates are in millimeters from the drill/place file origin of the board, or from its bottom left corner if it has none. The files are not written while a plate has problems; the message lists them. Existing files are only replaced after asking.

### Export for 3D printing

The format **3D print (STEP)** writes one STEP file for every ticked plate, with the parts whose type is marked **Include in 3D printing** modeled onto the plate as one solid. Instead of a hole, such a part stands on the side of its plate that faces the board, with its body or shoulder, step chamfer and tip.

- Probes, openings and parts whose type is not marked keep their holes.
- The files are named `<fixture> - <plate> (3D print).step`.
- At least one placed part needs a type marked for 3D printing.
- The parts are modeled exactly as entered. Allowing for the tolerances of your printer, and choosing diameters it can print, is up to you.

## When the board changes

The fixture refers to pads by footprint reference and pad number (e.g. `TP12.1`), so a changed board keeps the probes on their pads.

- **Reload board** (`F5`) reads the board file again, e.g. after editing it in KiCad. The filters of the Pads tab stay as they are.
- **Change board…** uses another board file, e.g. a new revision of the device.

Positions and nets always come from the current board file. The checks compare them with the state when the fixture was last saved, and report every probe whose pad has moved, has a different net or no longer exists.

## Build sheet

**Build sheet (PDF)…** (`Ctrl+P`) creates a PDF (A4 landscape) in the order of the work:

1. **Information** about fixture and board, including the board position (upside down, rotated).
2. **Bill of materials**: every probe type with its receptacle on a line of its own, every part type, the plates with their size, thickness, part number and note, and the components of the wiring, where identical ones share a line. Probes, parts and components show quantity, manufacturer and part number.
3. **Assembly**, once for every plate that probes or parts go into:
   - **Probes**: quantity, hole diameter, height above the plate and probe numbers per type, and the notes of individual probes,
   - **Pins** or **push rods**: quantity, hole diameter, height above the plate and part names per type,
   - the **assembly drawing**: the plate with its outline and openings, and the probes and parts in it. It shows the side facing the board, where receptacles, pins and push rods are inserted: the plates below the board from above, the plates above the board from below. The board is drawn with the side the plate faces.

   Short tables are on the same page as the drawing, long ones on a page before it.

   Every probe type has its own marker shape in the drawing: circle, square, diamond and hexagon, then the same shapes hollow. This covers eight types per plate; from the ninth type on, the shapes repeat. Parts have the same symbols as in the board view, with their name above. Every plate is drawn in its own color, explained in a legend.
4. **Wiring**: every wire to make, with both ends and the note. If the fixture has probes on both sides, the wires are listed by plate, and those without a probe or between two plates under **Other wires**. Every wire has a number: the wires of the [Wiring tab](#wiring-tab) keep their names there (W1, W2 …), and the connections of the probes (sorted by plate and pin) are numbered on from there. Below that are the probes that are **not wired**, so that none is forgotten. Then follows a **wiring drawing** of every probe plate, seen from its outside where the wires are connected; unwired probes are drawn hollow.

In the drawings every probe number stands inside its marker, so numbers never overlap. Where probes are so close that their numbers would be too small to read, the drawing leaves them out and frames the area; each framed area follows enlarged on a page of its own (**Detail A**, **Detail B** …).

Probes, parts list and wiring have a **Done** box to tick off while building. The board layers of the drawings are chosen on the [General tab](#general-tab). If the checks found errors, the Fixture Designer asks before exporting.

## Fixture file

A fixture is saved as an `.atlabfix` file (`Ctrl+S`, **Save as…** `Ctrl+Shift+S`): plain JSON like ATLab's project files, well suited for version control. It contains:

- the fixture information and the test hardware,
- the path of the board file (relative to the fixture file if both are on the same drive) and its checksum,
- the probe types and part types,
- every probe with its number, pad, side, probe type, connections, note and wiring note, and the net and position the pad had when saved,
- every part with its kind, type and position,
- the components of the wiring and the additional wires,
- the plate outlines (with a copy of imported drawings, so the fixture stays complete when the drawing is moved), the thicknesses, part numbers and notes of the plates, the distances between the plates and the board position,
- the layers of the build sheet drawings.

If the board file is not found when opening a fixture, the Fixture Designer asks for its new location. When closing or opening another fixture with unsaved changes, it asks whether to save them.

## Using the fixture in ATLab

In ATLab, **Import fixture…** in the [Board and Nets](06-configuration.md#board-and-nets) panel takes over the board, the net on every wired test hardware pin and the probe positions of a fixture. A pin wired to the board only through a component of the fixture gets no net. The [board view](14-running-tests.md#board-view) of the Test Execution tab then shows for every step where it connects to the board, including the probes. On request the nets also become the channel labels of the project.

## Language, theme, colors and about

The language (English, German) and the light or dark theme are switched in the toolbar and remembered. On the first start the Fixture Designer takes over the language and theme of ATLab. The palette button sets the colors of the probes, tooling, pre-centering and support pins, push rods and the outlines of the probe plates, moving plate and pressure plate. They apply to the board view and the build sheet drawings and are remembered; **Default colors** restores them. The plate files (DXF, SVG) are always black. The ⓘ button shows version, build and system information.
