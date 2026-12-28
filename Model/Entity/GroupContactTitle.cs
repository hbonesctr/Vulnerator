using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Vulnerator.Model.Entity
{
    /// <summary>A contact who holds a title (Program Manager, ISSM, ...) for a group.</summary>
    public class GroupContactTitle : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long GroupContactTitle_ID { get; set; }

        public long Group_ID { get; set; }

        public long Contact_ID { get; set; }

        public long Title_ID { get; set; }

        [ForeignKey("Group_ID")]
        public virtual Group Group { get; set; }

        [ForeignKey("Contact_ID")]
        public virtual Contact Contact { get; set; }

        [ForeignKey("Title_ID")]
        public virtual Title Title { get; set; }
    }
}
