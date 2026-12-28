using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Vulnerator.Model.Entity
{
    /// <summary>An information type the system handles, with how it applies.</summary>
    public class SystemCategorizationInformationType : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long SystemCategorizationInformationTypeImpactAdjustment_ID { get; set; }

        public long SystemCategorization_ID { get; set; }

        public long InformationType_ID { get; set; }

        [Required(AllowEmptyStrings = true)]
        [StringLength(500)]
        public string Description { get; set; }

        [ForeignKey("SystemCategorization_ID")]
        public virtual SystemCategorization SystemCategorization { get; set; }

        [ForeignKey("InformationType_ID")]
        public virtual InformationType InformationType { get; set; }
    }
}
