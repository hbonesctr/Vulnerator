using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vulnerator.Model.Rmf;
using Vulnerator.View.ViewHelper;
using Vulnerator.ViewModel;

namespace Vulnerator.View.UI
{
    /// <summary>
    /// Interaction logic for RmfView.xaml
    /// </summary>
    public partial class RmfView : UserControl
    {
        private Window _window;

        public RmfView()
        {
            InitializeComponent();
            SetUpControls();
            SetUpAssetTests();
            Loaded += (sender, e) =>
            {
                (DataContext as RmfViewModel)?.Refresh();
                Window window = Window.GetWindow(this);
                if (window == null || window == _window) return;
                _window = window;
                window.Closing += (closingSender, closing) =>
                {
                    // Finishes a field that is still being edited.
                    Keyboard.ClearFocus();
                    if (!closing.Cancel && DataContext is RmfViewModel viewModel && !viewModel.ConfirmLeave()) closing.Cancel = true;
                };
            };
        }

        private void SetUpControls()
        {
            controlsFilterPanel.AddText<ControlRow>("Control, Title or Text", (c, text) => ListFilterPanel.Contains(text, c.Name, c.ControlTitle, c.ControlText));
            controlsFilterPanel.AddChoice<ControlRow>("Control Family", c => c.ControlFamily);
            controlsFilterPanel.AddChoice<ControlRow>("In Control Set", c => YesNo(c.IsSelected));
            controlsFilterPanel.AddChoice<ControlRow>("Implementation Status", c => c.ImplementationStatus);
            controlsFilterPanel.AddChoice<ControlRow>("Inherited", c => YesNo(c.IsInherited));
            controlsFilterPanel.Attach(controlsGrid);

            controlsBulkPanel.AddYesNo("IsSelected", "In Control Set");
            controlsBulkPanel.AddYesNo("Inheritable", "Inheritable");
            controlsBulkPanel.AddYesNo("IsInherited", "Inherited");
            controlsBulkPanel.AddChoice("InheritedFrom", "Inherited From", () => Options((DataContext as RmfViewModel)?.OtherSystems));
            controlsBulkPanel.AddChoice("ImplementationStatus", "Implementation Status", () => Options(RmfChoices.ImplementationStatuses));
            controlsBulkPanel.AddDate("ImplementationDate", "Implementation Date");
            controlsBulkPanel.AddText("ImplementationNotes", "Implementation Notes", 2000);
            controlsBulkPanel.Attach(controlsGrid, controlsFilterPanel, "control(s)", row => ((ControlRow)row).Name, (rows, values) =>
                (DataContext as RmfViewModel)?.ChangeControls(rows.Cast<ControlRow>().ToList(), values), null, "Nothing is stored until you choose Save.");
        }

        private void SetUpAssetTests()
        {
            assetTestsFilterPanel.AddText<AssetTestRow>("Asset Name", (t, text) => ListFilterPanel.Contains(text, t.AssetName));
            assetTestsFilterPanel.AddChoice<AssetTestRow>("Applicable Testing", t => t.Testing);
            assetTestsFilterPanel.AddChoice<AssetTestRow>("Completed", t => YesNo(t.IsCompleted));
            assetTestsFilterPanel.Attach(assetTestsGrid);

            assetTestsBulkPanel.AddYesNo("IsCompleted", "Completed");
            assetTestsBulkPanel.AddDate("CompletionDate", "Completion Date");
            assetTestsBulkPanel.Attach(assetTestsGrid, assetTestsFilterPanel, "row(s)", row => ((AssetTestRow)row).AssetName + ": " + ((AssetTestRow)row).Testing, (rows, values) =>
                (DataContext as RmfViewModel)?.ChangeAssetTests(rows.Cast<AssetTestRow>().ToList(), values), null, "Nothing is stored until you choose Save.");
        }

        private static string YesNo(bool value)
        { return value ? "Yes" : "No"; }

        private static IEnumerable<BulkProcessPanel.Option> Options(IEnumerable<string> values)
        { return values?.Where(v => v.Length > 0).Select(v => new BulkProcessPanel.Option(v, v)); }

        private void StepsTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.OriginalSource == stepsTabControl) (DataContext as RmfViewModel)?.RefreshSummary();
        }

        /// <summary>Over a list that cannot scroll further, the wheel scrolls the page.</summary>
        private void Page_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            ScrollViewer page = (ScrollViewer)sender;
            for (DependencyObject element = e.OriginalSource as Visual; element != null && element != page; element = VisualTreeHelper.GetParent(element))
            {
                if (element is ScrollViewer inner && (e.Delta < 0 ? inner.VerticalOffset < inner.ScrollableHeight : inner.VerticalOffset > 0)) return;
                // An open drop-down keeps the wheel.
                if (element is ComboBoxItem) return;
            }
            page.ScrollToVerticalOffset(page.VerticalOffset - e.Delta);
            e.Handled = true;
        }
    }
}
