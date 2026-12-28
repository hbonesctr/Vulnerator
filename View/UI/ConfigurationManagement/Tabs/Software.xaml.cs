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
    /// Interaction logic for Software.xaml
    /// </summary>
    public partial class Software : UserControl
    {
        public Software()
        {
            InitializeComponent();
            SetUpFilter();
            SetUpBulkProcess();
        }

        private void SetUpFilter()
        {
            filterPanel.AddText<Entity.Software>("Name, Acronym, Version or Description", (s, text) =>
                ListFilterPanel.Contains(text, s.DisplayedSoftwareName, s.DiscoveredSoftwareName, s.SoftwareAcronym, s.SoftwareVersion, s.SoftwareDescription));
            filterPanel.AddText<Entity.Software>("Installed on Host", (s, text) =>
                s.SoftwareHardwares.Any(h => ListFilterPanel.Contains(text, h.Hardware?.DisplayedHostName, h.Hardware?.DiscoveredHostName)));
            filterPanel.AddChoice<Entity.Software>("OS / Firmware", s => ListFilterPanel.YesNo(s.IsOS_OrFirmware));
            filterPanel.AddChoice<Entity.Software>("Custom Code", s => ListFilterPanel.YesNo(s.HasCustomCode));
            filterPanel.AddChoice<Entity.Software>("IA / IA Enabled", s => ListFilterPanel.YesNo(s.IA_OrIA_Enabled));
            filterPanel.AddChoice<Entity.Software>("Report in Accreditation", s => ListFilterPanel.YesNo(s.ReportInAccreditationGlobal));
            filterPanel.AddChoice<Entity.Software>("Approved for Baseline", s => ListFilterPanel.YesNo(s.ApprovedForBaselineGlobal));
            filterPanel.AddChoice<Entity.Software>("DADMS Disposition", s => s.DADMS_Disposition);
            filterPanel.Attach(softwareGrid);
        }

        private void SetUpBulkProcess()
        {
            bulkPanel.AddYesNo("IsOsOrFirmware", "Is OS / Firmware");
            bulkPanel.AddYesNo("HasCustomCode", "Has Custom Code");
            bulkPanel.AddYesNo("IsIa", "Is IA / IA Enabled");
            bulkPanel.AddYesNo("FamAccepted", "Is FAM Accepted");
            bulkPanel.AddYesNo("ExternallyAuthorized", "Is Externally Authorized");
            bulkPanel.AddYesNo("ReportInAccreditation", "Report in Accreditation");
            bulkPanel.AddYesNo("ApprovedForBaseline", "Approved for Baseline");
            bulkPanel.AddText("BaselineApprover", "Baseline Approver", 50);
            bulkPanel.AddText("DadmsDisposition", "DADMS Disposition", 25);
            bulkPanel.AddText("Function", "Software Function", 500);
            bulkPanel.AddChoice("AddHardware", "Add to Hardware", HardwareOptions);
            bulkPanel.AddChoice("RemoveHardware", "Remove from Hardware", HardwareOptions);
            bulkPanel.Attach(softwareGrid, filterPanel, "software item(s)", row => ((Entity.Software)row).DisplayedSoftwareName, (rows, values) =>
                (DataContext as ViewModels.Software)?.BulkUpdate(rows.Cast<Entity.Software>().ToList(), values));
        }

        private IEnumerable<BulkProcessPanel.Option> HardwareOptions()
        { return (DataContext as ViewModels.Software)?.Hardwares?.Select(h => new BulkProcessPanel.Option(h.DisplayedHostName, h.Hardware_ID)); }
    }
}
