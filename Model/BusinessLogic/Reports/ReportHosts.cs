using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using Vulnerator.Model.DataAccess;

namespace Vulnerator.Model.BusinessLogic.Reports
{
    /// <summary>One device of the Hardware list, as the Configuration Management reports show it.</summary>
    public class ReportHost
    {
        public long HardwareId { get; set; }
        public string HostName { get; set; }
        public string DiscoveredHostName { get; set; }
        public string NetBios { get; set; }
        public string IpAddresses { get; set; }
        public string OperatingSystem { get; set; }
        public string Groups { get; set; }
        public string Manufacturer { get; set; }
        public string Model { get; set; }
        public string Role { get; set; }
        public DateTime? LastObserved { get; set; }
    }

    /// <summary>
    /// The devices a Configuration Management report covers: those in the groups selected for the report (or in the
    /// Global groups, when the report uses the global value). With no group selected, every device.
    /// </summary>
    public static class ReportHosts
    {
        private const string Query = @"
WITH ReportGroups AS (
    SELECT G.Group_ID
    FROM ReportGroupUserSettings S
             JOIN Groups G ON S.Group_ID = G.Group_ID
             JOIN RequiredReports R ON S.RequiredReport_ID = R.RequiredReport_ID
    WHERE S.IsSelected = 'True'
      AND S.UserName = @UserName
      AND R.DisplayedReportName = CASE
          WHEN EXISTS (SELECT 1 FROM ReportUseGlobalValueUserSettings U
                           JOIN RequiredReports R2 ON U.RequiredReport_ID = R2.RequiredReport_ID
                       WHERE U.UserName = @UserName AND R2.DisplayedReportName = @ReportName AND U.UseGlobalGroupValue = 'True')
          THEN 'Global' ELSE @ReportName END)
SELECT H.Hardware_ID,
       COALESCE(NULLIF(H.DisplayedHostName, ''), NULLIF(H.DiscoveredHostName, ''), NULLIF(H.FQDN, ''), H.ScanIP) AS HostName,
       H.DiscoveredHostName,
       H.NetBIOS,
       COALESCE((SELECT GROUP_CONCAT(IpAddress, ', ') FROM (SELECT DISTINCT IA.IP_Address AS IpAddress FROM Hardware_IP_Addresses HIA
                   JOIN IP_Addresses IA ON HIA.IP_Address_ID = IA.IP_Address_ID WHERE HIA.Hardware_ID = H.Hardware_ID ORDER BY 1)), H.ScanIP) AS IpAddresses,
       H.OperatingSystem,
       (SELECT GROUP_CONCAT(GroupName, ', ') FROM (SELECT DISTINCT G.GroupName FROM HardwareGroups HG2
            JOIN Groups G ON HG2.Group_ID = G.Group_ID WHERE HG2.Hardware_ID = H.Hardware_ID ORDER BY 1)) AS GroupNames,
       H.Manufacturer,
       H.ModelNumber,
       H.Role,
       (SELECT MAX(UF.LastObserved) FROM UniqueFindings UF WHERE UF.Hardware_ID = H.Hardware_ID) AS LastObserved
FROM Hardware H
WHERE NOT EXISTS (SELECT 1 FROM ReportGroups)
   OR EXISTS (SELECT 1 FROM HardwareGroups HG WHERE HG.Hardware_ID = H.Hardware_ID AND HG.Group_ID IN (SELECT Group_ID FROM ReportGroups))
ORDER BY HostName COLLATE NOCASE";

        /// <summary>Uses the open connection.</summary>
        public static List<ReportHost> Load(SQLiteConnection connection, string reportName)
        {
            List<ReportHost> hosts = new List<ReportHost>();
            using (SQLiteCommand command = connection.CreateCommand())
            {
                command.CommandText = Query;
                command.Parameters.Add(new SQLiteParameter("UserName", DatabaseBuilder.CurrentUser()));
                command.Parameters.Add(new SQLiteParameter("ReportName", reportName));
                using (SQLiteDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        hosts.Add(new ReportHost
                        {
                            HardwareId = Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture),
                            HostName = Text(reader, 1),
                            DiscoveredHostName = Text(reader, 2),
                            NetBios = Text(reader, 3),
                            IpAddresses = Text(reader, 4),
                            OperatingSystem = OneLine(Text(reader, 5)),
                            Groups = Text(reader, 6),
                            Manufacturer = Text(reader, 7),
                            Model = Text(reader, 8),
                            Role = Text(reader, 9),
                            LastObserved = HardwareScanDates.ToDate(reader.IsDBNull(10) ? null : reader.GetValue(10))
                        });
                    }
                }
            }
            return hosts;
        }

        /// <summary>Runs the query on the application's connection and leaves it as it was found.</summary>
        public static T WithConnection<T>(Func<SQLiteConnection, T> read)
        {
            SQLiteConnection connection = DatabaseBuilder.sqliteConnection;
            bool wasOpen = connection.State == System.Data.ConnectionState.Open;
            if (!wasOpen)
            { connection.Open(); }
            try
            { return read(connection); }
            finally
            {
                if (!wasOpen)
                { connection.Close(); }
            }
        }

        /// <summary>Header row, frozen, with filter buttons; call after the last data row is written.</summary>
        internal static void FinishTable(EmassSheet sheet, string[] headers, int lastRow)
        {
            for (int c = 0; c < headers.Length; c++)
            { sheet.Text(1, c + 1, headers[c], EmassWorkbookWriter.StyleColumnHeader); }
            sheet.FrozenRows = 1;
            sheet.AutoFilter = "A1:" + EmassSheet.ColumnName(headers.Length) + Math.Max(1, lastRow).ToString(CultureInfo.InvariantCulture);
            sheet.Save();
        }

        internal static string Text(SQLiteDataReader reader, int ordinal)
        { return reader.IsDBNull(ordinal) ? string.Empty : Convert.ToString(reader.GetValue(ordinal), CultureInfo.InvariantCulture).Trim(); }

        /// <summary>Entries of an earlier version may hold several possible systems on separate lines.</summary>
        private static string OneLine(string value)
        {
            return string.Join(" / ", value.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(v => v.Trim()).Where(v => v.Length > 0));
        }
    }
}
