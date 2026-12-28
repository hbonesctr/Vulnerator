# Checks that settings from the previous version are imported once, on the first start after an upgrade, and that
# changes made after that survive the next start.
#
# Starts the real Vulnerator.exe three times against its own user.config files under %LOCALAPPDATA%; whatever was
# there before is put back at the end.
#
# Windows PowerShell 5.1. Pure ASCII; no PowerShell 7 syntax.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-SettingsUpgrade.ps1 -BinDir bin\Release
param([Parameter(Mandatory = $true)][string]$BinDir, [int]$TimeoutSeconds = 60)
$ErrorActionPreference = 'Stop'
$script:failures = 0

function Note([string]$Level, [string]$Text) {
    Write-Host ($Level.ToUpper() + ' ' + $Text)
    if ($env:GITHUB_ACTIONS -eq 'true') { Write-Host ('::' + $Level + '::' + ($Text -replace '%', '%25' -replace "`r", '' -replace "`n", '%0A')) }
}

function Check([bool]$Ok, [string]$What) {
    if ($Ok) { Write-Host ('PASS ' + $What) }
    else { $script:failures++; Note 'error' ('FAIL ' + $What) }
}

$binPath = (Resolve-Path $BinDir).Path
$exe = Join-Path $binPath 'Vulnerator.exe'

# Settings are imported and saved before the first window opens, so once it shows the files are final.
function Start-Once {
    $process = Start-Process -FilePath $exe -WorkingDirectory $binPath -PassThru
    try {
        $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
        while ((Get-Date) -lt $deadline) {
            Start-Sleep -Milliseconds 500
            $process.Refresh()
            if ($process.HasExited) { throw ('Vulnerator exited (code ' + $process.ExitCode + ')') }
            if ($process.MainWindowHandle -ne [IntPtr]::Zero) { return }
        }
        throw 'Vulnerator showed no window'
    }
    finally {
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force; $process.WaitForExit() }
    }
}

function Get-Setting([string]$File, [string]$Name) {
    if (-not (Test-Path $File)) { return $null }
    $xml = New-Object System.Xml.XmlDocument
    $xml.Load($File)
    $value = $xml.SelectSingleNode("/configuration/userSettings/Vulnerator.Properties.Settings/setting[@name='$Name']/value")
    if ($null -eq $value) { return $null }
    return $value.InnerText
}

function Write-Settings([string]$File, [hashtable]$Values) {
    $xml = New-Object System.Xml.XmlDocument
    if (Test-Path $File) { $xml.Load($File) }
    else {
        $xml.LoadXml('<?xml version="1.0" encoding="utf-8"?><configuration><configSections><sectionGroup name="userSettings" type="System.Configuration.UserSettingsGroup, System, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089"><section name="Vulnerator.Properties.Settings" type="System.Configuration.ClientSettingsSection, System, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089" allowExeDefinition="MachineToLocalUser" requirePermission="false" /></sectionGroup></configSections><userSettings><Vulnerator.Properties.Settings /></userSettings></configuration>')
        New-Item -ItemType Directory -Force (Split-Path $File) | Out-Null
    }
    $section = $xml.SelectSingleNode('/configuration/userSettings/Vulnerator.Properties.Settings')
    foreach ($name in $Values.Keys) {
        $old = $section.SelectSingleNode("setting[@name='$name']")
        if ($null -ne $old) { [void]$section.RemoveChild($old) }
        $setting = $xml.CreateElement('setting')
        $setting.SetAttribute('name', $name)
        $setting.SetAttribute('serializeAs', 'String')
        $value = $xml.CreateElement('value')
        $value.InnerText = $Values[$name]
        [void]$setting.AppendChild($value)
        [void]$section.AppendChild($setting)
    }
    $xml.Save($File)
}

# The settings folder name holds a hash of the exe path, so find it by starting the program once.
$version = [System.Reflection.AssemblyName]::GetAssemblyName($exe).Version.ToString()
$localData = [Environment]::GetFolderPath('LocalApplicationData')
function Find-SettingsRoots { @(Get-ChildItem $localData -Directory | ForEach-Object { Get-ChildItem $_.FullName -Directory -Filter 'Vulnerator.exe_*' -ErrorAction SilentlyContinue }) }

$backup = Join-Path ([IO.Path]::GetTempPath()) ('vulnerator-settings-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $backup | Out-Null
$root = $null
try {
    Start-Once
    $roots = @(Find-SettingsRoots | Sort-Object LastWriteTime -Descending)
    if ($roots.Count -eq 0) { throw 'Vulnerator wrote no settings folder' }
    $root = $roots[0].FullName
    Copy-Item (Join-Path $root '*') $backup -Recurse
    Get-ChildItem $root | Remove-Item -Recurse -Force

    $previous = Join-Path $root '7.0.0.0\user.config'
    $current = Join-Path $root ($version + '\user.config')
    Write-Host ('Settings folder: ' + $root + '; this version: ' + $version)

    # As 7.5.2 and earlier leave it: no UpgradeSettings entry.
    Write-Settings $previous @{ Organization = 'Set in the old version'; Phone = '555-0100' }

    Start-Once
    Check ((Get-Setting $current 'Organization') -eq 'Set in the old version') 'first start after an upgrade imports the previous version''s settings'

    # What Settings does when the user edits a field and closes the program.
    Write-Settings $current @{ Organization = 'Changed after the upgrade' }
    Start-Once
    Check ((Get-Setting $current 'Organization') -eq 'Changed after the upgrade') ('a change made after the upgrade is kept on the next start (found "' + (Get-Setting $current 'Organization') + '")')
    Check ((Get-Setting $current 'Phone') -eq '555-0100') 'imported settings that were not changed are still there'
}
catch { $script:failures++; Note 'error' ('Settings upgrade test: ' + $_.Exception.Message) }
finally {
    if ($root) {
        Get-ChildItem $root | Remove-Item -Recurse -Force
        Copy-Item (Join-Path $backup '*') $root -Recurse
    }
    Remove-Item $backup -Recurse -Force
}
if ($script:failures -eq 0) { Note 'notice' 'Settings: imported once after an upgrade, later changes kept' }
exit $script:failures
