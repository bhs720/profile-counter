# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

ProFile Counter (internal namespace `TIFPDFCounter`) is a Windows desktop app for batch-analyzing PDF files: page count, page dimensions (mapped to named paper sizes like ANSI-A/ARCH-D), color vs. black-and-white classification, bookmark count, and duplicate detection via MD5. Users drag-and-drop files/folders onto the main window and get a grid report.

It is two separate projects glued together by a subprocess boundary:

- **`app/gui`** — a C# WinForms app (`ProFile Counter.csproj`, .NET Framework 4.8, target `TIFPDFCounter` namespace). This is the UI and orchestration layer.
- **`app/pfc-tool`** — a native C/C++ console EXE (`pfc-tool.vcxproj`, producing `pfc-tool.exe`) that links against MuPDF, built from source out of the `app/pfc-tool/mupdf` git submodule (pinned to tag `1.28.2`, vendored from [ArtifexSoftware/mupdf](https://github.com/ArtifexSoftware/mupdf)). It does the actual PDF parsing/rendering and prints results as plain text to stdout. The project and its output are deliberately *not* called `mupdf` — the submodule ships its own `platform/win32/mupdf.vcxproj` viewer, and sharing the name made the two easy to confuse.

The C# app never links against MuPDF directly — it shells out to `pfc-tool.exe` as a child process per file and parses its stdout line-by-line. Understanding that protocol is essential before touching either side.

## Build

The two halves have different prerequisites. The C# app needs only the .NET SDK: its net48 reference assemblies come from the `Microsoft.NETFramework.ReferenceAssemblies` package, so no Visual Studio targeting pack is required. `pfc-tool` needs Visual Studio 2019+ (or matching MSBuild) with the C++ desktop workload.

`pfc-tool.vcxproj` pins `PlatformToolset` to v142, matching the mupdf submodule, which hardcodes v142 in all 349 `<PlatformToolset>` entries across its 32 `platform/win32` project files. Artifex's own docs (`docs/reference/cxx-and-derived-bindings.rst`) tell you to install the v142 tools rather than retarget. On a newer Visual Studio that toolset is not present by default and MSBuild fails with **MSB8020**; add the individual component **"MSVC v142 - VS 2019 C++ x64/x86 build tools (v14.29-16.11)"** (VS 2026 still offers it — do not use "Remove out-of-support components", which strips it back out). The ARM, Spectre, ATL/MFC and C++/CLI v142 variants are not needed.

A newer toolset does work if you ever need one: pass `/p:PlatformToolset=`, which the `PreBuildEvent` forwards to the nested mupdf build so `libmupdf.lib` and `pfc-tool.exe` are never compiled with mismatched toolsets. Prefer installing v142 — it keeps a bare `msbuild app\pfc-tool\pfc-tool.sln` working and matches what upstream tests.

`pfc-tool.exe` links the **static** CRT (`/MT`, `/MTd`). It ships as a bare executable next to the GUI with no redistributable, so it must not depend on `MSVCP140.dll`/`VCRUNTIME140.dll`. mupdf's own projects hardcode `MultiThreadedDLL`, so the `PreBuildEvent` injects `static-crt.props` into the nested build via `/p:ForceImportAfterCppTargets` to override them without editing the submodule. If you change the runtime in `pfc-tool.vcxproj`, change `static-crt.props` to match or the link will fail on CRT mismatch. Verify with `dumpbin /dependents app\x64\Release\pfc-tool.exe` — `KERNEL32.dll` should be the only entry.

Clone with submodules, or run `git submodule update --init --recursive` after cloning — `app/pfc-tool/mupdf` and its own nested thirdparty submodules (freetype, harfbuzz, tesseract, etc.) must be checked out before building.

There are two solutions, and no project belongs to both:

- **`app/ProFileCounter.sln`** — managed only: the WinForms GUI, the `ProFileCounter.Core` class library it depends on, and the xUnit test project. `dotnet build app\ProFileCounter.sln -c Release` is the normal C# build; `dotnet test app\ProFileCounter.sln` is what to run after changing C# code.
- **`app/pfc-tool/pfc-tool.sln`** — native only. `msbuild app\pfc-tool\pfc-tool.sln /p:Configuration=Release /p:Platform=x64` builds the analyzer, and is only needed after editing `main.c`, bumping the mupdf tag, or refreshing a patch.

They are separate because the dotnet CLI cannot build C++ projects: the C++ targets are .NET Framework assemblies that MSBuild-on-.NET cannot load, and no flag changes that. While the vcxproj shared a solution with the GUI, `dotnet build` (and later `dotnet test`) could never run against the managed side.

**Both solutions deliberately output to the same `app\x64\$(Configuration)\`**, because `FileAnalyzer` launches `pfc-tool.exe` as a bare relative filename from the GUI's working directory, so the two executables have to sit side by side. Each project derives that directory from `$(ProjectDir)`, never `$(SolutionDir)`, so no solution file is load-bearing: either solution can be moved or renamed without changing what gets built or where it lands. Keep any new `OutDir`/`OutputPath` `$(ProjectDir)`-relative — a `$(SolutionDir)`-relative path relocates output silently rather than failing, and the stale `pfc-tool.exe` left behind in `app\x64\Release\` is what the GUI would then launch and the installer would package.

Building `pfc-tool` triggers a `PreBuildEvent` that applies the local mupdf patches (see below) and then invokes the submodule's own `mupdf/platform/win32/mupdf.sln` to build `libmupdf` from source (matching `$(Configuration)`/`$(Platform)`), after which `pfc-tool` links against the resulting `libmupdf.lib`. This nested-build approach (rather than folding mupdf's project graph directly into `pfc-tool.sln`) exists because mupdf's own build scripts (e.g. `bin2coff`'s font-embedding step) hardcode paths relative to `$(SolutionDir)` assuming `mupdf.sln` itself is the entry point — nesting the invocation keeps those assumptions intact instead of relying on `ProjectReference`-based inclusion.

## Local mupdf patches

`app/pfc-tool/patches/` holds fixes carried against the pinned mupdf tag. The submodule is a pristine upstream checkout, so edits made inside it are untracked here and are wiped by the next `git submodule update` — keeping them as patch files means they are version controlled and reapplied on every build. `apply-patches.cmd` (run from the `pfc-tool` `PreBuildEvent`) applies every `*.patch` in that directory to the submodule. It is idempotent: an already-applied patch is skipped, and a patch that no longer applies **fails the build** rather than silently producing an unpatched binary — which is the signal to refresh the patch after bumping the mupdf tag. It requires `git` on `PATH`.

These patches are deliberately not submitted upstream. Currently: `0001-test-device-colour-sampling.patch` fixes three defects in mupdf's test device (the device `FileAnalyzer` relies on for colour detection). Two made it sample uninitialised memory, so the same file could be classified black-and-white or colour at random between runs — most importantly, both image-sampling call sites passed the `fz_color_converter` arguments in `(dst, src)` order when the declared order is `(src, dst)`. The third made it sample *undecoded* data: the compressed fast path in `fz_test_fill_image()` assumed `fz_open_compressed_buffer()` returns samples, but the "full image formats" (JPX, PNG, TIFF, BMP, GIF, PNM, PSD, JXR) fall through the switch in `fz_open_image_decomp_stream()` and come back still encoded. A JPX image therefore tripped colour detection on the ASCII `jP` of its JP2 signature box at the second pixel, at any threshold, before anything was decoded. The fast path is now restricted to compressions that genuinely decode to samples; the rest go through `fz_get_pixmap_from_image()`.

`build.ps1` builds both, native first, and is what to use before cutting a release — the split removed the ordering guarantee a single-solution build used to give, that a fresh `pfc-tool.exe` ends up beside a fresh GUI:

```
.\build.ps1 -Configuration Release
```

Or each half on its own:

```
dotnet build app\ProFileCounter.sln -c Release
msbuild app\pfc-tool\pfc-tool.sln /p:Configuration=Release /p:Platform=x64
```

The managed build needs no `Platform` argument: the GUI project is x64 and writes to `app\x64\$(Configuration)\` unconditionally.

Output lands in `app\x64\Release\` (or `app\x64\Debug\`) containing `ProFile Counter.exe`, `ProFile Counter.exe.config`, `pfc-tool.exe`, `ProFileCounter.Core.dll`, `Newtonsoft.Json.dll`, and `System.Resources.Extensions.dll` plus its dependency closure (`System.Buffers.dll`, `System.Memory.dll`, `System.Numerics.Vectors.dll`, `System.Runtime.CompilerServices.Unsafe.dll`) side by side — `ProFile Counter.exe` expects `pfc-tool.exe` in its own working directory (see `AnalysisOptions.DefaultToolPath` in `app/core/AnalysisOptions.cs`, which holds `pfc-tool.exe` as a bare relative filename, and `PfcToolProcess`, which launches it). `libmupdf.lib` itself lands under `app\pfc-tool\mupdf\platform\win32\x64\Release\`, per the submodule's own build layout.

### Why System.Resources.Extensions ships

`MainForm.resx` (`$this.Icon`) and `SettingsWindow.resx` (`panel1.BackgroundImage`) each hold a `System.Drawing` object as `bytearray.base64`. The `GenerateResource` task running on .NET cannot instantiate those types in order to round-trip them, so `dotnet build` fails with **MSB3822**/**MSB3823**. The project sets `GenerateResourceUsePreserializedResources`, which copies the base64 through untouched instead — at the cost of making `System.Resources.Extensions` a *runtime* dependency, because those two `.resources` files now name `DeserializingResourceReader` in their header. The other five are unaffected and are byte-identical to what the pre-SDK build produced.

Two consequences worth knowing before touching any of this:

- **`ProFile Counter.exe.config` is now required at runtime, not merely nice to have.** The `.resources` headers name `System.Resources.Extensions, Version=4.0.0.0` while the shipped assembly is `8.0.0.0`, and the binding redirect reconciling them lives in that config, which the SDK generates from `app.config`. Without it `MainForm.InitializeComponent` throws `FileLoadException` reading its icon, so the app does not start at all. The installer ships it for exactly this reason; before the SDK conversion it did not need to.
- **The package is pinned to 8.0.0 deliberately.** From 9.0.0 it depends on the split-out NRBF reader and drags `System.Formats.Nrbf`, `System.Reflection.Metadata`, `System.Collections.Immutable` and `Microsoft.Bcl.HashCode` along too — ten files beside the exe instead of five. Nothing here needs `BinaryFormatter` payloads; both resources are TypeConverter-based.

A successful build proves none of this. After changing the resource pipeline, the package version or the installer's file list, launch the app and confirm the main window's title-bar icon and the settings window's panel background still render.

The managed side has an automated test suite; see **Tests** below. The native tool does not — it is covered by the `pfc-regression` skill against a shipped baseline.

## What pfc-tool will and won't open

`main.c` registers `pdf_document_handler` and `img_document_handler` individually instead of calling `fz_register_document_handlers()`. Only formats whose page count and page dimensions are properties of the file are counted — PDF, and TIFF/JPEG/PNG/BMP via the image handler.

Everything else mupdf can open is deliberately excluded. The reflowable formats (txt, html, xhtml, md, epub, mobi, fb2) and the Office formats have no intrinsic pagination: mupdf converts them to HTML and flows the result onto `FZ_DEFAULT_LAYOUT_W/H`, a 420x595pt A5 canvas. Measured before the handlers were dropped, a plain `.txt` reported 11 pages, a one-line `.html` reported 1, a spreadsheet reported 4, and a landscape PowerPoint deck reported 2 — every one of them A5 portrait. Those numbers describe mupdf's default layout rather than the document, and they would land in `PageSizeCounter` as 5.83x8.27in, a size matching no ANSI or ARCH bucket. `cbz` is excluded for the same reason: it turns an archive's image entries into "pages".

Dropping handlers is not sufficient on its own. mupdf's PDF repair scans a file for a `%PDF` marker and rebuilds a document from whatever it finds, so a `.zip` full of PDFs was reported as a document carrying the page count of the first one inside — and `pdf_document_handler` obviously cannot be dropped. `archive_kind()` therefore reads the first 262 bytes (enough to reach TAR's `ustar` magic at offset 257) and refuses ZIP, 7-Zip, RAR, gzip, bzip2, xz and TAR containers before `fz_open_document` sees the file. Recognition is by magic number, not extension, so a renamed archive is still caught. The ZIP signature also covers `.docx`/`.xlsx`/`.pptx`/`.epub`, which are ZIP containers.

This is a blocklist of container formats rather than an allowlist of known-good headers, and deliberately so: genuinely damaged PDFs may carry garbage before their `%PDF` marker, and mupdf repairs them successfully. `test-files/` and the wider problem-file corpus depend on that repair path continuing to work.

## The pfc-tool.exe stdout protocol

Defined by `app/pfc-tool/main.c` on the producer side and parsed by `PfcToolProtocol` (`app/core`) on the consumer side. If you change one, update the other:

```
pfc-tool.exe "<filename>" <colorThreshold|-1> <checkPixels 0|1>
```

stdout (unbuffered, flushed per line so the C# side can stream progress):
```
PageCount=<n> BookmarkCount=<n>
Page=<pageNum> Size=<widthPt>,<heightPt> Color=<-1|0|1|2>
Damaged=<pageNum>
Page=<pageNum> Size=<widthPt>,<heightPt> Color=<-1|0|1|2>
...
```
`Size` is in PDF points; `FileAnalyzer` converts to inches (÷72) before building a `TPCFilePage`. `Color` is `-1` (unknown/analysis skipped or failed), `0` (BW), `1` or `2` (color) — mapped to the `ColorMode` enum. A non-zero exit code, a missing/garbled line, a page count of zero, or a page count that doesn't match the number of `Page=` lines received are all treated as failures (`FileAnalyzer.Fail`).

A `Damaged=<pageNum>` line follows the `Page=` line of any page that has lost its record or
some of its content, or that could not be measured. The page is still counted and the file
still succeeds; `MainForm` marks the page. `page_damage()` in `main.c`
inspects the page objects rather than relying on MuPDF's warnings, which do not say which
page is affected and are not printed for lost content when colour analysis is off. A page
with no `/Contents` is blank on purpose and is not damaged. Content that exists but cannot
be decoded is not detected.

It is a separate line, rather than a field on `Page=`, so that the `pfc-regression` scripts
keep comparing every page. They list damaged pages separately.

stderr carries MuPDF's own messages, and the reason for each damaged page. A line about one page
starts `Page <pageNum>: `. MuPDF's page tree warnings are deliberately left without it, because
they are printed while looking for a different page. The text is shown when a file fails, and in
the tooltips of a damaged page and its file. Many intact files print messages too, so they never
mark a file.

One message does fail a file, even with exit code 0: `system error: read error: `, meaning Windows
could not read it, as when a network drive is lost partway. MuPDF treats that point as the end of
the file, so a color page can come out black and white. Do not match `read error; treating as end
of file` instead: MuPDF also prints that for damaged contents.

## Processing pipeline (C# side)

The managed side is two assemblies. `app/gui` is the WinForms application;
`app/core` (`ProFileCounter.Core.dll`) holds the whole analysis pipeline with no UI
dependency, so it can be tested without building a Form. **Both use the
`TIFPDFCounter` namespace** — namespaces span assemblies, so moving a type between them
changes no `using` statement. Only duplicate *type names* would collide.

1. `MainForm` handles drag-drop, expands dropped folders (`FileDiscovery`, `app/core`),
   filters out files already summarized (`DropFilter`, `app/core`), and opens a
   `ProcessWindow` with the result. `FileDiscovery` reads each folder once even when a
   junction or symbolic link also leads to it, and lists files under the folder's real
   path so that `DropFilter` recognises them later. A folder that cannot be read is
   reported to the user, never skipped silently.
2. `ProcessWindow` (`app/gui`) is now UI only. It builds `AnalysisOptions` from
   `Settings.Current`, wraps itself in a `ControlDispatcher`, and hands both plus the
   file list to an `AnalysisBatch`. The batch already posts every event through that
   dispatcher onto the UI thread, so `ProcessWindow`'s four handlers paint what it
   reports without marshalling themselves; see the comment on the `ControlDispatcher`
   class declaration for the starvation that blocking (rather than posting) would cause.
3. `AnalysisBatch` (`app/core`) runs the bounded worker pool: at most
   `ProcessorCount - 1` analyzers at once, refilled as each completes, finishing only
   when the queue and the running set are both empty. All of its state lives on the
   injected `IDispatcher`'s thread: `Start()`, `Cancel()` and both analyzer callbacks
   post onto it rather than mutating anything directly, so the batch holds no lock and
   no re-entrancy guard — `Post` never runs an action inline, so `FileAnalyzer.Go()`
   completing synchronously posts a completion rather than re-entering the pump. An
   `IDispatcher` must also never run two posted actions concurrently with each other —
   `ThreadPool.QueueUserWorkItem` is not a valid implementation on its own, because it
   satisfies "never inline" while still letting two callbacks mutate the batch's state at
   the same moment; see `IDispatcher.Post`'s XML doc for the full contract. `Cancel()` is
   itself asynchronous: it posts too, so cancellation does not take effect inside the
   caller's stack frame. Events carry a `BatchItem` (index plus filename), which is how
   the GUI maps a result back to a grid row. It also collapses duplicate paths, so no
   file can be counted twice in the totals. It and `DropFilter` both compare paths with
   `PathIdentity.NewComparer()`, which also treats a mapped drive as the network path behind
   it; do not give either its own rule, because the two disagreeing
   is how a file re-dropped in a different letter case came to be counted twice.
4. `FileAnalyzer` (`app/core`) owns one `pfc-tool.exe` child through the
   `IPfcToolProcess` seam, accumulates a `TPCFile` from the parsed lines, and completes
   only once all three signals — stdout EOF, stderr EOF and process exit — have arrived.
   There is deliberately no timeout; see the comments in the class. The real seam
   implementation is `PfcToolProcess`; tests substitute a fake.
5. `PfcToolProtocol` (`app/core`) is the pure half: it formats the command line and
   parses one line of stdout, with no state and no process. The culture-invariance and
   the unsigned `Size=` pattern both live here.
6. Completed `TPCFile` results feed `PageSizeCounter` (`app/core`), which buckets pages
   into user-defined `PageSize` ranges (`IsMatch` checks both orientations) plus
   colour/BW/unknown counts, for the summary grid in `MainForm`. `DuplicateFiles`
   (`app/core`) compares files that may have been moved or deleted since they were counted,
   so it returns the ones it could not read instead of throwing.

Open files and folders through `LongPath.ForOpening` (`app/core`), and keep the ordinary path
everywhere else. Without it Windows refuses paths of 260 characters or more, or silently finds
nothing in them. The test host is exempt from that limit and the app is not, so a test in the
test process proves nothing about long paths; `LongPathTests` compiles and runs a small program.

## Tests

```
dotnet test app\ProFileCounter.sln
```

**Run this after changing any C# code.** It builds `app/core` and `app/tests` only — not
the WinForms project, and not the native tool. The tests are in `app/tests`
(xUnit v2, net48) and reference `app/core` alone, which is what keeps them fast and
keeps `dotnet test` off the WinForms build.

Most are hermetic: a fake `IPfcToolProcess` drives the analyzer's three completion
signals in every order, a fake factory drives the batch's pool invariants, and the
protocol parser is tested as a pure function under a comma-decimal culture.

A handful of integration tests run the real `pfc-tool.exe` over `test-files/`. They find
it by walking up to `app\x64\{Release,Debug}\` and **report as skipped, not failed, when
it has not been built** — so a C# change does not require the multi-minute native build.
They assert protocol conformance only. Colour classification is verified by the
`pfc-regression` skill against a shipped baseline; do not duplicate it here.

One guard is deliberately untested on its contended path, because that path is not
reachable through the real seam: `FileAnalyzer`'s `completionRaised` `CompareExchange`
looks like it protects `Complete()`'s two callers — `SignalArrived()` and Go()'s catch —
from racing each other, but against the real `PfcToolProcess` they cannot actually
contend. If a later step in `PfcToolProcess.Start()` throws after an earlier one
succeeded, only a subset of the three completion signals can still fire, so the signal
counter never reaches zero and `SignalArrived()` never calls `Complete()` — Go()'s catch
is the only caller, for that file. The guard stays anyway as cheap defence-in-depth
against a differently-behaved `IPfcToolProcess` a third party could implement, and it
also makes a double `Go()` harmless. The concurrency test that remains measured 0
detections in 10 against a deliberately broken guard, which confirms there is nothing to
contend it with here, not that the guard is unverified. Do not remove that
`CompareExchange` on the strength of this reasoning — see the XML doc on
`completionRaised` in `FileAnalyzer.cs` for the full argument.

Neither new project sets `PlatformTarget`. `dotnet test` on net48 may host the tests at
x86, and an x64-marked `ProFileCounter.Core.dll` would fail to load. The GUI stays x64.

`app/tests` deliberately keeps the default `bin\` output rather than the
`app\x64\$(Configuration)\` the other two projects share: the installer packages from
that directory, and the xunit and testhost assemblies must never land in it.

## Continuous integration

`.github/workflows/build.yml` runs on every push to `develop` and every PR into `develop` or `master`. It
builds both solutions, runs the tests, builds the installer, installs it and starts the
app, then attaches the installer to the run. It does not replace the `pfc-regression` run,
whose corpus must not be uploaded.

Builds of `develop` also replace the installer on a single pre-release tagged
`development`. This needs `develop` to be the repository's default branch: GitHub does not
let a workflow's token release a commit whose workflow files differ from the default
branch's.

Every build other than a version tag is versioned
`<last published release>.9000.<run number>`, e.g. `3.3.9000.12` while 3.4 is in
development, taking the published version from
`docs/latest_version.json`. That sorts between the two releases, so testers are not
prompted to go back to 3.3 but are prompted to move to 3.4. The workflow rewrites
`AssemblyInfo.cs` in its own checkout only; the committed version stays that of the next
release.

`pfc-tool.exe` is cached under the git tree hash of `app/pfc-tool`, so mupdf is only
fetched and built when something in there changes. Anything that affects the binary has to
live under that directory, or a stale one will be reused.

Pushing a tag such as `v3.4` builds the committed version and puts the installer on a
**draft** release. The build stops if the tag, `AssemblyInfo.cs`, `script.iss` and the
download link in `docs/index.html` do not all name the same version. To release:

1. Run `pfc-regression`, then tag the `develop` commit and push the tag.
2. Install and test the draft's installer.
3. Merge `develop` into `master` with a merge commit, which updates the website, and
   publish the draft straight afterwards, because the website links to it.
4. Bump `docs/latest_version.json` on `develop` and merge that to `master`, last.

## Settings

`Settings.cs` is a static singleton over `UserSettingsStore` (`app/core`), which keeps `UserSettings` as JSON in `%LocalAppData%\ProFile Counter\UserSettings.json`. `MainForm` saves on every close.

- **Never write, rename or delete `UserSettings.xml`.** Versions from 3.2.1 to the first 3.4 keep their settings there and reject the whole file if it holds an element they do not know; 3.3 and earlier then overwrite it with defaults, losing custom page sizes. It is imported once, when there is no JSON file, and then left alone so that going back is safe. Changes made after that do not carry over between old and new versions. The import also reads 3.2.0, which called the page size list `PageStore`; the settings of 3.0 and 3.1 have another format, so those users get the defaults and a message.
- **To add a setting**, add a property with a default to `UserSettings`. `PageSizes` is the exception: a default there would be added to the user's own list, so the store fills it in.
- Settings the app does not know are kept and written back, so a later version's survive.
- `SettingsFile<T>` reads and writes the JSON. A file it cannot read is copied to `UserSettings.json.bad` before defaults replace it, and the user is told; if the copy fails, nothing is saved that session. The old XML file is not imported in its place, because its settings may be long out of date. If the XML file cannot be opened, nothing is saved that session either, so that the next start imports it. Having no file at all is a first run and says nothing.

`UserSettings.DefaultPageSizes` holds the standard paper sizes (ANSI/ARCH series). `PageSizeManager`/`PageSizeEditor` forms let users edit the page size list at runtime. `ShowWarnings` only hides the marks for damaged pages; `MainForm` records them either way.

## Other components

- `docs/` is the GitHub Pages update-check + download site (`index.html`, `latest_version.json`) — `Settings.DefaultUserSettings.AppUpdateJsonUrl` points at it, and `MainForm` polls it on startup when `CheckForProgramUpdates` is set.
- `installer/script.iss` is an Inno Setup script that packages the Release|x64 output (`ProFile Counter.exe`, `pfc-tool.exe`, `Newtonsoft.Json.dll`) into the distributable installer. Bump `MyAppVersion` there together with `AssemblyVersion` in `app/gui/Properties/AssemblyInfo.cs` when cutting a release. `AssemblyVersion` is the real product version; the csproj no longer carries one, its old `ApplicationVersion` having been ClickOnce leftover that never matched.
- **`docs/latest_version.json` is bumped last, and only once the release is genuinely published** — the installer built, uploaded, and linked for download from `docs/index.html`. That file is what triggers the update prompt in every running copy (`MainForm.CheckForProgramUpdates` compares it against `Application.ProductVersion`), so raising it before there is something to download points users at a release that does not exist. An `AssemblyInfo.cs`/installer/`index.html` version ahead of `latest_version.json` is the normal in-development state, **not** a bug to fix.
- `installer/THIRD-PARTY-NOTICES.txt` and `LICENSE` are installed beside the app, because the AGPL and the bundled components' licenses require it. The notices file is generated: after bumping the mupdf tag or a NuGet package, run `installer/update-notices.ps1` and review the diff. It is committed because CI does not check out mupdf when `pfc-tool.exe` is cached.
- `test-files/` contains sample files used for manual testing — there is no automated harness driving them. Three real-world PDFs (including a known mupdf color-detection edge case, per the filename) sit at the top; `test-files/libtiff/` holds the libtiff distribution's `pics-3.8.0` sample corpus, 66 files exercising decoder paths no PDF reaches (bilevel fax, palette, YCbCr, CMYK, CIE LogLuv, tiled and planar layouts, 2- to 64-bit depths). **`test-files/expected-results.md` records what `pfc-tool.exe` currently reports for every one of them**, including the 26 that deliberately fail, the two colour classifications that disagree with the corpus documentation, and a full `pfc-regression` comparison against the 3.3.0 binary. Consult it before assuming a page count, page size or colour verdict is a regression; update it when a change moves any of those numbers. The directory was called `test files` (with a space) until 2026-08-31 — `RepoLayout` finds it by exact name.
