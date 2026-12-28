# Expected analysis results

What `pfc-tool.exe` currently reports for every file in this directory. It exists so a
change to `main.c`, the mupdf submodule or the local patches can be checked against a
written baseline rather than against memory, and so that the failures below are
recognisable as *known* failures instead of new ones.

This is a snapshot of observed behaviour, not a specification. Where a result looks wrong
it is recorded as wrong and flagged, not quietly corrected.

## What is here

| Path | Contents |
| --- | --- |
| `*.pdf` (3 files) | Real-world PDFs, including the mupdf colour-detection edge case named in its own filename. |
| `damaged/` (3 files) | Synthetic PDFs that make the app show a warning. See [damaged/](#damaged). |
| `samples/` (7 files) | Made-up print jobs in several page sizes. See [samples/](#samples). |
| `libtiff/` (66 files) | The libtiff distribution's sample image corpus, `pics-3.8.0`. |

`libtiff/` was unpacked from
<https://download.osgeo.org/libtiff/pics-3.8.0.tar.gz>
(3,459,016 bytes, SHA-256 `e0e34732b61e1ce49eff2c7a079994c856d2a5f772f5228c84678272bc6829a9`),
stripping the leading `libtiffpic/` path component. Only the `CVS/` metadata directories
were dropped; everything else is verbatim, including the upstream `README`,
`depth/README.txt` and `depth/summary.txt`, which describe each image and are the source
of the "What it is" column below. The `depth/` images are public domain; the rest were
contributed to libtiff by various parties, per that `README`.

It is here because it exercises decoder paths the PDF corpus never reaches: bilevel fax,
palette, YCbCr, CMYK, CIE LogLuv, tiled and planar layouts, and bit depths from 2 to 64.
`pfc-tool` opens TIFFs through mupdf's `img_document_handler`, so all of that is live
surface area.

## How these numbers were produced

```
pfc-tool.exe "<file>" 0.25 1
```

`0.25` and `1` are the shipping defaults — `Settings.DefaultUserSettings.ColorThreshold`
and `CheckImagePixels`, the settings the GUI passes unless a user changes them.

- Binary: `app\x64\Release\pfc-tool.exe`, SHA-256 `82ab5a8f…5a84e84e`, built 2026-08-29.
- mupdf submodule at tag `1.28.2` with `patches/0001-test-device-colour-sampling.patch` applied.
- The whole corpus runs in about 17 seconds.

### Reading the tables

`Size` comes off the wire in PDF points; `FileAnalyzer` divides by 72 for inches, so both
are given. `Colour` is the protocol's `Color=` field: `0` black-and-white, `1` and `2`
colour, `-1` unknown. `Exit 1` means `FileAnalyzer` fails the file — the GUI shows the row
dark red with the tool's error text, and the file contributes nothing to the totals.

A failing file still prints a `PageCount=` line and a `Page=… Size=0,0 Color=-1` line
before exiting non-zero. The exit code is what decides, not the absence of output.

## Corpus totals

Dropping all 79 files on the app at once should report:

| | |
| --- | --- |
| Files analysed | 53 |
| Files failed | 26 |
| Pages counted | 158 |
| Colour pages | 87 |
| Black-and-white pages | 71 |
| Warnings (damaged pages) | 5 |

The libtiff half alone accounts for 40 analysed, 26 failed, 42 pages (22 colour, 20 BW).
Every libtiff failure is one of the four known causes in [Known failures](#known-failures).

## PDFs

| File | Pages | Bookmarks | Sizes | Colour split |
| --- | --- | --- | --- | --- |
| `260000-001 Lighting Package.pdf` | 56 | 45 | 612x792pt (8.5x11in) x52, 630x810pt (8.75x11.25in) x4 | 30 `Color=2`, 13 `Color=1`, 13 BW |
| `330500-004 Fire Main System Data.pdf` | 18 | 3 | 609x791pt (8.46x10.99in) x17, 612x792pt x1 | 7 `Color=2`, 2 `Color=1`, 9 BW |
| `red text covered by white box falsely reports color (mupdf-1.13).pdf` | 1 | 0 | 612x792pt (8.5x11in) | 1 `Color=2` |

The third file is named for its own defect and **is still reported as colour**. Red text
covered by an opaque white box is invisible in the rendered page, but mupdf's test device
sees the drawing operation. That is the expected result here, not a regression: the local
patch fixed uninitialised and undecoded *sampling*, not occlusion, which the test device
does not model at all.

The two 630x810pt / 609x791pt outliers are real — those pages are genuinely a slightly
different size, and they land in the ANSI-A bucket alongside the 612x792pt pages because
`PageSize` matching uses ranges, not equality.

## damaged/

Small PDFs written from scratch, not taken from real documents. Each has lost a page
record or a page's content, so it succeeds with its full page count but reports a
`Damaged=` line for each page listed here, with or without colour analysis. All pages are
612x792pt (8.5x11in) and there are no bookmarks.

| File | Pages | Damaged pages | Colour split |
| --- | --- | --- | --- |
| `lost page.pdf` | 4 | 3 (no page record) | 2 `Color=2`, 2 BW |
| `lost page content.pdf` | 3 | 2 (content missing) | 3 BW |
| `several damaged pages.pdf` | 6 | 2 (no page record), 4 and 5 (content missing) | 1 `Color=2`, 5 BW |

## samples/

Every name and drawing in these is invented, so they can be shown in public, such as in
screenshots.

| File | Pages | Bookmarks | Size | Colour split |
| --- | --- | --- | --- | --- |
| `Cover Photo.png` | 1 | 0 | 504x360pt (7x5in) | 1 `Color=1` |
| `Open House Brochure.pdf` | 2 | 0 | 1224x792pt (17x11in) | 2 `Color=2` |
| `Open House Brochure (final).pdf` | 2 | 0 | An exact copy, which triggers the duplicates window | 2 `Color=2` |
| `Riverside Library - Floor Plans.pdf` | 6 | 6 | 2592x1728pt (36x24in) | 1 `Color=2`, 5 BW |
| `Riverside Library - Project Manual.pdf` | 12 | 12 | 612x792pt (8.5x11in) | 2 `Color=2`, 10 BW |
| `Riverside Library - Site Survey.pdf` | 2 | 0 | 2448x1584pt (34x22in) | 1 `Color=2`, 1 BW |
| `Scanned Notes.tif` | 3 | 0 | 612x792pt (8.5x11in) | 3 BW |

## libtiff/

All bookmark counts are 0.

| File | What it is | Exit | Pages | Size/Colour (pt) | Inches |
| --- | --- | --- | --- | --- | --- |
| `caspian.tif` | 279x220 64-bit float, single band, deflate | 1 | 1 | 0x0/-1 | — |
| `cramps-tile.tif` | 256x256-tiled version of cramps.tif, uncompressed | 0 | 1 | 600x455.25/0 | 8.33x6.32 |
| `cramps.tif` | 800x607 8-bit greyscale, PackBits | 0 | 1 | 800x607/0 | 11.11x8.43 |
| `dscf0013.tif` | 640x480 YCbCr camera image, no compression, EXIF SubIFD | 0 | **2** | 640x480/1, 160x120/1 | 8.89x6.67, 2.22x1.67 |
| `fax2d.tif` | 1728x1082 1-bit bilevel, G3/2D fax | 0 | 1 | 609.88x794.94/0 | 8.47x11.04 |
| `g3test.g3` | raw Group 3 fax, no TIFF wrapper | 1 | — | — | — |
| `g3test.tif` | `fax2tiff` conversion of `g3test.g3` | 0 | 1 | 609.88x810.37/0 | 8.47x11.26 |
| `jello.tif` | 256x192 8-bit palette, LZW | 0 | 1 | 192x144/1 | 2.67x2 |
| `jim___ah.tif` | HP halftone reference, bilevel | 0 | 1 | 159.36x195.12/0 | 2.21x2.71 |
| `jim___cg.tif` | HP greyscale, tone range A, HalftoneHints | 0 | 1 | 159.55x195.26/0 | 2.22x2.71 |
| `jim___dg.tif` | HP greyscale, tone range B, no HalftoneHints | 0 | 1 | 159.55x195.26/0 | 2.22x2.71 |
| `jim___gg.tif` | HP greyscale, tone range B, HalftoneHints | 0 | 1 | 159.55x195.26/0 | 2.22x2.71 |
| `ladoga.tif` | 158x118 16-bit unsigned, single band, deflate | 0 | 1 | 118.5x88.5/0 | 1.65x1.23 |
| `off_l16.tif` | 333x225 CIE LogL (SGILog), luminance only | 0 | 1 | 333x225/0 | 4.62x3.12 |
| `off_luv24.tif` | 333x225 CIE LogLuv (SGILog24) | 0 | 1 | 333x225/1 | 4.62x3.12 |
| `off_luv32.tif` | 333x225 CIE LogLuv (SGILog) | 0 | 1 | 333x225/1 | 4.62x3.12 |
| `oxford.tif` | 601x81 8-bit RGB, LZW, PlanarConfiguration=2 | 1 | 1 | 0x0/-1 | — |
| `pc260001.tif` | 640x480 8-bit RGB, no compression, EXIF SubIFD | 0 | 1 | 640x480/1 | 8.89x6.67 |
| `quad-jpeg.tif` | 512x384 8-bit YCbCr, JPEG | 0 | 1 | 384x288/1 | 5.33x4 |
| `quad-lzw.tif` | 512x384 8-bit RGB, LZW | 0 | 1 | 384x288/1 | 5.33x4 |
| `quad-tile.tif` | tiled version of `quad-lzw.tif` | 0 | 1 | 384x288/1 | 5.33x4 |
| `smallliz.tif` | 160x160 8-bit YCbCr, deprecated "old JPEG" | 0 | 1 | 115.2x115.2/**0** | 1.6x1.6 |
| `strike.tif` | 256x200 8-bit RGBA, LZW | 0 | 1 | 192x150/1 | 2.67x2.08 |
| `text.tif` | 1512x359 4-bit greyscale, ThunderScan | 0 | **2** | 367.78x87.32/0 x2 | 5.11x1.21 x2 |
| `ycbcr-cat.tif` | 250x325 8-bit YCbCr, LZW | 0 | 1 | 187.5x243.75/1 | 2.6x3.39 |
| `zackthecat.tif` | 234x213 8-bit YCbCr, tiled, deprecated "old JPEG" | 1 | 1 | 0x0/-1 | — |
| `README` | upstream corpus description | 1 | — | — | — |

Point sizes are pixels at 72 dpi unless the file carries a resolution tag, which is why
`cramps.tif` reports its pixel dimensions while `fax2d.tif` (204x196 dpi fax) reports a
sensible 8.47x11.04in page.

### libtiff/depth/

Thirty-six generated 73x43-pixel images of the same flower across bit depths and layouts,
plus three text files. Every one that succeeds reports **1 page, 0 bookmarks,
73x43pt = 1.01x0.6in** — so only the colour classification and the pass/fail varies:

| Family | 02 | 04 | 06 | 08 | 10 | 12 | 14 | 16 | 24 | 32 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `flower-minisblack-*` | BW | BW | ✗ | BW | ✗ | ✗ | ✗ | BW | BW | BW |
| `flower-palette-*` | **BW** | Colour | — | Colour | — | — | — | Colour | — | — |
| `flower-rgb-contig-*` | Colour | Colour | — | Colour | ✗ | ✗ | ✗ | Colour | Colour | Colour |
| `flower-rgb-planar-*` | ✗ | ✗ | — | ✗ | ✗ | ✗ | ✗ | ✗ | ✗ | ✗ |
| `flower-separated-contig-*` | — | — | — | Colour | — | — | — | Colour | — | — |
| `flower-separated-planar-*` | — | — | — | ✗ | — | — | — | ✗ | — | — |

`—` = no such file in the corpus. `✗` = exit 1. `separated` is CMYK. The `palette` column
headings are the file's own suffix: `flower-palette-04.tif` is a 16-entry colormap.

`depth/README.txt`, `depth/summary.txt` and `depth/genimages` all exit 1 — see below.

Eighteen of the 36 images analyse; at 1.01x0.6in none of them matches an ANSI or ARCH
bucket, so a batch containing `depth/` puts 18 pages into `PageSizeCounter`'s catch-all.
That is correct behaviour and a useful exercise of it.

## Known failures

Twenty-six files exit 1. Four causes, none of them a defect in `pfc-tool`:

**1. Not a document (5 files)** — `README`, `depth/README.txt`, `depth/summary.txt`,
`depth/genimages`, `g3test.g3`.

```
unsupported error: cannot find document handler for file: …
```

Exactly the intended behaviour described in CLAUDE.md: `main.c` registers only
`pdf_document_handler` and `img_document_handler`, so plain text is refused rather than
flowed onto an A5 canvas and counted. `g3test.g3` is raw Group 3 fax with no TIFF
container; its wrapped twin `g3test.tif` analyses fine, which makes the pair a neat
demonstration that recognition is by content, not extension.

**2. Bit depths mupdf rejects (10 files)** — `flower-minisblack-06/10/12/14`,
`flower-rgb-contig-10/12/14`, and `flower-rgb-planar-10/12/14`, which hit the depth check
before the planar one below.

```
format error: bits per sample illegal 10
```

mupdf's TIFF decoder accepts 1/2/4/8/16 and clamps 24/32 down to 16; the in-between depths
are simply not implemented. Note 24- and 32-bit *do* succeed, after a
`limiting bits per component to 16` warning.

**3. PlanarConfiguration = 2 (10 files)** — `flower-rgb-planar-02/04/08/16/24/32`, both
`flower-separated-planar-*`, `oxford.tif`, and `caspian.tif`.

```
unsupported error: image data is not in chunky format
```

mupdf reads chunky (interleaved) samples only. `caspian.tif` reaches this message after
its 64-bit float samples are clamped to 16 bits.

**4. Deprecated "old JPEG" (1 file)** — `zackthecat.tif`.

```
library error: jpeg error: Not a JPEG file: starts with 0xb6 0xe4
format error: decoded tile is the wrong size
```

Pre-TIFF-Technical-Note-2 JPEG-in-TIFF, which libtiff ships specifically to test backwards
compatibility. Its sibling `smallliz.tif` uses the same deprecated scheme and *does*
decode — see below.

If a change makes one of these files start succeeding, that is an improvement worth
recording here, not a surprise. If it makes a currently-succeeding file fail, that is a
regression.

## Against the last shipped binary

The same corpus run through the `pfc-regression` skill, comparing the shipped
`mupdf.exe` from ProFile Counter 3.3.0 (`C:\Program Files (x86)\ProFile Counter\mupdf.exe`,
built 2023-07-02, SHA-256 `1510ae54…ab1406f9`) against the current `pfc-tool.exe`:

```
powershell -File <skill>/scripts/Run-Regression.ps1 -CorpusRoot C:\git\profile-counter\test-files
```

| Verdict | Files |
| --- | --- |
| `IDENTICAL` | 42 |
| `BOTH_FAIL+PAGE_LINES` | 21 |
| `BOTH_FAIL` | 6 |
| `COLOR` | 1 |

(70 files: the 69 outside `damaged/` and `samples/`, which were added later, plus this document, which both binaries correctly refuse.)

**The failure sets are identical** — the same 27 files fail under both, so nothing in
`libtiff/` regressed across the rename of the tool, the mupdf upgrade, or the local
patches, and nothing newly started succeeding either. Every one of the 66 libtiff files
is `IDENTICAL` or `BOTH_FAIL`.

Two failure *messages* changed without changing the outcome. The old binary rejected the
6/10/12/14-bit images with `cannot unpack tile with N bits per component`; the current one
says `bits per sample illegal N`, and reaches that check before the planar check on
`flower-rgb-planar-10/12/14.tif`. And on the five non-documents the old binary ran PDF
repair first (`warning: repairing PDF document`, `error: no objects found`,
`cannot recognize version marker`) before giving up, where the current one refuses at the
handler with `Failed to open document`. Same verdict, less work.

### The one behavioural difference

`260000-001 Lighting Package.pdf` pages **24 and 28**: old `Color=1`, new `Color=0`.
Nothing else in 70 files differs.

The current binary is right. Rendering both pages at 200 dpi
(`mutool draw -F ppm -r 200 … 24`) and measuring the per-pixel channel spread
`max(R,G,B) - min(R,G,B)`:

| Page | Max spread | vs threshold `0.25` (63/255) | Old | New |
| --- | --- | --- | --- | --- |
| 24 | 15/255 = 0.059 | under → BW | Colour | **BW** |
| 28 | 15/255 = 0.059 | under → BW | Colour | **BW** |
| 25 (control) | 207/255 = 0.812 | over → colour | Colour | Colour |
| 5 (control) | 4/255 = 0.016 | under → BW | BW | BW |

Pages 24 and 28 render byte-identically and carry a faint colour cast well under the
shipping threshold. The current binary also flips both to colour at `0.02` (0.059 > 0.02),
which is the arithmetic working in both directions; the 2023 binary called them colour at
`0.25`, which the rendered page does not support.

Attributing that to any single change would be a guess — the old binary is both a
different mupdf version *and* predates
`patches/0001-test-device-colour-sampling.patch` — but the shape fits the patch, which
fixed a test device that sampled uninitialised memory and so returned colour it had never
actually seen.

Timing is a wash: 4.2s for either binary over the whole corpus, +1.2% for the current one.

## Results worth a second look

Two classifications disagree with the corpus documentation. Both are recorded as observed;
neither is fixed.

**`smallliz.tif` is a colour image reported as black-and-white.** The libtiff `README`
calls it an 8-bit YCbCr lizard, and it is plainly colour. The classification depends
entirely on the pixel-checking setting:

| | `checkPixels=0` | `checkPixels=1` |
| --- | --- | --- |
| threshold `0.02` | Colour | **BW** |
| threshold `0.25` | Colour | **BW** |

Colourspace inspection alone gets it right; sampling the decoded pixels gets it wrong at
any threshold. Since mupdf decodes this deprecated old-JPEG file without complaint but
fails outright on its sibling `zackthecat.tif`, the likely explanation is that the decode
yields luma only — the samples really are grey by the time the test device sees them. It
is the only file in the corpus that pixel checking calls BW at *every* threshold tried
despite a colour colourspace, which makes it the specimen to reach for if that path is
ever reworked.

**`flower-palette-02.tif` flips on the threshold.** It reports BW at the shipping `0.25`
and colour at `0.02`. That is the threshold behaving as designed — a 4-entry colormap of a
small flower is nearly grey — and it is the only file in `libtiff/` whose verdict moves
across that range, so it is the one to check when touching threshold handling.

### Sensitivity sweep

Re-running the whole corpus with one setting changed, counting only pages whose
black-and-white/colour *verdict* moves (a `Color=1` ↔ `Color=2` change is colour either
way and is not counted):

| Change | Pages that flip |
| --- | --- |
| threshold `0.25` → `0.02`, pixel checking on | 3 in `260000-001 Lighting Package.pdf`; `flower-palette-02.tif` |
| pixel checking on → off, threshold `0.25` | 3 in `260000-001 Lighting Package.pdf`; 7 in `330500-004 Fire Main System Data.pdf`; `flower-palette-02.tif`; `smallliz.tif` |

Nothing else in 69 files moves under either change. Pass/fail moves under neither: the
same 26 files fail in all three runs.

**Two TIFFs report 2 pages.** `dscf0013.tif` counts its EXIF thumbnail as a second page
(640x480 then 160x120), and `text.tif` reports two identical 367.78x87.32pt pages. Both
are multiple IFDs in the file, and counting IFDs as pages is what the image handler does.
Worth knowing before treating a TIFF page count of 1 as a given.
