# Drives Configuration Management > Hardware > Merge Hardware the way a user does: shows the real Hardware tab with the
# application's styles, clicks with the real mouse, types in Find, merges, and checks the database and the list.
# Then ticks and deletes in the Groups, Software, Findings and Group Mitigations lists, and uses the Filter and Bulk
# Process panels of every list that has them. Any unexpected error or message box fails the test.
#
# With -Screen Reporting: the Reporting page's Configuration Management tab, Update Report and Discard Changes instead (ReportingDriver.cs).
# With -Screen Rmf: fills in, saves and reopens the RMF page instead (RmfPageDriver.cs).
#
# Windows PowerShell 5.1, 64-bit, in a desktop session. Pure ASCII; no PowerShell 7 syntax.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-MergeHardware.ps1 -BinDir bin\Release [-OutDir <screenshots>] [-Screen Lists|Reporting|Rmf]
param([Parameter(Mandatory = $true)][string]$BinDir, [string]$OutDir = '', [ValidateSet('Lists', 'Reporting', 'Rmf')][string]$Screen = 'Lists')
$ErrorActionPreference = 'Stop'

$binPath = (Resolve-Path $BinDir).Path
$fixtures = Join-Path $PSScriptRoot 'fixtures'
$workDir = Join-Path ([System.IO.Path]::GetTempPath()) ('VulneratorMerge_' + [Guid]::NewGuid().ToString('N'))
[void][System.IO.Directory]::CreateDirectory($workDir)
if ($OutDir -ne '') { $OutDir = [System.IO.Path]::GetFullPath((Join-Path (Get-Location).Path $OutDir)); [void][System.IO.Directory]::CreateDirectory($OutDir) }

function Fail([string]$Message) {
    Write-Host ('FAIL ' + $Message)
    if ($env:GITHUB_ACTIONS -eq 'true') { Write-Host ('::error::' + ($Message -replace '%', '%25' -replace "`r", '' -replace "`n", '%0A')) }
}

