using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Vulnerator.Helper;
using Vulnerator.Model.Rmf;

namespace Vulnerator.Model.DataAccess
{
    /// <summary>
    /// Loads and saves what the RMF page shows for one accreditation (a group marked "Is Accreditation"). Saving is one
    /// transaction: all of it is stored, or none. Uses its own connection, so an import that is running is not disturbed.
    /// </summary>
    public static class RmfPackageEditor
    {
        private static readonly string[] GroupColumns = { "GroupName", "GroupAcronym", "AccreditationVersion", "Accreditation_eMASS_ID" };

        private static readonly string[] QuestionnaireColumns =
        {
            "RegistrationType", "SystemType", "DITPR_DON_Number", "DOD_IT_RegistrationNumber", "DVS_Site", "LogicalAccess", "PhysicalAccess", "AV_Scan",
            "DODIN_ConnectionPeriodicity", "PPSM_RegistrationNumber", "PPSM_RegistrationDate", "IsTypeAuthorization", "InstallationNameOrOwningOrganization",
            "SecurityPlanApprovalStatus", "SecurityPlanApprovalDate", "AuthorizationStatus", "AuthorizationDate", "HasAuthorizationDocumentation",
            "AuthorizationTerminationDate", "RMF_Activity", "AssessmentCompletionDate", "AuthorizationTermsAndConditions", "AdditionalAuthorizationRequirements",
            "IsReportableToFISMA", "IsReportableToERS", "IsSecurityReviewCompleted", "SecurityReviewDate", "IsPIA_Required", "PIA_Date",
            "Is_eAuthenticationRiskAssessmentRequired", "eAuthenticationRiskAssessmentDate", "IsContingencyPlanRequired", "IsContingencyPlanTested",
            "ContingencyPlanTestDate", "MissionCriticality", "GoverningMissionArea", "DOD_Component", "ACQ_Category", "SoftwareCategory", "ACQ_Phase",
            "SystemOwnershipAndControl", "OtherInformation", "AuthorizationToConnectOrInterim_ATC_GrantedDate",
            "AuthorizationToConnectOrInterim_ATC_ExpirationDate", "AuthorizationToConnectOrInterim_ATC_CND_ServiceProvider"
        };

        private static readonly string[] CategorizationColumns =
        {
            "SystemClassification", "InformationClassification", "InformationReleasability", "VaryingClearanceRequirements", "ClearanceRequirementDescription",
            "HasAggregationImpact", "InvolvesIntelligenceActivities", "InvolvesCryptoActivities", "InvolvesCommandAndControl", "InvolvesWeaponsSystem",
            "IsMilitaryCritical", "IsBusinessInfo", "HasExecutiveOrderProtections", "CategorizationIsApproved"
        };

        private static readonly string[] AssessmentColumns = { "Background", "Scope" };

        private static readonly string[] ControlColumns =
        { "IsSelected", "Inheritable", "IsInherited", "InheritedFrom", "ImplementationStatus", "ImplementationDate", "ImplementationNotes" };

        private static readonly string[] AssetTestColumns = { "IsCompleted", "CompletionDate" };

        /// <summary>A list on the page: the table of its rows and the table that links them to the accreditation.</summary>
        private sealed class ListTable
        {
            public string Kind;
            public Type Row;
            public Func<RmfPackage, IList> Rows;
            public string Table;
            public string Id;
            /// <summary>The first one is the row's name and must be filled in.</summary>
            public string[] Columns;
            public string Link;
            public string LinkOwner;
            public string LinkId;
            public string[] LinkColumns = new string[0];
            /// <summary>The rows belong to one accreditation (no check box); otherwise the list is shared and ticked.</summary>
            public bool OwnRows;
        }

