# Rebuilds THIRD-PARTY-NOTICES.txt, which the installer puts beside the app.
#
# Run it after changing the mupdf version or a NuGet package, then review the diff. It
# needs the mupdf submodule and a restored app\ProFileCounter.sln.
#
# The list of components came from linking pfc-tool.exe with /MAP and matching the objects
# to mupdf's source folders. Check it again when mupdf is upgraded.
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot
$mupdf = Join-Path $root 'app\pfc-tool\mupdf'
$assets = Join-Path $root 'app\gui\obj\project.assets.json'
$target = Join-Path $PSScriptRoot 'THIRD-PARTY-NOTICES.txt'
$out = New-Object System.Text.StringBuilder

function Add-Text([string]$text) {
    [void]$out.Append($text.Replace("`r`n", "`n").Trim("`n") + "`n`n")
}

function Add-Section([string]$title, [string]$text) {
    $line = '=' * 78
    Add-Text "$line`n$title`n$line"
    Add-Text $text
}

function Read-Text([string]$path) {
    [IO.File]::ReadAllText((Join-Path $mupdf $path))
}

# The part of a file from the first match of $from up to the next match of $to.
function Read-Part([string]$path, [string]$from, [string]$to) {
    $text = Read-Text $path
    $start = [regex]::Match($text, $from)
    if (-not $start.Success) { throw "'$from' is not in $path." }
    $end = ([regex]$to).Match($text, $start.Index + $start.Length)
    if (-not $end.Success) { throw "'$to' is not in $path." }
    $text.Substring($start.Index, $end.Index - $start.Index)
}

Add-Text @'
PROFILE COUNTER: LICENSE AND THIRD-PARTY NOTICES

ProFile Counter is free software under the GNU Affero General Public License,
version 3. LICENSE.txt, installed beside this file, has the full text. It comes
with no warranty.

Source code, including the build scripts:

    https://github.com/bhs720/profile-counter

The code for each release is under the tag with its version number, such as v3.4.
MuPDF is a Git submodule, so get everything with:

    git clone --recurse-submodules https://github.com/bhs720/profile-counter.git

The "Source code (zip)" downloads that GitHub makes do not include MuPDF.

This program includes the components below. Their notices follow.
'@

Add-Section 'MuPDF (modified)' @'
Copyright (c) 2006-2026 Artifex Software, Inc.
https://mupdf.com/

Used under the GNU Affero General Public License, version 3 or later. See
LICENSE.txt.

pfc-tool.exe contains a MODIFIED version of MuPDF 1.28.2. It was changed for
ProFile Counter in August 2026 to fix how the test device samples image colors.
The changes are in app/pfc-tool/patches in the ProFile Counter source code. They
were not made or approved by Artifex.

MuPDF's jbig2dec and extract libraries are also copyright Artifex Software, Inc.
and used under the same license.
'@

# MuPDF's own sources that carry somebody else's notice.
Add-Section 'MuPDF: AES' (Read-Part 'source\fitz\crypt-aes.c' '/\*' '(?<=\*/)')
Add-Section 'MuPDF: Arcfour' (Read-Part 'source\fitz\crypt-arc4.c' '/\*' '(?<=\*/)')
Add-Section 'MuPDF: MD5' (Read-Part 'source\fitz\crypt-md5.c' '/\*' '(?<=\*/)')
Add-Section 'MuPDF: number formatting' (Read-Part 'source\fitz\ftoa.c' '/\*\s+Copyright' '(?<=\*/)')
Add-Section 'MuPDF: Unicode data' (Read-Part 'source\fitz\ucdn.c' '/\*' '(?<=\*/)')
Add-Section 'MuPDF: bidirectional text' (Read-Part 'source\fitz\bidi.c' '/\*' '/\*\s+\* Includes')

Add-Section 'Adobe CMap resources' (
    (Read-Part 'resources\cmaps\90ms-RKSJ-H' '%%Copyright: Copyright' '%%EndComments') -replace '(?m)^%%Copyright: ?', '')

Add-Section 'libjpeg' (
    "This software is based in part on the work of the Independent JPEG Group.`n`n" +
    (Read-Part 'thirdparty\libjpeg\README' 'The authors make NO WARRANTY' 'The Unix configuration script'))

