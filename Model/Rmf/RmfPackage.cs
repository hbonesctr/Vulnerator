using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;

namespace Vulnerator.Model.Rmf
{
    /// <summary>
    /// Everything the RMF page shows for one accreditation. Simple properties have the names of the database columns they
    /// are stored in; <see cref="DataAccess.RmfPackageEditor"/> loads and saves them.
    /// </summary>
    public sealed class RmfPackage : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>The title as the page shows it and as the Titles table names it, in the layout's order.</summary>
        public static readonly string[] TeamTitles =
        {
            "Program Manager", "Information System Security Manager", "Information System Security Engineer", "Authorizing Official",
            "(Functional) Security Control Assessor", "Validator", "Information System Owner", "User Representative",
            "Package Submitting Office Representative", "(F/N)AO CSA", "(F)SCA Liaison"
        };

        public RmfPackage()
        {
            Locations.CollectionChanged += (sender, e) =>
            {
                foreach (LocationRow row in (e.NewItems ?? new LocationRow[0]).Cast<LocationRow>())
                { row.PropertyChanged += LocationChanged; }
            };
        }

        /// <summary>Only one location is the baseline, and a location with a use belongs to the system.</summary>
        private void LocationChanged(object sender, PropertyChangedEventArgs e)
        {
            LocationRow row = (LocationRow)sender;
            if (e.PropertyName == nameof(LocationRow.IsBaselineLocation) && row.IsBaselineLocation)
            {
                foreach (LocationRow other in Locations.Where(l => l != row)) other.IsBaselineLocation = false;
                row.IsChecked = true;
            }
            if (e.PropertyName == nameof(LocationRow.IsDeploymentLocation) && row.IsDeploymentLocation || e.PropertyName == nameof(LocationRow.IsTestLocation) && row.IsTestLocation)
            { row.IsChecked = true; }
        }

        // Groups
        public long Group_ID { get; set; }
        public string GroupName { get; set; }
        public string GroupAcronym { get; set; }
        public string AccreditationVersion { get; set; }
        public string Accreditation_eMASS_ID { get; set; }

        // StepOneQuestionnaire
        public string RegistrationType { get; set; }
        public string SystemType { get; set; }
        public string DITPR_DON_Number { get; set; }
        public string DOD_IT_RegistrationNumber { get; set; }
        public string DVS_Site { get; set; }
        public string LogicalAccess { get; set; }
        public string PhysicalAccess { get; set; }
        public string AV_Scan { get; set; }
        public string DODIN_ConnectionPeriodicity { get; set; }
        public string PPSM_RegistrationNumber { get; set; }
        public DateTime? PPSM_RegistrationDate { get; set; }
        public bool IsTypeAuthorization { get; set; }
        public string InstallationNameOrOwningOrganization { get; set; }
        public string SecurityPlanApprovalStatus { get; set; }
        public DateTime? SecurityPlanApprovalDate { get; set; }
        public string AuthorizationStatus { get; set; }
        public DateTime? AuthorizationDate { get; set; }
        public bool HasAuthorizationDocumentation { get; set; }
        public DateTime? AuthorizationTerminationDate { get; set; }
        public string RMF_Activity { get; set; }
        public DateTime? AssessmentCompletionDate { get; set; }
        public string AuthorizationTermsAndConditions { get; set; }
        public string AdditionalAuthorizationRequirements { get; set; }
        public bool IsReportableToFISMA { get; set; }
        public bool IsReportableToERS { get; set; }
        public bool IsSecurityReviewCompleted { get; set; }
        public DateTime? SecurityReviewDate { get; set; }
        public bool IsPIA_Required { get; set; }
        public DateTime? PIA_Date { get; set; }
        public bool Is_eAuthenticationRiskAssessmentRequired { get; set; }
        public DateTime? eAuthenticationRiskAssessmentDate { get; set; }
        public bool IsContingencyPlanRequired { get; set; }
        public bool IsContingencyPlanTested { get; set; }
        public DateTime? ContingencyPlanTestDate { get; set; }
        public string MissionCriticality { get; set; }
        public string GoverningMissionArea { get; set; }
        public string DOD_Component { get; set; }
        public string ACQ_Category { get; set; }
        public string SoftwareCategory { get; set; }
        public string ACQ_Phase { get; set; }
        public string SystemOwnershipAndControl { get; set; }
        public string OtherInformation { get; set; }
        public DateTime? AuthorizationToConnectOrInterim_ATC_GrantedDate { get; set; }
        public DateTime? AuthorizationToConnectOrInterim_ATC_ExpirationDate { get; set; }
        public string AuthorizationToConnectOrInterim_ATC_CND_ServiceProvider { get; set; }

        // SystemCategorization
        public string SystemClassification { get; set; }
        public string InformationClassification { get; set; }
        public string InformationReleasability { get; set; }
        public bool VaryingClearanceRequirements { get; set; }
        public string ClearanceRequirementDescription { get; set; }
        public bool HasAggregationImpact { get; set; }
        public bool InvolvesIntelligenceActivities { get; set; }
        public bool InvolvesCryptoActivities { get; set; }
        public bool InvolvesCommandAndControl { get; set; }
        public bool InvolvesWeaponsSystem { get; set; }
        public bool IsMilitaryCritical { get; set; }
        public bool IsBusinessInfo { get; set; }
        public bool HasExecutiveOrderProtections { get; set; }
        public bool CategorizationIsApproved { get; set; }

        // SecurityAssessmentProcedures
        public string Background { get; set; }
        public string Scope { get; set; }

