using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Vulnerator.View.ViewHelper;
using Entity = Vulnerator.Model.Entity;
using ViewModels = Vulnerator.ViewModel.ConfigurationManagement.Tabs;

namespace Vulnerator.View.UI.ConfigurationManagement.Tabs
{
    /// <summary>
    /// Interaction logic for Groups.xaml
    /// </summary>
    public partial class Groups : UserControl
    {
        public Groups()
        {
            InitializeComponent();
            SetUpFilter();
            SetUpBulkProcess();
        }

        private void SetUpFilter()
        {
            filterPanel.AddText<Entity.Group>("Name, Acronym or eMASS ID", (g, text) =>
                ListFilterPanel.Contains(text, g.GroupName, g.GroupAcronym, g.Accreditation_eMASS_ID));
            filterPanel.AddText<Entity.Group>("Contains Host", (g, text) =>
                g.Hardwares.Any(h => ListFilterPanel.Contains(text, h.DisplayedHostName, h.DiscoveredHostName)));
            filterPanel.AddChoice<Entity.Group>("Tier", g => g.GroupTier.ToString());
            filterPanel.AddChoice<Entity.Group>("Is Accreditation", g => ListFilterPanel.YesNo(g.IsAccreditation));
            filterPanel.AddChoice<Entity.Group>("Is Platform", g => ListFilterPanel.YesNo(g.IsPlatform));
            filterPanel.AddChoice<Entity.Group>("Has Hardware", g => g.Hardwares.Count > 0 ? "Yes" : "No");
            filterPanel.Attach(groupsGrid);
        }

        private void SetUpBulkProcess()
        {
            bulkPanel.AddNumber("Tier", "Group Tier (Digits Only)");
            bulkPanel.AddYesNo("IsAccreditation", "Is Accreditation");
            bulkPanel.AddYesNo("IsPlatform", "Is Platform");
            bulkPanel.AddChoice("AddHardware", "Add Hardware", HardwareOptions);
            bulkPanel.AddChoice("RemoveHardware", "Remove Hardware", HardwareOptions);
            bulkPanel.Attach(groupsGrid, filterPanel, "group(s)", row => ((Entity.Group)row).GroupName, (rows, values) =>
                (DataContext as ViewModels.Groups)?.BulkUpdate(rows.Cast<Entity.Group>().ToList(), values));
        }

        private IEnumerable<BulkProcessPanel.Option> HardwareOptions()
        { return (DataContext as ViewModels.Groups)?.Hardwares?.Select(h => new BulkProcessPanel.Option(h.DisplayedHostName, h.Hardware_ID)); }
    }
}
