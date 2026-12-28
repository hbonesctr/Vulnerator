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
    /// Interaction logic for PortsProtocolsServces.xaml
    /// </summary>
    public partial class PortsProtocolsServces : UserControl
    {
        public PortsProtocolsServces()
        {
            InitializeComponent();
            SetUpFilter();
            SetUpBulkProcess();
        }

        private void SetUpFilter()
        {
            filterPanel.AddText<Entity.PortProtocolService>("Port or Range", (p, text) => PortMatches(p.Port, text), "A port (443) or a range (8000-8999)");
            filterPanel.AddText<Entity.PortProtocolService>("Service Name or Acronym", (p, text) =>
                ListFilterPanel.Contains(text, p.DiscoveredServiceName, p.DisplayedServiceName, p.ServiceAcronym));
            filterPanel.AddText<Entity.PortProtocolService>("Seen on Host", (p, text) =>
                p.HardwarePortsProtocolsServices.Any(h => ListFilterPanel.Contains(text, h.Hardware?.DisplayedHostName, h.Hardware?.DiscoveredHostName)));
            filterPanel.AddChoice<Entity.PortProtocolService>("Protocol", p => p.Protocol);
            filterPanel.AddChoice<Entity.PortProtocolService>("Has Acronym", p => string.IsNullOrWhiteSpace(p.ServiceAcronym) ? "No" : "Yes");
            filterPanel.Attach(ppsGrid);
        }

        private void SetUpBulkProcess()
        {
            bulkPanel.AddText("ServiceName", "Service Name", 500);
            bulkPanel.AddText("Acronym", "Service Acronym", 100);
            bulkPanel.Attach(ppsGrid, filterPanel, "port(s) / protocol(s) / service(s)", row => ViewModels.PortsProtocolsServices.Label((Entity.PortProtocolService)row), (rows, values) =>
                (DataContext as ViewModels.PortsProtocolsServices)?.BulkUpdate(rows.Cast<Entity.PortProtocolService>().ToList(), values));
        }

        /// <summary>True for the port itself or a range it is in; text that is neither matches nothing.</summary>
        public static bool PortMatches(long port, string text)
        {
            string[] ends = text.Split('-');
            if (ends.Length > 2 || !long.TryParse(ends[0].Trim(), out long first)) return false;
            // While the second number of a range is still being typed ("8000-"), only the first counts.
            long last = ends.Length == 2 && long.TryParse(ends[1].Trim(), out long end) ? end : first;
            return port >= first && port <= last;
        }
    }
}
