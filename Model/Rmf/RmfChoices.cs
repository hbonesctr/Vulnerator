namespace Vulnerator.Model.Rmf
{
    /// <summary>What the drop-downs of the RMF page offer (the values eMASS uses). An empty entry clears the field.</summary>
    public static class RmfChoices
    {
        public static string[] Levels { get; } = { "", "Low", "Moderate", "High" };
        public static string[] RegistrationTypes { get; } = { "", "Assess and Authorize", "Assess Only", "Guest", "Regular", "Functional", "Cloud Service Provider", "Common Control Provider", "Authorization To Use" };
        public static string[] SystemTypes { get; } = { "", "IS Major Application", "IS Enclave", "Platform IT System", "Platform IT" };
        public static string[] AccessControls { get; } = { "", "Restricted", "Limited", "Unrestricted" };
        public static string[] Periodicities { get; } = { "", "Continuous", "Daily", "Weekly", "Monthly", "Quarterly", "Annually", "As required", "Never" };
        public static string[] PlanApprovals { get; } = { "", "Approved", "Not Yet Approved", "Denied" };
        public static string[] AuthorizationStatuses { get; } =
        {
            "", "Authorization to Operate (ATO)", "Authorization to Operate with Conditions (ATO w/Conditions)", "Interim Authorization to Test (IATT)",
            "Denied Authorization to Operate (DATO)", "Not Yet Authorized", "Decommissioned"
        };
        public static string[] Activities { get; } =
        {
            "", "Initiate and plan cybersecurity Assessment Authorization", "Implement and validate assigned security controls",
            "Make assessment determination and authorization decision", "Maintain ATO and conduct reviews", "Decommission"
        };
        public static string[] Criticalities { get; } = { "", "Mission Critical (MC)", "Mission Essential (ME)", "Mission Support (MS)" };
        public static string[] MissionAreas { get; } = { "", "Business MA (BMA)", "Enterprise Information Environment MA (EIEMA)", "Warfighting MA (WMA)", "DoD portion of the Intelligence MA (DIMA)" };
        public static string[] AcquisitionCategories { get; } = { "", "I", "II", "III", "IV", "Not applicable" };
        public static string[] AcquisitionPhases { get; } = { "", "Pre-Milestone A", "Post-Milestone A", "Post-Milestone B", "Post-Milestone C", "Post-Full Rate Production", "Operations and Support", "Not applicable" };
        public static string[] SoftwareCategories { get; } = { "", "Commercial Off-The-Shelf Software (COTS)", "Government Off-The-Shelf Software (GOTS)", "Custom", "Mixed" };
        public static string[] Ownerships { get; } =
        {
            "", "DoD owned and DoD operated", "DoD owned and contractor operated", "Contractor owned and contractor operated for DoD", "Partnered", "Other"
        };
        public static string[] Classifications { get; } = { "", "Unclassified", "CUI", "Confidential", "Secret", "Top Secret", "Top Secret / SCI" };
        public static string[] Releasabilities { get; } = { "", "Public release", "FEDCON", "FED ONLY", "NOFORN", "REL TO", "Other" };
        public static string[] ImplementationStatuses { get; } = { "", "Planned", "Implemented", "Inherited", "Manually Inherited", "Not Applicable" };
        public static string[] ConnectivityTypes { get; } = { "", "NIPRNet", "SIPRNet", "DREN", "SDREN", "Internet", "Standalone", "Other" };
    }
}
