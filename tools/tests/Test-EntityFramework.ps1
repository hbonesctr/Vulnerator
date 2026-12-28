# Checks the Entity Framework 6 path the screens use to load data (System.Data.SQLite.EF6 provider), which the
# import tests do not touch. Runs with Vulnerator.exe.config as the configuration file, builds a scratch database,
# imports one synthetic checklist, then runs the same EF queries as the Vulnerability Management screen.
#
# Windows PowerShell 5.1, 64-bit (the build is x64). Pure ASCII; no PowerShell 7 syntax.
# Usage: %SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe -File tools\tests\Test-EntityFramework.ps1 -BinDir bin\Release
param([Parameter(Mandatory = $true)][string]$BinDir)
$ErrorActionPreference = 'Stop'

$binPath = (Resolve-Path $BinDir).Path
$fixtures = Join-Path $PSScriptRoot 'fixtures'
$workDir = Join-Path ([System.IO.Path]::GetTempPath()) ('VulneratorEf_' + [Guid]::NewGuid().ToString('N'))
[void][System.IO.Directory]::CreateDirectory($workDir)

function Fail([string]$Message) {
    Write-Host ('FAIL ' + $Message)
    if ($env:GITHUB_ACTIONS -eq 'true') { Write-Host ('::error::' + ($Message -replace "`r?`n", ' ')) }
    exit 1
}