        private static readonly ListTable[] Lists =
        {
            new ListTable
            {
                Kind = "overlay", Row = typeof(OverlayRow), Rows = p => p.Overlays, Table = "Overlays", Id = "Overlay_ID", Columns = new[] { "OverlayName" },
                Link = "GroupsOverlays", LinkOwner = "Group_ID", LinkId = "Overlay_ID"
            },
            new ListTable
            {
                Kind = "executive order or policy", Row = typeof(PolicyRow), Rows = p => p.Policies, Table = "GoverningPolicies", Id = "GoverningPolicy_ID", Columns = new[] { "GoverningPolicyName" },
                Link = "SystemCategorizationGoverningPolicies", LinkOwner = "SystemCategorization_ID", LinkId = "GoverningPolicy_ID"
            },
            new ListTable
            {
                Kind = "interconnected system", Row = typeof(InterconnectedSystemRow), Rows = p => p.InterconnectedSystems, Table = "InterconnectedSystems", Id = "InterconnectedSystem_ID",
                Columns = new[] { "InterconnectedSystemName" }, Link = "SystemCategorizationInterconnectedSystems", LinkOwner = "SystemCategorization_ID", LinkId = "InterconnectedSystem_ID"
            },
            new ListTable
            {
                Kind = "joint authorization organization", Row = typeof(JointOrganizationRow), Rows = p => p.JointOrganizations, Table = "JointAuthorizationOrganizations",
                Id = "JointAuthorizationOrganization_ID", Columns = new[] { "JointAuthorizationOrganizationName" }, Link = "SystemCategorizationJointAuthorizationOrganizations",
                LinkOwner = "SystemCategorization_ID", LinkId = "JointAuthorizationOrganization_ID"
            },
            new ListTable
            {
                Kind = "encryption technique", Row = typeof(EncryptionRow), Rows = p => p.EncryptionTechniques, Table = "EncryptionTechniques", Id = "EncryptionTechnique_ID",
                Columns = new[] { "EncryptionTechnique", "KeyManagement" }, Link = "StepOneQuestionnaireEncryptionTechniques", LinkOwner = "StepOneQuestionnaire_ID", LinkId = "EncryptionTechnique_ID"
            },
            new ListTable
            {
                Kind = "location", Row = typeof(LocationRow), Rows = p => p.Locations, Table = "Locations", Id = "Location_ID",
                Columns = new[]
                {
                    "LocationName", "StreetAddressOne", "StreeAddressTwo", "BuildingNumber", "FloorNumber", "RoomNumber", "City", "State", "Country", "ZipCode", "APO_FPO",
                    "OSS_AccreditationDate"
                },
                Link = "StepOneQuestionnaireDeploymentLocations", LinkOwner = "StepOneQuestionnaire_ID", LinkId = "Location_ID", LinkColumns = new[] { "IsDeploymentLocation", "IsTestLocation" }
            },
            new ListTable
            {
                Kind = "authorization condition", Row = typeof(ConditionRow), Rows = p => p.Conditions, Table = "AuthorizationConditions", Id = "AuthorizationCondition_ID",
                Columns = new[] { "AuthorizationCondition", "AuthorizationConditionCompletionDate", "AuthorizationConditionIsCompleted" }, OwnRows = true,
                Link = "StepOneQuestionnaireAuthorizationConditions", LinkOwner = "StepOneQuestionnaire_ID", LinkId = "AuthorizationCondition_ID"
            },
            new ListTable
            {
                Kind = "external security service", Row = typeof(ExternalServiceRow), Rows = p => p.ExternalServices, Table = "ExternalSecurityServices", Id = "ExternalSecurityServices_ID",
                Columns = new[] { "ExternalSecurityService", "ServiceDescription", "SecurityRequirementsDescription", "RiskDetermination" },
                Link = "StepOneQuestionnaireExternalSecurityServices", LinkOwner = "StepOneQuestionnaire_ID", LinkId = "ExternalSecurityServices_ID"
            },
            new ListTable
            {
                Kind = "connection", Row = typeof(ConnectivityRow), Rows = p => p.Connectivities, Table = "Connectivity", Id = "Connectivity_ID",
                Columns = new[]
                {
                    "ConnectivityName", "HasOwnCircuit", "CommandCommunicationsSecurityDesignatorNumber", "CommandCommunicationsSecurityDesignatorLocation",
                    "CommandCommunicationsSecurityDesignatorSupport"
                },
                Link = "StepOneQuestionnaireConnectivity", LinkOwner = "StepOneQuestionnaire_ID", LinkId = "Connectivity_ID"
            },
            new ListTable
            {
                Kind = "pending item", Row = typeof(PendingItemRow), Rows = p => p.PendingItems, Table = "AuthorizationToConnectOrInterim_ATC_PendingItems",
                Id = "AuthorizationToConnectOrInterim_ATC_PendingItem_ID", OwnRows = true,
                Columns = new[] { "AuthorizationToConnectOrInterim_ATC_PendingItem", "AuthorizationToConnectOrInterim_ATC_PendingItemDueDate" },
                Link = "StepOneQuestionnaireAuthorizationToConnectOrInterim_ATC_PendingItems", LinkOwner = "StepOneQuestionnaire_ID", LinkId = "AuthorizationToConnectOrInterim_ATC_PendingItem_ID"
            },
            new ListTable
            {
                Kind = "reference", Row = typeof(ReferenceRow), Rows = p => p.References, Table = "TestReferences", Id = "TestReference_ID", Columns = new[] { "TestReferenceName" },
                Link = "SecurityAssessmentProceduresTestReferences", LinkOwner = "SecurityAssessmentProcedure_ID", LinkId = "TestReference_ID"
            },
            new ListTable
            {
                Kind = "information type", Row = typeof(InformationTypeRow), Rows = p => p.InformationTypes, Table = "InformationTypes", Id = "InformationType_ID",
                Columns = new[] { "InfoTypeName", "InfoTypeIdentifier" }, Link = "SystemCategorizationInformationTypes", LinkOwner = "SystemCategorization_ID", LinkId = "InformationType_ID",
                LinkColumns = new[] { "Description" }
            }
        };

        /// <summary>Removes what the page stored for the group @Group_ID; run before the group itself is deleted.</summary>
        public static readonly string DeleteGroupSql = string.Join(" ",
            new[]
            {
                "DELETE FROM GroupsNIST_Controls WHERE Group_ID = @Group_ID;",
                "DELETE FROM GroupsAssetTesting WHERE Group_ID = @Group_ID;"
            }
            .Concat(Lists.Where(l => l.OwnRows).Select(l => $"DELETE FROM {l.Table} WHERE {l.Id} IN (SELECT {l.LinkId} FROM {l.Link} WHERE {l.LinkOwner} = {OwnerSql(l.LinkOwner)});"))
            .Concat(new[]
            {
                "DELETE FROM ImpactAdjustments WHERE ImpactAdjustment_ID IN (SELECT ImpactAdjustment_ID FROM SystemCategorizationInformationTypesImpactAdjustments " +
                $"WHERE SystemCategorization_ID = {OwnerSql("SystemCategorization_ID")});",
                $"DELETE FROM SystemCategorizationInformationTypesImpactAdjustments WHERE SystemCategorization_ID = {OwnerSql("SystemCategorization_ID")};"
            })
            .Concat(Lists.Select(l => $"DELETE FROM {l.Link} WHERE {l.LinkOwner} = {OwnerSql(l.LinkOwner)};"))
            .Concat(new[]
            {
                $"DELETE FROM StepOneQuestionnaire WHERE StepOneQuestionnaire_ID = {OwnerSql("StepOneQuestionnaire_ID")};",
                $"DELETE FROM SystemCategorization WHERE SystemCategorization_ID = {OwnerSql("SystemCategorization_ID")};",
                $"DELETE FROM SecurityAssessmentProcedures WHERE SecurityAssessmentProcedure_ID = {OwnerSql("SecurityAssessmentProcedure_ID")};"
            }));

        private static string OwnerSql(string column)
        { return column == "Group_ID" ? "@Group_ID" : $"(SELECT {column} FROM Groups WHERE Group_ID = @Group_ID)"; }

        public static List<RmfAccreditation> Accreditations()
        {
            return Run(false, command =>
            {
                List<RmfAccreditation> accreditations = new List<RmfAccreditation>();
                Query(command, "SELECT Group_ID, GroupName FROM Groups WHERE IsAccreditation = 'True' ORDER BY GroupName COLLATE NOCASE;",
                    reader => accreditations.Add(new RmfAccreditation { Group_ID = Convert.ToInt64(reader["Group_ID"]), GroupName = reader["GroupName"].ToString() }));
                return accreditations;
            });
        }

