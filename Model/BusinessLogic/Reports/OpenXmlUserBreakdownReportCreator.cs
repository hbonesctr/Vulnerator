using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Vulnerator.Helper;

namespace Vulnerator.Model.BusinessLogic.Reports
{
    /// <summary>
    /// "User Breakdown": the Windows accounts ACAS / Nessus scans listed on each device. Sheet 1 counts them by device,
    /// sheet 2 has one row per account, sheet 3 one row per member of a privileged group. Only the group filter applies.
    /// </summary>
    public class OpenXmlUserBreakdownReportCreator
    {
        public const string ReportName = "User Breakdown";
        public const string NoAccountData = "No account data in the imported scans";

        public static readonly string[] HostHeaders =
        {
            "Host Name", "Groups", "Operating System", "Local Accounts", "Domain Accounts", "Administrators Group Members",
            "Disabled", "Password Never Expires", "Never Changed Password", "Never Logged On", "Last Observed", "Notes"
        };

        public static readonly string[] AccountHeaders =
        {
            "Host Name", "Groups", "Account", "Account Type", "Account ID", "Built-in Account", "Privileged Windows Groups", "Disabled",
            "Disabled Automatically", "Cannot Change Password", "Never Changed Password", "Never Logged On", "Password Never Expires", "Last Observed"
        };

        public static readonly string[] MemberHeaders = { "Host Name", "Groups", "Windows Group", "Member", "Member Type", "Last Observed" };

        public class Entry
        {
            public ReportHost Host { get; set; }

            /// <summary>Null when no imported scan listed the device's accounts.</summary>
            public HostWindowsAccounts Windows { get; set; }
        }

        public string CreateUserBreakdownReport(string fileName)
        {
            try
            {
                List<Entry> entries = Load();
                Write(fileName, entries, Properties.Settings.Default.EmassClassificationMarking);
                LogWriter.LogStatusUpdate($"User Breakdown: {entries.Sum(e => e.Windows?.Accounts.Count ?? 0)} account(s) on {entries.Count} host(s) written to '{fileName}'.");
                return "Excel report creation successful";
            }
            catch (Exception exception)
            {
                LogWriter.LogErrorWithDebug($"Unable to create '{fileName}' (User Breakdown).", exception);
                return "Excel report creation failed - see log for details";
            }
        }

        public static List<Entry> Load()
        {
            return ReportHosts.WithConnection(connection =>
            {
                List<ReportHost> hosts = ReportHosts.Load(connection, ReportName);
                Dictionary<long, List<WindowsAccounts.PluginOutput>> outputs = WindowsAccounts.Load(connection);
                return hosts.Select(host => new Entry
                {
                    Host = host,
                    Windows = outputs.ContainsKey(host.HardwareId) ? WindowsAccounts.Read(host, outputs[host.HardwareId]) : null
                }).ToList();
            });
        }

        public static void Write(string fileName, List<Entry> entries, string marking)
        {
            using (EmassWorkbookWriter workbook = new EmassWorkbookWriter(fileName, marking))
            {
                EmassSheet byHost = workbook.AddSheet("By Host", new double[] { 28, 24, 44, 10, 10, 16, 10, 14, 14, 12, 12, 36 });
                int row = 2;
                foreach (Entry entry in entries)
                {
                    byHost.Text(row, 1, entry.Host.HostName);
                    byHost.Text(row, 2, entry.Host.Groups);
                    byHost.Text(row, 3, entry.Host.OperatingSystem);
                    HostWindowsAccounts windows = entry.Windows;
                    byHost.Text(row, 4, Count(windows, a => a.IsLocal));
                    byHost.Text(row, 5, Count(windows, a => !a.IsLocal));
                    byHost.Text(row, 6, windows?.Members.Count(m => m.WindowsGroup == "Administrators").ToString(CultureInfo.InvariantCulture));
                    byHost.Text(row, 7, Count(windows, a => a.Disabled || a.DisabledAutomatically));
                    byHost.Text(row, 8, Count(windows, a => a.PasswordNeverExpires));
                    byHost.Text(row, 9, Count(windows, a => a.NeverChangedPassword));
                    byHost.Text(row, 10, Count(windows, a => a.NeverLoggedOn));
                    byHost.Date(row, 11, windows?.Observed);
                    byHost.Text(row, 12, windows == null ? NoAccountData : string.Empty);
                    row++;
                }
                ReportHosts.FinishTable(byHost, HostHeaders, row - 1);

                EmassSheet accounts = workbook.AddSheet("Accounts", new double[] { 28, 24, 34, 10, 10, 22, 30, 10, 14, 14, 14, 12, 14, 12 });
                row = 2;
                foreach (Entry entry in entries.Where(e => e.Windows != null))
                {
                    foreach (WindowsAccount account in entry.Windows.Accounts
                                 .OrderBy(a => a.IsLocal ? 0 : 1).ThenBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase))
                    {
                        int c = 1;
                        accounts.Text(row, c++, entry.Host.HostName);
                        accounts.Text(row, c++, entry.Host.Groups);
                        accounts.Text(row, c++, account.DisplayName);
                        accounts.Text(row, c++, account.IsLocal ? "Local" : "Domain");
                        accounts.Text(row, c++, account.Id);
                        accounts.Text(row, c++, account.BuiltIn);
                        accounts.Text(row, c++, string.Join(", ", account.WindowsGroups));
                        accounts.Text(row, c++, Yes(account.Disabled));
                        accounts.Text(row, c++, Yes(account.DisabledAutomatically));
                        accounts.Text(row, c++, Yes(account.CannotChangePassword));
                        accounts.Text(row, c++, Yes(account.NeverChangedPassword));
                        accounts.Text(row, c++, Yes(account.NeverLoggedOn));
                        accounts.Text(row, c++, Yes(account.PasswordNeverExpires));
                        accounts.Date(row, c, entry.Windows.Observed);
                        row++;
                    }
                }
                ReportHosts.FinishTable(accounts, AccountHeaders, row - 1);

                EmassSheet members = workbook.AddSheet("Privileged Groups", new double[] { 28, 24, 24, 44, 18, 12 });
                row = 2;
                foreach (Entry entry in entries.Where(e => e.Windows != null))
                {
                    foreach (WindowsGroupMember member in entry.Windows.Members
                                 .OrderBy(m => m.WindowsGroup, StringComparer.Ordinal).ThenBy(m => m.Member, StringComparer.OrdinalIgnoreCase))
                    {
                        members.Text(row, 1, entry.Host.HostName);
                        members.Text(row, 2, entry.Host.Groups);
                        members.Text(row, 3, member.WindowsGroup);
                        members.Text(row, 4, member.Member);
                        members.Text(row, 5, member.MemberType);
                        members.Date(row, 6, entry.Windows.Observed);
                        row++;
                    }
                }
                ReportHosts.FinishTable(members, MemberHeaders, row - 1);
            }
        }

        private static string Count(HostWindowsAccounts windows, Func<WindowsAccount, bool> matches)
        { return windows == null ? string.Empty : windows.Accounts.Count(matches).ToString(CultureInfo.InvariantCulture); }

        // Blank, not "No": the scan only names accounts that have the setting, and may not have checked every account.
        private static string Yes(bool value)
        { return value ? "Yes" : string.Empty; }
    }
}
