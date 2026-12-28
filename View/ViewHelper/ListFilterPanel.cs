using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using MahApps.Metro.Controls;

namespace Vulnerator.View.ViewHelper
{
    /// <summary>
    /// The Filter panel beside a list: text boxes and drop-downs that narrow what the list shows (a row must match all of
    /// them). The filter stays on when the list is reloaded after an edit or import. The drop-downs offer the values found in the list.
    /// </summary>
    public sealed class ListFilterPanel : StackPanel
    {
        public const string Any = "(any)";
        public const string Blank = "(blank)";

        private sealed class Criterion
        {
            public ComboBox Choice;
            public Func<object, IEnumerable<string>> Values;
            public TextBox Text;
            public Func<object, string, bool> Matches;
        }

        private static readonly DependencyProperty ListItemsProperty = DependencyProperty.Register("ListItems", typeof(IEnumerable), typeof(ListFilterPanel),
            new PropertyMetadata(null, (d, e) => ((ListFilterPanel)d).ListReplaced()));

        public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register("Header", typeof(string), typeof(ListFilterPanel), new PropertyMetadata("Filter"));

        /// <summary>For the expander's header: "Filter", or "Filter (on)" while some rows may be hidden.</summary>
        public string Header
        {
            get { return (string)GetValue(HeaderProperty); }
            private set { SetValue(HeaderProperty, value); }
        }

        private readonly List<Criterion> criteria = new List<Criterion>();
        private readonly TextBlock status = new TextBlock { Name = "filterStatus", Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
        private readonly Button clear = new Button { Content = "Clear Filter", Margin = new Thickness(0, 5, 0, 5), HorizontalAlignment = HorizontalAlignment.Center };
        private DataGrid grid;
        private Predicate<object> current;
        private bool updating;

        /// <summary>A further condition from outside the panel (the Hardware list's Find box); null for none.</summary>
        public Predicate<object> Also { get; set; }

        /// <summary>The list was replaced or the filter changed.</summary>
        public event Action Applied;

        public ListFilterPanel()
        {
            clear.Click += (sender, e) => Clear();
            Children.Add(status);
            Children.Add(clear);
        }

        /// <summary>A text box; <paramref name="matches"/> gets the row and the trimmed text.</summary>
        public void AddText<T>(string label, Func<T, string, bool> matches, string toolTip = null) where T : class
        {
            TextBox box = PanelFields.Text(label, toolTip);
            box.TextChanged += (sender, e) => Changed();
            Add(box, new Criterion { Text = box, Matches = (item, text) => item is T row && matches(row, text) });
        }

        /// <summary>A drop-down of the values the rows have for something each row has once.</summary>
        public void AddChoice<T>(string label, Func<T, string> value) where T : class
        { AddChoices<T>(label, row => new[] { value(row) }); }

        /// <summary>A drop-down for something a row can have several times (its groups); a row matches when one of them is picked.</summary>
        public void AddChoices<T>(string label, Func<T, IEnumerable<string>> values) where T : class
        {
            ComboBox box = PanelFields.Choice(label);
            box.ItemsSource = new[] { Any };
            box.SelectedItem = Any;
            box.SelectionChanged += (sender, e) => Changed();
            Criterion criterion = new Criterion { Choice = box, Values = item => item is T row ? Normalize(values(row)) : new[] { Blank } };
            box.DropDownOpened += (sender, e) => RefreshChoices(criterion);
            Add(box, criterion);
        }

        /// <summary>Starts filtering the list; call after adding the fields.</summary>
        public void Attach(DataGrid list)
        {
            grid = list;
            SetBinding(ListItemsProperty, new Binding("ItemsSource") { Source = list, Mode = BindingMode.OneWay });
        }

        /// <summary>True when the row passes the filter.</summary>
        public bool Shows(object item)
        { return current == null || current(item); }

        /// <summary>Applies the fields (and <see cref="Also"/>) to the list.</summary>
        public void Apply()
        {
            if (grid == null) return;
            List<Predicate<object>> conditions = new List<Predicate<object>>();
            foreach (Criterion criterion in criteria)
            {
                if (criterion.Text != null)
                {
                    string text = (criterion.Text.Text ?? string.Empty).Trim();
                    Func<object, string, bool> matches = criterion.Matches;
                    if (text.Length > 0) conditions.Add(item => matches(item, text));
                }
                else if (criterion.Choice.SelectedItem is string picked && picked != Any)
                {
                    Func<object, IEnumerable<string>> values = criterion.Values;
                    conditions.Add(item => values(item).Contains(picked, StringComparer.OrdinalIgnoreCase));
                }
            }
            Header = conditions.Count == 0 ? "Filter" : "Filter (on)";
            clear.IsEnabled = conditions.Count > 0;
            if (Also != null) conditions.Add(Also);
            current = conditions.Count == 0 ? null : (Predicate<object>)(item => conditions.All(condition => condition(item)));

            ICollectionView view = grid.ItemsSource == null ? null : CollectionViewSource.GetDefaultView(grid.ItemsSource);
            if (view != null)
            {
                // The list cannot be filtered while a row is being edited (an exception otherwise): finish the edit first.
                grid.CommitEdit(DataGridEditingUnit.Row, true);
                view.Filter = current;
            }
            status.Text = $"Showing {grid.Items.Count} of {(grid.ItemsSource == null ? 0 : grid.ItemsSource.Cast<object>().Count())}";
            Applied?.Invoke();
        }

        private void Add(Control box, Criterion criterion)
        {
            criteria.Add(criterion);
            Children.Insert(criteria.Count - 1, box);
        }

        private void Changed()
        { if (!updating) Apply(); }

        private void Clear()
        {
            updating = true;
            try
            {
                foreach (Criterion criterion in criteria)
                {
                    if (criterion.Text != null) criterion.Text.Text = string.Empty;
                    else criterion.Choice.SelectedItem = Any;
                }
            }
            finally { updating = false; }
            Apply();
        }

        private void ListReplaced()
        {
            List<object> items = grid?.ItemsSource == null ? new List<object>() : grid.ItemsSource.Cast<object>().ToList();
            updating = true;
            try
            {
                foreach (Criterion criterion in criteria.Where(c => c.Choice != null)) FillChoices(criterion, items);
            }
            finally { updating = false; }
            Apply();
        }

        /// <summary>Offers the values the rows have now: a page that stores its changes later keeps its list while values change.</summary>
        private void RefreshChoices(Criterion criterion)
        {
            if (grid?.ItemsSource == null) return;
            updating = true;
            try { FillChoices(criterion, grid.ItemsSource.Cast<object>()); }
            finally { updating = false; }
        }

        private static void FillChoices(Criterion criterion, IEnumerable<object> items)
        {
            string picked = criterion.Choice.SelectedItem as string ?? Any;
            HashSet<string> found = new HashSet<string>(items.SelectMany(criterion.Values), StringComparer.OrdinalIgnoreCase);
            // A picked value stays picked even when no row has it any more: a filter never switches off by itself.
            if (picked != Any) found.Add(picked);
            List<string> choices = new List<string> { Any };
            choices.AddRange(found.Where(v => v != Blank).OrderBy(v => v, StringComparer.OrdinalIgnoreCase));
            if (found.Contains(Blank)) choices.Add(Blank);
            criterion.Choice.ItemsSource = choices;
            criterion.Choice.SelectedItem = choices.First(c => string.Equals(c, picked, StringComparison.OrdinalIgnoreCase));
        }

        private static string[] Normalize(IEnumerable<string> values)
        {
            string[] filled = (values ?? new string[0]).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).ToArray();
            return filled.Length == 0 ? new[] { Blank } : filled;
        }

