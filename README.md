# ProFile Counter

[![Build](https://github.com/bhs720/profile-counter/actions/workflows/build.yml/badge.svg?branch=develop)](https://github.com/bhs720/profile-counter/actions/workflows/build.yml?query=branch%3Adevelop)

A Windows app that counts pages in batches of PDF and image files, and sorts them by page size and color.

**[Download the latest release](https://bhs720.github.io/profile-counter/)** (64-bit Windows, needs .NET Framework 4.8)

## What it does

Drop files or whole folders onto the window to get:

- The total number of files, pages and bookmarks
- Page counts for each paper size, such as ANSI A to E and ARCH B to E, split into color and black and white
- The size and color of every page
- A warning when two files have identical contents

You can edit the list of page sizes and adjust how sensitive the color detection is.

It reads PDF, TIFF, JPEG, PNG and BMP files. Word documents, web pages, e-books and ZIP files are rejected, because they have no fixed page count. To count a Word document, save it as a PDF first.

## Building it

You need Windows, the [.NET SDK](https://dotnet.microsoft.com/download), and Visual Studio 2019 or later with:

- The "Desktop development with C++" workload
- The "MSVC v142 - VS 2019 C++ x64/x86 build tools" component

```powershell
git clone --recurse-submodules https://github.com/bhs720/profile-counter.git
cd profile-counter
.\build.ps1
```

The first build takes several minutes because it compiles MuPDF from source. The finished app is in `app\x64\Release`.

To run the tests:

```powershell
dotnet test app\ProFileCounter.sln
```

The app has two parts: a C# window, and `pfc-tool.exe`, a small C program that reads the files. [CLAUDE.md](CLAUDE.md) explains how they fit together and why the build works the way it does.

## License

[GNU Affero General Public License v3.0](LICENSE). PDF and image files are read with [MuPDF](https://mupdf.com/), which is also available under the AGPL and is changed slightly by [these patches](app/pfc-tool/patches). The other components and their licenses are listed in [THIRD-PARTY-NOTICES.txt](installer/THIRD-PARTY-NOTICES.txt).
