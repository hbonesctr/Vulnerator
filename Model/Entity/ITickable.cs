namespace Vulnerator.Model.Entity
{
    /// <summary>A record with a check box in its list (Delete, Merge and Bulk Process act on the ticked records).</summary>
    public interface ITickable
    {
        bool IsChecked { get; set; }
    }
}
