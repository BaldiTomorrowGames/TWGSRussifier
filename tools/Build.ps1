<#
.SYNOPSIS
    Builds TWGSRussifier, checks the DLL and the mod's data, and packages the release zip.

.DESCRIPTION
    Windows PowerShell 5.1 and PowerShell 7 compatible. Steps:
      1. dotnet build TWGSRussifier.sln -c Release (always a full rebuild; any warning fails the build).
      2. DLL check: the version equals the csproj <Version>, the target is .NET Standard 2.0, no reference to a test,
         probe or automation assembly, no DEBUG-only code (PosterScanner, the "Enable Dev Mode" setting).
      3. With -DataDir: data check (tools\RussifierDataCheck.cs): JSON, keys, placeholders, long dashes, the keys the
         code references, poster data, PNG and audio files, unused files.
      4. With -Package: the release zip TWGSRussifier_v<Version>.zip in -OutDir, laid out like release 1.5.5
         (BepInEx/plugins/TWGSRussifier.dll + BALDI_Data/StreamingAssets/Modded/twgs.plus.russifier/...), entries in
         ordinal order with one fixed time stamp (the commit time of HEAD), plus a SHA-256 list of every entry.
    The script never writes under a path that contains "steamapps" or into a game folder (one with BALDI.exe or
    BALDI_Data), and it never starts the game.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build.ps1 -DataDir ..\TWGSRussifier.work\assets\twgs.plus.russifier -Package -OutDir ..\out