try {
    # Use the application's configuration (EF provider) instead of powershell.exe.config.
    [AppDomain]::CurrentDomain.SetData('APP_CONFIG_FILE', (Join-Path $binPath 'Vulnerator.exe.config'))
    Add-Type -AssemblyName System.Configuration, PresentationFramework, PresentationCore, WindowsBase, System.Xaml, System.Drawing
    $manager = [System.Configuration.ConfigurationManager]
    $manager.GetField('s_initState', [System.Reflection.BindingFlags]'NonPublic,Static').SetValue($null, 0)
    $manager.GetField('s_configSystem', [System.Reflection.BindingFlags]'NonPublic,Static').SetValue($null, $null)
    ($manager.Assembly.GetTypes() | Where-Object { $_.FullName -eq 'System.Configuration.ClientConfigPaths' }).GetField('s_current', [System.Reflection.BindingFlags]'NonPublic,Static').SetValue($null, $null)
    [System.IO.Directory]::SetCurrentDirectory($binPath)

    Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Linq;
using System.Reflection;
public static class ProgramFolder
{
    // The app's binding redirects do not apply to this host: hand back the copy in the program folder.
    public static void Use(string folder)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
        {
            string name = new AssemblyName(args.Name).Name;
            Assembly loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name);
            if (loaded != null) return loaded;
            string path = Path.Combine(folder, name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
    }
}
'@
    [ProgramFolder]::Use($binPath)
    foreach ($name in 'Vulnerator.exe', 'EntityFramework.dll', 'System.Data.SQLite.dll', 'System.Data.SQLite.EF6.dll', 'log4net.dll') {
        [void][System.Reflection.Assembly]::LoadFrom((Join-Path $binPath $name))
    }
    Get-ChildItem $binPath -Filter 'GalaSoft.MvvmLight*.dll' | ForEach-Object { [void][System.Reflection.Assembly]::LoadFrom($_.FullName) }
    Get-ChildItem $binPath -Filter 'MahApps.Metro*.dll' | ForEach-Object { [void][System.Reflection.Assembly]::LoadFrom($_.FullName) }

    $app = [AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -eq 'Vulnerator' } | Select-Object -First 1
    $defaultSettings = $app.GetType('Vulnerator.Properties.Settings', $true).GetProperty('Default', [System.Reflection.BindingFlags]'Public,Static').GetValue($null, $null)
    $indexer = [System.Configuration.ApplicationSettingsBase].GetProperty('Item', [Type[]]@([string]))
    $useTestSettings = {
        $indexer.SetValue($defaultSettings, (Join-Path $workDir 'merge.sqlite'), [object[]]@('Database'))
        $indexer.SetValue($defaultSettings, (Join-Path $workDir 'log.txt'), [object[]]@('LogPath'))
        $indexer.SetValue($defaultSettings, 'merge-test', [object[]]@('ActiveUser'))
    }
    # Nothing to import here; importing would also save a settings file for powershell.exe that breaks later scripts.
    $indexer.SetValue($defaultSettings, $false, [object[]]@('UpgradeSettings'))
    & $useTestSettings
    (New-Object Vulnerator.Helper.Logger).Setup()
    [void](New-Object Vulnerator.Model.DataAccess.DatabaseBuilder)

    # Two devices with two records each (as ACAS and a checklist name them), and one more device.
    $source = [System.IO.File]::ReadAllText((Join-Path $fixtures 'multi-stig.ckl'))
    $index = 0
    foreach ($name in 'W01', 'W01.contoso.test', 'W02', 'W02.contoso.test', 'OTHER01') {
        $index++
        $path = Join-Path $workDir ('host' + $index + '.ckl')
        [System.IO.File]::WriteAllText($path, $source.Replace('<HOST_NAME>TESTHOST01</HOST_NAME>', '<HOST_NAME>' + $name + '</HOST_NAME>').Replace('testhost01.example.test', 'fqdn-' + $index + '.example.test'))
        $file = New-Object Vulnerator.Model.Object.File (('host' + $index), 'Checklist', 'Ready', $path, 'True')
        $status = (New-Object Vulnerator.Model.BusinessLogic.CklReader).ReadCklFile($file, 'All')
        if ($status -ne 'Processed') { throw ('checklist for ' + $name + ' did not import (' + $status + ')') }
    }

    $reference = Join-Path $workDir 'Vulnerator.dll'
    Copy-Item (Join-Path $binPath 'Vulnerator.exe') $reference
    $wpf = 'PresentationFramework', 'PresentationCore', 'WindowsBase', 'System.Xaml', 'System.Drawing' | ForEach-Object { $n = $_; ([AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -eq $n } | Select-Object -First 1).Location }
    $references = @($reference, 'System.dll', 'System.Core.dll', 'System.Data.dll', 'System.Runtime.dll', 'System.ObjectModel.dll', (Join-Path $binPath 'EntityFramework.dll'), (Join-Path $binPath 'System.Data.SQLite.dll')) + $wpf + @(Get-ChildItem $binPath -Filter 'GalaSoft.MvvmLight*.dll' | ForEach-Object { $_.FullName })
    Add-Type -Path (Join-Path $PSScriptRoot 'MergeHardwareDriver.cs'), (Join-Path $PSScriptRoot 'RmfPageDriver.cs'), (Join-Path $PSScriptRoot 'ReportingDriver.cs') -ReferencedAssemblies $references
    $failures = @([MergeHardwareDriver]::Run($OutDir, [Action]$useTestSettings, $Screen))
    if (Test-Path (Join-Path $workDir 'log.txt')) {
        $errors = @(Get-Content (Join-Path $workDir 'log.txt') | Where-Object { $_ -match '\bERROR\b' })
        if ($errors.Count) { Write-Host 'Errors in the Vulnerator log:'; Get-Content (Join-Path $workDir 'log.txt') -Tail 25 | ForEach-Object { Write-Host $_ } }
    }
    foreach ($failure in $failures) { Fail $failure }
    if ($failures.Count) { exit 1 }
    if ($Screen -eq 'Reporting') { Write-Host 'The Reporting page works with the mouse.' }
    elseif ($Screen -eq 'Rmf') { Write-Host 'The RMF page works with the mouse and keyboard.' }
    else { Write-Host 'Merge Hardware and the lists with check boxes work with the mouse and keyboard.' }
    exit 0
}
catch {
    Fail ('Merge Hardware test failed: ' + $_.Exception.ToString() + "`n" + $_.ScriptStackTrace)
    exit 1
}
