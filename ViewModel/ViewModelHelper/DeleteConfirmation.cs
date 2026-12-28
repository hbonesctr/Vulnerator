using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Vulnerator.ViewModel.ViewModelHelper
{
    /// <summary>Asks before records are deleted, naming them (the first few when there are many).</summary>
    public static class DeleteConfirmation
    {
        private const int NamesShown = 10;

        /// <param name="kind">What is deleted, for example "group(s)".</param>
        /// <param name="names">The records to delete.</param>
        /// <param name="consequence">What goes with them.</param>
        public static bool Ask(string title, string kind, IEnumerable<string> names, string consequence)
        {
            List<string> all = names.Select(n => string.IsNullOrWhiteSpace(n) ? "(no name)" : n).ToList();
            string list = string.Join("\n", all.Take(NamesShown).Select(n => "  - " + n));
            if (all.Count > NamesShown)
            { list += $"\n  ... and {all.Count - NamesShown} more"; }
            return MessageBox.Show($"Delete {all.Count} {kind}?\n\n{list}\n\n{consequence} This cannot be undone.", title,
                       MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
        }
    }
}