        // ----- Loading ------------------------------------------------------------------------------------------

        public static RmfPackage Load(long groupId)
        { return Run(false, command => Load(command, groupId)); }

        private static RmfPackage Load(SQLiteCommand command, long groupId)
        {
            RmfPackage package = new RmfPackage { Group_ID = groupId };
            bool found = false;
            Query(command, "SELECT * FROM Groups WHERE Group_ID = @Id;", reader => { found = true; Fill(package, reader, GroupColumns); }, "@Id", groupId);
            if (!found) throw new InvalidOperationException("This accreditation no longer exists.");
            Dictionary<string, long> owners = Owners(command, groupId);

            // An accreditation that was never saved here has no rows yet: its fields start empty.
            Blank(package, QuestionnaireColumns.Concat(CategorizationColumns).Concat(AssessmentColumns));
            long baselineLocation = 0;
            Query(command, "SELECT * FROM StepOneQuestionnaire WHERE StepOneQuestionnaire_ID = @Id;", reader =>
            {
                Fill(package, reader, QuestionnaireColumns);
                baselineLocation = Number(reader["BaselineLocation_ID"]);
            }, "@Id", owners["StepOneQuestionnaire_ID"]);
            Query(command, "SELECT * FROM SystemCategorization WHERE SystemCategorization_ID = @Id;", reader => Fill(package, reader, CategorizationColumns),
                "@Id", owners["SystemCategorization_ID"]);
            Query(command, "SELECT * FROM SecurityAssessmentProcedures WHERE SecurityAssessmentProcedure_ID = @Id;", reader => Fill(package, reader, AssessmentColumns),
                "@Id", owners["SecurityAssessmentProcedure_ID"]);

            foreach (ListTable list in Lists)
            { LoadList(command, list, package, owners[list.LinkOwner]); }
            foreach (LocationRow location in package.Locations)
            { location.IsBaselineLocation = location.Id == baselineLocation; }
            LoadImpacts(command, package, owners["SystemCategorization_ID"]);
            LoadLevels(command, package);
            LoadTeam(command, package);
            LoadControls(command, package);
            LoadAssetTests(command, package);
            return package;
        }

        private static void LoadList(SQLiteCommand command, ListTable list, RmfPackage package, long owner)
        {
            IList rows = list.Rows(package);
            string linkColumns = string.Concat(list.LinkColumns.Select(c => ", L." + c));
            // Earlier versions added the built-in overlays again at every start; the first of each name is used.
            string only = list.OwnRows ? $"WHERE L.{list.LinkId} IS NOT NULL" : $"WHERE L.{list.LinkId} IS NOT NULL OR T.{list.Id} IN (SELECT MIN({list.Id}) FROM {list.Table} GROUP BY {string.Join(", ", list.Columns)})";
            Query(command,
                $"SELECT T.*, L.{list.LinkId} AS Linked{linkColumns} FROM {list.Table} T LEFT JOIN {list.Link} L ON L.{list.LinkId} = T.{list.Id} AND L.{list.LinkOwner} = @Owner " +
                $"{only} ORDER BY " + (list.OwnRows ? $"T.{list.Id};" : $"T.{list.Columns[0]} COLLATE NOCASE;"),
                reader =>
                {
                    RmfRow row = (RmfRow)Activator.CreateInstance(list.Row);
                    row.Id = Convert.ToInt64(reader[list.Id]);
                    row.IsChecked = !(reader["Linked"] is DBNull);
                    Fill(row, reader, list.Columns.Concat(list.LinkColumns));
                    if (row is InformationTypeRow type)
                    {
                        FillLevels(type.Baseline, reader, "Baseline", string.Empty);
                        FillLevels(type.Enhanced, reader, "Enhanced", string.Empty);
                        FillLevels(type.Adjusted, null, null, null);
                        FillLevels(type.Justification, null, null, null);
                        package.AddInformationType(type);
                    }
                    else
                    { rows.Add(row); }
                }, "@Owner", owner);
        }

        private static void LoadImpacts(SQLiteCommand command, RmfPackage package, long categorization)
        {
            Dictionary<long, InformationTypeRow> types = package.InformationTypes.ToDictionary(t => t.Id);
            Query(command,
                "SELECT L.InformationType_ID, A.* FROM SystemCategorizationInformationTypesImpactAdjustments L " +
                "JOIN ImpactAdjustments A ON A.ImpactAdjustment_ID = L.ImpactAdjustment_ID WHERE L.SystemCategorization_ID = @Id;",
                reader =>
                {
                    if (!types.TryGetValue(Convert.ToInt64(reader["InformationType_ID"]), out InformationTypeRow type)) return;
                    FillLevels(type.Adjusted, reader, "Adjusted", string.Empty);
                    FillLevels(type.Justification, reader, "Adjusted", "Justification");
                }, "@Id", categorization);
        }

        private static void FillLevels(ImpactRow row, SQLiteDataReader reader, string before, string after)
        {
            row.Confidentiality = reader?[before + "Confidentiality" + after].ToString() ?? string.Empty;
            row.Integrity = reader?[before + "Integrity" + after].ToString() ?? string.Empty;
            row.Availability = reader?[before + "Availability" + after].ToString() ?? string.Empty;
        }

        private static void LoadLevels(SQLiteCommand command, RmfPackage package)
        {
            package.OverallConfidentiality = package.OverallIntegrity = package.OverallAvailability = string.Empty;
            Query(command,
                "SELECT C.ConfidentialityLevel, I.IntegrityLevel, A.AvailabilityLevel FROM Groups G LEFT JOIN ConfidentialityLevels C ON C.ConfidentialityLevel_ID = G.ConfidentialityLevel_ID " +
                "LEFT JOIN IntegrityLevels I ON I.IntegrityLevel_ID = G.IntegrityLevel_ID LEFT JOIN AvailabilityLevels A ON A.AvailabilityLevel_ID = G.AvailabilityLevel_ID WHERE G.Group_ID = @Id;",
                reader =>
                {
                    package.OverallConfidentiality = reader["ConfidentialityLevel"].ToString();
                    package.OverallIntegrity = reader["IntegrityLevel"].ToString();
                    package.OverallAvailability = reader["AvailabilityLevel"].ToString();
                }, "@Id", package.Group_ID);
            package.UpdateCategory();
        }

