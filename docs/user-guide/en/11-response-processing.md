# 11. Response Processing

Instruments and DUTs do not always answer with a bare number. A DMM might answer `+1.2001555E+01` (fine), but a DUT might send `ID:42;OK\r\n`, a binary frame, or a status register. **Response Processing** turns such raw answers into the single number that the step evaluates.

The **Response Processing** panel is available for the evaluation sources **Script**, **Device Command**, **Interface Command**, **Boundary Scan Bus**, **External Program** (with **Evaluate Output**), **File** and **User Input**.

## Without custom processing

If **Enable Custom Response Processing** is off, the raw answer is interpreted as ASCII text and converted to a number. Leading/trailing white space (including the line terminator) is ignored. Anything else that is not a number causes an execution error.

## With custom processing

Enable **Enable Custom Response Processing** and fill in:

| Field | Description |
|-------|-------------|
| **Skip** | Number of bytes to discard from the start of the answer. |
| **Length** | Number of bytes to keep after skipping (`0` = all remaining bytes). If fewer bytes are left, the step reports an execution error. |
| **Mask** | Rules that the remaining bytes must match, and/or how to convert them to a number. |
| **Display Mode** | `ASCII` or `HEX` – how the received data is shown in the panel. |

Processing order:

1. **Skip** and **Length** cut out the relevant part of the answer.
2. The **match rules** of the mask are checked against that part.
3. If all match rules are satisfied, the **numeric extraction** (if any) converts that part into a number.

### Received sequence

After the step has run, the panel's **Received Sequence** area shows:

- **Original:** the complete raw answer,
- **Processed:** the part left after Skip/Length,
- **Result:** the value passed on to limit evaluation, or why there is none.

The last answer is processed again whenever you change **Mask**, **Skip** or **Length**, so you can work on a mask without running the step again. The answer is also shown while custom processing is off. `ASCII` mode shows line endings and tabs as `\r`, `\n` and `\t`. Of long answers, only the first 1000 bytes are displayed; the whole answer is processed.

To get an answer to work with, run the step with **Execute single step** (`F3`). Switch **Display Mode** to `HEX` for binary protocols. The area stays empty if the last run got no answer, e.g. after a timeout.

## Mask syntax

A mask is a sequence of elements separated by spaces. Text always needs quotes, and the bytes of a sequence are written without spaces (`0xAA55`, not `0xAA 55`). Anything else makes the mask invalid.

Inside the quotes, write `\r` and `\n` for line endings, `\t` for a tab, `\"` for a quote and `\\` for a backslash, e.g. `"OK\r\n"`.

### Match rules

| Element | Matches | Example |
|---------|---------|---------|
| `"text"` | The text appears in the data | `"OK"` |
| `0x…` | The byte sequence appears in the data; two digits per byte | `0xAA55` |

Several match rules must all be found. Text rules are searched **in the given order**, e.g. `"ID:" ";OK"` requires `ID:` followed later by `;OK`; the same applies among byte-sequence rules. (Text and byte rules are tracked separately, so the order between a text rule and a byte rule is not enforced.)

Characters such as `°` or `µ` are found in UTF-8 and in Latin-1 answers. In `ASCII` display mode they appear as `?`; write the real character in the mask, or use a byte rule.

### Numeric extraction

