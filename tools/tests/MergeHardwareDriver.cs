// Clicks through Merge Hardware and the other lists with check boxes. Used by Test-MergeHardware.ps1 (compiled with the C# 5 compiler of Windows PowerShell 5.1).
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Vulnerator.Model.DataAccess;
using Vulnerator.View.UI.ConfigurationManagement;
using Vulnerator.View.ViewHelper;

public static partial class MergeHardwareDriver
{
    private static readonly List<string> failures = new List<string>();
    private static Dispatcher ui;
    private static Window host;
    private static string outDir;
    private static int shot;
    private static volatile string step = "start";

    public static string[] Run(string screenshots, Action useTestSettings, string screen)
    {
        outDir = screenshots;
        Application.ResourceAssembly = typeof(Vulnerator.App).Assembly;
        Vulnerator.App app = new Vulnerator.App();
        app.InitializeComponent();
        app.DispatcherUnhandledException += (s, e) => { Check(false, "no unexpected error: " + e.Exception); e.Handled = true; };
        ui = Dispatcher.CurrentDispatcher;
        // The database worker reports back to this thread.
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(ui));
        host = new Window { Title = "Host", Width = 1000, Height = 700, Left = 0, Top = 0, Topmost = false, Content = new Vulnerator.View.UI.ConfigurationManagement.Tabs.Hardware() };
        // The program reloads the user's settings as it starts: apply the test's again after that, and leave only this window.
        ui.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            useTestSettings();
            foreach (Window other in app.Windows.OfType<Window>().Where(w => w != host).ToList()) other.Hide();
            host.Activate();
        }));
        host.Show();
        Thread driver = new Thread(() =>
        {
            try { if (screen == "Rmf") RmfPage(); else if (screen == "Reporting") DriveReporting(); else Drive(); }
            catch (Exception exception) { Check(false, "the steps ran: " + exception); Shot("error"); }
            ui.BeginInvokeShutdown(DispatcherPriority.Send);
        });
        driver.IsBackground = true;
        driver.Start();
        Thread uiThread = Thread.CurrentThread;
        Thread watchdog = new Thread(() =>
        {
            if (driver.Join(TimeSpan.FromSeconds(300))) return;
            // Stuck: say where, then end the process instead of running into the build's time limit.
            Shot("stuck");
            Console.WriteLine("::error::The screens stopped answering at: " + step);
            foreach (Thread thread in new[] { uiThread, driver })
            {
                try
                {
#pragma warning disable 618
                    thread.Suspend();
                    string trace = new System.Diagnostics.StackTrace(thread, false).ToString();
                    thread.Resume();
#pragma warning restore 618
                    Console.WriteLine((thread == uiThread ? "Screen thread:" : "Test thread:") + Environment.NewLine + trace);
                }
                catch (Exception exception) { Console.WriteLine("No stack: " + exception.Message); }
            }
            Environment.Exit(1);
        });
        watchdog.IsBackground = true;
        watchdog.Start();
        Dispatcher.Run();
        return failures.ToArray();
    }

    private static void Drive()
    {
        Thread.Sleep(2000);
        Shot("hardware-tab");
        Check(Rows() == 5, "five hardware records are imported (" + Rows() + ")");

        // 1. Nothing selected: open, look a device up, tick its two records in the window, merge.
        MergeHardwareWindow window = Open();
        if (window == null) return;
        Shot("merge-window");
        ClickTick(window, 1);
        Check(Ticked(window) == 1, "clicking a check box ticks the record (" + Ticked(window) + " ticked)");
        ClickTick(window, 1);
        Check(Ticked(window) == 0, "clicking it again unticks the record (" + Ticked(window) + " ticked)");
        ClickTick(window, 1);
        Check(Ticked(window) == 1, "and again ticks it (" + Ticked(window) + " ticked)");
        Press(0x71); // F2 in the list, then Find: the list must not be stuck in an edit
        TypeInFind(window, "W01");
        Shot("find-w01");
        Click(Get(() => (FrameworkElement)Buttons(window, "Untick All").First()));
        Check(Ticked(window) == 0, "Untick All unticks every record (" + Ticked(window) + " ticked)");
        Check(Visible(window) == 2, "Find W01 shows the two W01 records (" + Visible(window) + " shown)");
        ClickRow(window, 0);
        ClickRow(window, 1);
        Check(Ticked(window) == 2, "clicking the rows ticks both (" + Ticked(window) + " ticked)");
        Shot("two-ticked");
        Merge(window, 4);

        // 2. Records ticked in the Hardware list start ticked.
        DataGrid list = Get(() => Find<DataGrid>(host).First(g => g.Name == "hardwareGrid"));
        for (int i = 0; i < 5; i++)
        {
            int row = i;
            string name = Get(() => row < list.Items.Count ? ((Vulnerator.Model.Entity.Hardware)list.Items[row]).DiscoveredHostName : null);
            if (name != null && name.StartsWith("W02", StringComparison.Ordinal)) Click(Get(() => (FrameworkElement)Find<CheckBox>((DependencyObject)list.ItemContainerGenerator.ContainerFromIndex(row)).First()));
        }
        Shot("ticked-in-list");
        window = Open();
        if (window == null) return;
        Check(Ticked(window) == 2, "the two records ticked in the Hardware list start ticked (" + Ticked(window) + " ticked)");
        Merge(window, 3);

        // 3. A name open for editing in the Hardware list does not break its search box or Merge Hardware.
        Click(Get(() => (FrameworkElement)Find<DataGridCell>((DependencyObject)list.ItemContainerGenerator.ContainerFromIndex(0)).First(c => (c.Column.Header as string) == "Preferred Host Name")));
        Press(0x71);
        Click(Get(() => (FrameworkElement)Find<TextBox>(host).First(b => b.Name == "hardwareSearchBox")));
        Type("W0");
        CloseMessage("Searching the Hardware list");
        Check(Get(() => list.Items.Count) == 2, "the Hardware list search finds the two W0 devices (" + Get(() => list.Items.Count) + " shown)");
        Shot("list-search");
        window = Open();
        if (window == null) return;
        Check(Ticked(window) <= 1 && !Get(() => Buttons(window, "Merge").First().IsEnabled), "with nothing ticked, Merge stays off (" + Ticked(window) + " ticked)");
        Click(Get(() => (FrameworkElement)Buttons(window, "Cancel").First()));
        Check(!Get(() => window.IsVisible) && Rows() == 3, "Cancel changes nothing");

        // 4. The other lists with check boxes: Delete acts on the ticked rows, not the highlighted one, after asking.
        Sql("INSERT INTO Groups (GroupName, GroupTier) SELECT 'Tick group ' || value, 1 FROM (SELECT 1 AS value UNION SELECT 2 UNION SELECT 3)");
        Sql("INSERT INTO HardwareGroups (Hardware_ID, Group_ID) SELECT (SELECT MIN(Hardware_ID) FROM Hardware), Group_ID FROM Groups WHERE GroupName LIKE 'Tick group%'");
        Sql("INSERT INTO Software (DiscoveredSoftwareName, DisplayedSoftwareName) SELECT 'Tick program ' || value, 'Tick program ' || value FROM (SELECT 1 AS value UNION SELECT 2 UNION SELECT 3)");
        Sql("INSERT INTO MitigationsOrConditions (MitigationOrCondition_ID, IsApproved, CreatedOn) VALUES (9001, 'False', " + DateTime.Today.Ticks + "), (9002, 'False', " + DateTime.Today.Ticks + ")");
        Sql("INSERT INTO GroupsMitigationsOrConditionsVulnerabilities (Group_ID, MitigationOrCondition_ID, Vulnerability_ID) SELECT (SELECT MIN(Group_ID) FROM Groups), 9001, Vulnerability_ID FROM Vulnerabilities ORDER BY Vulnerability_ID LIMIT 2");
        Sql("INSERT INTO GroupsMitigationsOrConditionsVulnerabilities (Group_ID, MitigationOrCondition_ID, Vulnerability_ID) SELECT (SELECT MIN(Group_ID) FROM Groups), 9002, MAX(Vulnerability_ID) FROM Vulnerabilities");
        Show(() => new Vulnerator.View.UI.ConfigurationManagement.Tabs.Groups(), null);
        DeleteTicked("Group", "Group_ID", "Groups", "Delete Selected Group", new[] { 1, 2 }, 3, 2);
        Check(Count("SELECT COUNT(*) FROM HardwareGroups WHERE Group_ID NOT IN (SELECT Group_ID FROM Groups)") == 0, "no hardware link to a deleted group is left");
        Show(() => new Vulnerator.View.UI.ConfigurationManagement.Tabs.Software(), null);
        DeleteTicked("Software", "Software_ID", "Software", "Delete Selected Software", new[] { 0, 1 }, 2, 2);
        Show(() => new Vulnerator.View.UI.VulnerabilityManagementView(), "Findings");
        DeleteTicked("UniqueFinding", "UniqueFinding_ID", "UniqueFindings", "Delete Selected Finding", new[] { 0, 1 }, 2, 2);
        Show(null, "Group Mitigations");
        // The first row's mitigation covers two vulnerabilities: both rows go.
        DeleteTicked("GroupMitigationOrConditionVulnerability", "GroupMitigationOrConditionVulnerability_ID", "GroupsMitigationsOrConditionsVulnerabilities", "Delete Selected Mitigation", new[] { 0 }, 2, 2);
        Check(Count("SELECT COUNT(*) FROM MitigationsOrConditions WHERE MitigationOrCondition_ID = 9001") == 0 && Count("SELECT COUNT(*) FROM MitigationsOrConditions WHERE MitigationOrCondition_ID = 9002") == 1, "only the ticked row's mitigation is deleted");

        FilterAndBulkProcess();
        CciMapping();
    }

    /// <summary>6. The CCI Mapping tab: approve a mapping, change it (the approval goes), and add a CCI to the ticked vulnerabilities.</summary>
    private static void CciMapping()
    {
        const string approvals = "SELECT COUNT(*) FROM VulnerabilityCciApprovals WHERE Approver = 'merge-test' AND Vulnerability_ID = ";
        Show(() => new Vulnerator.View.UI.VulnerabilityManagementView(), "CCI Mapping");
        DataGrid grid = Named<DataGrid>("cciMappingGrid");
        int row = Get(() => grid.Items.Cast<Vulnerator.Model.Entity.Vulnerability>().ToList().FindIndex(v => v.CCIs.Count > 0));
        Check(row >= 0, "an imported vulnerability has CCIs");
        if (row < 0) return;
        Func<Vulnerator.Model.Entity.Vulnerability> vulnerability = () => (Vulnerator.Model.Entity.Vulnerability)grid.Items[row];
        long id = Get(() => vulnerability().Vulnerability_ID);
        Func<string, long> mapped = cci => Count("SELECT COUNT(*) FROM VulnerabilitiesCCIs VC JOIN CCIs C ON C.CCI_ID = VC.CCI_ID WHERE C.CCI_Number = '" + cci + "' AND VC.Vulnerability_ID = " + id);
        Action clickApproved = () => Click(Get(() => (FrameworkElement)Find<CheckBox>((DependencyObject)grid.ItemContainerGenerator.ContainerFromIndex(row)).Last()));

        clickApproved();
        CloseMessage("Approving a CCI mapping");
        Check(Count(approvals + id) == 1, "Approved records the current user as approver");
        Check(Get(() => vulnerability().CciMappingApprover) == "merge-test", "the Approver column shows the approver");
        Reload();
        Check(Get(() => vulnerability().CciMappingIsApproved), "the approval is still shown when the list reloads");
        clickApproved();
        Check(Count(approvals + id) == 0 && Get(() => vulnerability().CciMappingApprover) == null, "clicking Approved again withdraws the approval");
        clickApproved();

        Click(Get(() => (FrameworkElement)Find<DataGridCell>((DependencyObject)grid.ItemContainerGenerator.ContainerFromIndex(row)).First(c => (c.Column.Header as string) == "Vulnerability ID")));
        Expand("cciMappingExpander");
        DataGrid ccis = Named<DataGrid>("nistControlsCcisGrid");
        Check(Get(() => ((Vulnerator.Model.Entity.NIST_ControlCCI)ccis.Items[0]).IsChecked), "the mapped CCIs are ticked and listed first");
        Click(Named<TextBox>("cciFindBox"));
        Type("000057");
        Check(Get(() => ccis.Items.Count) == 1, "Find shows the one CCI (" + Get(() => ccis.Items.Count) + " shown)");
        Click(Get(() => (FrameworkElement)Find<CheckBox>((DependencyObject)ccis.ItemContainerGenerator.ContainerFromIndex(0)).First()));
        CloseMessage("Mapping a CCI");
        Check(mapped("000057") == 1, "ticking a CCI maps it");
        Check(Count(approvals + id) == 0 && !Get(() => vulnerability().CciMappingIsApproved), "a changed mapping is no longer approved");
        Check(Get(() => Find<TextBox>(host).Any(b => b.IsVisible && b.Text.Contains("NIST text, not DoD guidance"))), "a CCI without DoD text shows the NIST objectives, labeled");
        Shot("cci-mapping");
        Click(Get(() => (FrameworkElement)Find<CheckBox>((DependencyObject)ccis.ItemContainerGenerator.ContainerFromIndex(0)).First()));
        Check(mapped("000057") == 0, "unticking it removes the mapping");
        Expand("cciMappingExpander");

        long before = Count("SELECT COUNT(*) FROM VulnerabilitiesCCIs");
        foreach (int index in new[] { 0, 1 })
        {
            int tick = index;
            Click(Get(() => (FrameworkElement)Find<CheckBox>((DependencyObject)grid.ItemContainerGenerator.ContainerFromIndex(tick)).First()));
        }
        Expand("bulkCciExpander");
        Click(Named<TextBox>("bulkCciFindBox"));
        Type("000184");
        DataGrid bulk = Named<DataGrid>("bulkNistControlsCcisGrid");
        Click(Get(() => (FrameworkElement)Find<CheckBox>((DependencyObject)bulk.ItemContainerGenerator.ContainerFromIndex(0)).First()));
        Shot("cci-mapping-bulk");
        Click(Get(() => (FrameworkElement)Buttons(host, "Apply").First(b => b.IsVisible)));
        string question = Answer(6);
        Check(question != null && question.Contains("Add CCI-000184 to 2 "), "Bulk Process CCI Mappings asks first (" + question + ")");
        for (int i = 0; i < 60 && Count("SELECT COUNT(*) FROM VulnerabilitiesCCIs") != before + 2; i++) Thread.Sleep(100);
        Thread.Sleep(1500);
        CloseMessage("Bulk Process CCI Mappings");
        Check(Count("SELECT COUNT(*) FROM VulnerabilitiesCCIs") == before + 2, "the CCI is added to the two ticked vulnerabilities");
    }

    private static T Named<T>(string name) where T : FrameworkElement
    { return Get(() => Find<T>(host).First(e => e.Name == name && e.IsVisible)); }

    private static void Expand(string name)
    { Click(Get(() => (FrameworkElement)Find<System.Windows.Controls.Primitives.ToggleButton>(Find<Expander>(host).First(e => e.Name == name && e.IsVisible)).First())); }

    /// <summary>5. The Filter and Bulk Process panels: only the ticked rows change, after asking, and hidden ticks are counted.</summary>
    private static void FilterAndBulkProcess()
    {
        Sql("UPDATE Hardware SET Role = CASE WHEN Hardware_ID = (SELECT MAX(Hardware_ID) FROM Hardware) THEN 'Printer' END");
        Sql("INSERT INTO Groups (GroupName, GroupTier) SELECT 'Bulk group ' || value, 1 FROM (SELECT 1 AS value UNION SELECT 2)");
        Sql("INSERT INTO Software (DiscoveredSoftwareName, DisplayedSoftwareName) SELECT 'Bulk program ' || value, 'Bulk program ' || value FROM (SELECT 1 AS value UNION SELECT 2 UNION SELECT 3)");
        Sql("INSERT INTO PortsProtocolsServices (Port, Protocol, DiscoveredServiceName) VALUES (53, 'udp', 'dns'), (80, 'tcp', 'www'), (443, 'tcp', 'www'), (8443, 'tcp', 'www')");
        Sql("INSERT INTO HardwarePortsProtocolsServices (Hardware_ID, PortProtocolService_ID) SELECT (SELECT MIN(Hardware_ID) FROM Hardware), PortProtocolService_ID FROM PortsProtocolsServices");
        Sql("INSERT INTO MitigationsOrConditions (MitigationOrCondition_ID, IsApproved, ResidualRisk, CreatedOn) VALUES (9004, 'False', 'High', " + DateTime.Today.Ticks + ")");
        Sql("INSERT INTO GroupsMitigationsOrConditionsVulnerabilities (Group_ID, MitigationOrCondition_ID, Vulnerability_ID) SELECT (SELECT MIN(Group_ID) FROM Groups), 9004, MIN(Vulnerability_ID) FROM Vulnerabilities");
        Reload();

        // Hardware: filter, tick what is shown, change it, and keep the filter when the list reloads.
        Show(() => new Vulnerator.View.UI.ConfigurationManagement.Tabs.Hardware(), null);
        OpenPanels("Hardware");
        Pick(FilterPanel(), "Role", "(blank)");
        CheckText("filterStatus", "Showing 2 of 3", "the Role filter shows the two devices without a role");
        Check(Get(() => FilterPanel().Header) == "Filter (on)", "the Filter header says that it is on");
        Click(Get(() => (FrameworkElement)Buttons(BulkPanel(), "Tick All Shown").First()));
        CheckText("bulkStatus", "2 ticked", "Tick All Shown ticks the two shown");
        Check(!Get(() => Buttons(BulkPanel(), "Apply to Ticked").First().IsEnabled), "Apply stays off until a change is filled in");
        Pick(FilterPanel(), "Role", "Printer");
        CheckText("bulkStatus", "2 ticked (2 hidden by the filter)", "ticked rows the filter hides are counted");
        Click(Get(() => (FrameworkElement)Buttons(FilterPanel(), "Clear Filter").First()));
        CheckText("filterStatus", "Showing 3 of 3", "Clear Filter shows every device");
        Click(Get(() => (FrameworkElement)Box<TextBox>(BulkPanel(), "Role")));
        Type("SERVER");
        Pick(BulkPanel(), "Add to Group", "Bulk group 1");
        Shot("bulk-hardware");
        Click(Get(() => (FrameworkElement)Buttons(BulkPanel(), "Apply to Ticked").First()));
        string question = Answer(7);
        Check(question != null && question.Contains("Change 2 device(s)") && question.Contains("Add to Group: Bulk group 1"), "Bulk Process asks first and says what changes (" + question + ")");
        Check(Count("SELECT COUNT(*) FROM Hardware WHERE Role = 'server' COLLATE NOCASE") == 0, "No changes nothing");
        ApplyBulk("SELECT COUNT(*) FROM Hardware WHERE Role = 'server' COLLATE NOCASE", 2);
        Check(Count("SELECT COUNT(*) FROM Hardware WHERE Role = 'Printer'") == 1, "the device that was not ticked keeps its role");
        Check(Count("SELECT COUNT(*) FROM HardwareGroups HG JOIN Groups G ON G.Group_ID = HG.Group_ID WHERE G.GroupName = 'Bulk group 1'") == 2, "both ticked devices are in the group");
        CheckText("bulkStatus", "0 ticked", "nothing is ticked after the change");
        Check(Get(() => Box<TextBox>(BulkPanel(), "Role").Text) == "", "the Bulk Process fields are empty again");
        Pick(FilterPanel(), "Group", "Bulk group 1");
        Reload();
        CheckText("filterStatus", "Showing 2 of 3", "the filter stays on when the list reloads");
        Shot("bulk-hardware-done");

        Show(() => new Vulnerator.View.UI.ConfigurationManagement.Tabs.Software(), null);
        OpenPanels("Software");
        Click(Get(() => (FrameworkElement)Box<TextBox>(FilterPanel(), "Name, Acronym, Version or Description")));
        Type("BULK");
        Pick(BulkPanel(), "Approved for Baseline", "Yes");
        TickShown("3 ticked");
        Shot("bulk-software");
        ApplyBulk("SELECT COUNT(*) FROM Software WHERE ApprovedForBaselineGlobal = 'True' AND DisplayedSoftwareName LIKE 'Bulk%'", 3);
        Check(Count("SELECT COUNT(*) FROM Software WHERE ApprovedForBaselineGlobal = 'True'") == 3, "other software is not changed");

        Show(() => new Vulnerator.View.UI.ConfigurationManagement.Tabs.Groups(), null);
        OpenPanels("Groups");
        Click(Get(() => (FrameworkElement)Box<TextBox>(FilterPanel(), "Name, Acronym or eMASS ID")));
        Type("BULK");
        Click(Get(() => (FrameworkElement)Box<TextBox>(BulkPanel(), "Group Tier (Digits Only)")));
        Type("3");
        TickShown("2 ticked");
        Shot("bulk-groups");
        ApplyBulk("SELECT COUNT(*) FROM Groups WHERE GroupTier = 3", 2);

        Show(() => new Vulnerator.View.UI.ConfigurationManagement.Tabs.PortsProtocolsServces(), null);
        OpenPanels("Ports");
        Get<object>(() => { Box<TextBox>(FilterPanel(), "Port or Range").Text = "400-9000"; return null; });
        Click(Get(() => (FrameworkElement)Box<TextBox>(BulkPanel(), "Service Acronym")));
        Type("WEB");
        TickShown("2 ticked");
        Shot("bulk-ports");
        ApplyBulk("SELECT COUNT(*) FROM PortsProtocolsServices WHERE ServiceAcronym = 'web' COLLATE NOCASE AND Port > 400", 2);
        Show(() => new Vulnerator.View.UI.ConfigurationManagement.Tabs.PortsProtocolsServces(), null);
        DeleteTicked("PortProtocolService", "PortProtocolService_ID", "PortsProtocolsServices", "Delete PPS", new[] { 0, 1 }, 2, 2);

        Show(() => new Vulnerator.View.UI.VulnerabilityManagementView(), "Group Mitigations");
        OpenPanels("Group Mitigations");
        Pick(FilterPanel(), "Residual Risk", "High");
        Pick(BulkPanel(), "Mitigated Status", "Completed");
        TickShown("1 ticked");
        Shot("bulk-mitigations");
        ApplyBulk("SELECT COUNT(*) FROM MitigationsOrConditions WHERE MitigationOrCondition_ID = 9004 AND MitigatedStatus = 'Completed' AND ResidualRisk = 'High'", 1);
        Check(Count("SELECT COUNT(*) FROM MitigationsOrConditions WHERE MitigatedStatus = 'Completed'") == 1, "other mitigations are not changed");

        Show(() => new Vulnerator.View.UI.ConfigurationManagement.Tabs.Hardware(), null);
        DeleteTicked("Hardware", "Hardware_ID", "Hardware", "Delete Selected Hardware", new[] { 0, 1 }, 2, 2);
    }

    private static void Reload()
    {
        Get<object>(() =>
        {
            GalaSoft.MvvmLight.Messaging.Messenger.Default.Send(new GalaSoft.MvvmLight.Messaging.NotificationMessage<string>("ModelUpdate", "AllModels"), Vulnerator.ViewModel.MessengerToken.ModelUpdated);
            return null;
        });
        Thread.Sleep(500);
    }

    private static ListFilterPanel FilterPanel()
    { return Get(() => Find<ListFilterPanel>(host).First(p => p.IsVisible)); }

    private static BulkProcessPanel BulkPanel()
    { return Get(() => Find<BulkProcessPanel>(host).First(p => p.IsVisible)); }

    /// <summary>Opens both panels by their headers.</summary>
    private static void OpenPanels(string page)
    {
        step = "opening the panels of " + page;
        foreach (string name in new[] { "bulkExpander", "filterExpander" })
        {
            string expander = name;
            Click(Get(() => (FrameworkElement)Find<System.Windows.Controls.Primitives.ToggleButton>(Find<Expander>(host).First(e => e.Name == expander && e.IsVisible)).First()));
        }
        Check(Get(() => Find<ListFilterPanel>(host).Any(p => p.IsVisible) && Find<BulkProcessPanel>(host).Any(p => p.IsVisible)), page + ": the Filter and Bulk Process panels open");
    }

    private static T Box<T>(DependencyObject panel, string label) where T : FrameworkElement
    { return Find<T>(panel).First(b => System.Windows.Automation.AutomationProperties.GetName(b) == label); }

    private static void Pick(DependencyObject panel, string label, string choice)
    {
        step = "picking " + choice + " for " + label;
        Get<object>(() =>
        {
            ComboBox box = Box<ComboBox>(panel, label);
            // Opening it brings its values up to date.
            box.IsDropDownOpen = true;
            box.IsDropDownOpen = false;
            box.SelectedItem = box.Items.Cast<object>().First(i => i.ToString() == choice);
            return null;
        });
        Thread.Sleep(300);
    }

    private static void TickShown(string expected)
    {
        Click(Get(() => (FrameworkElement)Buttons(BulkPanel(), "Tick All Shown").First()));
        CheckText("bulkStatus", expected, "Tick All Shown ticks the filtered rows");
    }

    private static void CheckText(string name, string expected, string message)
    {
        string text = Get(() => Find<TextBlock>(host).First(t => t.Name == name && t.IsVisible).Text);
        Check(text == expected, message + " (" + text + ")");
    }

    /// <summary>Apply to Ticked, answer Yes, and wait for the count.</summary>
    private static void ApplyBulk(string countSql, long expected)
    {
        Click(Get(() => (FrameworkElement)Buttons(BulkPanel(), "Apply to Ticked").First()));
        string question = Answer(6);
        Check(question != null && question.Contains("Change " + expected + " "), "Bulk Process names the number of rows (" + question + ")");
        for (int i = 0; i < 60 && Count(countSql) != expected; i++) Thread.Sleep(100);
        Thread.Sleep(1500);
        CloseMessage("Bulk Process");
        Check(Count(countSql) == expected, "Bulk Process changes the ticked rows (" + Count(countSql) + " of " + expected + ")");
    }

    private static void Show(Func<object> create, string tab)
    {
        step = "opening " + (tab ?? "the next list");
        if (create != null) Get(() => host.Content = create());
        Thread.Sleep(2500);
        if (tab == null) return;
        Get<object>(() => { Find<TabItem>(host).First(t => (t.Header as string) == tab).IsSelected = true; return null; });
        Thread.Sleep(1500);
    }

    /// <summary>Ticks rows, highlights another, and deletes: No keeps everything, Yes deletes the ticked rows only.</summary>
    private static void DeleteTicked(string entity, string idProperty, string table, string button, int[] tick, int highlight, int expected)
    {
        DataGrid grid = Get(() => Find<DataGrid>(host).First(g => g.IsVisible && g.Items.Count > highlight && Entity(g.Items[0]) == entity));
        foreach (int index in tick)
        {
            int row = index;
            step = "ticking row " + row + " in " + table;
            Click(Get(() => (FrameworkElement)Find<CheckBox>((DependencyObject)grid.ItemContainerGenerator.ContainerFromIndex(row)).First()));
        }
        Click(Get(() => (FrameworkElement)Find<DataGridCell>((DependencyObject)grid.ItemContainerGenerator.ContainerFromIndex(highlight)).Skip(1).First()));
        Func<int, long> id = row => Get(() => Convert.ToInt64(grid.Items[row].GetType().GetProperty(idProperty).GetValue(grid.Items[row], null)));
        step = "deleting in " + table;
        long kept = id(highlight);
        List<long> ticked = tick.Select(id).ToList();
        long before = Count("SELECT COUNT(*) FROM " + table);
        Shot("delete-" + table);

        Click(Get(() => (FrameworkElement)Buttons(host, button).First(b => b.IsVisible)));
        string question = Answer(7);
        Check(question != null && question.Contains("Delete " + expected + " "), button + " asks first, with the number of rows (" + question + ")");
        Check(Count("SELECT COUNT(*) FROM " + table) == before, button + ": No deletes nothing");
        Click(Get(() => (FrameworkElement)Buttons(host, button).First(b => b.IsVisible)));
        Answer(6);
        for (int i = 0; i < 60 && Count("SELECT COUNT(*) FROM " + table) != before - expected; i++) Thread.Sleep(100);
        Thread.Sleep(1500);
        CloseMessage(button);
        long after = Count("SELECT COUNT(*) FROM " + table);
        long left = Count("SELECT COUNT(*) FROM " + table + " WHERE " + idProperty + " IN (" + string.Join(",", ticked) + ")");
        long keptRows = Count("SELECT COUNT(*) FROM " + table + " WHERE " + idProperty + " = " + kept);
        Check(after == before - expected && left == 0 && keptRows == 1, button + " deletes the ticked rows and keeps the highlighted one (" + before + " -> " + after + ", ticked left " + left + ", highlighted " + keptRows + ")");
        Shot("deleted-" + table);
    }

    private static string Entity(object item)
    {
        // Entity Framework hands out generated subclasses of some entities.
        Type type = item.GetType();
        return type.Assembly.IsDynamic ? type.BaseType.Name : type.Name;
    }

    /// <summary>Answers the open message box (6 = Yes, 7 = No) and returns its text; null when none appears.</summary>
    private static string Answer(int button)
    {
        for (int i = 0; i < 30; i++)
        {
            string text = null;
            foreach (KeyValuePair<IntPtr, string> message in Messages())
            {
                text = message.Value;
                PostMessage(message.Key, 0x0111, new IntPtr(button), IntPtr.Zero);
            }
            if (text != null) { Thread.Sleep(500); return text; }
            Thread.Sleep(100);
        }
        return null;
    }

    private static long Count(string sql)
    { return Convert.ToInt64(Sql(sql)); }

    private static object Sql(string sql)
    {
        using (SQLiteConnection connection = new SQLiteConnection(DatabaseBuilder.databaseConnection))
        {
            connection.Open();
            using (SQLiteCommand command = connection.CreateCommand())
            {
                // The program may be saving at this moment: wait for it.
                command.CommandText = "PRAGMA busy_timeout = 10000;";
                command.ExecuteNonQuery();
                command.CommandText = sql;
                return command.ExecuteScalar();
            }
        }
    }

    private static MergeHardwareWindow Open()
    {
        Click(Get(() => (FrameworkElement)Buttons(host, "Merge Hardware...").First()));
        MergeHardwareWindow window = null;
        for (int i = 0; i < 50 && window == null; i++)
        {
            Thread.Sleep(100);
            CloseMessage("Merge Hardware opens");
            window = Get(() => Application.Current.Windows.OfType<MergeHardwareWindow>().FirstOrDefault(w => w.IsVisible));
        }
        Thread.Sleep(700);
        Check(window != null, "Merge Hardware... opens the window");
        if (window == null) Shot("not-open");
        return window;
    }

    private static void Merge(MergeHardwareWindow window, long expected)
    {
        bool enabled = Get(() => Buttons(window, "Merge").First().IsEnabled);
        Check(enabled, "Merge is enabled");
        if (!enabled)
        {
            Click(Get(() => (FrameworkElement)Buttons(window, "Cancel").First()));
            return;
        }
        Click(Get(() => (FrameworkElement)Buttons(window, "Merge").First()));
        for (int i = 0; i < 100 && (Rows() != expected || ListCount() != expected); i++)
        {
            Thread.Sleep(100);
            CloseMessage("Merge finishes");
        }
        Thread.Sleep(500);
        Check(!Get(() => window.IsVisible), "the window closes");
        Check(Rows() == expected, "the records are one device in the database (" + Rows() + " records, expected " + expected + ")");
        Check(ListCount() == expected, "the Hardware list shows the result (" + ListCount() + " shown, expected " + expected + ")");
        Shot("merged");
    }

    private static int ListCount()
    {
        return Get(() =>
        {
            object tab = ((FrameworkElement)host.Content).DataContext;
            return ((System.Collections.ICollection)tab.GetType().GetProperty("Hardwares").GetValue(tab, null)).Count;
        });
    }

    private static long Rows()
    { return Count("SELECT COUNT(*) FROM Hardware"); }

    private static DataGridRow Row(Window window, int index)
    {
        DataGrid grid = Find<DataGrid>(window).First();
        return (DataGridRow)grid.ItemContainerGenerator.ContainerFromIndex(index);
    }

    private static void ClickTick(Window window, int index)
    { Click(Get(() => (FrameworkElement)Find<CheckBox>(Row(window, index)).First())); }

    private static void ClickRow(Window window, int index)
    { Click(Get(() => (FrameworkElement)Find<DataGridCell>(Row(window, index)).First(c => (string)c.Column.Header == "Host Name"))); }

    private static int Visible(Window window)
    { return Get(() => Find<DataGrid>(window).First().Items.Count); }

    private static int Ticked(Window window)
    { return Get(() => Find<CheckBox>(Find<DataGrid>(window).First()).Count(c => c.IsChecked == true)); }

    private static void TypeInFind(Window window, string text)
    {
        Click(Get(() => (FrameworkElement)Find<TextBox>(window).First()));
        Type(text);
        string typed = Get(() => Find<TextBox>(window).First().Text);
        Check(string.Equals(typed, text, StringComparison.OrdinalIgnoreCase), "Find takes the typed text (\"" + typed + "\")");
    }

    private static void Type(string text)
    {
        foreach (char c in text) Press((byte)char.ToUpperInvariant(c));
        Thread.Sleep(400);
    }

    private static void Press(byte key)
    {
        keybd_event(key, 0, 0, UIntPtr.Zero);
        keybd_event(key, 0, 2, UIntPtr.Zero);
        Thread.Sleep(100);
    }

    private static void Click(FrameworkElement element)
    {
        Point point = Get(() => element.PointToScreen(new Point(Math.Min(element.ActualWidth / 2, 60), element.ActualHeight / 2)));
        SetCursorPos((int)point.X, (int)point.Y);
        Thread.Sleep(120);
        mouse_event(2, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(60);
        mouse_event(4, 0, 0, 0, UIntPtr.Zero);
        // Longer than a double-click, and time for the program to react.
        Thread.Sleep(700);
    }

    private static T Get<T>(Func<T> read)
    {
        if (ui.CheckAccess()) return read();
        // An error in the test's own look-up belongs to the test, not to the program's error handler.
        Exception error = null;
        T value = default(T);
        ui.Invoke(DispatcherPriority.Background, new Action(() =>
        {
            try { value = read(); }
            catch (Exception exception) { error = exception; }
        }));
        if (error != null) throw new InvalidOperationException("At " + step + ": " + error.Message, error);
        return value;
    }

    private static IEnumerable<Button> Buttons(DependencyObject root, string content)
    { return Find<Button>(root).Where(b => (b.Content as string) == content); }

    private static List<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        List<T> found = new List<T>();
        if (root == null) return found;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            T match = child as T;
            if (match != null) found.Add(match);
            found.AddRange(Find<T>(child));
        }
        return found;
    }

    private static void Check(bool condition, string message)
    {
        lock (failures)
        {
            step = "after: " + message;
            Console.WriteLine((condition ? "PASS " : "FAIL ") + message);
            if (!condition) failures.Add(message);
        }
    }

    /// <summary>A message box is a failure here: report its text and close it.</summary>
    private static void CloseMessage(string step)
    {
        foreach (KeyValuePair<IntPtr, string> message in Messages())
        {
            Check(false, step + " without a message (" + message.Value + ")");
            Shot("message");
            PostMessage(message.Key, 0x0010, IntPtr.Zero, IntPtr.Zero);
        }
    }

    /// <summary>The message boxes this program shows, with their text.</summary>
    private static List<KeyValuePair<IntPtr, string>> Messages()
    {
        List<KeyValuePair<IntPtr, string>> found = new List<KeyValuePair<IntPtr, string>>();
        EnumWindows((handle, parameter) =>
        {
            uint process;
            GetWindowThreadProcessId(handle, out process);
            StringBuilder name = new StringBuilder(64);
            GetClassName(handle, name, 64);
            if (process != (uint)System.Diagnostics.Process.GetCurrentProcess().Id || name.ToString() != "#32770" || !IsWindowVisible(handle)) return true;
            StringBuilder text = new StringBuilder();
            EnumChildWindows(handle, (child, p) =>
            {
                StringBuilder part = new StringBuilder(2000);
                GetWindowText(child, part, 2000);
                text.Append(part).Append(" | ");
                return true;
            }, IntPtr.Zero);
            found.Add(new KeyValuePair<IntPtr, string>(handle, text.ToString()));
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static void Shot(string name)
    {
        if (string.IsNullOrEmpty(outDir)) return;
        try
        {
            using (System.Drawing.Bitmap bitmap = new System.Drawing.Bitmap((int)SystemParameters.PrimaryScreenWidth, (int)SystemParameters.PrimaryScreenHeight))
            {
                using (System.Drawing.Graphics graphics = System.Drawing.Graphics.FromImage(bitmap))
                { graphics.CopyFromScreen(0, 0, 0, 0, bitmap.Size); }
                bitmap.Save(Path.Combine(outDir, (++shot).ToString("00") + "-" + name + ".png"), ImageFormat.Png);
            }
        }
        catch (Exception exception) { Console.WriteLine("Screenshot: " + exception.Message); }
    }

    private delegate bool EnumProc(IntPtr handle, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extra);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumProc callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr handle, StringBuilder name, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr handle, StringBuilder text, int size);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr handle, uint message, IntPtr w, IntPtr l);
}