        /// <summary>
        /// 44 U.S.C. 3552(b)(6): a mission-critical system does not count when it is used for routine administrative and
        /// business applications; the other criteria count on their own.
        /// </summary>
        public bool IsNss => InvolvesIntelligenceActivities || InvolvesCryptoActivities || InvolvesCommandAndControl || InvolvesWeaponsSystem ||
                             IsMilitaryCritical && !IsBusinessInfo || HasExecutiveOrderProtections;

        public string NssDetermination => "NSS Determination: " + (IsNss ? "National Security System" : "Not a National Security System");

        /// <summary>The highest level of the ticked information types; picked by hand while none is ticked.</summary>
        public string OverallConfidentiality { get; set; }
        public string OverallIntegrity { get; set; }
        public string OverallAvailability { get; set; }
        public bool PicksOverallByHand { get; set; } = true;

        public List<RmfTeamMember> Team { get; set; } = new List<RmfTeamMember>();

        /// <summary>Everyone in the database, after an empty entry.</summary>
        public ObservableCollection<RmfContact> Contacts { get; set; } = new ObservableCollection<RmfContact>();

        public ObservableCollection<OverlayRow> Overlays { get; } = new ObservableCollection<OverlayRow>();
        public ObservableCollection<PolicyRow> Policies { get; } = new ObservableCollection<PolicyRow>();
        public ObservableCollection<InterconnectedSystemRow> InterconnectedSystems { get; } = new ObservableCollection<InterconnectedSystemRow>();
        public ObservableCollection<JointOrganizationRow> JointOrganizations { get; } = new ObservableCollection<JointOrganizationRow>();
        public ObservableCollection<EncryptionRow> EncryptionTechniques { get; } = new ObservableCollection<EncryptionRow>();
        public ObservableCollection<LocationRow> Locations { get; } = new ObservableCollection<LocationRow>();
        public ObservableCollection<ConditionRow> Conditions { get; } = new ObservableCollection<ConditionRow>();
        public ObservableCollection<ExternalServiceRow> ExternalServices { get; } = new ObservableCollection<ExternalServiceRow>();
        public ObservableCollection<ConnectivityRow> Connectivities { get; } = new ObservableCollection<ConnectivityRow>();
        public ObservableCollection<PendingItemRow> PendingItems { get; } = new ObservableCollection<PendingItemRow>();
        public ObservableCollection<ReferenceRow> References { get; } = new ObservableCollection<ReferenceRow>();
        public ObservableCollection<InformationTypeRow> InformationTypes { get; } = new ObservableCollection<InformationTypeRow>();
        public List<ControlRow> Controls { get; } = new List<ControlRow>();
        public List<AssetTestRow> AssetTests { get; } = new List<AssetTestRow>();

        /// <summary>Saved rows taken out of a list; saving deletes them, unless another accreditation uses them.</summary>
        public List<RmfRow> Removed { get; } = new List<RmfRow>();

        /// <summary>Adds the information types' rows and keeps the overall category up to date with them.</summary>
        public void AddInformationType(InformationTypeRow row)
        {
            row.PropertyChanged += (sender, e) =>
            {
                if (e.PropertyName == nameof(RmfRow.IsChecked) || e.PropertyName == nameof(InformationTypeRow.Impacts)) UpdateCategory();
            };
            InformationTypes.Add(row);
        }

        /// <summary>The high-water mark (FIPS 199 / CNSSI 1253): an adjusted level replaces the enhanced one, which replaces the provisional one.</summary>
        public void UpdateCategory()
        {
            List<InformationTypeRow> applicable = InformationTypes.Where(t => t.IsChecked).ToList();
            PicksOverallByHand = applicable.Count == 0;
            if (applicable.Count == 0) return;
            OverallConfidentiality = Highest(applicable, i => i.Confidentiality);
            OverallIntegrity = Highest(applicable, i => i.Integrity);
            OverallAvailability = Highest(applicable, i => i.Availability);
        }

        private static string Highest(IEnumerable<InformationTypeRow> types, Func<ImpactRow, string> level)
        {
            int highest = types.Select(t => new[] { t.Adjusted, t.Enhanced, t.Baseline }.Select(level).FirstOrDefault(l => !string.IsNullOrWhiteSpace(l)))
                .Select(l => Math.Max(0, Array.FindIndex(RmfChoices.Levels, x => string.Equals(x, l?.Trim(), StringComparison.OrdinalIgnoreCase))))
                .Max();
            return RmfChoices.Levels[highest];
        }

        /// <summary>Where the package stands, for the Authorize step.</summary>
        public string Summary
        {
            get
            {
                List<ControlRow> selected = Controls.Where(c => c.IsSelected).ToList();
                int done = selected.Count(c => c.ImplementationStatus == "Implemented" || c.ImplementationStatus == "Not Applicable" ||
                                               c.ImplementationStatus == "Inherited" || c.ImplementationStatus == "Manually Inherited");
                string category = string.Join(" / ", new[] { OverallConfidentiality, OverallIntegrity, OverallAvailability }.Select(l => string.IsNullOrEmpty(l) ? "not set" : l));
                return string.Join(Environment.NewLine,
                    $"Security category (confidentiality / integrity / availability): {category}",
                    $"Controls in the control set: {selected.Count}, of which {done} implemented, inherited or not applicable and {selected.Count - done} still open",
                    $"Controls with open findings: {selected.Count(c => c.OpenFindings > 0)}",
                    $"Asset testing completed: {AssetTests.Count(t => t.IsCompleted)} of {AssetTests.Count}",
                    $"Authorization conditions still open: {Conditions.Count(c => !c.AuthorizationConditionIsCompleted)} of {Conditions.Count}");
            }
        }
    }
}