        private static void LoadTeam(SQLiteCommand command, RmfPackage package)
        {
            package.Contacts.Add(new RmfContact());
            Query(command, "SELECT * FROM Contacts ORDER BY ContactLastName COLLATE NOCASE, ContactFirstName COLLATE NOCASE;", reader => package.Contacts.Add(new RmfContact
            {
                Id = Convert.ToInt64(reader["Contact_ID"]), ContactFirstName = reader["ContactFirstName"].ToString(), ContactLastName = reader["ContactLastName"].ToString(),
                ContactEmail = reader["ContactEmail"].ToString(), ContactPhone = reader["ContactPhone"].ToString()
            }));
            Dictionary<string, long> holders = new Dictionary<string, long>();
            Query(command, "SELECT T.TitleName, L.Contact_ID FROM GroupsContactsTitles L JOIN Titles T ON T.Title_ID = L.Title_ID WHERE L.Group_ID = @Id ORDER BY L.GroupContactTitle_ID DESC;",
                reader => holders[reader["TitleName"].ToString()] = Convert.ToInt64(reader["Contact_ID"]), "@Id", package.Group_ID);
            foreach (string title in RmfPackage.TeamTitles)
            {
                holders.TryGetValue(title, out long contact);
                package.Team.Add(new RmfTeamMember { Title = title, Contact = package.Contacts.FirstOrDefault(c => c.Id == contact) ?? package.Contacts[0] });
            }
        }

        private static void LoadControls(SQLiteCommand command, RmfPackage package)
        {
            Dictionary<long, long> findings = new Dictionary<long, long>();
            Query(command,
                "SELECT NC.NIST_Control_ID, COUNT(DISTINCT UF.UniqueFinding_ID) AS Findings FROM HardwareGroups HG JOIN UniqueFindings UF ON UF.Hardware_ID = HG.Hardware_ID " +
                "JOIN VulnerabilitiesCCIs VC ON VC.Vulnerability_ID = UF.Vulnerability_ID JOIN NIST_ControlsCCIs NC ON NC.CCI_ID = VC.CCI_ID " +
                "WHERE HG.Group_ID = @Id AND UF.Status = 'Ongoing' GROUP BY NC.NIST_Control_ID;",
                reader => findings[Number(reader["NIST_Control_ID"])] = Number(reader["Findings"]), "@Id", package.Group_ID);
            Query(command,
                "SELECT N.*, L.IsSelected, L.Inheritable, L.IsInherited, L.InheritedFrom, L.ImplementationStatus, L.ImplementationDate, L.ImplementationNotes " +
                "FROM NIST_Controls N LEFT JOIN GroupsNIST_Controls L ON L.NIST_Control_ID = N.NIST_Control_ID AND L.Group_ID = @Id " +
                "ORDER BY N.ControlFamily, N.ControlNumber, N.ControlEnhancement;",
                reader =>
                {
                    ControlRow row = new ControlRow
                    {
                        Id = Convert.ToInt64(reader["NIST_Control_ID"]), ControlNumber = Number(reader["ControlNumber"]),
                        ControlEnhancement = reader["ControlEnhancement"] is DBNull ? (long?)null : Number(reader["ControlEnhancement"])
                    };
                    Fill(row, reader, new[] { "ControlFamily", "ControlTitle", "ControlText", "SupplementalGuidance", "MonitoringFrequency" }.Concat(ControlColumns));
                    findings.TryGetValue(row.Id, out long open);
                    row.OpenFindings = open;
                    package.Controls.Add(row);
                }, "@Id", package.Group_ID);
        }

        private static void LoadAssetTests(SQLiteCommand command, RmfPackage package)
        {
            Query(command,
                "SELECT H.Hardware_ID, H.DisplayedHostName, H.DiscoveredHostName, V.VulnerabilitySource_ID, V.SourceName, V.SourceVersion, V.SourceRelease, R.LastObserved, L.IsCompleted, L.CompletionDate " +
                "FROM HardwareGroups HG JOIN Hardware H ON H.Hardware_ID = HG.Hardware_ID " +
                "LEFT JOIN (SELECT Hardware_ID, VulnerabilitySource_ID, MAX(LastObserved) AS LastObserved FROM UniqueFindings WHERE Hardware_ID IS NOT NULL GROUP BY Hardware_ID, VulnerabilitySource_ID) R " +
                "ON R.Hardware_ID = H.Hardware_ID LEFT JOIN VulnerabilitySources V ON V.VulnerabilitySource_ID = R.VulnerabilitySource_ID " +
                "LEFT JOIN GroupsAssetTesting L ON L.Group_ID = HG.Group_ID AND L.Hardware_ID = H.Hardware_ID AND L.VulnerabilitySource_ID = COALESCE(V.VulnerabilitySource_ID, 0) " +
                "WHERE HG.Group_ID = @Id ORDER BY H.DisplayedHostName COLLATE NOCASE, V.SourceName COLLATE NOCASE;",
                reader =>
                {
                    long source = Number(reader["VulnerabilitySource_ID"]);
                    string release = string.Join(" ", new[] { Labeled("V", reader["SourceVersion"]), Labeled("R", reader["SourceRelease"]) }.Where(t => t.Length > 0));
                    AssetTestRow row = new AssetTestRow
                    {
                        Hardware_ID = Convert.ToInt64(reader["Hardware_ID"]), VulnerabilitySource_ID = source,
                        AssetName = string.IsNullOrWhiteSpace(reader["DisplayedHostName"].ToString()) ? reader["DiscoveredHostName"].ToString() : reader["DisplayedHostName"].ToString(),
                        Testing = source == 0 ? "(no results imported)" : (reader["SourceName"] + (release.Length == 0 ? string.Empty : $" ({release})")),
                        LastResult = Date(reader["LastObserved"])
                    };
                    Fill(row, reader, AssetTestColumns);
                    package.AssetTests.Add(row);
                }, "@Id", package.Group_ID);
        }

        /// <summary>"V2", or nothing for a source without that number (scanners).</summary>
        private static string Labeled(string label, object number)
        {
            string text = number.ToString().Trim();
            return text.Length == 0 || !text.All(char.IsDigit) ? string.Empty : label + text;
        }

