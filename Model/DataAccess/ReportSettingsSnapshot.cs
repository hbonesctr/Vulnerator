using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;

namespace Vulnerator.Model.DataAccess
{
    /// <summary>
    /// The current user's filter settings of one report at one moment. The Reporting page saves every tick at once, so a
    /// report always uses what is on the screen; "Discard Changes" puts the settings back as this snapshot has them.
    /// </summary>
    public sealed class ReportSettingsSnapshot
    {
        private const string Query = @"
SELECT 'FindingType' AS Setting, ReportFindingTypeUserSettings_ID AS Id, IsSelected AS Value FROM ReportFindingTypeUserSettings WHERE RequiredReport_ID = @Report AND UserName = @User
UNION ALL SELECT 'Severity', ReportSeverityUserSettings_ID, IsSelected FROM ReportSeverityUserSettings WHERE RequiredReport_ID = @Report AND UserName = @User
UNION ALL SELECT 'Status', ReportStatusUserSettings_ID, IsSelected FROM ReportStatusUserSettings WHERE RequiredReport_ID = @Report AND UserName = @User
UNION ALL SELECT 'Group', ReportGroupUserSettings_ID, IsSelected FROM ReportGroupUserSettings WHERE RequiredReport_ID = @Report AND UserName = @User
UNION ALL SELECT 'OverrideGroup', ReportRmfOverrideUserSettings_ID, Group_ID FROM ReportRmfOverrideUserSettings WHERE RequiredReport_ID = @Report AND UserName = @User
UNION ALL SELECT 'OverrideSelected', ReportRmfOverrideUserSettings_ID, IsSelected FROM ReportRmfOverrideUserSettings WHERE RequiredReport_ID = @Report AND UserName = @User
UNION ALL SELECT 'GlobalFindingType', ReportUseGlobalValueUserSettings_ID, UseGlobalFindingTypeValue FROM ReportUseGlobalValueUserSettings WHERE RequiredReport_ID = @Report AND UserName = @User
UNION ALL SELECT 'GlobalGroup', ReportUseGlobalValueUserSettings_ID, UseGlobalGroupValue FROM ReportUseGlobalValueUserSettings WHERE RequiredReport_ID = @Report AND UserName = @User
UNION ALL SELECT 'GlobalOverride', ReportUseGlobalValueUserSettings_ID, UseGlobalRmfOverrideValue FROM ReportUseGlobalValueUserSettings WHERE RequiredReport_ID = @Report AND UserName = @User
UNION ALL SELECT 'GlobalSeverity', ReportUseGlobalValueUserSettings_ID, UseGlobalSeverityValue FROM ReportUseGlobalValueUserSettings WHERE RequiredReport_ID = @Report AND UserName = @User
UNION ALL SELECT 'GlobalStatus', ReportUseGlobalValueUserSettings_ID, UseGlobalStatusValue FROM ReportUseGlobalValueUserSettings WHERE RequiredReport_ID = @Report AND UserName = @User";

        private sealed class Setting
        {
            public string Name;
            public long Id;
            public object Value;
            public string Key => Name + "|" + Id.ToString(CultureInfo.InvariantCulture);
            public string Text => Convert.ToString(Value, CultureInfo.InvariantCulture);
        }

        private readonly Dictionary<string, Setting> _settings = new Dictionary<string, Setting>();

        public long RequiredReportId { get; private set; }

        private ReportSettingsSnapshot() { }

