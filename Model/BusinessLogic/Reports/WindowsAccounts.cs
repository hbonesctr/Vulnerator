using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Vulnerator.Model.DataAccess;

namespace Vulnerator.Model.BusinessLogic.Reports
{
    /// <summary>A Windows account a scan listed on one device. A setting is true only when its plugin named the account.</summary>
    public class WindowsAccount
    {
        public string Domain { get; set; } = string.Empty;
        public string Name { get; set; }
        public bool IsLocal { get; set; }
        public string Id { get; set; } = string.Empty;
        public string BuiltIn { get; set; } = string.Empty;
        public bool Disabled { get; set; }
        public bool DisabledAutomatically { get; set; }
        public bool CannotChangePassword { get; set; }
        public bool NeverChangedPassword { get; set; }
        public bool NeverLoggedOn { get; set; }
        public bool PasswordNeverExpires { get; set; }
        public List<string> WindowsGroups { get; } = new List<string>();

        public string DisplayName => Domain.Length > 0 && !IsLocal ? Domain + "\\" + Name : Name;
    }

    /// <summary>A member of a privileged Windows group on one device.</summary>
    public class WindowsGroupMember
    {
        public string WindowsGroup { get; set; }
        public string Member { get; set; }
        public string MemberType { get; set; }
    }

    /// <summary>What the newest scan with account plugins showed for one device.</summary>
    public class HostWindowsAccounts
    {
        public DateTime? Observed { get; set; }
        public List<WindowsAccount> Accounts { get; } = new List<WindowsAccount>();
        public List<WindowsGroupMember> Members { get; } = new List<WindowsGroupMember>();
    }

    /// <summary>
    /// Windows accounts and privileged group members, read from the output of the Nessus "Windows : User management"
    /// plugins that ACAS / Nessus imports already store with their findings.
    /// </summary>
    public static class WindowsAccounts
    {
        public sealed class PluginOutput
        {
            public string PluginId { get; set; }
            public string Output { get; set; }
            public DateTime? Observed { get; set; }
        }

        // Keep the plugin IDs here and in Query the same.
        private static readonly Dictionary<string, string> GroupPlugins = new Dictionary<string, string>
        {
            { "10901", "Account Operators" }, { "10902", "Administrators" }, { "10903", "Server Operators" },
            { "10904", "Backup Operators" }, { "10905", "Print Operators" }, { "10906", "Replicator" },
            { "10908", "Domain Administrators" }
        };

        private const string Query = @"
SELECT UF.Hardware_ID, V.UniqueVulnerabilityIdentifier, UF.ToolGeneratedOutput, UF.LastObserved
FROM UniqueFindings UF
         JOIN Vulnerabilities V ON UF.Vulnerability_ID = V.Vulnerability_ID
         JOIN FindingTypes FT ON UF.FindingType_ID = FT.FindingType_ID
WHERE FT.FindingType = 'ACAS'
  AND UF.Hardware_ID IS NOT NULL
  AND UF.ToolGeneratedOutput IS NOT NULL
  AND V.UniqueVulnerabilityIdentifier IN (
      '10399', '10860', '56211',
      '10895', '10896', '10897', '10898', '10899', '10900',
      '10911', '10912', '10913', '10914', '10915', '10916',
      '10901', '10902', '10903', '10904', '10905', '10906', '10908')
ORDER BY UF.Hardware_ID, V.UniqueVulnerabilityIdentifier";

        // "  - name", "  - name (id 500, Administrator account)", "  - DOMAIN\name (User)"
        private static readonly Regex Entry = new Regex(@"^\s*-\s+(?<entry>\S.*?)\s*$");
        private static readonly Regex AccountId = new Regex(@"^(?<name>.+?)\s+\(id\s+(?<id>\d+)(?:,\s*(?<label>[^)]*))?\)$", RegexOptions.IgnoreCase);
        private static readonly Regex GroupMember = new Regex(@"^(?:(?<domain>[^\\]+)\\)?(?<name>.+?)(?:\s+\((?<type>[A-Za-z ]+)\))?$");