        /// <summary>The controls CNSSI 1253 / SP 800-53B asks for at these levels. Some apply to national security systems only.</summary>
        public static HashSet<long> Baseline(string confidentiality, string integrity, string availability, bool isNss)
        {
            return Run(false, command =>
            {
                HashSet<long> controls = new HashSet<long>();
                foreach (var part in new[]
                {
                    new { Name = "Confidentiality", Level = confidentiality, NssColumn = "NSS_Systems_Only" },
                    new { Name = "Integrity", Level = integrity, NssColumn = "NSS_Systems_Only" },
                    new { Name = "Availability", Level = availability, NssColumn = "NSS_SystemsOnly" }
                })
                {
                    Query(command,
                        $"SELECT L.NIST_Control_ID FROM NIST_Controls{part.Name}Levels L JOIN {part.Name}Levels N ON N.{part.Name}Level_ID = L.{part.Name}Level_ID " +
                        $"WHERE N.{part.Name}Level = @Level AND (@Nss = 1 OR L.{part.NssColumn} <> 'True');",
                        reader => controls.Add(Convert.ToInt64(reader["NIST_Control_ID"])), "@Level", part.Level ?? string.Empty, "@Nss", isNss ? 1 : 0);
                }
                return controls;
            });
        }

        // ----- Saving -------------------------------------------------------------------------------------------

        /// <summary>Stores the package. Throws <see cref="InvalidOperationException"/> with a message for the user when something is not valid.</summary>
        public static void Save(RmfPackage package)
        {
            Validate(package);
            List<RmfRow> added = new List<RmfRow>();
            List<RmfContact> addedContacts = new List<RmfContact>();
            try
            {
                Run(true, command =>
                {
                    Save(command, package, added, addedContacts);
                    return 0;
                });
                package.Removed.Clear();
            }
            catch
            {
                // Nothing was stored: the new rows are still new.
                foreach (RmfRow row in added) row.Id = 0;
                foreach (RmfContact contact in addedContacts) contact.Id = 0;
                throw;
            }
        }

        private static void Validate(RmfPackage package)
        {
            if (string.IsNullOrWhiteSpace(package.GroupName))
            { throw new InvalidOperationException("Enter a System Name."); }
            string ditpr = (package.DITPR_DON_Number ?? string.Empty).Trim();
            if (ditpr.Length > 18 || !ditpr.All(c => c >= '0' && c <= '9'))
            { throw new InvalidOperationException("DITPR ID: enter digits only."); }
            foreach (ListTable list in Lists)
            {
                foreach (RmfRow row in list.Rows(package))
                {
                    if (string.IsNullOrWhiteSpace(Text(row, list.Columns[0])) && (row.Id != 0 || !IsEmpty(row, list)))
                    { throw new InvalidOperationException($"A row in the {list.Kind} list has no name. Fill it in, or remove the row."); }
                }
            }
            foreach (InformationTypeRow type in package.InformationTypes)
            {
                foreach (ImpactRow impact in type.Impacts.Where(i => i.IsLevel))
                {
                    impact.Confidentiality = Level(type, impact.Confidentiality);
                    impact.Integrity = Level(type, impact.Integrity);
                    impact.Availability = Level(type, impact.Availability);
                }
            }
        }

