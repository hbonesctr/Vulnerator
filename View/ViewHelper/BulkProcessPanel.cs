using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Vulnerator.Model.Entity;
using Vulnerator.ViewModel.ViewModelHelper;

namespace Vulnerator.View.ViewHelper
{
    /// <summary>
    /// The Bulk Process panel beside a list: ticks the rows shown, and makes the same change to every ticked row after
    /// asking. Fields left alone are not changed. Rows ticked before the filter hid them count too; the panel says how many.
    /// </summary>
    public sealed class BulkProcessPanel : StackPanel
    {
        private const int NamesShown = 10;

        /// <summary>One entry of a drop-down: its text and the value it stands for (null for "no change").</summary>
        public sealed class Option
        {
            public Option(string text, object value)
            {
                Text = text;
                Value = value;
            }

            public string Text { get; }
            public object Value { get; }
            public override string ToString() { return Text; }
        }

        private sealed class Field
        {
            public string Key;
            public string Label;
            public TextBox Text;
            public bool WholeNumber;
            public DatePicker Date;
            public ComboBox Choice;
            public Func<IEnumerable<Option>> Options;
        }

        private static readonly DependencyProperty ListItemsProperty = DependencyProperty.Register("ListItems", typeof(IEnumerable), typeof(BulkProcessPanel),
            new PropertyMetadata(null, (d, e) => ((BulkProcessPanel)d).ListReplaced()));

        private readonly List<Field> fields = new List<Field>();
        private readonly StackPanel fieldPanel = new StackPanel();
        private readonly TextBlock status = new TextBlock { Name = "bulkStatus", Margin = new Thickness(0, 5, 0, 5), TextWrapping = TextWrapping.Wrap };
        private readonly Button tickShown = new Button { Content = "Tick All Shown", Margin = new Thickness(0, 0, 5, 0) };
        private readonly Button untick = new Button { Content = "Untick All" };
        private readonly Button apply = new Button { Content = "Apply to Ticked", Margin = new Thickness(0, 8, 0, 5), HorizontalAlignment = HorizontalAlignment.Center };
        private DataGrid grid;
        private ListFilterPanel filter;
        private string kind;
        private string note;
        private string warning;
        private Func<object, string> name;
        private Action<List<object>, BulkValues> change;
        private bool updateQueued;
        private bool applied;

        public BulkProcessPanel()
        {
            StackPanel ticks = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
            ticks.Children.Add(tickShown);
            ticks.Children.Add(untick);
            Children.Add(ticks);
            Children.Add(status);
            Children.Add(fieldPanel);
            Children.Add(apply);
            tickShown.Click += (sender, e) => { foreach (ITickable row in grid.Items.OfType<ITickable>().ToList()) row.IsChecked = true; };
            untick.Click += (sender, e) => { foreach (ITickable row in Rows()) row.IsChecked = false; };
            apply.Click += (sender, e) => ApplyToTicked();
        }

        /// <summary>A text to set on every ticked row (empty: no change).</summary>
        public void AddText(string key, string label, int maxLength)
        { AddText(new Field { Key = key, Label = label, Text = PanelFields.Text(label) }, maxLength); }

        /// <summary>A whole number to set on every ticked row (empty: no change).</summary>
        public void AddNumber(string key, string label)
        { AddText(new Field { Key = key, Label = label, Text = PanelFields.Text(label), WholeNumber = true }, 9); }

        /// <summary>A date to set on every ticked row (empty: no change).</summary>
        public void AddDate(string key, string label)
        {
            Field field = new Field { Key = key, Label = label, Date = PanelFields.Date(label) };
            field.Date.SelectedDateChanged += (sender, e) => QueueUpdate();
            fields.Add(field);
            fieldPanel.Children.Add(field.Date);
        }

        /// <summary>A drop-down; "(no change)" is added in front of the options.</summary>
        public void AddChoice(string key, string label, Func<IEnumerable<Option>> options)
        {
            Field field = new Field { Key = key, Label = label, Choice = PanelFields.Choice(label), Options = options };
            fields.Add(field);
            fieldPanel.Children.Add(field.Choice);
            LoadOptions(field);
            field.Choice.SelectionChanged += (sender, e) => QueueUpdate();
            field.Choice.DropDownOpened += (sender, e) => LoadOptions(field);
        }

        public void AddYesNo(string key, string label)
        { AddChoice(key, label, () => new[] { new Option("Yes", "True"), new Option("No", "False") }); }

        /// <summary>Connects the panel to its list; call after adding the fields.</summary>
        /// <param name="kind">What the rows are, for the question: "device(s)".</param>
        /// <param name="name">A row's name, for the question.</param>
        /// <param name="change">Makes the change, given the ticked rows and the filled-in fields.</param>
        /// <param name="note">A further sentence for the question, or null.</param>
        /// <param name="warning">The question's last sentence, for a page that stores changes later.</param>
        public void Attach(DataGrid list, ListFilterPanel filterPanel, string kind, Func<object, string> name, Action<List<object>, BulkValues> change, string note = null,
            string warning = "This cannot be undone.")
        {
            grid = list;
            filter = filterPanel;
            this.kind = kind;
            this.name = name;
            this.change = change;
            this.note = note;
            this.warning = warning;
            filter.Applied += QueueUpdate;
            SetBinding(ListItemsProperty, new Binding("ItemsSource") { Source = list, Mode = BindingMode.OneWay });
            QueueUpdate();
        }

