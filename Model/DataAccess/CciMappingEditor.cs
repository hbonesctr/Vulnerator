using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;

namespace Vulnerator.Model.DataAccess
{
    /// <summary>
    /// The CCI Mapping tab's changes: which CCIs a vulnerability maps to, and who approved that mapping. An approval
    /// records the CCIs it covers and counts only while the mapping is still the same, so a change made here or by an
    /// import needs a new approval. Each method runs in one transaction.
    /// </summary>
    public static class CciMappingEditor
    {
        public sealed class Approval
        {
            public string Approver { get; internal set; }
            public DateTime ApprovedOn { get; internal set; }
        }

        /// <summary>The approvals that still match their vulnerability's mapping, by Vulnerability_ID.</summary>
        public static Dictionary<long, Approval> CurrentApprovals()
        {
            Dictionary<long, Approval> approvals = new Dictionary<long, Approval>();
            AssetEditor.Run(command =>
            {
                command.CommandText =
                    "SELECT A.Vulnerability_ID, A.Approver, A.ApprovedOn FROM VulnerabilityCciApprovals A WHERE A.ApprovedCcis = " +
                    "(SELECT GROUP_CONCAT(CCI_Number, ',') FROM (SELECT C.CCI_Number FROM VulnerabilitiesCCIs VC " +
                    "JOIN CCIs C ON C.CCI_ID = VC.CCI_ID WHERE VC.Vulnerability_ID = A.Vulnerability_ID ORDER BY C.CCI_Number));";
                using (SQLiteDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    { approvals[reader.GetInt64(0)] = new Approval { Approver = reader.GetString(1), ApprovedOn = reader.GetDateTime(2) }; }
                }
                return 0L;
            });
            return approvals;
        }

        /// <summary>Approves the vulnerability's present mapping.</summary>
        public static Approval Approve(long vulnerabilityId, string approver)
        {
            if (string.IsNullOrWhiteSpace(approver))
            { throw new InvalidOperationException("The approver's user name is not known."); }
            Approval approval = new Approval { Approver = approver.Trim(), ApprovedOn = DateTime.Now };
            AssetEditor.Run(command =>
            {
                command.Parameters.AddWithValue("@Id", vulnerabilityId);
                command.CommandText = "SELECT COUNT(*) FROM VulnerabilitiesCCIs WHERE Vulnerability_ID = @Id;";
                if (Convert.ToInt64(command.ExecuteScalar()) == 0)
                { throw new InvalidOperationException("This vulnerability has no CCI to approve. Map one first."); }
                command.CommandText =
                    "INSERT OR REPLACE INTO VulnerabilityCciApprovals (Vulnerability_ID, Approver, ApprovedOn, ApprovedCcis) " +
                    "SELECT @Id, @Approver, @ApprovedOn, GROUP_CONCAT(CCI_Number, ',') FROM (SELECT C.CCI_Number FROM VulnerabilitiesCCIs VC " +
                    "JOIN CCIs C ON C.CCI_ID = VC.CCI_ID WHERE VC.Vulnerability_ID = @Id ORDER BY C.CCI_Number);";
                command.Parameters.AddWithValue("@Approver", approval.Approver);
                command.Parameters.AddWithValue("@ApprovedOn", approval.ApprovedOn);
                command.ExecuteNonQuery();
                return 0L;
            });
            return approval;
        }

        public static void RemoveApproval(long vulnerabilityId)
        {
            AssetEditor.Run(command =>
            {
                command.CommandText = "DELETE FROM VulnerabilityCciApprovals WHERE Vulnerability_ID = @Id;";
                command.Parameters.AddWithValue("@Id", vulnerabilityId);
                command.ExecuteNonQuery();
                return 0L;
            });
        }

        /// <summary>Maps the vulnerability to the CCI, or removes that mapping. An approval of the old mapping is dropped.</summary>
        public static void SetMapping(long vulnerabilityId, long cciId, bool mapped)
        {
            if (mapped)
            {
                AddMappings(new[] { vulnerabilityId }, new[] { cciId });
                return;
            }
            AssetEditor.Run(command =>
            {
                command.CommandText = "DELETE FROM VulnerabilitiesCCIs WHERE Vulnerability_ID = @Id AND CCI_ID = @Cci;";
                command.Parameters.AddWithValue("@Id", vulnerabilityId);
                command.Parameters.AddWithValue("@Cci", cciId);
                command.ExecuteNonQuery();
                DropOutdatedApproval(command);
                return 0L;
            });
        }

        /// <summary>Maps every vulnerability to every CCI; mappings they already have stay.</summary>
        public static void AddMappings(IEnumerable<long> vulnerabilityIds, IEnumerable<long> cciIds)
        {
            List<long> ccis = cciIds.Distinct().ToList();
            AssetEditor.Run(command =>
            {
                SQLiteParameter id = command.Parameters.AddWithValue("@Id", 0L);
                SQLiteParameter cci = command.Parameters.AddWithValue("@Cci", 0L);
                foreach (long vulnerabilityId in vulnerabilityIds.Distinct())
                {
                    id.Value = vulnerabilityId;
                    command.CommandText = "INSERT OR IGNORE INTO VulnerabilitiesCCIs (Vulnerability_ID, CCI_ID) VALUES (@Id, @Cci);";
                    foreach (long cciId in ccis)
                    {
                        cci.Value = cciId;
                        command.ExecuteNonQuery();
                    }
                    DropOutdatedApproval(command);
                }
                return 0L;
            });
        }

        /// <summary>Removes the approval of the vulnerability in @Id when its mapping is no longer the approved one.</summary>
        private static void DropOutdatedApproval(SQLiteCommand command)
        {
            command.CommandText =
                "DELETE FROM VulnerabilityCciApprovals WHERE Vulnerability_ID = @Id AND ApprovedCcis IS NOT " +
                "(SELECT GROUP_CONCAT(CCI_Number, ',') FROM (SELECT C.CCI_Number FROM VulnerabilitiesCCIs VC " +
                "JOIN CCIs C ON C.CCI_ID = VC.CCI_ID WHERE VC.Vulnerability_ID = @Id ORDER BY C.CCI_Number));";
            command.ExecuteNonQuery();
        }
    }
}
