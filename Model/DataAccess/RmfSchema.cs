using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;
using System.Text.RegularExpressions;
using Vulnerator.Helper;

namespace Vulnerator.Model.DataAccess
{
    /// <summary>
    /// Brings the RMF tables of a database made by an earlier version to the current layout (the page behind them did not
    /// work before 7.5.3, so they are normally empty). Rows are kept.
    /// </summary>
    public static class RmfSchema
    {
        private static readonly string[] Tables =
        {
            "StepOneQuestionnaire", "StepOneQuestionnaireDeploymentLocations", "SystemCategorization", "SystemCategorizationInformationTypes",
            "SystemCategorizationInformationTypesImpactAdjustments", "Locations", "AuthorizationConditions",
            "AuthorizationToConnectOrInterim_ATC_PendingItems", "SecurityAssessmentProcedures"
        };

        /// <summary>Runs inside the caller's transaction, before the missing tables are created.</summary>
        /// <param name="readDdl">Reads an embedded table definition by its resource name.</param>
        public static void Upgrade(SQLiteCommand command, Func<string, string> readDdl)
        {
            foreach (string table in Tables)
            {
                command.Parameters.Clear();
                command.CommandText = "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = @Name;";
                command.Parameters.AddWithValue("@Name", table);
                string existing = command.ExecuteScalar() as string;
                command.Parameters.Clear();
                if (existing == null) continue;
                string wanted = Body(readDdl($"Vulnerator.Resources.DdlFiles.Tables.Create.{table}.ddl"));
                if (Normalize(Body(existing)) == Normalize(wanted)) continue;

                LogWriter.LogStatusUpdate($"Updating the layout of table '{table}'.");
                // The new table is built beside the old one and then takes its name, so links from other tables stay as they are.
                string temporary = table + "_new";
                List<string> before = Columns(command, table);
                Execute(command, $"DROP TABLE IF EXISTS {temporary};");
                Execute(command, $"CREATE TABLE {temporary} {wanted}");
                string shared = string.Join(", ", Columns(command, temporary).Where(c => before.Contains(c, StringComparer.OrdinalIgnoreCase)));
                Execute(command, $"INSERT INTO {temporary} ({shared}) SELECT {shared} FROM {table};");
                Execute(command, $"DROP TABLE {table};");
                Execute(command, $"ALTER TABLE {temporary} RENAME TO {table};");
            }
        }

        private static string Body(string sql)
        { return sql.Substring(sql.IndexOf('(')); }

        private static string Normalize(string body)
        { return Regex.Replace(body, @"\s+", string.Empty).TrimEnd(';'); }

        private static List<string> Columns(SQLiteCommand command, string table)
        {
            List<string> columns = new List<string>();
            command.CommandText = $"PRAGMA table_info({table});";
            using (SQLiteDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                { columns.Add(reader["name"].ToString()); }
            }
            return columns;
        }

        private static void Execute(SQLiteCommand command, string sql)
        {
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
    }
}
