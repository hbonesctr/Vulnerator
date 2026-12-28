# Starts the program in this process the way a first-time user does: fills in the welcome window, presses Launch, and checks
# that the loading window is up and answering while the main window is built, and gone once it is drawn.
# Then applies every base theme with every accent color. Any unexpected error fails the test.
#
# Windows PowerShell 5.1, 64-bit, in a desktop session. Pure ASCII; no PowerShell 7 syntax.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-LoadingAndThemes.ps1 -BinDir bin\Release [-OutDir <screenshots>]
param([Parameter(Mandatory = $true)][string]$BinDir, [string]$OutDir = '')
$ErrorActionPreference = 'Stop'

$binPath = (Resolve-Path $BinDir).Path
$workDir = Join-Path ([System.IO.Path]::GetTempPath()) ('VulneratorThemes_' + [Guid]::NewGuid().ToString('N'))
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

    $reference = Join-Path $workDir 'Vulnerator.dll'
    Copy-Item (Join-Path $binPath 'Vulnerator.exe') $reference
    $wpf = 'PresentationFramework', 'PresentationCore', 'WindowsBase', 'System.Xaml', 'System.Drawing' | ForEach-Object { $n = $_; ([AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -eq $n } | Select-Object -First 1).Location }
    # ControlzEx is built against the System.Runtime facade.
    $facade = [System.Reflection.Assembly]::Load('System.Runtime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a').Location
    $references = @($reference, $facade, 'System.dll', 'System.Core.dll', 'System.ObjectModel.dll', 'System.Configuration.dll', (Join-Path $binPath 'MahApps.Metro.dll'), (Join-Path $binPath 'ControlzEx.dll')) + $wpf + @(Get-ChildItem $binPath -Filter 'GalaSoft.MvvmLight*.dll' | ForEach-Object { $_.FullName })
    Add-Type -TypeDefinition ([System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'LoadingAndThemesDriver.cs'))) -ReferencedAssemblies $references
    $failures = @([LoadingAndThemesDriver]::Run($OutDir, $workDir))
    foreach ($failure in $failures) { Fail $failure }
    if ($failures.Count) { exit 1 }
    Write-Host 'The loading window and every theme work.'
    exit 0
}
catch {
    Fail ('Loading window and theme test failed: ' + $_.Exception.ToString() + "`n" + $_.ScriptStackTrace)
    exit 1
}
