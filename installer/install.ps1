# HoryTweaks installer for Windows. Works in Windows PowerShell 5.1 and PowerShell 7.
#   curl.exe -fsSL https://github.com/horizzon3507/HoryTweaks/releases/latest/download/install.ps1 | Out-String | iex
# Options: -Dir "C:\path\Among Us", -Uninstall, -Force. Without a file, use $env:HT_DIR, $env:HT_UNINSTALL=1, $env:HT_FORCE=1.
param([string]$Dir = $env:HT_DIR, [switch]$Uninstall, [switch]$Force)

function Install-HoryTweaks {
    param([string]$Dir, [bool]$Uninstall, [bool]$Force)
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    $version = '@VERSION@'
    $hashes = @{ x64 = '@SHA_X64@'; x86 = '@SHA_X86@' }
    $loader = [int]'@LOADER@'
    $exe = 'Among Us.exe'
    if ($version.StartsWith('@')) { throw 'This is the template. Use the install.ps1 of a release.' }
    $source = if ($env:HT_SOURCE) { $env:HT_SOURCE } else { "https://github.com/horizzon3507/HoryTweaks/releases/download/$version" }

    function Step([string]$text) { Write-Host '==> ' -ForegroundColor Cyan -NoNewline; Write-Host $text }

    # x64 or x86, read from the executable's own header.
    function Get-Machine([string]$path) {
        if (-not (Test-Path -LiteralPath $path)) { return '' }
        $stream = [IO.File]::Open($path, 'Open', 'Read', 'ReadWrite')
        try {
            $reader = New-Object IO.BinaryReader $stream
            $stream.Position = 60
            $stream.Position = $reader.ReadInt32() + 4
            switch ($reader.ReadUInt16()) { 0x8664 { return 'x64' } 0x014c { return 'x86' } }
            return ''
        }
        finally { $stream.Dispose() }
    }

    function Find-Game {
        $folders = @()
        foreach ($entry in @('HKCU:\Software\Valve\Steam', 'SteamPath'), @('HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'InstallPath'), @('HKLM:\SOFTWARE\Valve\Steam', 'InstallPath')) {
            $key = Get-ItemProperty -Path $entry[0] -ErrorAction SilentlyContinue
            if (-not $key) { continue }
            $steam = $key.($entry[1])
            if (-not $steam) { continue }
            $folders += Join-Path $steam 'steamapps\common\Among Us'
            $list = Join-Path $steam 'steamapps\libraryfolders.vdf'
            if (Test-Path -LiteralPath $list) {
                foreach ($match in [regex]::Matches([IO.File]::ReadAllText($list), '"path"\s+"([^"]+)"')) {
                    $folders += [IO.Path]::Combine($match.Groups[1].Value.Replace('\\', '\'), 'steamapps\common\Among Us')
                }
            }
        }
        if ($env:ProgramData) {
            $manifests = Join-Path $env:ProgramData 'Epic\EpicGamesLauncher\Data\Manifests'
            foreach ($file in @(Get-ChildItem -Path $manifests -Filter '*.item' -ErrorAction SilentlyContinue)) {
                try { $item = [IO.File]::ReadAllText($file.FullName) | ConvertFrom-Json } catch { continue }
                if ($item.LaunchExecutable -eq $exe -or $item.DisplayName -eq 'Among Us') { $folders += $item.InstallLocation }
            }
        }
        if ($env:APPDATA) {
            $itch = Join-Path $env:APPDATA 'itch\apps'
            foreach ($file in @(Get-ChildItem -Path "$itch\among-us*\$exe", "$itch\among-us*\*\$exe" -ErrorAction SilentlyContinue)) { $folders += $file.DirectoryName }
        }
        foreach ($drive in [IO.DriveInfo]::GetDrives()) {
            if ($drive.DriveType -eq 'Fixed') { $folders += [IO.Path]::Combine($drive.Name, 'XboxGames\Among Us\Content') }
        }
        $seen = @{}
        foreach ($folder in $folders) {
            if (-not $folder -or -not [IO.File]::Exists([IO.Path]::Combine($folder, $exe))) { continue }
            $full = [IO.Path]::GetFullPath($folder).TrimEnd('\')
            if ($seen.ContainsKey($full.ToLowerInvariant())) { continue }
            $seen[$full.ToLowerInvariant()] = $true
            $full
        }
    }

    if ($Dir) {
        $Dir = $Dir.Trim('"').TrimEnd('\')
        if ($Dir.EndsWith($exe)) { $Dir = Split-Path -Parent $Dir }
        if (-not (Test-Path -LiteralPath (Join-Path $Dir $exe))) { throw "There is no $exe in $Dir" }
        $game = (Resolve-Path -LiteralPath $Dir).ProviderPath
    }
    else {
        $games = @(Find-Game)
        if ($games.Count -eq 0) { throw 'Among Us was not found. Install it first, or set the folder with $env:HT_DIR = "C:\path\Among Us" and run this again.' }
        $pick = 1
        if ($games.Count -gt 1) {
            Write-Host 'Found more than one Among Us:'
            for ($i = 0; $i -lt $games.Count; $i++) { Write-Host "  $($i + 1)) $($games[$i])" }
            $answer = Read-Host 'Which one? [1]'
            if ($answer -and (-not [int]::TryParse($answer, [ref]$pick) -or $pick -lt 1 -or $pick -gt $games.Count)) { throw 'Not a valid choice.' }
        }
        $game = $games[$pick - 1]
    }
    Step "Among Us: $game"
    if (-not $Force -and (Get-Process -Name 'Among Us' -ErrorAction SilentlyContinue)) { throw 'Close Among Us and run this again.' }
    $probe = Join-Path $game ('.ht-' + [guid]::NewGuid().ToString('N'))
    try { [IO.File]::WriteAllText($probe, ''); [IO.File]::Delete($probe) }
    catch { throw 'You cannot write to that folder. Open PowerShell or Command Prompt as administrator and run this again.' }

    $plugins = Join-Path $game 'BepInEx\plugins'
    $target = Join-Path $plugins 'HT.dll'
    if ($Uninstall) {
        if (-not (Test-Path -LiteralPath $target)) { throw 'HoryTweaks is not installed there.' }
        Remove-Item -LiteralPath $target
        Step 'HoryTweaks was removed. BepInEx, your other mods and HT-DATA stay.'
        return
    }

    $arch = Get-Machine (Join-Path $game $exe)
    if (-not $hashes.ContainsKey($arch)) { throw "$exe is not a Windows program this mod supports." }
    $zip = if ($arch -eq 'x64') { "HoryTweaks-$version.zip" } else { "HoryTweaks-$version-x86.zip" }
    if ($arch -eq 'x86') { Write-Warning 'This is a 32-bit Among Us. HoryTweaks was not tested on it.' }

    $work = Join-Path ([IO.Path]::GetTempPath()) ('HoryTweaks-' + [guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $work)
    try {
        Step "Downloading HoryTweaks $version ($arch)"
        $file = Join-Path $work 'mod.zip'
        if (Test-Path -LiteralPath $source -PathType Container) { Copy-Item -LiteralPath (Join-Path $source $zip) -Destination $file }
        else {
            [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
            try { Invoke-WebRequest -Uri "$source/$zip" -OutFile $file -UseBasicParsing }
            catch { throw "Could not download $zip from $source. $($_.Exception.Message)" }
        }
        $sha = [Security.Cryptography.SHA256]::Create()
        $stream = [IO.File]::OpenRead($file)
        try { $sum = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '').ToLowerInvariant() }
        finally { $stream.Dispose(); $sha.Dispose() }
        if ($sum -ne $hashes[$arch]) { throw 'The download is damaged. Nothing was changed. Try again.' }
        $mod = Join-Path $work 'mod'
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::ExtractToDirectory($file, $mod)
        $new = Join-Path $mod 'BepInEx\plugins\HT.dll'
        if (-not (Test-Path -LiteralPath $new)) { throw 'The package is incomplete. Nothing was changed.' }

        $backup = Join-Path $game ('HoryTweaks-backup-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
        function Move-Aside([string]$name) {
            $from = Join-Path $game $name
            if (-not (Test-Path -LiteralPath $from)) { return }
            $to = Join-Path $backup $name
            [void][IO.Directory]::CreateDirectory((Split-Path -Parent $to))
            Move-Item -LiteralPath $from -Destination $to
        }

        $build = 0
        $core = Join-Path $game 'BepInEx\core\BepInEx.Core.dll'
        if ((Test-Path -LiteralPath $core) -and (Test-Path -LiteralPath (Join-Path $game 'BepInEx\core\BepInEx.Unity.IL2CPP.dll')) -and
            [Diagnostics.FileVersionInfo]::GetVersionInfo($core).ProductVersion -match '^6\.0\.0-be\.(\d+)') { $build = [int]$Matches[1] }
        foreach ($old in @(Get-ChildItem -LiteralPath $plugins -Filter 'HT*.dll' -ErrorAction SilentlyContinue)) { Move-Aside "BepInEx\plugins\$($old.Name)" }
        if ($build -ge $loader -and (Get-Machine (Join-Path $game 'winhttp.dll')) -eq $arch -and (Test-Path -LiteralPath (Join-Path $game 'dotnet'))) {
            Step "Keeping your BepInEx (be.$build)"
            [void][IO.Directory]::CreateDirectory($plugins)
            Copy-Item -LiteralPath $new -Destination $target
        }
        else {
            Step "Installing BepInEx be.$loader"
            foreach ($old in 'BepInEx\core', 'dotnet', 'winhttp.dll', 'doorstop_config.ini', '.doorstop_version') { Move-Aside $old }
            foreach ($item in @(Get-ChildItem -LiteralPath $mod -Force)) { Copy-Item -LiteralPath $item.FullName -Destination $game -Recurse -Force }
        }
        if ((Get-Item -LiteralPath $target).Length -ne (Get-Item -LiteralPath $new).Length) { throw 'HT.dll was not copied correctly.' }
        if (Test-Path -LiteralPath $backup) { Write-Host "    The files it replaced are in $(Split-Path -Leaf $backup)" }
        Step "HoryTweaks $version is installed. Open Among Us as usual."
        Write-Host '    The first start needs internet and can take a few minutes on a black screen.'
    }
    finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
}

# HT_UNINSTALL is used once, so that pasting the install line next does install.
# "exit" would close the window of someone who piped this into iex, so only a file sets the exit code.
try { Install-HoryTweaks -Dir $Dir -Uninstall ($Uninstall -or $env:HT_UNINSTALL -eq '1') -Force ($Force -or $env:HT_FORCE -eq '1'); $env:HT_UNINSTALL = $null }
catch {
    $env:HT_UNINSTALL = $null
    Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red
    if ($PSCommandPath) { exit 1 }
}
