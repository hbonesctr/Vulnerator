using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Vulnerator.Model.Entity
{
    /// <summary>The system's change to an information type's impact levels.</summary>
    public class SystemCategorizationInformationTypeImpactAdjustment : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long SystemCategorizationInformationTypeImpactAdjustment_ID { get; set; }

        public long SystemCategorization_ID { get; set; }

        public long InformationType_ID { get; set; }

        public long ImpactAdjustment_ID { get; set; }

        [ForeignKey("SystemCategorization_ID")]
        public virtual SystemCategorization SystemCategorization { get; set; }

        [ForeignKey("InformationType_ID")]
        public virtual InformationType InformationType { get; set; }

        [ForeignKey("ImpactAdjustment_ID")]
        public virtual ImpactAdjustment ImpactAdjustment { get; set; }
    }
}
