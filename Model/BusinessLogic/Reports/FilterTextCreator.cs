using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Vulnerator.Helper;

namespace Vulnerator.Model.BusinessLogic.Reports
{
    public class FilterTextCreator
    {
        private DdlReader _ddlReader = new DdlReader();
        private Assembly assembly = Assembly.GetExecutingAssembly();
        private string _storedProcedureBase = "Vulnerator.Resources.DdlFiles.StoredProcedures.";

        private const string ParameterPrefix = "@ReportFilter";

        /// <summary>
        /// Adds the values to the command as parameters and returns their names ("@ReportFilterStatus0, @ReportFilterStatus1").
        /// Values from the database never become part of the SQL text. When the filter is used in another command,
        /// copy the parameters to it with <see cref="CopyParameters"/>.
        /// </summary>
        private static string AddParameters(SQLiteCommand sqliteCommand, string filterName, IList<object> values)
        {
            List<string> names = new List<string>();
            for (int i = 0; i < values.Count; i++)
            {
                string name = ParameterPrefix + filterName + i;
                sqliteCommand.Parameters.Add(new SQLiteParameter(name, values[i]));
                names.Add(name);
            }
            return string.Join(", ", names);
        }

        /// <summary>Copies the filter values from the command a filter was created with to the command that uses it.</summary>
        public static void CopyParameters(SQLiteCommand source, SQLiteCommand target)
        {
            foreach (SQLiteParameter parameter in source.Parameters)
            {
                if (parameter.ParameterName.StartsWith(ParameterPrefix, StringComparison.Ordinal))
                { target.Parameters.Add(new SQLiteParameter(parameter.ParameterName, parameter.Value)); }
            }
        }

        private bool GetUseGlobalValue(SQLiteCommand sqliteCommand, string columnName)
        {
            try
            {
                sqliteCommand.CommandText = _ddlReader.ReadDdl(_storedProcedureBase + "Select.ReportUseGlobalValueUserSettings.dml", assembly);
                sqliteCommand.CommandText =
                    sqliteCommand.CommandText.Replace("[COLUMN_NAME]", columnName);
                
                using (SQLiteDataReader sqliteDataReader = sqliteCommand.ExecuteReader())
                {
                    if (sqliteDataReader.HasRows)
                    {
                        while (sqliteDataReader.Read())
                        {
                            if (bool.Parse(sqliteDataReader[columnName].ToString()))
                            { return true; }

                            return false;
                        }
                    }

                    return false;
                }
            }
            catch (Exception exception)
            {
                LogWriter.LogError($"Unable to obtain user global filter requirements for '{columnName}'.");
                throw exception;
            }
        }

        public string FindingType(SQLiteCommand sqliteCommand, string displayedReportName)
        {
            try
            {
                sqliteCommand.Parameters.Add(new SQLiteParameter("DisplayedReportName", displayedReportName));
                if (GetUseGlobalValue(sqliteCommand, "UseGlobalFindingTypeValue"))
                { sqliteCommand.Parameters["DisplayedReportName"].Value = "Global"; }

                string filter = string.Empty;
                sqliteCommand.CommandText = _ddlReader.ReadDdl(_storedProcedureBase + "Select.RequiredFindingTypes.dml", assembly);
                using (SQLiteDataReader sqliteDataReader = sqliteCommand.ExecuteReader())
                {
                    if (!sqliteDataReader.HasRows)
                    { return filter; }

                    filter = "(UF.FindingType_ID IN (";
                    List<object> values = new List<object>();
                    while (sqliteDataReader.Read())
                    {
                        values.Add(sqliteDataReader["FindingType_ID"]);
                    }
                    sqliteDataReader.Close();

                    filter += AddParameters(sqliteCommand, "FindingType", values);
                    filter += ")) ";
                    return filter;
                }
            }
            catch (Exception exception)
            {
                LogWriter.LogError("Unable to obtain 'FindingType' filter requirements.");
                throw exception;
            }
        }

        public string Group(SQLiteCommand sqliteCommand, string displayedReportName)
        {
            try
            {
                sqliteCommand.Parameters.Add(new SQLiteParameter("DisplayedReportName", displayedReportName));
                if (GetUseGlobalValue(sqliteCommand, "UseGlobalGroupValue"))
                { sqliteCommand.Parameters["DisplayedReportName"].Value = "Global"; }

                string filter = string.Empty;
                sqliteCommand.CommandText = _ddlReader.ReadDdl(_storedProcedureBase + "Select.RequiredGroups.dml", assembly);
                using (SQLiteDataReader sqliteDataReader = sqliteCommand.ExecuteReader())
                {
                    if (!sqliteDataReader.HasRows)
                    { return filter; }

                    filter = "(HG.Group_ID IN (";
                    List<object> values = new List<object>();
                    while (sqliteDataReader.Read())
                    {
                        values.Add(sqliteDataReader["Group_ID"]);
                    }
                    sqliteDataReader.Close();

                    filter += AddParameters(sqliteCommand, "Group", values);
                    filter += ")) ";
                    return filter;
                }
            }
            catch (Exception exception)
            {
                LogWriter.LogError("Unable to obtain 'Group' filter requirements.");
                throw exception;
            }
        }

