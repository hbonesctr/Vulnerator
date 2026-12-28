// Fills in the RMF page with the mouse and keyboard, saves it, and opens it again. Part of MergeHardwareDriver.cs (Test-MergeHardware.ps1).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Vulnerator.Model.Rmf;
using Vulnerator.View.ViewHelper;
using Vulnerator.ViewModel;

public static partial class MergeHardwareDriver
{
    /// <summary>Collects the bindings that point at nothing.</summary>
    private sealed class BindingErrors : TraceListener
    {
        public readonly List<string> Found = new List<string>();
        public override void Write(string message) { }
        public override void WriteLine(string message)
        { lock (Found) { if (message != null && message.Contains("path error")) Found.Add(message); } }
    }

    /// <summary>The RMF page: every step opens, what is filled in is saved, comes back, and stays with its accreditation.</summary>
    private static void RmfPage()
    {
        Thread.Sleep(2000);
        Sql("INSERT INTO Groups (GroupName, GroupTier, IsAccreditation) VALUES ('AAA system', 1, 'True'), ('BBB system', 1, 'True')");
        Sql("INSERT INTO HardwareGroups (Hardware_ID, Group_ID) SELECT (SELECT MAX(Hardware_ID) FROM Hardware), Group_ID FROM Groups WHERE GroupName = 'AAA system'");
        long id = Count("SELECT Group_ID FROM Groups WHERE GroupName = 'AAA system'");
        BindingErrors errors = new BindingErrors();
        Get<object>(() =>
        {
            PresentationTraceSources.Refresh();
            PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;
            PresentationTraceSources.DataBindingSource.Listeners.Add(errors);
            return null;
        });
        Show(() => new Vulnerator.View.UI.RmfView(), null);
        Shot("rmf-empty");
        PickAccreditation(1);
        Check(Get(() => Bound<TextBox>("Package.GroupName").Text) == "AAA system", "picking an accreditation with the mouse opens its package");

        // System overview.
        TypeIn("Package.GroupAcronym", "AAA");
        TypeIn("Package.AccreditationVersion", "7");
        Get<object>(() => { Bound<ComboBox>("Package.SystemType").SelectedIndex = 1; return null; });
        string systemType = Get(() => Rmf().Package.SystemType);
        Check(!string.IsNullOrEmpty(systemType), "picking a System Type reaches the package (" + systemType + ")");
        AddRow("Locations", "locationsGrid");
        Check(Get(() => Rmf().Package.Locations.Count) == 1, "Add puts a row in the list of locations");
        TypeInRow("locationsGrid", "SITE");
        Check(string.Equals(Get(() => Rmf().Package.Locations[0].LocationName), "SITE", StringComparison.OrdinalIgnoreCase), "typing in the new row reaches the location");
        Shot("rmf-overview");

        // Categorize: a contact, the team, the NSS determination, an information type and its impact.
        Step("Categorize");
        TypeIn("NewContactFirstName", "PAT");
        TypeIn("NewContactLastName", "EXAMPLE");
        Get<object>(() => { Bound<TextBox>("NewContactEmail").Text = "pat@example.test"; return null; });
        ClickInView(() => Buttons(host, "Add Contact").First());
        Get<object>(() => { ComboBox pm = Bound<ComboBox>("Package.Team[0].Contact"); pm.SelectedItem = pm.Items.OfType<RmfContact>().First(c => c.ContactEmail == "pat@example.test"); return null; });
        Check(Get(() => OnPage<TextBlock>("nssDetermination").Text).Contains("Not a National Security System"), "the page starts as not an NSS");
        ClickInView(() => Bound<CheckBox>("Package.InvolvesWeaponsSystem"));
        Check(Get(() => OnPage<TextBlock>("nssDetermination").Text).EndsWith(": National Security System", StringComparison.Ordinal), "ticking a criterion makes it an NSS");
        AddRow("InformationTypes", "informationTypesGrid");
        TypeInRow("informationTypesGrid", "C351");
        TypeInRow("informationTypesGrid", "DEVELOPMENT", 1);
        DataGrid types = Get(() => OnPage<DataGrid>("informationTypesGrid"));
        Check(!Get(() => Rmf().Package.PicksOverallByHand), "with an information type, the overall category is calculated");
        List<ComboBox> levels = Get(() => Find<ComboBox>(types).Where(c => c.IsVisible).ToList());
        Check(levels.Count >= 9, "the impact levels of the information type are shown (" + levels.Count + ")");
        if (levels.Count >= 3)
        {
            string[] picks = { "High", "Moderate", "Low" };
            for (int i = 0; i < 3; i++) { int level = i; Get<object>(() => { levels[level].SelectedItem = picks[level]; return null; }); }
        }
        Thread.Sleep(300);
        string overall = Get(() => string.Join("/", new[] { "Confidentiality", "Integrity", "Availability" }.Select(n => Bound<ComboBox>("Package.Overall" + n).SelectedItem)));
        Check(overall == "High/Moderate/Low", "the overall category follows the information type (" + overall + ")");
        Shot("rmf-categorize");

        // Select: the baseline, one control with the mouse, and Bulk Process.
        Step("Select");
        Click(Get(() => (FrameworkElement)Buttons(host, "Add Baseline Controls").First()));
        long baseline = Get(() => Rmf().Package.Controls.Count(c => c.IsSelected));
        Check(baseline > 100, "Add Baseline Controls fills the control set (" + baseline + " controls)");
        Shot("rmf-select");
        OpenRmfPanel("controlsFilterExpander");
        OpenRmfPanel("controlsBulkExpander");
        Pick(FilterPanel(), "In Control Set", "No");
        DataGrid controls = Get(() => OnPage<DataGrid>("controlsGrid"));
        ControlRow single = Get(() => (ControlRow)controls.Items[0]);
        ClickInView(() => Find<CheckBox>(controls.ItemContainerGenerator.ContainerFromIndex(0)).Skip(1).First());
        Check(Get(() => single.IsSelected && !single.IsChecked), "the In Control Set check box adds one control (" + single.Name + ")");
        Pick(FilterPanel(), "In Control Set", "Yes");
        Pick(FilterPanel(), "Control Family", "AC");
        Click(Get(() => (FrameworkElement)Buttons(BulkPanel(), "Tick All Shown").First()));
        long family = Get(() => controls.Items.Count);
        Pick(BulkPanel(), "Implementation Status", "Implemented");
        Shot("rmf-bulk");
        Click(Get(() => (FrameworkElement)Buttons(BulkPanel(), "Apply to Ticked").First()));
        string question = Answer(6);
        Thread.Sleep(1000);
        Check(question != null && question.Contains("Change " + family + " control(s)") && question.Contains("Nothing is stored until you choose Save."), "Bulk Process asks first (" + question + ")");
        Check(Get(() => Rmf().Package.Controls.Count(c => c.ImplementationStatus == "Implemented")) == family, "Bulk Process changes the ticked controls");

        Step("Implement");
        DataGrid tests = Get(() => OnPage<DataGrid>("assetTestsGrid"));
        Check(Get(() => tests.Items.Count) > 0, "the system's assets are listed for testing (" + Get(() => tests.Items.Count) + ")");
        ClickInView(() => Find<CheckBox>(tests.ItemContainerGenerator.ContainerFromIndex(0)).Skip(1).First());
        Check(Get(() => ((AssetTestRow)tests.Items[0]).IsCompleted), "the Completed check box reaches the row");
        Shot("rmf-implement");
        Step("Assess");
        TypeIn("Package.Scope", "ALL");
        Shot("rmf-assess");
        Step("Authorize");
        string summary = Get(() => OnPage<TextBlock>("packageSummary").Text);
        Check(summary.Contains("High / Moderate / Low") && summary.Contains("Controls in the control set: " + (baseline + 1)), "Authorize sums the package up (" + summary.Replace(Environment.NewLine, "; ") + ")");
        Shot("rmf-authorize");
        Step("Monitor");
        Check(Get(() => OnPage<DataGrid>("monitorGrid").Items.Count) == baseline + 1, "Monitor lists the controls in the control set (" + Get(() => OnPage<DataGrid>("monitorGrid").Items.Count) + ")");
        Shot("rmf-monitor");

        // Save, and what the database holds.
        Check(Count("SELECT COUNT(*) FROM GroupsNIST_Controls") == 0, "nothing is stored before Save");
        Click(Get(() => (FrameworkElement)Buttons(host, "Save").First()));
        for (int i = 0; i < 100 && !Get(() => OnPage<TextBlock>("rmfStatus").Text ?? string.Empty).StartsWith("Saved", StringComparison.Ordinal); i++) Thread.Sleep(100);
        CloseMessage("Saving the RMF page");
        Check(Get(() => OnPage<TextBlock>("rmfStatus").Text ?? string.Empty).StartsWith("Saved", StringComparison.Ordinal), "Save says so (" + Get(() => OnPage<TextBlock>("rmfStatus").Text) + ")");
        Check(Count("SELECT COUNT(*) FROM GroupsNIST_Controls WHERE Group_ID = " + id + " AND IsSelected = 'True'") == baseline + 1, "the control set is stored");
        Check(Count("SELECT COUNT(*) FROM GroupsContactsTitles L JOIN Contacts C ON C.Contact_ID = L.Contact_ID JOIN Titles T ON T.Title_ID = L.Title_ID WHERE L.Group_ID = " + id +
            " AND C.ContactEmail = 'pat@example.test' AND T.TitleName = 'Program Manager'") == 1, "the program manager is stored");

        // Unsaved changes: Cancel stays, No leaves; the other accreditation starts empty.
        Step(null);
        TypeIn("Package.DVS_Site", "X");
        PickAccreditation(1);
        question = Answer(2);
        Check(question != null && question.Contains("Save the changes to 'AAA system'?"), "leaving with unsaved changes asks first (" + question + ")");
        Check(Get(() => Bound<TextBox>("Package.GroupName").Text + "|" + OnPage<ComboBox>("accreditationComboBox").SelectedItem) == "AAA system|AAA system", "Cancel stays with the accreditation");
        PickAccreditation(1);
        Answer(7);
        Thread.Sleep(1500);
        Check(Get(() => Bound<TextBox>("Package.GroupName").Text) == "BBB system" && Get(() => Rmf().Package.Controls.Count(c => c.IsSelected)) == 0 &&
            string.IsNullOrEmpty(Get(() => Rmf().Package.SystemType)) && Get(() => Rmf().Package.Team.All(t => t.Contact == null || t.Contact.Id == 0)), "the other accreditation has its own, empty package");
        PickAccreditation(-1);
        Thread.Sleep(1500);
        CloseMessage("Going back without changes");
        Check(Get(() => Bound<TextBox>("Package.DVS_Site").Text) == "" && Get(() => Bound<TextBox>("Package.GroupAcronym").Text).ToUpperInvariant() == "AAA", "back at the first one, the saved fields are there and the dropped change is not");
        Check(Get(() => Bound<ComboBox>("Package.SystemType").Text) == systemType, "the System Type is shown again");

        // A new page, as after a restart.
        Show(() => new Vulnerator.View.UI.RmfView(), null);
        if (Get(() => OnPage<ComboBox>("accreditationComboBox").SelectedItem) == null) PickAccreditation(1);
        Step("Categorize");
        Check((Get(() => Convert.ToString(Bound<ComboBox>("Package.Team[0].Contact").SelectedItem)) ?? "").ToUpperInvariant().Contains("EXAMPLE"), "the program manager is shown again");
        Check(Get(() => OnPage<TextBlock>("nssDetermination").Text).EndsWith(": National Security System", StringComparison.Ordinal) &&
            Get(() => Convert.ToString(Bound<ComboBox>("Package.OverallConfidentiality").SelectedItem)) == "High", "the determination and the category are shown again");

        // Remove a row, save, and check that the page alone did not ask for anything else.
        types = Get(() => OnPage<DataGrid>("informationTypesGrid"));
        ClickInView(() => Cells(types, 0).Skip(1).First());
        ClickInView(() => Find<Button>(host).First(b => b.IsVisible && (b.Content as string) == "Remove Selected" && b.CommandParameter is InformationTypeRow));
        Check(Get(() => types.Items.Count) == 0 && Get(() => Rmf().Package.PicksOverallByHand), "Remove Selected takes the information type out");
        Click(Get(() => (FrameworkElement)Buttons(host, "Save").First()));
        Thread.Sleep(1500);
        CloseMessage("Saving after a removal");
        Check(Count("SELECT COUNT(*) FROM InformationTypes") == 0 && Count("SELECT COUNT(*) FROM SystemCategorizationInformationTypes") == 0, "the removed information type is gone from the database");

        // The Groups tab still edits the group, and keeps its RMF package.
        Show(() => new Vulnerator.View.UI.ConfigurationManagement.Tabs.Groups(), null);
        Get<object>(() =>
        {
            Vulnerator.ViewModel.ConfigurationManagement.Tabs.Groups tab = (Vulnerator.ViewModel.ConfigurationManagement.Tabs.Groups)((FrameworkElement)host.Content).DataContext;
            tab.SelectedGroup = tab.GroupsList.First(g => g.Group_ID == id);
            tab.EditableGroup.GroupAcronym = "EDITED";
            tab.ModifyGroupCommand.Execute(null);
            return null;
        });
        for (int i = 0; i < 50 && Count("SELECT COUNT(*) FROM Groups WHERE GroupAcronym = 'EDITED'") == 0; i++) Thread.Sleep(100);
        CloseMessage("Editing the group");
        Check(Count("SELECT COUNT(*) FROM Groups WHERE Group_ID = " + id + " AND GroupAcronym = 'EDITED' AND StepOneQuestionnaire_ID IS NOT NULL AND ConfidentialityLevel_ID IS NOT NULL AND AccreditationVersion = '7'") == 1,
            "editing the group in the Groups list keeps its RMF package");
        lock (errors.Found) { Check(errors.Found.Count == 0, "every field of the RMF page is bound (" + string.Join("; ", errors.Found.Distinct().Take(5)) + ")"); }
    }

