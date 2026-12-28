using System;
using System.Collections.Generic;
using System.Data.SQLite;

namespace Vulnerator.Model.DataAccess
{
    /// <summary>
    /// The changes the Bulk Process panels make to all ticked records. Each method runs in one transaction (all records
    /// change, or none). A null value leaves that field as it is on every record.
    /// </summary>
    public static class BulkEditor
    {
        /// <summary>Uses Role, Manufacturer, ModelNumber, IsVirtualServer and IsIA_Enabled of <paramref name="changes"/>.</summary>
        public static void UpdateHardware(IEnumerable<long> hardwareIds, Entity.Hardware changes, long? lifecycleStatusId, long? addGroupId, long? removeGroupId)
        {
            RequireDifferent(addGroupId, removeGroupId, "group");
            ForEach(hardwareIds, command =>
            {
                command.CommandText =
                    "UPDATE Hardware SET Role = COALESCE(@Role, Role), Manufacturer = COALESCE(@Manufacturer, Manufacturer), " +
                    "ModelNumber = COALESCE(@ModelNumber, ModelNumber), IsVirtualServer = COALESCE(@IsVirtualServer, IsVirtualServer), " +
                    "IsIA_Enabled = COALESCE(@IsIA_Enabled, IsIA_Enabled), LifecycleStatus_ID = COALESCE(@LifecycleStatus_ID, LifecycleStatus_ID) " +
                    "WHERE Hardware_ID = @Id; " +
                    "INSERT INTO HardwareGroups (Hardware_ID, Group_ID) SELECT @Id, @AddGroup WHERE @AddGroup IS NOT NULL; " +
                    "DELETE FROM HardwareGroups WHERE Hardware_ID = @Id AND Group_ID = @RemoveGroup;";
                Add(command, "@Role", changes.Role);
                Add(command, "@Manufacturer", changes.Manufacturer);
                Add(command, "@ModelNumber", changes.ModelNumber);
                Add(command, "@IsVirtualServer", changes.IsVirtualServer);
                Add(command, "@IsIA_Enabled", changes.IsIA_Enabled);
                Add(command, "@LifecycleStatus_ID", lifecycleStatusId);
                Add(command, "@AddGroup", addGroupId);
                Add(command, "@RemoveGroup", removeGroupId);
            });
        }

        /// <summary>Uses the function, DADMS disposition, baseline approver and yes / no fields of <paramref name="changes"/>.</summary>
        public static void UpdateSoftware(IEnumerable<long> softwareIds, Entity.Software changes, long? addHardwareId, long? removeHardwareId)
        {
            RequireDifferent(addHardwareId, removeHardwareId, "hardware");
            ForEach(softwareIds, command =>
            {
                command.CommandText =
                    "UPDATE Software SET SoftwareFunction = COALESCE(@SoftwareFunction, SoftwareFunction), " +
                    "DADMS_Disposition = COALESCE(@DADMS_Disposition, DADMS_Disposition), HasCustomCode = COALESCE(@HasCustomCode, HasCustomCode), " +
                    "IA_OrIA_Enabled = COALESCE(@IA_OrIA_Enabled, IA_OrIA_Enabled), IsOS_OrFirmware = COALESCE(@IsOS_OrFirmware, IsOS_OrFirmware), " +
                    "FAM_Accepted = COALESCE(@FAM_Accepted, FAM_Accepted), ExternallyAuthorized = COALESCE(@ExternallyAuthorized, ExternallyAuthorized), " +
                    "ReportInAccreditationGlobal = COALESCE(@ReportInAccreditationGlobal, ReportInAccreditationGlobal), " +
                    "ApprovedForBaselineGlobal = COALESCE(@ApprovedForBaselineGlobal, ApprovedForBaselineGlobal), " +
                    "BaselineApproverGlobal = COALESCE(@BaselineApproverGlobal, BaselineApproverGlobal) WHERE Software_ID = @Id; " +
                    "INSERT INTO SoftwareHardware (Hardware_ID, Software_ID) SELECT @AddHardware, @Id WHERE @AddHardware IS NOT NULL; " +
                    "DELETE FROM SoftwareHardware WHERE Software_ID = @Id AND Hardware_ID = @RemoveHardware;";
                Add(command, "@SoftwareFunction", changes.SoftwareFunction);
                Add(command, "@DADMS_Disposition", changes.DADMS_Disposition);
                Add(command, "@HasCustomCode", changes.HasCustomCode);
                Add(command, "@IA_OrIA_Enabled", changes.IA_OrIA_Enabled);
                Add(command, "@IsOS_OrFirmware", changes.IsOS_OrFirmware);
                Add(command, "@FAM_Accepted", changes.FAM_Accepted);
                Add(command, "@ExternallyAuthorized", changes.ExternallyAuthorized);
                Add(command, "@ReportInAccreditationGlobal", changes.ReportInAccreditationGlobal);
                Add(command, "@ApprovedForBaselineGlobal", changes.ApprovedForBaselineGlobal);
                Add(command, "@BaselineApproverGlobal", changes.BaselineApproverGlobal);
                Add(command, "@AddHardware", addHardwareId);
                Add(command, "@RemoveHardware", removeHardwareId);
            });
        }