        public string Severity(SQLiteCommand sqliteCommand, string displayedReportName)
        {
            try
            {
                sqliteCommand.Parameters.Add(new SQLiteParameter("DisplayedReportName", displayedReportName));
                if (GetUseGlobalValue(sqliteCommand, "UseGlobalSeverityValue"))
                { sqliteCommand.Parameters["DisplayedReportName"].Value = "Global"; }

                string filter = string.Empty;
                sqliteCommand.CommandText = _ddlReader.ReadDdl(_storedProcedureBase + "Select.RequiredSeverities.dml", assembly);
                using (SQLiteDataReader sqliteDataReader = sqliteCommand.ExecuteReader())
                {
                    if (!sqliteDataReader.HasRows)
                    { return filter; }

                    filter = "IN (";
                    List<object> values = new List<object>();
                    while (sqliteDataReader.Read())
                    {
                        values.Add(sqliteDataReader["Severity"].ToString().Remove(0, 4));
                    }
                    sqliteDataReader.Close();

                    filter += AddParameters(sqliteCommand, "Severity", values);
                    filter += ")";
                    return filter;
                }
            }
            catch (Exception exception)
            {
                LogWriter.LogError("Unable to obtain 'Severity' filter requirements.");
                throw exception;
            }
        }

        public string Status(SQLiteCommand sqliteCommand, string displayedReportName)
        {
            try
            {
                sqliteCommand.Parameters.Add(new SQLiteParameter("DisplayedReportName", displayedReportName));
                if (GetUseGlobalValue(sqliteCommand, "UseGlobalStatusValue"))
                { sqliteCommand.Parameters["DisplayedReportName"].Value = "Global"; }

                string filter = string.Empty;
                sqliteCommand.CommandText = _ddlReader.ReadDdl(_storedProcedureBase + "Select.RequiredStatuses.dml", assembly);
                using (SQLiteDataReader sqliteDataReader = sqliteCommand.ExecuteReader())
                {
                    if (!sqliteDataReader.HasRows)
                    { return filter; }

                    filter = "IN (";
                    List<object> values = new List<object>();
                    while (sqliteDataReader.Read())
                    {
                        values.Add(sqliteDataReader["Status"]);
                    }
                    sqliteDataReader.Close();

                    filter += AddParameters(sqliteCommand, "Status", values);
                    filter += ")";
                    return filter;
                }
            }
            catch (Exception exception)
            {
                LogWriter.LogError("Unable to obtain 'Status' filter requirements.");
                throw exception;
            }
        }

        public string RmfOverride(SQLiteCommand sqliteCommand, string displayedReportName)
        {
            try
            {
                sqliteCommand.Parameters.Add(new SQLiteParameter("DisplayedReportName", displayedReportName));
                if (GetUseGlobalValue(sqliteCommand, "UseGlobalRmfOverrideValue"))
                { sqliteCommand.Parameters["DisplayedReportName"].Value = "Global"; }

                sqliteCommand.CommandText = _ddlReader.ReadDdl(_storedProcedureBase + "Select.ReportRmfOverrideUserSettings.dml", assembly);
                using (SQLiteDataReader sqliteDataReader = sqliteCommand.ExecuteReader())
                {
                    if (!sqliteDataReader.HasRows)
                    { return string.Empty; }

                    sqliteDataReader.Read();
                    if (string.IsNullOrWhiteSpace(sqliteDataReader["Group_ID"].ToString()))
                    {
                        return string.Empty;
                    }
                    object groupId = sqliteDataReader["Group_ID"];
                    sqliteDataReader.Close();
                    string groupParameter = AddParameters(sqliteCommand, "RmfOverrideGroup", new List<object> { groupId });
                    return "LEFT JOIN (SELECT GMOCV.Group_ID, GMOCV.Vulnerability_ID, GMOCV.MitigationOrCondition_ID, MitigatedStatus, " +
                           "SeverityPervasiveness, ThreatRelevance, Likelihood, Impact, ResidualRisk, ResidualRiskAfterProposed, " +
                           "EstimatedCompletionDate FROM GroupsMitigationsOrConditionsVulnerabilities GMOCV LEFT JOIN MitigationsOrConditions MOC " +
                           "on GMOCV.MitigationOrCondition_ID = MOC.MitigationOrCondition_ID LEFT JOIN Groups G2 on GMOCV.Group_ID = G2.Group_ID " + 
                           $"WHERE GMOCV.Group_ID = {groupParameter}) " +
                           "GroupsMitigationsOrConditionsVulnerabilities2 on (UF.Vulnerability_ID = GroupsMitigationsOrConditionsVulnerabilities2.Vulnerability_ID " +
                           "AND HG.Group_ID = GroupsMitigationsOrConditionsVulnerabilities2.Group_ID)";
                }
            }
            catch (Exception exception)
            {
                LogWriter.LogError("Unable to obtain 'Status' filter requirements.");
                throw exception;
            }
        }
    }
}