        public static ReportSettingsSnapshot Take(long requiredReportId)
        {
            ReportSettingsSnapshot snapshot = new ReportSettingsSnapshot { RequiredReportId = requiredReportId };
            using (SQLiteConnection connection = Open())
            using (SQLiteCommand command = connection.CreateCommand())
            {
                command.CommandText = Query;
                command.Parameters.Add(new SQLiteParameter("Report", requiredReportId));
                command.Parameters.Add(new SQLiteParameter("User", DatabaseBuilder.CurrentUser()));
                using (SQLiteDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        Setting setting = new Setting
                        {
                            Name = reader.GetString(0),
                            Id = Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture),
                            Value = reader.GetValue(2)
                        };
                        snapshot._settings[setting.Key] = setting;
                    }
                }
            }
            return snapshot;
        }

        /// <summary>True when a setting in the database is not as it was. A group added or deleted since is not a change.</summary>
        public bool HasChanges()
        { return Changed(Take(RequiredReportId)).Any(); }

        /// <summary>Puts back the settings that changed, all or none.</summary>
        public void Restore()
        {
            List<Setting> changed = Changed(Take(RequiredReportId)).ToList();
            using (SQLiteConnection connection = Open())
            using (SQLiteTransaction transaction = connection.BeginTransaction())
            {
                foreach (Setting setting in changed)
                {
                    using (SQLiteCommand command = connection.CreateCommand())
                    {
                        SetUpdate(command, setting.Name);
                        command.Parameters.Add(new SQLiteParameter("Value", setting.Value));
                        command.Parameters.Add(new SQLiteParameter("Id", setting.Id));
                        command.ExecuteNonQuery();
                    }
                }
                transaction.Commit();
            }
        }

        private IEnumerable<Setting> Changed(ReportSettingsSnapshot current)
        { return _settings.Values.Where(s => current._settings.ContainsKey(s.Key) && current._settings[s.Key].Text != s.Text); }

        private static void SetUpdate(SQLiteCommand command, string setting)
        {
            switch (setting)
            {
                case "FindingType":
                    command.CommandText = "UPDATE ReportFindingTypeUserSettings SET IsSelected = @Value WHERE ReportFindingTypeUserSettings_ID = @Id"; break;
                case "Severity":
                    command.CommandText = "UPDATE ReportSeverityUserSettings SET IsSelected = @Value WHERE ReportSeverityUserSettings_ID = @Id"; break;
                case "Status":
                    command.CommandText = "UPDATE ReportStatusUserSettings SET IsSelected = @Value WHERE ReportStatusUserSettings_ID = @Id"; break;
                case "Group":
                    command.CommandText = "UPDATE ReportGroupUserSettings SET IsSelected = @Value WHERE ReportGroupUserSettings_ID = @Id"; break;
                case "OverrideGroup":
                    command.CommandText = "UPDATE ReportRmfOverrideUserSettings SET Group_ID = @Value WHERE ReportRmfOverrideUserSettings_ID = @Id"; break;
                case "OverrideSelected":
                    command.CommandText = "UPDATE ReportRmfOverrideUserSettings SET IsSelected = @Value WHERE ReportRmfOverrideUserSettings_ID = @Id"; break;
                case "GlobalFindingType":
                    command.CommandText = "UPDATE ReportUseGlobalValueUserSettings SET UseGlobalFindingTypeValue = @Value WHERE ReportUseGlobalValueUserSettings_ID = @Id"; break;
                case "GlobalGroup":
                    command.CommandText = "UPDATE ReportUseGlobalValueUserSettings SET UseGlobalGroupValue = @Value WHERE ReportUseGlobalValueUserSettings_ID = @Id"; break;
                case "GlobalOverride":
                    command.CommandText = "UPDATE ReportUseGlobalValueUserSettings SET UseGlobalRmfOverrideValue = @Value WHERE ReportUseGlobalValueUserSettings_ID = @Id"; break;
                case "GlobalSeverity":
                    command.CommandText = "UPDATE ReportUseGlobalValueUserSettings SET UseGlobalSeverityValue = @Value WHERE ReportUseGlobalValueUserSettings_ID = @Id"; break;
                case "GlobalStatus":
                    command.CommandText = "UPDATE ReportUseGlobalValueUserSettings SET UseGlobalStatusValue = @Value WHERE ReportUseGlobalValueUserSettings_ID = @Id"; break;
                default:
                    throw new ArgumentException("Unknown report setting '" + setting + "'.", nameof(setting));
            }
        }

        // Its own connection: the page's saves run on background threads that share the application's connection.
        private static SQLiteConnection Open()
        {
            SQLiteConnection connection = new SQLiteConnection(DatabaseBuilder.ConnectionStringFor(Properties.Settings.Default.Database));
            connection.Open();
            return connection;
        }
    }
}