.EXAMPLE
    # Translators: check the data only (no .NET SDK needed).
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build.ps1 -DataOnly -DataDir <folder twgs.plus.russifier>
#>
[CmdletBinding()]
param(
    # The mod's data folder (twgs.plus.russifier). Without it the data is not checked and nothing can be packaged.
    [string]$DataDir,

    # The game's Subtitles_En.json (BALDI_Data\StreamingAssets). Optional: compares the {n} placeholders with the
    # English text and accepts game keys that have no translation.
    [string]$EnglishFile,

    # List of files that must not be shipped. Default: UNUSED.md in the folder "unused" next to the data folder, if any.
    [string]$UnusedList,

    # Folder with the reference DLLs (passed to MSBuild as DependenciesDir). Default: Dependencies\ in the repository.
    [string]$DependenciesDir,

    # Build the release zip (needs -DataDir and a run without errors).
    [switch]$Package,

    # Where the zip goes. Default: build\release in the repository (git-ignored).
    [string]$OutDir,

    # Use the DLL that is already built instead of building again.
    [switch]$SkipBuild,

    # Check the data only: no build, no DLL check, no package.
    [switch]$DataOnly,

    # Treat data warnings as errors.
    [switch]$WarningsAsErrors,

    # List every key the code references (kind, key, file:line).
    [switch]$ShowCodeKeys
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$RepoRoot = Split-Path -Parent $PSScriptRoot
$ProjectDir = Join-Path $RepoRoot 'TWGSRussifier'
$Csproj = Join-Path $ProjectDir 'TWGSRussifier.csproj'
$Solution = Join-Path $RepoRoot 'TWGSRussifier.sln'
$DllPath = Join-Path $ProjectDir 'Build\TWGSRussifier.dll'
$CheckerSource = Join-Path $PSScriptRoot 'RussifierDataCheck.cs'
$ModFolder = 'twgs.plus.russifier'

$script:Errors = 0
$script:Warnings = 0

function Write-Step([string]$text) { Write-Host ''; Write-Host "== $text" -ForegroundColor Cyan }
function Write-Ok([string]$text) { Write-Host "   ok: $text" }
function Write-Bad([string]$text) { $script:Errors++; Write-Host "   ERROR: $text" -ForegroundColor Red }
function Write-Warn([string]$text) { $script:Warnings++; Write-Host "   WARNING: $text" -ForegroundColor Yellow }

# Refuses any write target under steamapps or inside a game folder.
function Assert-SafeWritePath([string]$path, [string]$what) {
    $full = [IO.Path]::GetFullPath($path)
    if ($full -match '(?i)steamapps') {
        throw "Refusing to write $what under a path that contains 'steamapps': $full"
    }
    $dir = $full
    while ($dir) {
        if ((Test-Path -LiteralPath (Join-Path $dir 'BALDI.exe')) -or (Test-Path -LiteralPath (Join-Path $dir 'BALDI_Data'))) {
            throw "Refusing to write $what inside a game folder ($dir): $full"
        }
        $parent = Split-Path -Parent $dir
        if ($parent -eq $dir) { break }
        $dir = $parent
    }
    return $full
}

function Get-Sha256([string]$path) {
    return (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
}

function Get-CsprojVersion {
    [xml]$xml = Get-Content -LiteralPath $Csproj -Raw -Encoding UTF8
    $node = $xml.SelectSingleNode('/Project/PropertyGroup/Version')
    if ($null -eq $node) { throw "No <Version> in $Csproj" }
    $v = $node.InnerText.Trim()
    if ($v -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$') { throw "The csproj <Version> '$v' is not of the form X.Y.Z" }
    return $v
}

# Latin-1 view of the bytes: every byte becomes one char, so ASCII and UTF-16 needles can be searched ordinally.
function Find-Bytes([string]$latin1, [string]$text, [switch]$Utf16) {
    if ($Utf16) {
        $needle = [Text.Encoding]::GetEncoding(28591).GetString([Text.Encoding]::Unicode.GetBytes($text))
    }
    else {
        $needle = [Text.Encoding]::GetEncoding(28591).GetString([Text.Encoding]::UTF8.GetBytes($text))
    }
    return $latin1.IndexOf($needle, [StringComparison]::Ordinal) -ge 0
}

function Get-ReferencedAssemblyNames([string]$path) {
    if ($PSVersionTable.PSEdition -eq 'Core') {
        $stream = [IO.File]::OpenRead($path)
        try {
            $pe = New-Object System.Reflection.PortableExecutable.PEReader($stream)
            $md = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
            $names = @()
            foreach ($h in $md.AssemblyReferences) {
                $r = $md.GetAssemblyReference($h)
                $names += ($md.GetString($r.Name) + ' ' + $r.Version)
            }
            return $names
        }
        finally { $stream.Dispose() }
    }
    $asm = [Reflection.Assembly]::ReflectionOnlyLoad([IO.File]::ReadAllBytes($path))
    return @($asm.GetReferencedAssemblies() | ForEach-Object { $_.Name + ' ' + $_.Version })
}

# ---------------------------------------------------------------------------------------------------------------- start

$Version = Get-CsprojVersion
Write-Host "TWGSRussifier build script; csproj version $Version; repository $RepoRoot"

if ($DataOnly -and $Package) { throw '-DataOnly and -Package cannot be combined.' }
if ($Package -and -not $DataDir) { throw '-Package needs -DataDir.' }

if (-not $DataOnly) {
    # The build writes into the repository (obj\, TWGSRussifier\Build\).
    [void](Assert-SafeWritePath $RepoRoot 'the build output')
}

if ($Package) {
    if (-not $OutDir) { $OutDir = Join-Path $RepoRoot 'build\release' }
    $OutDir = Assert-SafeWritePath $OutDir 'the release package'
}

# ---------------------------------------------------------------------------------------------------------------- build

if (-not $DataOnly -and -not $SkipBuild) {
    Write-Step 'Build (Release, full rebuild, warnings are errors)'
    $buildArgs = @('build', $Solution, '-c', 'Release', '--no-incremental', '-nologo', '-warnaserror', '-v:minimal')
    if ($DependenciesDir) {
        $dep = [IO.Path]::GetFullPath($DependenciesDir).TrimEnd('\') + '\'
        # The extra backslash keeps the closing quote of a path with spaces (Windows PowerShell's argument quoting).
        $buildArgs += ('-p:DependenciesDir=' + $dep + '\')
    }
    # dotnet resolves global.json (the SDK pin) from the current folder, so it runs from the repository root, not
    # from wherever the caller stands.
    Push-Location $RepoRoot
    try {
        & dotnet @buildArgs
        $buildExit = $LASTEXITCODE
    }
    finally {
        Pop-Location
    }
    if ($buildExit -ne 0) {
        Write-Bad "dotnet build failed (exit code $buildExit)"
        exit 1
    }
    Write-Ok 'build succeeded with 0 warnings'
}

# ---------------------------------------------------------------------------------------------------------------- DLL check

if (-not $DataOnly) {
    Write-Step 'DLL check'
    if (-not (Test-Path -LiteralPath $DllPath)) {
        Write-Bad "no DLL at $DllPath"
        exit 1
    }

    $name = [Reflection.AssemblyName]::GetAssemblyName($DllPath)
    $expected = New-Object Version ($Version + '.0')
    if ($name.Version -eq $expected) { Write-Ok "assembly version $($name.Version) = csproj $Version" }
    else { Write-Bad "assembly version $($name.Version), csproj says $Version" }

    $bytes = [IO.File]::ReadAllBytes($DllPath)
    $latin1 = [Text.Encoding]::GetEncoding(28591).GetString($bytes)
    if (Find-Bytes $latin1 '.NETStandard,Version=v2.0') { Write-Ok 'target framework .NETStandard,Version=v2.0' }
    else { Write-Bad 'the DLL does not target .NETStandard,Version=v2.0 (the game''s Mono lacks parts of 2.1)' }

    if (Find-Bytes $latin1 'PosterScanner') { Write-Bad 'the DLL contains PosterScanner: a Debug build (DEBUG-only code)' }
    elseif (Find-Bytes $latin1 'Enable Dev Mode' -Utf16) { Write-Bad 'the DLL contains the "Enable Dev Mode" setting: a Debug build' }
    else { Write-Ok 'no DEBUG-only code (PosterScanner, Enable Dev Mode)' }

    $refs = Get-ReferencedAssemblyNames $DllPath
    $allowed = '^(netstandard|0Harmony|BepInEx|Assembly-CSharp|MTM101BaldAPI|Newtonsoft\.Json|Unity\.TextMeshPro|UnityEngine(\.[A-Za-z0-9]+)?|CyrillicPlus) '
    $forbidden = '(?i)(probe|test|xunit|nunit|mstest|automation|moq|fluentassertions|bridge)'
    foreach ($r in $refs) {
        if ($r -match $forbidden) { Write-Bad "reference to a test/automation assembly: $r" }
        elseif ($r -notmatch $allowed) { Write-Warn "unexpected reference: $r" }
    }
    if ($refs -match '^netstandard 2\.0\.0\.0$') { Write-Ok "references: $($refs.Count) ($((@($refs | ForEach-Object { $_.Split(' ')[0] })) -join ', '))" }
    else { Write-Bad "no reference to netstandard 2.0.0.0: $($refs -join ', ')" }

    $readme = Join-Path $RepoRoot 'README.md'
    if (Test-Path -LiteralPath $readme) {
        $m = [regex]::Match((Get-Content -LiteralPath $readme -Raw -Encoding UTF8), 'img\.shields\.io/badge/[^-/]+-([0-9]+\.[0-9]+\.[0-9]+)-')
        if ($m.Success -and $m.Groups[1].Value -ne $Version) { Write-Warn "README.md shows version $($m.Groups[1].Value), the csproj says $Version" }
    }

    Write-Host "   DLL SHA-256: $(Get-Sha256 $DllPath)  ($((Get-Item -LiteralPath $DllPath).Length) bytes)"
}

# ---------------------------------------------------------------------------------------------------------------- data check

$result = $null
if ($DataDir) {
    Write-Step 'Data check'
    $DataDir = [IO.Path]::GetFullPath($DataDir)
    if ((Split-Path -Leaf $DataDir) -ne $ModFolder) { Write-Warn "the data folder is called '$(Split-Path -Leaf $DataDir)', the mod's folder is '$ModFolder'" }
    if (-not $UnusedList) {
        $guess = Join-Path (Split-Path -Parent $DataDir) 'unused\UNUSED.md'
        if (Test-Path -LiteralPath $guess) { $UnusedList = $guess }
    }

    if (-not ('TWGSRussifier.Tools.DataCheck' -as [type])) {
        if ($PSVersionTable.PSEdition -eq 'Core') { Add-Type -Path $CheckerSource }
        else { Add-Type -Path $CheckerSource -ReferencedAssemblies 'System.Core' }
    }

    $options = New-Object TWGSRussifier.Tools.CheckOptions
    $options.DataDir = $DataDir
    $options.SourceDir = $ProjectDir
    if ($EnglishFile) { $options.EnglishFile = [IO.Path]::GetFullPath($EnglishFile) }
    if ($UnusedList) { $options.UnusedList = [IO.Path]::GetFullPath($UnusedList) }
    $result = [TWGSRussifier.Tools.DataCheck]::Run($options)

    foreach ($line in $result.Summary) { Write-Host "   $line" }
    if ($ShowCodeKeys) {
        foreach ($k in $result.CodeKeys) { Write-Host ("   code key  {0,-7} {1,-45} {2}" -f $k.Kind, $k.Key, $k.Where) }
    }
    $infos = 0
    foreach ($f in $result.Findings) {
        $text = "[$($f.Code)] $($f.Where): $($f.Message)"
        switch ($f.Severity.ToString()) {
            'Error' { Write-Bad $text }
            'Warning' { if ($WarningsAsErrors) { Write-Bad $text } else { Write-Warn $text } }
            default { $infos++; Write-Verbose "info: $text" }
        }
    }
    if ($infos -gt 0) { Write-Host "   ($infos info notes; -Verbose shows them)" }
    if ($result.Count([TWGSRussifier.Tools.Severity]::Error) -eq 0) { Write-Ok 'no data errors' }
}

# ---------------------------------------------------------------------------------------------------------------- package

if ($Package) {
    Write-Step 'Package'
    if ($script:Errors -gt 0) {
        Write-Host "   not packaged: $($script:Errors) error(s) above" -ForegroundColor Red
        exit 1
    }

    if (-not (Test-Path -LiteralPath $OutDir)) { [void](New-Item -ItemType Directory -Path $OutDir) }
    $zipName = "TWGSRussifier_v$Version.zip"
    $zipPath = Join-Path $OutDir $zipName
    $tmpPath = $zipPath + '.tmp'
    $listPath = Join-Path $OutDir "TWGSRussifier_v$Version.sha256.txt"

    # Entry name -> source file (empty for a folder entry: PowerShell stores $null as "" in a string dictionary).
    $entries = New-Object 'System.Collections.Generic.SortedDictionary[string,string]' ([StringComparer]::Ordinal)
    $entries['BepInEx/plugins/TWGSRussifier.dll'] = $DllPath
    foreach ($rel in $result.ShipFiles) {
        $entries["BALDI_Data/StreamingAssets/Modded/$ModFolder/$rel"] = Join-Path $DataDir ($rel.Replace('/', '\'))
    }
    foreach ($name in @($entries.Keys)) {
        $parts = $name.Split([char[]]@('/'))
        for ($k = 1; $k -lt $parts.Length; $k++) {
            $folder = ([string]::Join('/', $parts, 0, $k)) + '/'
            if (-not $entries.ContainsKey($folder)) { $entries[$folder] = '' }
        }
    }

    # One fixed time stamp for every entry: the commit time of HEAD (UTC), so the same commit and data give the same zip.
    $stamp = New-Object DateTimeOffset (2026, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
    $commitTime = (& git -C $RepoRoot log -1 '--format=%ct' 2>$null)
    if ($LASTEXITCODE -eq 0 -and $commitTime -match '^[0-9]+$') {
        $utc = [DateTimeOffset]::FromUnixTimeSeconds([long]$commitTime).UtcDateTime
        $stamp = New-Object DateTimeOffset ($utc.Year, $utc.Month, $utc.Day, $utc.Hour, $utc.Minute, $utc.Second, [TimeSpan]::Zero)
    }

    Add-Type -AssemblyName System.IO.Compression
    if (Test-Path -LiteralPath $tmpPath) { Remove-Item -LiteralPath $tmpPath -Force }
    $files = 0
    $lines = New-Object 'System.Collections.Generic.List[string]'
    try {
    $fs = New-Object IO.FileStream ($tmpPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::ReadWrite)
    try {
        $zip = New-Object IO.Compression.ZipArchive ($fs, [IO.Compression.ZipArchiveMode]::Create, $true)
        try {
            foreach ($pair in $entries.GetEnumerator()) {
                if ([string]::IsNullOrEmpty($pair.Value)) {
                    $e = $zip.CreateEntry($pair.Key)
                    $e.LastWriteTime = $stamp
                    continue
                }
                $e = $zip.CreateEntry($pair.Key, [IO.Compression.CompressionLevel]::Optimal)
                $e.LastWriteTime = $stamp
                $out = $e.Open()
                try {
                    $in = [IO.File]::OpenRead($pair.Value)
                    try { $in.CopyTo($out) } finally { $in.Dispose() }
                }
                finally { $out.Dispose() }
                $files++
                $lines.Add((Get-Sha256 $pair.Value) + '  ' + $pair.Key)
            }
        }
        finally { $zip.Dispose() }
    }
    finally { $fs.Dispose() }

    # Read the zip back: the entry list must be exactly the planned one.
    $read = New-Object IO.Compression.ZipArchive ([IO.File]::OpenRead($tmpPath), [IO.Compression.ZipArchiveMode]::Read, $false)
    try {
        $names = @($read.Entries | ForEach-Object { $_.FullName })
        $planned = @($entries.Keys)
        if ($names.Count -ne $planned.Count -or (Compare-Object $names $planned -SyncWindow 0 -CaseSensitive)) { throw 'The zip read back does not hold the planned entries.' }
        foreach ($n in $names) {
            if ($n -match '(^|/)\.git(/|$)' -or $n -match '\\') { throw "Bad entry name in the zip: $n" }
        }
    }
    finally { $read.Dispose() }
    }
    catch {
        # A half-written package never stays behind.
        if (Test-Path -LiteralPath $tmpPath) { Remove-Item -LiteralPath $tmpPath -Force }
        throw
    }

    Move-Item -LiteralPath $tmpPath -Destination $zipPath -Force
    $zipHash = Get-Sha256 $zipPath
    $lines.Insert(0, "# TWGSRussifier $Version release: SHA-256 of every file in $zipName; zip SHA-256 $zipHash")
    [IO.File]::WriteAllLines($listPath, $lines, (New-Object Text.UTF8Encoding($false)))

    Write-Ok "$zipPath"
    Write-Host "   entries: $($entries.Count) ($files files, $($entries.Count - $files) folders); time stamp $($stamp.ToString('u'))"
    Write-Host "   DLL SHA-256: $(Get-Sha256 $DllPath)"
    Write-Host "   zip SHA-256: $zipHash  ($((Get-Item -LiteralPath $zipPath).Length) bytes)"
    Write-Host "   file list:   $listPath"
}

Write-Host ''
if ($script:Errors -gt 0) {
    Write-Host "FAILED: $($script:Errors) error(s), $($script:Warnings) warning(s)" -ForegroundColor Red
    exit 1
}
Write-Host "OK: 0 errors, $($script:Warnings) warning(s)" -ForegroundColor Green
exit 0