    private static RmfViewModel Rmf()
    { return (RmfViewModel)((FrameworkElement)host.Content).DataContext; }

    private static T OnPage<T>(string name) where T : FrameworkElement
    { return (T)((FrameworkElement)host.Content).FindName(name); }

    /// <summary>The visible control whose value is bound to this path.</summary>
    private static T Bound<T>(string path) where T : FrameworkElement
    {
        DependencyProperty[] values = { TextBox.TextProperty, ComboBox.TextProperty, Selector.SelectedItemProperty, ToggleButton.IsCheckedProperty };
        T found = Find<T>(host).FirstOrDefault(e => values.Select(v => BindingOperations.GetBinding(e, v)).Any(b => b != null && b.Path != null && b.Path.Path == path));
        if (found == null) throw new InvalidOperationException("Nothing on the page is bound to " + path);
        return found;
    }

    /// <summary>Opens the drop-down with the mouse and moves by this many entries with the keyboard.</summary>
    private static void PickAccreditation(int move)
    {
        step = "picking an accreditation";
        Click(Get(() => (FrameworkElement)OnPage<ComboBox>("accreditationComboBox")));
        for (int i = 0; i < Math.Abs(move); i++) Press((byte)(move > 0 ? 0x28 : 0x26));
        Press(0x0D);
        Thread.Sleep(1500);
    }