        public static void UpdateGroups(IEnumerable<long> groupIds, long? tier, string isAccreditation, string isPlatform, long? addHardwareId, long? removeHardwareId)
        {
            RequireDifferent(addHardwareId, removeHardwareId, "hardware");
            ForEach(groupIds, command =>
            {
                command.CommandText =
                    "UPDATE Groups SET GroupTier = COALESCE(@Tier, GroupTier), IsAccreditation = COALESCE(@IsAccreditation, IsAccreditation), " +
                    "IsPlatform = COALESCE(@IsPlatform, IsPlatform) WHERE Group_ID = @Id; " +
                    "INSERT INTO HardwareGroups (Hardware_ID, Group_ID) SELECT @AddHardware, @Id WHERE @AddHardware IS NOT NULL; " +
                    "DELETE FROM HardwareGroups WHERE Group_ID = @Id AND Hardware_ID = @RemoveHardware;";
                Add(command, "@Tier", tier);
                Add(command, "@IsAccreditation", isAccreditation);
                Add(command, "@IsPlatform", isPlatform);
                Add(command, "@AddHardware", addHardwareId);
                Add(command, "@RemoveHardware", removeHardwareId);
            });
        }

        public static void UpdatePortsProtocolsServices(IEnumerable<long> ids, string serviceName, string acronym)
        {
            ForEach(ids, command =>
            {
                command.CommandText =
                    "UPDATE PortsProtocolsServices SET DisplayedServiceName = COALESCE(@Name, DisplayedServiceName), " +
                    "ServiceAcronym = COALESCE(@Acronym, ServiceAcronym) WHERE PortProtocolService_ID = @Id;";
                Add(command, "@Name", serviceName);
                Add(command, "@Acronym", acronym);
            });
        }

        /// <summary>Removes ports / protocols / services with their host links (a later scan adds them back if still seen).</summary>
        public static void DeletePortsProtocolsServices(IEnumerable<long> ids)
        {
            ForEach(ids, command => command.CommandText =
                "DELETE FROM PortProtocolServiceEvidence WHERE HardwarePortProtocolService_ID IN " +
                "(SELECT HardwarePortProtocolService_ID FROM HardwarePortsProtocolsServices WHERE PortProtocolService_ID = @Id); " +
                "DELETE FROM HardwareSoftwarePortsProtocolsServicesBoundaries WHERE HardwareSoftwarePortProtocolService_ID IN " +
                "(SELECT HSPPS.HardwareSoftwarePortProtocolService_ID FROM HardwareSoftwarePortsProtocolsServices HSPPS " +
                "JOIN HardwarePortsProtocolsServices HPPS ON HPPS.HardwarePortProtocolService_ID = HSPPS.HardwarePortProtocolService_ID " +
                "WHERE HPPS.PortProtocolService_ID = @Id); " +
                "DELETE FROM HardwareSoftwarePortsProtocolsServices WHERE HardwarePortProtocolService_ID IN " +
                "(SELECT HardwarePortProtocolService_ID FROM HardwarePortsProtocolsServices WHERE PortProtocolService_ID = @Id); " +
                "DELETE FROM HardwarePortsProtocolsServices WHERE PortProtocolService_ID = @Id; " +
                "DELETE FROM PortsProtocolsServices WHERE PortProtocolService_ID = @Id;");
        }

        public static void UpdateMitigations(IEnumerable<long> mitigationIds, string mitigatedStatus, string residualRisk, string residualRiskAfterProposed)
        {
            ForEach(mitigationIds, command =>
            {
                command.CommandText =
                    "UPDATE MitigationsOrConditions SET MitigatedStatus = COALESCE(@MitigatedStatus, MitigatedStatus), " +
                    "ResidualRisk = COALESCE(@ResidualRisk, ResidualRisk), " +
                    "ResidualRiskAfterProposed = COALESCE(@ResidualRiskAfterProposed, ResidualRiskAfterProposed) WHERE MitigationOrCondition_ID = @Id;";
                Add(command, "@MitigatedStatus", mitigatedStatus);
                Add(command, "@ResidualRisk", residualRisk);
                Add(command, "@ResidualRiskAfterProposed", residualRiskAfterProposed);
            });
        }

        private static void RequireDifferent(long? add, long? remove, string kind)
        {
            if (add.HasValue && add == remove)
            { throw new InvalidOperationException($"The same {kind} is picked under both Add and Remove; pick it in one of them."); }
        }

        private static void Add(SQLiteCommand command, string name, object value)
        { command.Parameters.AddWithValue(name, value ?? DBNull.Value); }

        /// <summary>Runs the prepared statement once for each ID (its @Id parameter), in one transaction.</summary>
        private static void ForEach(IEnumerable<long> ids, Action<SQLiteCommand> prepare)
        {
            AssetEditor.Run(command =>
            {
                prepare(command);
                SQLiteParameter id = command.Parameters.AddWithValue("@Id", 0L);
                foreach (long value in ids)
                {
                    id.Value = value;
                    command.ExecuteNonQuery();
                }
                return 0L;
            });
        }
    }
}