        /// <summary>True when one of the values contains the text (upper and lower case are the same).</summary>
        public static bool Contains(string text, params string[] values)
        { return values.Any(v => !string.IsNullOrEmpty(v) && v.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0); }

        /// <summary>A stored True / False as Yes / No (never set counts as No, as the screens show it).</summary>
        public static string YesNo(string stored)
        { return string.Equals(stored?.Trim(), "True", StringComparison.OrdinalIgnoreCase) ? "Yes" : "No"; }
    }

    /// <summary>The fields of the Filter and Bulk Process panels, in the style of the other side panels.</summary>
    internal static class PanelFields
    {
        public static TextBox Text(string label, string toolTip = null)
        {
            // Text and SelectedItem are set here because the shared styles bind them to other properties.
            TextBox box = new TextBox { Text = string.Empty };
            Prepare(box, label, "HeaderedTextBoxStyle", toolTip);
            return box;
        }

        public static ComboBox Choice(string label)
        {
            ComboBox box = new ComboBox { SelectedItem = null };
            Prepare(box, label, "HeaderedComboBoxStyle", null);
            return box;
        }

        public static DatePicker Date(string label)
        {
            DatePicker box = new DatePicker { SelectedDate = null };
            Prepare(box, label, "HeaderedDatePickerStyle", null);
            return box;
        }

        private static void Prepare(Control box, string label, string style, string toolTip)
        {
            TextBoxHelper.SetWatermark(box, label);
            DependencyProperties.SetFloatingWatermark(box, label);
            System.Windows.Automation.AutomationProperties.SetName(box, label);
            box.SetResourceReference(FrameworkElement.StyleProperty, style);
            if (toolTip != null) box.ToolTip = toolTip;
        }
    }
}