    private static void Step(string header)
    {
        step = "opening the step " + (header ?? "System Overview");
        TabItem tab = Get(() => OnPage<TabControl>("stepsTabControl").Items.OfType<TabItem>().First(t => header == null ? !(t.Header is string) : (t.Header as string) == header));
        if (header == null) Get<object>(() => { tab.IsSelected = true; return null; });
        else Click(tab);
        Thread.Sleep(1200);
        Check(Get(() => tab.IsSelected), "the step " + (header ?? "System Overview") + " opens");
    }

    private static void OpenRmfPanel(string name)
    { Click(Get(() => (FrameworkElement)Find<ToggleButton>(OnPage<Expander>(name)).First())); }

    private static void ClickInView(Func<FrameworkElement> find)
    {
        FrameworkElement element = Get(() => { FrameworkElement e = find(); e.BringIntoView(); return e; });
        Thread.Sleep(400);
        Click(element);
    }

    private static void TypeIn(string path, string text)
    {
        ClickInView(() => Bound<TextBox>(path));
        Type(text);
        string typed = Get(() => Bound<TextBox>(path).Text);
        Check(string.Equals(typed, text, StringComparison.OrdinalIgnoreCase), "typing in " + path + " (\"" + typed + "\")");
    }

    private static void AddRow(string list, string grid)
    {
        step = "adding to " + list;
        ClickInView(() => Buttons(host, "Add").First(b => (b.CommandParameter as string) == list));
        Get<object>(() => { OnPage<DataGrid>(grid).UpdateLayout(); return null; });
        Thread.Sleep(400);
    }

    private static List<DataGridCell> Cells(DataGrid grid, int row)
    { return Find<DataGridCell>(grid.ItemContainerGenerator.ContainerFromIndex(row)).ToList(); }

    /// <summary>Types in a text column of the first row.</summary>
    private static void TypeInRow(string name, string text, int column = 0)
    {
        DataGrid grid = Get(() => OnPage<DataGrid>(name));
        ClickInView(() => Cells(grid, 0).Where(c => c.Column is DataGridTextColumn && ItemsControl.ItemsControlFromItemContainer(DataGridRow.GetRowContainingElement(c)) == grid).ElementAt(column));
        Press(0x71);
        Type(text);
        Press(0x0D);
        Thread.Sleep(400);
    }
}
