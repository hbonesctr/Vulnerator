using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Vulnerator.Model.Entity;
using Vulnerator.ViewModel;

// The Reporting page, driven with the mouse. Shares the window and helpers of MergeHardwareDriver.cs.
public static partial class MergeHardwareDriver
{
    // The user set in Test-MergeHardware.ps1; the database also has the settings of the Windows user.
    private const string OffGroups = "SELECT COUNT(*) FROM ReportGroupUserSettings WHERE IsSelected = 'False' AND UserName = 'merge-test' AND RequiredReport_ID = ";

    private static void DriveReporting()
    {
        Sql("INSERT INTO Groups (GroupName, GroupTier) VALUES ('Report group', 1)");
        Get(() => Vulnerator.Model.DataAccess.DatabaseBuilder.EnsureUserReportSettings());
        ReportingViewModel page = null;
        Show(() => { var view = new Vulnerator.View.UI.ReportingView(); page = (ReportingViewModel)view.DataContext; return view; }, "Configuration Management");

        step = "the Configuration Management reports";
        DataGrid reports = Get(() => Find<DataGrid>(host).First(g => g.IsVisible && g.Items.Count > 0 && g.Items[0] is RequiredReportUserSelection));
        string names = Get(() => string.Join(", ", reports.Items.OfType<RequiredReportUserSelection>().Select(r => r.RequiredReport.DisplayedReportName)));
        Check(names == "OS Breakdown, User Breakdown", "the tab lists its reports (" + names + ")");
        Check(!Enabled("Update Report") && !Enabled("Discard Changes"), "with nothing changed, Update Report and Discard Changes are off");

        // A tick reaches the record at once: Launch Selected Reports reads it.
        Click(Tick(reports, 1));
        Thread.Sleep(800);
        Check(Get(() => ((RequiredReportUserSelection)reports.Items[1]).IsReportSelected) == "False", "an unticked report is not launched");
        Check(Count("SELECT COUNT(*) FROM RequiredReportUserSelections WHERE RequiredReport_ID = 10 AND IsReportSelected = 'False'") == 1, "the tick is saved");

        Click(Get(() => (FrameworkElement)reports.ItemContainerGenerator.ContainerFromIndex(0)));
        Thread.Sleep(1500);
        Check(Get(() => page.SelectedConfigurationReport != null && page.SelectedReport == null), "selecting a report here leaves the Vulnerabilities tab alone");
        ChangeAndUndo("9", () => Get(() => (FrameworkElement)Find<CheckBox>(host).First(c => c.IsVisible && c.Name == "ConfigurationUseGlobalGroup")), "configuration");

        // The same two buttons on the Vulnerabilities tab.
        Show(null, "Vulnerabilities");
        step = "the Vulnerabilities reports";
        DataGrid vulnerabilityReports = Get(() => Find<DataGrid>(host).First(g => g.IsVisible && g.Items.Count > 2 && g.Items[0] is RequiredReportUserSelection));
        Click(Get(() => (FrameworkElement)vulnerabilityReports.ItemContainerGenerator.ContainerFromIndex(0)));
        Thread.Sleep(1500);
        string id = Get(() => page.SelectedReport.RequiredReport_ID.ToString());
        Check(!Enabled("Discard Changes"), "selecting a report is not a change");
        ChangeAndUndo(id, () =>
        {
            FrameworkElement box = Get(() => (FrameworkElement)Find<CheckBox>(host).First(c => c.IsVisible && c.Name == "UseGlobalGroupValue"));
            Get<object>(() => { box.BringIntoView(); return null; });
            Thread.Sleep(500);
            return box;
        }, "vulnerability");
    }

    /// <summary>Turns off the global group, unticks a group, discards; then changes again and keeps it.</summary>
    private static void ChangeAndUndo(string reportId, Func<FrameworkElement> useGlobalGroup, string name)
    {
        string usesGlobal = "SELECT COUNT(*) FROM ReportUseGlobalValueUserSettings WHERE UseGlobalGroupValue = 'True' AND UserName = 'merge-test' AND RequiredReport_ID = " + reportId;
        step = "changing the " + name + " report";
        Click(useGlobalGroup());
        Thread.Sleep(1000);
        Check(Count(usesGlobal) == 0, name + ": the report no longer uses the global group");
        Check(Enabled("Update Report") && Enabled("Discard Changes"), name + ": a change turns both buttons on");
        DataGrid groups = Get(() => Find<DataGrid>(host).Last(g => g.IsVisible && g.Items.Count > 0 && g.Items[0] is ReportGroupUserSettings));
        Get<object>(() => { groups.BringIntoView(); return null; });
        Thread.Sleep(500);
        Click(Tick(groups, 0));
        Thread.Sleep(1000);
        Check(Count(OffGroups + reportId) == 1, name + ": the unticked group is saved");
        Shot(name + "-changed");
        Click(Button("Discard Changes"));
        Thread.Sleep(1500);
        Check(Count(usesGlobal) == 1 && Count(OffGroups + reportId) == 0, name + ": Discard Changes puts the settings back");
        CheckBox shown = (CheckBox)useGlobalGroup();
        Check(Get(() => shown.IsChecked) == true, name + ": the screen shows them");
        Check(!Enabled("Update Report") && !Enabled("Discard Changes"), name + ": the buttons are off again");

        Click(useGlobalGroup());
        Thread.Sleep(1000);
        Click(Button("Update Report"));
        Thread.Sleep(1000);
        Check(Count(usesGlobal) == 0 && !Enabled("Discard Changes"), name + ": Update Report keeps the change");
        Shot(name + "-updated");
    }

    private static FrameworkElement Tick(DataGrid grid, int row)
    { return Get(() => (FrameworkElement)Find<CheckBox>(grid.ItemContainerGenerator.ContainerFromIndex(row)).First()); }

    private static FrameworkElement Button(string content)
    { return Get(() => (FrameworkElement)Buttons(host, content).First(b => b.IsVisible)); }

    private static bool Enabled(string content)
    { return Get(() => Buttons(host, content).First(b => b.IsVisible).IsEnabled); }
}
