using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Vulnerator.Helper;

namespace Vulnerator.Model.BusinessLogic.Reports
{
    /// <summary>
    /// "OS Breakdown": how many devices run each operating system. Sheet 1 has one row per operating system, sheet 2 one
    /// row per device. Only the group filter applies.
    /// </summary>
    public class OpenXmlOsBreakdownReportCreator
    {
        public const string ReportName = "OS Breakdown";
        public const string NotRecorded = "Not recorded";

        public static readonly string[] SystemHeaders = { "Operating System", "Host Count", "Percent of Hosts", "Hosts", "Groups" };

        public static readonly string[] HostHeaders =
        { "Host Name", "IP Address", "Operating System", "Groups", "Manufacturer", "Model", "Role", "Last Observed" };

        public string CreateOsBreakdownReport(string fileName)
        {
            try
            {
                List<ReportHost> hosts = Load();
                Write(fileName, hosts, Properties.Settings.Default.EmassClassificationMarking);
                LogWriter.LogStatusUpdate($"OS Breakdown: {hosts.Count} host(s) written to '{fileName}'.");
                return "Excel report creation successful";
            }
            catch (Exception exception)
            {
                LogWriter.LogErrorWithDebug($"Unable to create '{fileName}' (OS Breakdown).", exception);
                return "Excel report creation failed - see log for details";
            }
        }

        public static List<ReportHost> Load()
        { return ReportHosts.WithConnection(connection => ReportHosts.Load(connection, ReportName)); }

        public static void Write(string fileName, List<ReportHost> hosts, string marking)
        {
            using (EmassWorkbookWriter workbook = new EmassWorkbookWriter(fileName, marking))
            {
                EmassSheet systems = workbook.AddSheet("OS Breakdown", new double[] { 60, 10, 12, 70, 30 });
                int row = 2;
                foreach (IGrouping<string, ReportHost> system in hosts
                             .GroupBy(SystemOf, StringComparer.OrdinalIgnoreCase)
                             .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
                {
                    systems.Text(row, 1, system.Key);
                    systems.Text(row, 2, system.Count().ToString(CultureInfo.InvariantCulture));
                    systems.Text(row, 3, (100.0 * system.Count() / hosts.Count).ToString("0.0", CultureInfo.InvariantCulture) + "%");
                    systems.Text(row, 4, string.Join(", ", system.Select(h => h.HostName)));
                    systems.Text(row, 5, string.Join(", ", system
                        .SelectMany(h => h.Groups.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries))
                        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(g => g, StringComparer.OrdinalIgnoreCase)));
                    row++;
                }
                ReportHosts.FinishTable(systems, SystemHeaders, row - 1);

                EmassSheet byHost = workbook.AddSheet("By Host", new double[] { 28, 26, 60, 30, 20, 20, 20, 12 });
                row = 2;
                foreach (ReportHost host in hosts)
                {
                    byHost.Text(row, 1, host.HostName);
                    byHost.Text(row, 2, host.IpAddresses);
                    byHost.Text(row, 3, SystemOf(host));
                    byHost.Text(row, 4, host.Groups);
                    byHost.Text(row, 5, host.Manufacturer);
                    byHost.Text(row, 6, host.Model);
                    byHost.Text(row, 7, host.Role);
                    byHost.Date(row, 8, host.LastObserved);
                    row++;
                }
                ReportHosts.FinishTable(byHost, HostHeaders, row - 1);
            }
        }

        private static string SystemOf(ReportHost host)
        { return string.IsNullOrWhiteSpace(host.OperatingSystem) ? NotRecorded : host.OperatingSystem; }
    }
}