Add-Section 'FreeType' (
    "Portions of this software are copyright The FreeType Project (https://freetype.org).`n" +
    "All rights reserved.`n`n" + (Read-Text 'thirdparty\freetype\docs\FTL.TXT'))

Add-Section 'HarfBuzz' (Read-Text 'thirdparty\harfbuzz\COPYING')
Add-Section 'HarfBuzz: Universal Shaping Engine data' (Read-Text 'thirdparty\harfbuzz\src\ms-use\COPYING')
Add-Section 'OpenJPEG' (Read-Text 'thirdparty\openjpeg\LICENSE')
Add-Section 'Little CMS' (Read-Text 'thirdparty\lcms2\LICENSE')
Add-Section 'zlib' (Read-Text 'thirdparty\zlib\LICENSE')
Add-Section 'Brotli' (Read-Text 'thirdparty\brotli\LICENSE')
Add-Section 'MuJS' (Read-Text 'thirdparty\mujs\COPYING')
Add-Section 'Leptonica' (Read-Text 'thirdparty\leptonica\leptonica-license.txt')

Add-Section 'Tesseract OCR and Gumbo' (
    "Tesseract: copyright Google Inc., Hewlett-Packard and the Tesseract authors.`n" +
    "Gumbo: copyright Google Inc.`n`n" + (Read-Text 'thirdparty\tesseract\LICENSE'))

Add-Section 'Fonts: URW++ base 14' (Read-Text 'resources\fonts\urw\OFL.txt')
Add-Section 'Fonts: Charis SIL' (Read-Text 'resources\fonts\sil\OFL.txt')
Add-Section 'Fonts: Noto' (
    "Copyright Google LLC and the Noto Project Authors.`nNoto is a trademark of Google LLC.`n`n" +
    (Read-Text 'resources\fonts\noto\COPYING'))
Add-Section 'Fonts: Source Han Serif' (
    "Copyright Adobe Systems Incorporated (http://www.adobe.com/), with Reserved Font`nName 'Source'.`n`n" +
    (Read-Text 'resources\fonts\han\LICENSE.txt'))

# The .NET assemblies, at the versions the build resolved.
if (-not (Test-Path $assets)) { throw 'Run "dotnet restore app\ProFileCounter.sln" first.' }
$project = [IO.File]::ReadAllText($assets) | ConvertFrom-Json
$folder = @($project.packageFolders.PSObject.Properties)[0].Name
$packages = @{}
foreach ($library in $project.libraries.PSObject.Properties) {
    if ($library.Value.type -eq 'package') {
        $packages[$library.Name.Split('/')[0]] = Join-Path $folder $library.Value.path
    }
}

Add-Section 'Newtonsoft.Json' ([IO.File]::ReadAllText((Join-Path $packages['Newtonsoft.Json'] 'LICENSE.md')))

$microsoft = $packages['System.Resources.Extensions']
Add-Section "Microsoft .NET libraries`n(System.Buffers, System.Memory, System.Numerics.Vectors,`nSystem.Resources.Extensions, System.Runtime.CompilerServices.Unsafe)" (
    [IO.File]::ReadAllText((Join-Path $microsoft 'LICENSE.TXT')) +
    "`n`nMicrosoft's own third-party notices:`n`n" +
    [IO.File]::ReadAllText((Join-Path $microsoft 'THIRD-PARTY-NOTICES.TXT')))

$patterns = Get-ChildItem (Join-Path $mupdf 'resources\hyphen\license') -Filter *.info | Sort-Object Name
Add-Section 'Hyphenation patterns' (
    "From the tex-hyphen project, https://github.com/hyphenation/tex-hyphen`n" +
    "Each language has its own authors and license, listed below.`n`n" +
    (($patterns | ForEach-Object { "--- $($_.BaseName)`n`n" + [IO.File]::ReadAllText($_.FullName).Trim() }) -join "`n`n"))

# UTF-8 with a byte order mark, so that Notepad always shows the authors' names correctly.
$text = [regex]::Replace($out.ToString().Replace("`r`n", "`n"), '[ \t]+\n', "`n").TrimEnd() + "`n"
[IO.File]::WriteAllText($target, $text.Replace("`n", "`r`n"), (New-Object System.Text.UTF8Encoding $true))
"Wrote $target ($([Math]::Round((Get-Item $target).Length / 1KB)) KB)"