try {
    # Use the application's configuration (EF provider, DbProviderFactories) instead of powershell.exe.config.
    [AppDomain]::CurrentDomain.SetData('APP_CONFIG_FILE', (Join-Path $binPath 'Vulnerator.exe.config'))
    Add-Type -AssemblyName System.Configuration
    $manager = [System.Configuration.ConfigurationManager]
    $manager.GetField('s_initState', [System.Reflection.BindingFlags]'NonPublic,Static').SetValue($null, 0)
    $manager.GetField('s_configSystem', [System.Reflection.BindingFlags]'NonPublic,Static').SetValue($null, $null)
    ($manager.Assembly.GetTypes() | Where-Object { $_.FullName -eq 'System.Configuration.ClientConfigPaths' }).GetField('s_current', [System.Reflection.BindingFlags]'NonPublic,Static').SetValue($null, $null)

    [System.IO.Directory]::SetCurrentDirectory($binPath)
    foreach ($name in 'Vulnerator.exe', 'EntityFramework.dll', 'System.Data.SQLite.dll', 'System.Data.SQLite.EF6.dll', 'log4net.dll') {
        [void][System.Reflection.Assembly]::LoadFrom((Join-Path $binPath $name))
    }

    $probe = @'
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Vulnerator.Model.DataAccess;
using Vulnerator.Model.Entity;
using Vulnerator.Model.Rmf;

public static class EntityFrameworkProbe
{
    // The app's binding redirects (Vulnerator.exe.config) do not apply to this host: hand back the loaded copies.
    public static void RedirectToLoadedAssemblies()
    {
        AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
        {
            string name = new System.Reflection.AssemblyName(args.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name);
        };
    }

    // The queries VulnerabilityViewModel runs when the Vulnerability Management screen opens.
    public static string Run()
    {
        using (DatabaseContext databaseContext = new DatabaseContext())
        {
            int vulnerabilities = databaseContext.Vulnerabilities
                .Include(v => v.CCIs.Select(c => c.NIST_ControlsCCIs))
                .Include(v => v.VulnerabilitySources)
                .AsNoTracking().ToList().Count;
            int mappings = databaseContext.NIST_ControlsCCIs.Include(n => n.CCI).AsNoTracking().ToList().Count;
            int groups = databaseContext.Groups.AsNoTracking().ToList().Count;
            int hardware = databaseContext.Hardwares.AsNoTracking().ToList().Count;
            int withCcis = databaseContext.Vulnerabilities.Include(v => v.CCIs).AsNoTracking().ToList().Count(v => v.CCIs.Count > 0);
            return vulnerabilities + "|" + mappings + "|" + groups + "|" + hardware + "|" + withCcis;
        }
    }

    // An RMF package saved by the RMF page, read back through the model's mappings. Returns what is wrong, or nothing.
    public static string Rmf()
    {
        long id;
        using (DatabaseContext databaseContext = new DatabaseContext()) { id = databaseContext.Groups.AsNoTracking().OrderBy(g => g.Group_ID).First().Group_ID; }
        RmfPackage package = RmfPackageEditor.Load(id);
        RmfContact contact = new RmfContact { ContactFirstName = "Pat", ContactLastName = "Example", ContactEmail = "pat@example.test" };
        package.Contacts.Add(contact);
        package.Team[1].Contact = contact;
        InformationTypeRow type = new InformationTypeRow { InfoTypeIdentifier = "C.3.5.1", InfoTypeName = "System Development", Description = "Source code", IsChecked = true };
        type.Baseline.Confidentiality = "Low";
        type.Adjusted.Confidentiality = "Moderate";
        type.Justification.Confidentiality = "Test reason";
        package.AddInformationType(type);
        package.UpdateCategory();
        package.Locations.Add(new LocationRow { IsChecked = true, LocationName = "Site", FloorNumber = "2B", ZipCode = "00501", IsBaselineLocation = true, IsDeploymentLocation = true });
        package.Connectivities.Add(new ConnectivityRow { IsChecked = true, ConnectivityName = "NIPRNet", CommandCommunicationsSecurityDesignatorNumber = "CCSD1" });
        package.Conditions.Add(new ConditionRow { AuthorizationCondition = "Condition", IsChecked = true });
        package.PendingItems.Add(new PendingItemRow { AuthorizationToConnectOrInterim_ATC_PendingItem = "Pending", IsChecked = true });
        package.Policies.Add(new PolicyRow { GoverningPolicyName = "Policy", IsChecked = true });
        package.Scope = "Scope text";
        package.SystemType = "Enclave";
        RmfPackageEditor.Save(package);

        List<string> wrong = new List<string>();
        Action<bool, string> check = (right, name) => { if (!right) wrong.Add(name); };
        using (DatabaseContext databaseContext = new DatabaseContext())
        {
            Group group = databaseContext.Groups.Include(g => g.GroupsContactsTitles.Select(l => l.Contact)).Include(g => g.GroupsContactsTitles.Select(l => l.Title))
                .AsNoTracking().Single(g => g.Group_ID == id);
            check(group.GroupsContactsTitles.Count == 1 && group.GroupsContactsTitles.First().Contact.ContactLastName == "Example" &&
                group.GroupsContactsTitles.First().Title.TitleName == "Information System Security Manager", "Group > GroupsContactsTitles");
            check(databaseContext.Contacts.Include(c => c.GroupsContactsTitles).AsNoTracking().ToList().Sum(c => c.GroupsContactsTitles.Count) == 1, "Contact > GroupsContactsTitles");
            SystemCategorization category = databaseContext.SystemCategorizations.Include(c => c.InformationTypes.Select(t => t.InformationType))
                .Include(c => c.ImpactAdjustments.Select(t => t.ImpactAdjustment)).Include(c => c.ImpactAdjustments.Select(t => t.InformationType)).Include(c => c.GoverningPolicies)
                .Include(c => c.Group).AsNoTracking().Single();
            check(category.InformationTypes.Count == 1 && category.InformationTypes.First().Description == "Source code" &&
                category.InformationTypes.First().InformationType.InfoTypeName == "System Development", "SystemCategorization > InformationTypes");
            check(category.ImpactAdjustments.Count == 1 && category.ImpactAdjustments.First().ImpactAdjustment.AdjustedConfidentiality == "Moderate" &&
                category.ImpactAdjustments.First().InformationType.InfoTypeIdentifier == "C.3.5.1", "SystemCategorization > ImpactAdjustments");
            check(category.GoverningPolicies.Count == 1, "SystemCategorization > GoverningPolicies");
            check(category.Group != null && category.Group.Group_ID == id, "SystemCategorization > Group");
            StepOneQuestionnaire questionnaire = databaseContext.StepOneQuestionnaires.Include(q => q.BaselineLocation).Include(q => q.DeploymentLocations).Include(q => q.Connectivities)
                .Include(q => q.AuthorizationConditions).Include(q => q.AuthorizationToConnectOrInterim_ATC_PendingItems).AsNoTracking().Single();
            check(questionnaire.SystemType == "Enclave", "StepOneQuestionnaire > SystemType");
            check(questionnaire.BaselineLocation != null && questionnaire.BaselineLocation.ZipCode == "00501" && questionnaire.BaselineLocation.FloorNumber == "2B", "StepOneQuestionnaire > BaselineLocation");
            check(questionnaire.DeploymentLocations.Count == 1, "StepOneQuestionnaire > DeploymentLocations");
            check(questionnaire.Connectivities.Count == 1, "StepOneQuestionnaire > Connectivities");
            check(questionnaire.AuthorizationConditions.Count == 1 && questionnaire.AuthorizationToConnectOrInterim_ATC_PendingItems.Count == 1, "StepOneQuestionnaire > conditions and pending items");
            check(databaseContext.SecurityAssessmentProcedures.AsNoTracking().Single().Scope == "Scope text", "SecurityAssessmentProcedures");

            // Writing through the mappings.
            GroupContactTitle link = databaseContext.GroupsContactsTitles.Single();
            databaseContext.GroupsContactsTitles.Add(new GroupContactTitle { Group_ID = link.Group_ID, Contact_ID = link.Contact_ID, Title_ID = databaseContext.Titles.First(t => t.TitleName == "Validator").Title_ID });
            databaseContext.SystemCategorizationInformationTypes.Single().Description = "Changed";
            databaseContext.SystemCategorizationInformationTypesImpactAdjustments.Remove(databaseContext.SystemCategorizationInformationTypesImpactAdjustments.Single());
            databaseContext.SaveChanges();
        }
        package = RmfPackageEditor.Load(id);
        check(package.Team[5].Contact != null && package.Team[5].Contact.ContactLastName == "Example", "adding to GroupsContactsTitles");
        check(package.InformationTypes.Single().Description == "Changed", "changing SystemCategorizationInformationTypes");
        check(string.IsNullOrEmpty(package.InformationTypes.Single().Adjusted.Confidentiality), "removing from SystemCategorizationInformationTypesImpactAdjustments");
        return string.Join("; ", wrong);
    }

}
'@
    # Add-Type only takes .dll references: compile against a copy; at run time the loaded Vulnerator.exe is used.
    $reference = Join-Path $workDir 'Vulnerator.dll'
    Copy-Item (Join-Path $binPath 'Vulnerator.exe') $reference
    $mvvm = @(Get-ChildItem $binPath -Filter 'GalaSoft.MvvmLight*.dll' | ForEach-Object { $_.FullName })
    foreach ($dll in $mvvm) { [void][System.Reflection.Assembly]::LoadFrom($dll) }
    $references = @($reference, (Join-Path $binPath 'EntityFramework.dll'), 'System.dll', 'System.Data.dll', 'System.Core.dll', 'System.ComponentModel.DataAnnotations.dll', 'System.ObjectModel.dll')
    Add-Type -TypeDefinition $probe -ReferencedAssemblies $references
    [EntityFrameworkProbe]::RedirectToLoadedAssemblies()

    $app = [AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -eq 'Vulnerator' } | Select-Object -First 1
    $settingsType = $app.GetType('Vulnerator.Properties.Settings', $true)
    $defaultSettings = $settingsType.GetProperty('Default', [System.Reflection.BindingFlags]'Public,Static').GetValue($null, $null)
    $indexer = [System.Configuration.ApplicationSettingsBase].GetProperty('Item', [Type[]]@([string]))
    $indexer.SetValue($defaultSettings, (Join-Path $workDir 'ef.sqlite'), [object[]]@('Database'))
    $indexer.SetValue($defaultSettings, 'ef-test', [object[]]@('ActiveUser'))
    [void](New-Object Vulnerator.Model.DataAccess.DatabaseBuilder)

    $ckl = Join-Path $fixtures 'multi-stig.ckl'
    $file = New-Object Vulnerator.Model.Object.File ('multi-stig', 'Checklist', 'Ready', $ckl, 'True')
    $status = (New-Object Vulnerator.Model.BusinessLogic.CklReader).ReadCklFile($file, 'All')
    if ($status -ne 'Processed') { Fail ('fixture checklist did not import (got "' + $status + '")') }

    $scan = New-Object Vulnerator.Model.Object.File ('scan', 'ACAS - Nessus', 'Ready', (Join-Path $fixtures 'scan.nessus'), 'True')
    $scanStatus = (New-Object Vulnerator.Model.BusinessLogic.AcasNessusReader).ReadAcasNessusFile($scan, 'All')
    if ($scanStatus -ne 'Processed') { Fail ('fixture scan did not import (got "' + $scanStatus + '")') }

    $counts = [EntityFrameworkProbe]::Run().Split('|') | ForEach-Object { [int]$_ }
    Write-Host ('EF counts: vulnerabilities ' + $counts[0] + ', CCI mappings ' + $counts[1] + ', groups ' + $counts[2] + ', hardware ' + $counts[3] + ', vulnerabilities with CCIs ' + $counts[4])
    if ($counts[0] -lt 3 -or $counts[1] -lt 3000 -or $counts[2] -lt 1 -or $counts[3] -lt 1 -or $counts[4] -lt 1) { Fail ('unexpected EF counts ' + ($counts -join '|')) }
    $wrong = [EntityFrameworkProbe]::Rmf()
    if ($wrong) { Fail ('RMF package read through the model: wrong ' + $wrong) }
    Write-Host 'RMF package: contacts and titles, information types, impact adjustments and the questionnaire read and written through the model.'
    # The Configuration Management > Ports, Protocols, Services tab, built as the screen builds it.
    $tab = New-Object Vulnerator.ViewModel.ConfigurationManagement.Tabs.PortsProtocolsServices
    $list = @($tab.PortsProtocolsServicesList)
    $withHosts = @($list | Where-Object { $_.HardwarePortsProtocolsServices.Count -gt 0 -and @($_.HardwarePortsProtocolsServices | Where-Object { $null -eq $_.Hardware }).Count -eq 0 }).Count
    $ports = '' + $list.Count + '|' + $withHosts + '|' + @($list | Where-Object { $_.Port -eq 0 }).Count
    Write-Host ('Ports, Protocols, Services tab: ' + $ports + ' (services | with hosts | port 0)')
    $portCounts = $ports.Split('|')
    if ($portCounts.Count -ne 3 -or [int]$portCounts[0] -lt 2 -or [int]$portCounts[1] -ne [int]$portCounts[0] -or [int]$portCounts[2] -ne 0) { Fail ('Ports, Protocols, Services tab did not load the scan''s services (got ' + $ports + ')') }
    $hardwareTab = New-Object Vulnerator.ViewModel.ConfigurationManagement.Tabs.Hardware
    $softwareTab = New-Object Vulnerator.ViewModel.ConfigurationManagement.Tabs.Software
    $hwCount = @($hardwareTab.Hardwares).Count
    $swHosts = @($softwareTab.Hardwares).Count
    Write-Host ('Hardware tab: ' + $hwCount + ' host(s); Software tab host list: ' + $swHosts + '; software: ' + @($softwareTab.Softwares).Count)
    if ($hwCount -lt 1 -or $swHosts -ne $hwCount) { Fail ('Hardware / Software tabs did not load (hosts ' + $hwCount + ', software tab hosts ' + $swHosts + ')') }
    foreach ($name in 'ClearSelectedHardwareCommand', 'DeleteHardwareCommand', 'ModifyHardwareCommand', 'RemoveGroupFromHardwareCommand', 'RemoveMacAddressFromHardwareCommand', 'AssociatePpsToHardwareCommand') {
        if ($null -eq $hardwareTab.GetType().GetProperty($name)) { Fail ('Hardware tab has no ' + $name) }
    }
    foreach ($name in 'ClearSelectedSoftwareCommand', 'DeleteSoftwareCommand', 'ModifySoftwareCommand', 'AddHardwareToSoftwareCommand', 'RemoveHardwareFromSoftwareCommand') {
        if ($null -eq $softwareTab.GetType().GetProperty($name)) { Fail ('Software tab has no ' + $name) }
    }
    $shown = [Vulnerator.Helper.AppVersion]::Display
    Write-Host ('Version shown on About / Help: ' + $shown)
    if ($env:VULNERATOR_VERSION -and $shown -ne $env:VULNERATOR_VERSION) { Fail ('About / Help show "' + $shown + '", expected "' + $env:VULNERATOR_VERSION + '"') }
    Write-Host 'Entity Framework (System.Data.SQLite.EF6) queries passed.'
    exit 0
}
catch {
    $inner = $_.Exception
    while ($null -ne $inner.InnerException) { $inner = $inner.InnerException }
    Fail ('Entity Framework check failed: ' + $_.Exception.Message + ' / innermost: ' + $inner.GetType().FullName + ': ' + $inner.Message)
}