        /// <summary>Plugin output by Hardware_ID. Uses the open connection.</summary>
        public static Dictionary<long, List<PluginOutput>> Load(SQLiteConnection connection)
        {
            Dictionary<long, List<PluginOutput>> outputs = new Dictionary<long, List<PluginOutput>>();
            using (SQLiteCommand command = connection.CreateCommand())
            {
                command.CommandText = Query;
                using (SQLiteDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        long hardwareId = Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture);
                        List<PluginOutput> list;
                        if (!outputs.TryGetValue(hardwareId, out list))
                        {
                            list = new List<PluginOutput>();
                            outputs.Add(hardwareId, list);
                        }
                        list.Add(new PluginOutput
                        {
                            PluginId = ReportHosts.Text(reader, 1),
                            Output = ReportHosts.Text(reader, 2),
                            Observed = HardwareScanDates.ToDate(reader.IsDBNull(3) ? null : reader.GetValue(3))
                        });
                    }
                }
            }
            return outputs;
        }

        /// <summary>
        /// Reads one device's plugin output. Only the newest scan day with account plugins counts: a plugin that no longer
        /// reports (for example, no account is disabled any more) leaves its older finding behind.
        /// </summary>
        public static HostWindowsAccounts Read(ReportHost host, IEnumerable<PluginOutput> outputs)
        {
            HostWindowsAccounts result = new HostWindowsAccounts();
            List<PluginOutput> all = outputs.ToList();
            result.Observed = all.Max(o => o.Observed);
            List<PluginOutput> newest = all.Where(o => !result.Observed.HasValue || (o.Observed.HasValue && o.Observed.Value.Date == result.Observed.Value.Date)).ToList();

            // The account lists first, then the settings, then the groups: members are matched to accounts already read.
            foreach (PluginOutput output in newest.Where(o => !GroupPlugins.ContainsKey(o.PluginId)).OrderBy(o => IsAccountList(o.PluginId) ? 0 : 1))
            {
                bool isLocal = IsLocalPlugin(output.PluginId);
                foreach (string entry in Entries(output.Output))
                {
                    Match match = IsAccountList(output.PluginId) ? AccountId.Match(entry) : Match.Empty;
                    WindowsAccount account = FindOrAdd(result, isLocal, string.Empty, match.Success ? match.Groups["name"].Value : entry);
                    if (match.Success)
                    {
                        account.Id = match.Groups["id"].Value;
                        account.BuiltIn = match.Groups["label"].Value.Trim();
                    }
                    ApplySetting(account, output.PluginId);
                }
            }
            foreach (PluginOutput output in newest.Where(o => GroupPlugins.ContainsKey(o.PluginId)))
            {
                string windowsGroup = GroupPlugins[output.PluginId];
                foreach (string entry in Entries(output.Output))
                {
                    Match match = GroupMember.Match(entry);
                    if (!match.Success) continue;
                    string domain = match.Groups["domain"].Value.Trim();
                    string type = match.Groups["type"].Value.Trim();
                    string member = domain.Length > 0 ? domain + "\\" + match.Groups["name"].Value : match.Groups["name"].Value;
                    if (result.Members.Any(m => m.WindowsGroup == windowsGroup && m.Member.Equals(member, StringComparison.OrdinalIgnoreCase))) continue;
                    result.Members.Add(new WindowsGroupMember { WindowsGroup = windowsGroup, Member = member, MemberType = type });
                    if (!type.Equals("User", StringComparison.OrdinalIgnoreCase)) continue;
                    bool isLocal = domain.Length == 0 || IsHostName(host, domain);
                    WindowsAccount account = FindOrAdd(result, isLocal, domain, match.Groups["name"].Value);
                    if (!account.WindowsGroups.Contains(windowsGroup))
                    { account.WindowsGroups.Add(windowsGroup); }
                }
            }
            return result;
        }

        private static bool IsAccountList(string pluginId)
        { return pluginId == "10399" || pluginId == "10860" || pluginId == "56211"; }

        private static bool IsLocalPlugin(string pluginId)
        { return pluginId == "10860" || pluginId == "56211" || pluginId.StartsWith("1091", StringComparison.Ordinal); }

        private static void ApplySetting(WindowsAccount account, string pluginId)
        {
            switch (pluginId)
            {
                case "10895": case "10911": account.DisabledAutomatically = true; break;
                case "10896": case "10912": account.CannotChangePassword = true; break;
                case "10897": case "10913": account.Disabled = true; break;
                case "10898": case "10914": account.NeverChangedPassword = true; break;
                case "10899": case "10915": account.NeverLoggedOn = true; break;
                case "10900": case "10916": account.PasswordNeverExpires = true; break;
            }
        }

        private static IEnumerable<string> Entries(string output)
        {
            return output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => Entry.Match(line)).Where(m => m.Success).Select(m => m.Groups["entry"].Value);
        }

        private static WindowsAccount FindOrAdd(HostWindowsAccounts result, bool isLocal, string domain, string name)
        {
            // The domain account plugins give no domain: the first group member with that name supplies it.
            WindowsAccount account = result.Accounts.FirstOrDefault(a => a.IsLocal == isLocal && a.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                (isLocal || a.Domain.Length == 0 || domain.Length == 0 || a.Domain.Equals(domain, StringComparison.OrdinalIgnoreCase)));
            if (account == null)
            {
                account = new WindowsAccount { Name = name, IsLocal = isLocal };
                result.Accounts.Add(account);
            }
            if (account.Domain.Length == 0)
            { account.Domain = domain; }
            return account;
        }

        /// <summary>True when the name in front of the backslash is the device itself (NetBIOS names stop at 15 characters).</summary>
        private static bool IsHostName(ReportHost host, string domain)
        {
            return new[] { host.NetBios, host.DiscoveredHostName, host.HostName }
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .SelectMany(n => n.Split('\\'))
                .Select(n => n.Trim().Split('.')[0])
                .Any(n => n.Length > 0 && (n.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
                                           (n.Length > 15 && n.Substring(0, 15).Equals(domain, StringComparison.OrdinalIgnoreCase))));
        }
    }
}
