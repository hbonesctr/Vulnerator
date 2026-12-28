using System;
using System.Collections.Generic;
using System.ComponentModel;
using Vulnerator.Model.Entity;

namespace Vulnerator.Model.Rmf
{
    /// <summary>A row in one of the RMF page's lists. Property names match the database columns they are stored in.</summary>
    public abstract class RmfRow : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>The database ID; 0 until the row is saved.</summary>
        public long Id { get; set; }

        /// <summary>Applies to this accreditation.</summary>
        public bool IsChecked { get; set; }

        protected void Raise(string property)
        { PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property)); }
    }

    public sealed class OverlayRow : RmfRow
    { public string OverlayName { get; set; } }

    public sealed class PolicyRow : RmfRow
    { public string GoverningPolicyName { get; set; } }

    public sealed class InterconnectedSystemRow : RmfRow
    { public string InterconnectedSystemName { get; set; } }

    public sealed class JointOrganizationRow : RmfRow
    { public string JointAuthorizationOrganizationName { get; set; } }

    public sealed class ReferenceRow : RmfRow
    { public string TestReferenceName { get; set; } }

    public sealed class EncryptionRow : RmfRow
    {
        public string EncryptionTechnique { get; set; }
        public string KeyManagement { get; set; }
    }

    public sealed class ExternalServiceRow : RmfRow
    {
        public string ExternalSecurityService { get; set; }
        public string ServiceDescription { get; set; }
        public string SecurityRequirementsDescription { get; set; }
        public string RiskDetermination { get; set; }
    }

    public sealed class ConnectivityRow : RmfRow
    {
        public string ConnectivityName { get; set; }
        public bool HasOwnCircuit { get; set; }
        public string CommandCommunicationsSecurityDesignatorNumber { get; set; }
        public string CommandCommunicationsSecurityDesignatorLocation { get; set; }
        public string CommandCommunicationsSecurityDesignatorSupport { get; set; }
    }

    public sealed class ConditionRow : RmfRow
    {
        public string AuthorizationCondition { get; set; }
        public DateTime? AuthorizationConditionCompletionDate { get; set; }
        public bool AuthorizationConditionIsCompleted { get; set; }
    }

    public sealed class PendingItemRow : RmfRow
    {
        public string AuthorizationToConnectOrInterim_ATC_PendingItem { get; set; }
        public DateTime? AuthorizationToConnectOrInterim_ATC_PendingItemDueDate { get; set; }
    }

    public sealed class LocationRow : RmfRow
    {
        public string LocationName { get; set; }
        public string StreetAddressOne { get; set; }
        public string StreeAddressTwo { get; set; }
        public string BuildingNumber { get; set; }
        public string FloorNumber { get; set; }
        public string RoomNumber { get; set; }
        public string City { get; set; }
        public string State { get; set; }
        public string Country { get; set; }
        public string ZipCode { get; set; }
        public string APO_FPO { get; set; }
        public DateTime? OSS_AccreditationDate { get; set; }
        public bool IsBaselineLocation { get; set; }
        public bool IsDeploymentLocation { get; set; }
        public bool IsTestLocation { get; set; }
    }

    /// <summary>An information type (NIST SP 800-60) with its impact levels and this system's changes to them.</summary>
    public sealed class InformationTypeRow : RmfRow
    {
        public InformationTypeRow()
        {
            Impacts = new List<ImpactRow> { Baseline, Enhanced, Adjusted, Justification };
            foreach (ImpactRow impact in Impacts)
            { impact.PropertyChanged += (sender, e) => Raise(nameof(Impacts)); }
        }

        public string InfoTypeIdentifier { get; set; }
        public string InfoTypeName { get; set; }

        /// <summary>How the type applies to this system.</summary>
        public string Description { get; set; }

        public List<ImpactRow> Impacts { get; }
        public ImpactRow Baseline { get; } = new ImpactRow("Provisional", true);
        public ImpactRow Enhanced { get; } = new ImpactRow("Enhanced", true);
        public ImpactRow Adjusted { get; } = new ImpactRow("Adjusted for this system", true);
        public ImpactRow Justification { get; } = new ImpactRow("Reason for the adjustment", false);
    }

    public sealed class ImpactRow : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public ImpactRow(string key, bool isLevel)
        {
            Key = key;
            IsLevel = isLevel;
        }

        public string Key { get; }

        /// <summary>True for Low / Moderate / High, false for free text.</summary>
        public bool IsLevel { get; }

        public string[] Levels => IsLevel ? RmfChoices.Levels : new string[0];
        public string Confidentiality { get; set; }
        public string Integrity { get; set; }
        public string Availability { get; set; }
    }

    /// <summary>A NIST SP 800-53 control and how this system implements it. The check box is for Bulk Process only.</summary>
    public sealed class ControlRow : RmfRow, ITickable
    {
        public string ControlFamily { get; set; }
        public long ControlNumber { get; set; }
        public long? ControlEnhancement { get; set; }
        public string ControlTitle { get; set; }
        public string ControlText { get; set; }
        public string SupplementalGuidance { get; set; }
        public string MonitoringFrequency { get; set; }
        public long OpenFindings { get; set; }

        /// <summary>In the system's control set.</summary>
        public bool IsSelected { get; set; }
        public bool Inheritable { get; set; }
        public bool IsInherited { get; set; }
        public string InheritedFrom { get; set; }
        public string ImplementationStatus { get; set; }
        public DateTime? ImplementationDate { get; set; }
        public string ImplementationNotes { get; set; }

        public string Name => $"{ControlFamily}-{ControlNumber}" + (ControlEnhancement > 0 ? $"({ControlEnhancement})" : string.Empty);
    }

    /// <summary>One kind of testing (a STIG, a scan) that applies to an asset. The check box is for Bulk Process only.</summary>
    public sealed class AssetTestRow : RmfRow, ITickable
    {
        public long Hardware_ID { get; set; }
        public long VulnerabilitySource_ID { get; set; }
        public string AssetName { get; set; }
        public string Testing { get; set; }
        public DateTime? LastResult { get; set; }
        public bool IsCompleted { get; set; }
        public DateTime? CompletionDate { get; set; }
    }

    public sealed class RmfContact
    {
        public long Id { get; set; }
        public string ContactFirstName { get; set; }
        public string ContactLastName { get; set; }
        public string ContactEmail { get; set; }
        public string ContactPhone { get; set; }
        public override string ToString()
        { return ContactLastName == null ? "(none)" : $"{ContactLastName}, {ContactFirstName} ({ContactEmail})"; }
    }

    /// <summary>A position on the RMF team and who holds it.</summary>
    public sealed class RmfTeamMember : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        public string Title { get; set; }
        public RmfContact Contact { get; set; }
    }

    public sealed class RmfAccreditation
    {
        public long Group_ID { get; set; }
        public string GroupName { get; set; }
        public override string ToString() { return GroupName; }
    }
}