        private static string Level(InformationTypeRow type, string text)
        {
            string level = RmfChoices.Levels.FirstOrDefault(l => string.Equals(l, (text ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase));
            if (level == null) throw new InvalidOperationException($"Information type '{type.InfoTypeName}': '{text}' is not an impact level. Use Low, Moderate or High.");
            return level;
        }

        private static bool IsEmpty(RmfRow row, ListTable list)
        {
            return list.Columns.Concat(list.LinkColumns).All(c => !(Property(row, c).GetValue(row, null) is DateTime) && string.IsNullOrWhiteSpace(Text(row, c))) &&
                   (!(row is InformationTypeRow type) || type.Impacts.All(i => string.IsNullOrWhiteSpace(i.Confidentiality + i.Integrity + i.Availability)));
        }

        private static void Save(SQLiteCommand command, RmfPackage package, List<RmfRow> added, List<RmfContact> addedContacts)
        {
            if (Scalar(command, "SELECT COUNT(*) FROM Groups WHERE Group_ID = @Id;", "@Id", package.Group_ID) == 0)
            { throw new InvalidOperationException("This accreditation no longer exists; it was deleted under Configuration Management > Groups."); }
            if (Scalar(command, "SELECT COUNT(*) FROM Groups WHERE GroupName = @Name AND Group_ID <> @Id;", "@Name", package.GroupName.Trim(), "@Id", package.Group_ID) > 0)
            { throw new InvalidOperationException($"Another group is already named '{package.GroupName.Trim()}'."); }
            Update(command, "Groups", "Group_ID", package.Group_ID, package, GroupColumns, DBNull.Value);

            Dictionary<string, long> owners = Owners(command, package.Group_ID);
            CreateOwner(command, owners, package.Group_ID, "StepOneQuestionnaire", "StepOneQuestionnaire_ID", null);
            CreateOwner(command, owners, package.Group_ID, "SystemCategorization", "SystemCategorization_ID",
                "SystemClassification, InformationClassification, InformationReleasability, HasGoverningPolicy, VaryingClearanceRequirements, HasAggregationImpact, IsJointAuthorization, " +
                "InvolvesIntelligenceActivities, InvolvesCryptoActivities, InvolvesCommandAndControl, IsMilitaryCritical, IsBusinessInfo, HasExecutiveOrderProtections, IsNss, CategorizationIsApproved");
            CreateOwner(command, owners, package.Group_ID, "SecurityAssessmentProcedures", "SecurityAssessmentProcedure_ID", "Scope, TestConfiguration, LogisticsSupport, Security");

            Update(command, "StepOneQuestionnaire", "StepOneQuestionnaire_ID", owners["StepOneQuestionnaire_ID"], package, QuestionnaireColumns, DBNull.Value);
            Update(command, "SystemCategorization", "SystemCategorization_ID", owners["SystemCategorization_ID"], package, CategorizationColumns, string.Empty);
            Update(command, "SecurityAssessmentProcedures", "SecurityAssessmentProcedure_ID", owners["SecurityAssessmentProcedure_ID"], package, AssessmentColumns, string.Empty);

            foreach (ListTable list in Lists)
            { SaveList(command, list, package, owners[list.LinkOwner], added); }
            SaveImpacts(command, package, owners["SystemCategorization_ID"]);

            LocationRow baseline = package.Locations.FirstOrDefault(l => l.IsBaselineLocation && l.Id != 0);
            Execute(command, "UPDATE StepOneQuestionnaire SET BaselineLocation_ID = @Location, IsNationalSecuritySystem = @Nss WHERE StepOneQuestionnaire_ID = @Id;",
                "@Location", (object)baseline?.Id ?? DBNull.Value, "@Nss", package.IsNss.ToString(), "@Id", owners["StepOneQuestionnaire_ID"]);
            Execute(command, "UPDATE SystemCategorization SET IsNss = @Nss, HasGoverningPolicy = @Policy, IsJointAuthorization = @Joint WHERE SystemCategorization_ID = @Id;",
                "@Nss", package.IsNss.ToString(), "@Policy", package.Policies.Any(p => p.IsChecked).ToString(), "@Joint", package.JointOrganizations.Any(o => o.IsChecked).ToString(),
                "@Id", owners["SystemCategorization_ID"]);
            Execute(command,
                "UPDATE Groups SET ConfidentialityLevel_ID = (SELECT MIN(ConfidentialityLevel_ID) FROM ConfidentialityLevels WHERE ConfidentialityLevel = @C), " +
                "IntegrityLevel_ID = (SELECT MIN(IntegrityLevel_ID) FROM IntegrityLevels WHERE IntegrityLevel = @I), " +
                "AvailabilityLevel_ID = (SELECT MIN(AvailabilityLevel_ID) FROM AvailabilityLevels WHERE AvailabilityLevel = @A) WHERE Group_ID = @Id;",
                "@C", package.OverallConfidentiality ?? string.Empty, "@I", package.OverallIntegrity ?? string.Empty, "@A", package.OverallAvailability ?? string.Empty, "@Id", package.Group_ID);

            SaveTeam(command, package, addedContacts);
            SaveControls(command, package);
            foreach (AssetTestRow row in package.AssetTests)
            {
                Execute(command, "DELETE FROM GroupsAssetTesting WHERE Group_ID = @Group AND Hardware_ID = @Hardware AND VulnerabilitySource_ID = @Source;",
                    "@Group", package.Group_ID, "@Hardware", row.Hardware_ID, "@Source", row.VulnerabilitySource_ID);
                if (!row.IsCompleted && row.CompletionDate == null) continue;
                // The asset may have been deleted or merged since the page was loaded.
                Execute(command,
                    "INSERT INTO GroupsAssetTesting (Group_ID, Hardware_ID, VulnerabilitySource_ID, IsCompleted, CompletionDate) " +
                    "SELECT @Group, Hardware_ID, @Source, @Completed, @Date FROM Hardware WHERE Hardware_ID = @Hardware;",
                    "@Group", package.Group_ID, "@Hardware", row.Hardware_ID, "@Source", row.VulnerabilitySource_ID, "@Completed", row.IsCompleted.ToString(),
                    "@Date", (object)row.CompletionDate ?? DBNull.Value);
            }
        }

        /// <summary>Creates the accreditation's row in a table the group points to, with the same ID as the group (the Entity Framework model expects that).</summary>
        private static void CreateOwner(SQLiteCommand command, Dictionary<string, long> owners, long groupId, string table, string id, string requiredColumns)
        {
            if (owners[id] != 0 && Scalar(command, $"SELECT COUNT(*) FROM {table} WHERE {id} = @Id;", "@Id", owners[id]) > 0) return;
            string values = requiredColumns == null ? string.Empty : string.Concat(requiredColumns.Split(',').Select(c => ", ''"));
            Execute(command, $"INSERT INTO {table} ({id}{(requiredColumns == null ? string.Empty : ", " + requiredColumns)}) VALUES (@Id{values});", "@Id", groupId);
            Execute(command, $"UPDATE Groups SET {id} = @Id WHERE Group_ID = @Id;", "@Id", groupId);
            owners[id] = groupId;
        }

        private static void SaveList(SQLiteCommand command, ListTable list, RmfPackage package, long owner, List<RmfRow> added)
        {
            Execute(command, $"DELETE FROM {list.Link} WHERE {list.LinkOwner} = @Owner;", "@Owner", owner);
            foreach (RmfRow row in package.Removed.Where(r => r.GetType() == list.Row && r.Id != 0))
            {
                Execute(command, $"DELETE FROM {list.Table} WHERE {list.Id} = @Id AND NOT EXISTS (SELECT 1 FROM {list.Link} WHERE {list.LinkId} = @Id);", "@Id", row.Id);
            }
            foreach (RmfRow row in list.Rows(package))
            {
                if (row.Id == 0)
                {
                    if (IsEmpty(row, list)) continue;
                    command.CommandText = $"INSERT INTO {list.Table} ({string.Join(", ", list.Columns)}) VALUES ({string.Join(", ", list.Columns.Select(c => "@" + c))});";
                    Bind(command, row, list.Columns, string.Empty);
                    command.ExecuteNonQuery();
                    row.Id = Scalar(command, "SELECT last_insert_rowid();");
                    added.Add(row);
                }
                else
                { Update(command, list.Table, list.Id, row.Id, row, list.Columns, string.Empty); }
                if (row is InformationTypeRow type)
                {
                    Execute(command,
                        "UPDATE InformationTypes SET BaselineConfidentiality = @BC, BaselineIntegrity = @BI, BaselineAvailability = @BA, EnhancedConfidentiality = @EC, EnhancedIntegrity = @EI, " +
                        "EnhancedAvailability = @EA WHERE InformationType_ID = @Id;",
                        "@BC", type.Baseline.Confidentiality, "@BI", type.Baseline.Integrity, "@BA", type.Baseline.Availability,
                        "@EC", type.Enhanced.Confidentiality, "@EI", type.Enhanced.Integrity, "@EA", type.Enhanced.Availability, "@Id", row.Id);
                }
                if (!row.IsChecked && !list.OwnRows) continue;
                command.CommandText = $"INSERT INTO {list.Link} ({list.LinkOwner}, {list.LinkId}{string.Concat(list.LinkColumns.Select(c => ", " + c))}) " +
                                      $"VALUES (@LinkOwner, @LinkId{string.Concat(list.LinkColumns.Select(c => ", @" + c))});";
                Bind(command, row, list.LinkColumns, string.Empty);
                command.Parameters.AddWithValue("@LinkOwner", owner);
                command.Parameters.AddWithValue("@LinkId", row.Id);
                command.ExecuteNonQuery();
            }
        }

        private static void SaveImpacts(SQLiteCommand command, RmfPackage package, long categorization)
        {
            Execute(command,
                "DELETE FROM ImpactAdjustments WHERE ImpactAdjustment_ID IN (SELECT ImpactAdjustment_ID FROM SystemCategorizationInformationTypesImpactAdjustments WHERE SystemCategorization_ID = @Id); " +
                "DELETE FROM SystemCategorizationInformationTypesImpactAdjustments WHERE SystemCategorization_ID = @Id;", "@Id", categorization);
            foreach (InformationTypeRow type in package.InformationTypes.Where(t => t.Id != 0 && t.IsChecked))
            {
                ImpactRow a = type.Adjusted, j = type.Justification;
                if (string.IsNullOrWhiteSpace(a.Confidentiality + a.Integrity + a.Availability + j.Confidentiality + j.Integrity + j.Availability)) continue;
                Execute(command,
                    "INSERT INTO ImpactAdjustments (AdjustedConfidentiality, AdjustedConfidentialityJustification, AdjustedIntegrity, AdjustedIntegrityJustification, " +
                    "AdjustedAvailability, AdjustedAvailabilityJustification) VALUES (@C, @CJ, @I, @IJ, @A, @AJ); " +
                    "INSERT INTO SystemCategorizationInformationTypesImpactAdjustments (SystemCategorization_ID, InformationType_ID, ImpactAdjustment_ID) VALUES (@Id, @Type, last_insert_rowid());",
                    "@C", a.Confidentiality, "@CJ", j.Confidentiality ?? string.Empty, "@I", a.Integrity, "@IJ", j.Integrity ?? string.Empty,
                    "@A", a.Availability, "@AJ", j.Availability ?? string.Empty, "@Id", categorization, "@Type", type.Id);
            }
        }

        private static void SaveTeam(SQLiteCommand command, RmfPackage package, List<RmfContact> addedContacts)
        {
            foreach (RmfContact contact in package.Contacts.Skip(1).Where(c => c.Id == 0))
            {
                Execute(command, "INSERT INTO Contacts (ContactFirstName, ContactLastName, ContactEmail, ContactPhone) VALUES (@First, @Last, @Email, @Phone);",
                    "@First", contact.ContactFirstName, "@Last", contact.ContactLastName, "@Email", contact.ContactEmail, "@Phone", contact.ContactPhone ?? string.Empty);
                contact.Id = Scalar(command, "SELECT last_insert_rowid();");
                addedContacts.Add(contact);
            }
            foreach (RmfTeamMember member in package.Team)
            {
                Execute(command,
                    "DELETE FROM GroupsContactsTitles WHERE Group_ID = @Group AND Title_ID IN (SELECT Title_ID FROM Titles WHERE TitleName = @Title); " +
                    "INSERT INTO GroupsContactsTitles (Group_ID, Contact_ID, Title_ID) SELECT @Group, Contact_ID, (SELECT Title_ID FROM Titles WHERE TitleName = @Title) FROM Contacts WHERE Contact_ID = @Contact;",
                    "@Group", package.Group_ID, "@Title", member.Title, "@Contact", member.Contact?.Id ?? 0);
            }
        }

        private static void SaveControls(SQLiteCommand command, RmfPackage package)
        {
            Execute(command, "DELETE FROM GroupsNIST_Controls WHERE Group_ID = @Id;", "@Id", package.Group_ID);
            command.CommandText = $"INSERT INTO GroupsNIST_Controls (Group_ID, NIST_Control_ID, {string.Join(", ", ControlColumns)}) VALUES (@Group, @Control, {string.Join(", ", ControlColumns.Select(c => "@" + c))});";
            foreach (ControlRow row in package.Controls)
            {
                // A control outside the set keeps what was entered for it.
                if (!row.IsSelected && !row.Inheritable && !row.IsInherited && row.ImplementationDate == null &&
                    string.IsNullOrWhiteSpace(row.InheritedFrom + row.ImplementationStatus + row.ImplementationNotes)) continue;
                Bind(command, row, ControlColumns, DBNull.Value);
                command.Parameters.AddWithValue("@Group", package.Group_ID);
                command.Parameters.AddWithValue("@Control", row.Id);
                command.ExecuteNonQuery();
            }
            command.Parameters.Clear();
        }

        // ----- Shared -------------------------------------------------------------------------------------------

        /// <summary>True when another accreditation has ticked this row of a shared list (removing it would take it away there too).</summary>
        public static bool IsUsedElsewhere(RmfRow row, long groupId)
        {
            ListTable list = Lists.First(l => l.Row == row.GetType());
            return row.Id != 0 && Run(false, command => Scalar(command,
                $"SELECT COUNT(*) FROM {list.Link} WHERE {list.LinkId} = @Id AND {list.LinkOwner} <> COALESCE({OwnerSql(list.LinkOwner)}, 0);", "@Id", row.Id, "@Group_ID", groupId)) > 0;
        }

        /// <summary>Everything that is saved, as one text: differs from an earlier one when there are changes to save.</summary>
        public static string Snapshot(RmfPackage package)
        {
            StringBuilder text = new StringBuilder();
            Action<object, IEnumerable<string>> add = (target, columns) =>
            {
                foreach (string column in columns) text.Append(Text(target, column)).Append('\u001f');
                text.Append('\n');
            };
            add(package, GroupColumns.Concat(QuestionnaireColumns).Concat(CategorizationColumns).Concat(AssessmentColumns)
                .Concat(new[] { "OverallConfidentiality", "OverallIntegrity", "OverallAvailability" }));
            foreach (ListTable list in Lists)
            {
                text.Append(list.Table).Append('\n');
                foreach (RmfRow row in list.Rows(package))
                {
                    text.Append(row.Id).Append(row.IsChecked);
                    add(row, list.Columns.Concat(list.LinkColumns));
                    if (row is LocationRow location) text.Append(location.IsBaselineLocation);
                    if (!(row is InformationTypeRow type)) continue;
                    foreach (ImpactRow impact in type.Impacts) add(impact, new[] { "Confidentiality", "Integrity", "Availability" });
                }
            }
            foreach (RmfContact contact in package.Contacts.Where(c => c.Id == 0)) text.Append(contact).Append('\n');
            foreach (RmfTeamMember member in package.Team) text.Append(member.Contact?.Id).Append(member.Contact).Append('\n');
            foreach (ControlRow row in package.Controls) add(row, ControlColumns);
            foreach (AssetTestRow row in package.AssetTests) add(row, AssetTestColumns);
            return text.ToString();
        }

        private static Dictionary<string, long> Owners(SQLiteCommand command, long groupId)
        {
            Dictionary<string, long> owners = new Dictionary<string, long> { { "Group_ID", groupId } };
            Query(command, "SELECT StepOneQuestionnaire_ID, SystemCategorization_ID, SecurityAssessmentProcedure_ID FROM Groups WHERE Group_ID = @Id;", reader =>
            {
                foreach (string column in new[] { "StepOneQuestionnaire_ID", "SystemCategorization_ID", "SecurityAssessmentProcedure_ID" })
                { owners[column] = Number(reader[column]); }
            }, "@Id", groupId);
            return owners;
        }

        private static PropertyInfo Property(object target, string name)
        { return target.GetType().GetProperty(name) ?? throw new MissingMemberException(target.GetType().Name, name); }

        private static string Text(object target, string column)
        {
            object value = Property(target, column).GetValue(target, null);
            return value is bool flag ? (flag ? "True" : string.Empty) : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static void Blank(object target, IEnumerable<string> columns)
        {
            foreach (PropertyInfo property in columns.Select(c => Property(target, c)).Where(p => p.PropertyType == typeof(string)))
            { property.SetValue(target, string.Empty, null); }
        }

        private static void Fill(object target, SQLiteDataReader reader, IEnumerable<string> columns)
        {
            foreach (string column in columns)
            {
                PropertyInfo property = Property(target, column);
                object value = reader[column];
                property.SetValue(target, property.PropertyType == typeof(bool) ? string.Equals(value.ToString(), "True", StringComparison.OrdinalIgnoreCase)
                    : property.PropertyType == typeof(DateTime?) ? Date(value)
                    : (object)value.ToString(), null);
            }
        }

        private static long Number(object value)
        { return value is DBNull ? 0 : Convert.ToInt64(value); }

        /// <summary>Dates are stored as ticks; a calculated column arrives as the number.</summary>
        private static DateTime? Date(object value)
        { return value is DBNull ? (DateTime?)null : value is DateTime date ? date : new DateTime(Convert.ToInt64(value)); }

        private static void Bind(SQLiteCommand command, object source, IEnumerable<string> columns, object blank)
        {
            command.Parameters.Clear();
            foreach (string column in columns)
            {
                object value = Property(source, column).GetValue(source, null);
                if (value is bool flag) value = flag ? "True" : "False";
                else if (value is string text) value = string.IsNullOrWhiteSpace(text) ? blank : text.Trim();
                else if (value == null) value = Property(source, column).PropertyType == typeof(string) ? blank : DBNull.Value;
                command.Parameters.AddWithValue("@" + column, value);
            }
        }

        private static void Update(SQLiteCommand command, string table, string id, long idValue, object source, string[] columns, object blank)
        {
            command.CommandText = $"UPDATE {table} SET {string.Join(", ", columns.Select(c => $"{c} = @{c}"))} WHERE {id} = @RowId;";
            Bind(command, source, columns, blank);
            command.Parameters.AddWithValue("@RowId", idValue);
            command.ExecuteNonQuery();
        }

        private static void Prepare(SQLiteCommand command, string sql, object[] parameters)
        {
            command.CommandText = sql;
            command.Parameters.Clear();
            for (int i = 0; i < parameters.Length; i += 2)
            { command.Parameters.AddWithValue((string)parameters[i], parameters[i + 1] ?? DBNull.Value); }
        }

        private static void Execute(SQLiteCommand command, string sql, params object[] parameters)
        {
            Prepare(command, sql, parameters);
            command.ExecuteNonQuery();
        }

        private static long Scalar(SQLiteCommand command, string sql, params object[] parameters)
        {
            Prepare(command, sql, parameters);
            return Convert.ToInt64(command.ExecuteScalar());
        }

        private static void Query(SQLiteCommand command, string sql, Action<SQLiteDataReader> row, params object[] parameters)
        {
            Prepare(command, sql, parameters);
            using (SQLiteDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                { row(reader); }
            }
        }

        private static T Run<T>(bool writes, Func<SQLiteCommand, T> action)
        {
            try
            {
                using (SQLiteConnection connection = new SQLiteConnection(DatabaseBuilder.databaseConnection))
                {
                    connection.Open();
                    using (SQLiteCommand command = connection.CreateCommand())
                    {
                        command.CommandText = "PRAGMA busy_timeout = 3000;";
                        command.ExecuteNonQuery();
                        if (!writes) return action(command);
                        using (SQLiteTransaction transaction = connection.BeginTransaction())
                        {
                            command.Transaction = transaction;
                            T result = action(command);
                            transaction.Commit();
                            return result;
                        }
                    }
                }
            }
            catch (InvalidOperationException)
            { throw; }
            catch (Exception exception)
            {
                LogWriter.LogErrorWithDebug("The RMF page could not read or save its data.", exception);
                bool busy = exception is SQLiteException sqlite && (sqlite.ResultCode == SQLiteErrorCode.Busy || sqlite.ResultCode == SQLiteErrorCode.Locked);
                throw new InvalidOperationException(busy ? "The database is busy (an import may be running). Try again when it is done."
                    : "The RMF data could not be read or saved: " + exception.Message, exception);
            }
        }
    }
}