        private void AddText(Field field, int maxLength)
        {
            field.Text.MaxLength = maxLength;
            field.Text.TextChanged += (sender, e) => QueueUpdate();
            fields.Add(field);
            fieldPanel.Children.Add(field.Text);
        }

        private List<ITickable> Rows()
        { return grid?.ItemsSource == null ? new List<ITickable>() : grid.ItemsSource.OfType<ITickable>().ToList(); }

        private void ListReplaced()
        {
            foreach (INotifyPropertyChanged row in Rows().OfType<INotifyPropertyChanged>())
            { PropertyChangedEventManager.AddHandler(row, RowTicked, nameof(ITickable.IsChecked)); }
            // The page's other lists (groups, hosts) are loaded right after this one.
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                foreach (Field field in fields.Where(f => f.Choice != null)) LoadOptions(field);
                if (!applied) return;
                applied = false;
                foreach (Field field in fields)
                {
                    if (field.Text != null) field.Text.Text = string.Empty;
                    else if (field.Date != null) field.Date.SelectedDate = null;
                    else field.Choice.SelectedIndex = 0;
                }
            }));
            QueueUpdate();
        }

        private static void LoadOptions(Field field)
        {
            List<Option> options = new List<Option> { new Option("(no change)", null) };
            options.AddRange(field.Options() ?? new Option[0]);
            List<Option> shown = field.Choice.ItemsSource as List<Option>;
            if (shown != null && shown.Count == options.Count && shown.Zip(options, (a, b) => a.Text == b.Text && Equals(a.Value, b.Value)).All(same => same)) return;
            object picked = (field.Choice.SelectedItem as Option)?.Value;
            field.Choice.ItemsSource = options;
            field.Choice.SelectedItem = options.FirstOrDefault(o => Equals(o.Value, picked)) ?? options[0];
        }

        private void RowTicked(object sender, PropertyChangedEventArgs e)
        { QueueUpdate(); }

        /// <summary>Updates the counts once after a burst of changes (Tick All Shown changes many rows).</summary>
        private void QueueUpdate()
        {
            if (updateQueued) return;
            updateQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                updateQueued = false;
                List<ITickable> ticked = Rows().Where(r => r.IsChecked).ToList();
                status.Text = $"{ticked.Count} ticked{HiddenText(ticked)}";
                untick.IsEnabled = ticked.Count > 0;
                apply.IsEnabled = ticked.Count > 0 && Filled().Summary.Count > 0;
            }));
        }

        private string HiddenText(IEnumerable<ITickable> ticked)
        {
            int hidden = ticked.Count(r => !filter.Shows(r));
            return hidden == 0 ? string.Empty : $" ({hidden} hidden by the filter)";
        }

        private BulkValues Filled()
        {
            BulkValues values = new BulkValues();
            foreach (Field field in fields)
            {
                if (field.Text != null)
                {
                    string text = (field.Text.Text ?? string.Empty).Trim();
                    if (text.Length > 0) values.Add(field.Key, text, $"{field.Label}: {text}");
                }
                else if (field.Date != null)
                {
                    if (field.Date.SelectedDate.HasValue) values.Add(field.Key, field.Date.SelectedDate.Value, $"{field.Label}: {field.Date.SelectedDate.Value:d}");
                }
                else if (field.Choice.SelectedItem is Option option && option.Value != null)
                { values.Add(field.Key, option.Value, $"{field.Label}: {option.Text}"); }
            }
            return values;
        }

        private void ApplyToTicked()
        {
            // Finish a name open for editing in the list, so that it is not lost when the list reloads.
            grid.CommitEdit(DataGridEditingUnit.Row, true);
            List<ITickable> ticked = Rows().Where(r => r.IsChecked).ToList();
            BulkValues values = Filled();
            if (ticked.Count == 0 || values.Summary.Count == 0) return;
            Field wrong = fields.FirstOrDefault(f => f.WholeNumber && values.Text(f.Key) != null && !values.Text(f.Key).All(c => c >= '0' && c <= '9'));
            if (wrong != null)
            {
                MessageBox.Show($"{wrong.Label}: enter digits only.", "Bulk Process", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            string names = string.Join("\n", ticked.Take(NamesShown).Select(r => "  - " + (string.IsNullOrWhiteSpace(name(r)) ? "(no name)" : name(r))));
            if (ticked.Count > NamesShown) names += $"\n  ... and {ticked.Count - NamesShown} more";
            string question = $"Change {ticked.Count} {kind}{HiddenText(ticked)}?\n\n" +
                              string.Join("\n", values.Summary) + "\n\n" + names + "\n\n" +
                              (note == null ? string.Empty : note + " ") + warning;
            if (MessageBox.Show(question, "Bulk Process", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            applied = true;
            change(ticked.Cast<object>().ToList(), values);
        }
    }
}