| Element | Converts the processed bytes as … | Example data → result |
|---------|------------------------------------|-----------------------|
| `{float}` | ASCII decimal number with optional fraction/exponent; `.` or `,` as decimal separator, no thousands separators | `3.274` → 3.274, `3,274` → 3.274 |
| `{dec}` | ASCII integer | `42` → 42 |
| `{hex}` | ASCII hexadecimal digits (up to 16), with or without a `0x` prefix | `1F` → 31 |
| `{bin}` | ASCII binary digits (up to 64) | `1010` → 10 |
| `{byte:N}` | the first *N* raw bytes (1–8) as an unsigned integer, big-endian (most significant byte first) | `0x01 0x2C` with `{byte:2}` → 300 |
| `{byte:N,le}` | the first *N* raw bytes, little-endian (least significant byte first) | `0x2C 0x01` with `{byte:2,le}` → 300 |
| `{byte:N,be}` | same as `{byte:N}` | |
| `{byte:N,signed}` | the first *N* raw bytes as a signed integer (two's complement); combinable with `le` | `0xFF 0xFE` with `{byte:2,signed}` → -2, `0xFE 0xFF` with `{byte:2,le,signed}` → -2 |
| `{f32}` | the first 4 raw bytes as a 32-bit float (IEEE 754), big-endian | `0x40 0x53 0x33 0x33` → 3.3 |
| `{f32:le}` | same, little-endian | `0x33 0x33 0x53 0x40` → 3.3 |

`{byte:7}` and `{byte:8}` can return numbers with more than 15 digits, which are rounded. To check a long value such as a 64-bit ID exactly, use a byte rule, e.g. `0x0123456789ABCDEF` with limits `1 … 1`.

A mask can contain only one numeric extraction. Where it reads depends on its position in the mask:

- **Extraction first** (no match rule before it, e.g. `{float}` or `{dec} "OK"`): the extraction works on the **complete processed part** (after Skip/Length).
- **Extraction after a match rule** (e.g. `"U3=" {float}`): the extraction starts **directly after the text or byte sequence** found by the last match rule before it.
  - Text extractions (`{float}`, `{dec}`, `{hex}`, `{bin}`) read only the number at that point; leading spaces are skipped, and everything after the number is ignored. The number must not be cut off: if `.` or `,` and another digit follow it directly, as in `1,234.5` or `3,5,7` (or `4.2` with `{dec}`), an execution error is reported. For `{hex}` and `{bin}`, no letter or digit may follow the number directly: `FAIL` is not read as `FA`, but causes an execution error.
  - Binary extractions (`{byte:N}`, `{f32}`) read the bytes directly following the match.

#### Reading a number after a label

Example — a DUT answers `Result=3.27\r\n`:

| Mask | Skip | Length | What happens | Result |
|------|------|--------|--------------|--------|
| `"Result=" {float}` | 0 | 0 | `Result=` is found ✔, `{float}` reads `3.27` right after it ✔ | `3.27` |
| `{float}` | 7 | 0 | Skip removes `Result=`, `{float}` parses `3.27\r\n` ✔ | `3.27` |
| `{float}` | 0 | 0 | `{float}` tries to parse the whole text `Result=3.27\r\n` ✘ | execution error |
| `"3."` | 7 | 0 | Skip removes `Result=`, `3.` is found ✔, no extraction | `1` |

Unlike Skip, a label also works when the number's position varies, e.g. `CH1:3.27` vs. `CH12:3.27`, or when an answer contains several values. A tool that prints

```text
U1=3.271
U2=3.305
U3=12.48
```

can be evaluated with one step per value: `"U1=" {float}` → 3.271, `"U2=" {float}` → 3.305, `"U3=" {float}` → 12.48. The text is searched from the start of the processed part, so the first occurrence wins — make the label unique, e.g. `"U1="` rather than `"U1"`, which would also match inside `U10`. If the label is not found, the result is `0` (see below).

Match rules after the extraction (e.g. `"ID:" {dec} ";OK"`) are still checked; if one of them is missing, the result is `0`.

### Result rules

| Mask content | Data matches all rules | Data does not match |
|--------------|------------------------|---------------------|
| Match rules only | `1` | `0` |
| Numeric extraction only | the extracted number | – |
| Match rules + extraction | the extracted number | `0` |
| *(empty mask)* | the number, parsed like `{float}` (e.g. `3` → 3, `3.27` → 3.27) | – |

The step reports an **execution error** (instead of a result) if

- the answer is shorter than **Skip** + **Length** (with Length > 0), e.g. a truncated frame,
- no data is left after **Skip**, or the answer is empty,
- the numeric extraction fails, e.g. `{dec}` on `4.2`, or `{byte:2}` on a single byte,
- the mask is invalid, e.g. text without quotes (`OK`), a missing closing quote, bytes with spaces (`0xAA 55`), an odd number of digits (`0x414`), two extractions, or an unknown extraction or option such as `{foo}` or `{dec:3}`.

The error message names the cause, e.g. *Response too short: expected 5 bytes after skipping 2, but only 3 available*.

## Examples

**1. Check for an acknowledge**

DUT answers `ACK\r\n` or `NAK\r\n`.

| Field | Value |
|-------|-------|
| Mask | `"ACK"` |
| Limits | `1 … 1` |

**2. Value at a fixed position**

DUT answers `T=023.5C\r\n`.

| Field | Value |
|-------|-------|
| Skip | `2` |
| Length | `5` |
| Mask | `{float}` |
| Result | `23.5` |

**3. 16-bit register over I²C**

Interface Command, I²C, **Read Bytes** `2`, sensor sends `0x0C 0xE4`.

| Field | Value |
|-------|-------|
| Mask | `{byte:2}` |
| Result | `3300` |

Scale it in the same step with [Apply Expression](08-building-test-sequences.md#apply-expression), e.g. `{sys.Value} * 0.001`.

**4. Binary frame with header**

Answer `0xAA 0x55 0x03 0xE8`: two header bytes, then a big-endian value.

| Field | Value |
|-------|-------|
| Skip | `0` |
| Mask | `0xAA55` |

checks the header → result `1`. To read the value instead, use Skip `2`, Mask `{byte:2}` → `1000`.

**5. Status bit**

Register read gives one byte; bit 3 must be set. Read it with `{byte:1}` and set [Apply Expression](08-building-test-sequences.md#apply-expression) to `({sys.Value} >> 3) & 1` with limits `1 … 1`.
