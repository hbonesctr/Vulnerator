using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.Command;
using GalaSoft.MvvmLight.Messaging;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using Vulnerator.Helper;
using Vulnerator.Model.DataAccess;
using Vulnerator.Model.Rmf;
using Vulnerator.ViewModel.ViewModelHelper;

namespace Vulnerator.ViewModel
{
    /// <summary>
    /// The RMF page: the RMF package of one accreditation (a group marked "Is Accreditation"), from the system overview to
    /// monitoring. Edits stay on the page until Save.
    /// </summary>
    public class RmfViewModel : ViewModelBase
    {
        private const string Caption = "RMF";
        private bool _reloading;
        private string _saved;
        private string _database;

        private List<RmfAccreditation> _accreditations = new List<RmfAccreditation>();
        public List<RmfAccreditation> Accreditations
        {
            get => _accreditations;
            private set
            {
                _accreditations = value;
                RaisePropertyChanged("Accreditations");
            }
        }

        private RmfAccreditation _selectedAccreditation;
        public RmfAccreditation SelectedAccreditation
        {
            get => _selectedAccreditation;
            set
            {
                if (_reloading || _selectedAccreditation == value) return;
                if (!ConfirmLeave())
                {
                    // Put the drop-down back once it is done with this change.
                    Application.Current?.Dispatcher.BeginInvoke(new Action(() => RaisePropertyChanged("SelectedAccreditation")));
                    return;
                }
                _selectedAccreditation = value;
                RaisePropertyChanged("SelectedAccreditation");
                LoadPackage();
            }
        }

        private RmfPackage _package;
        public RmfPackage Package
        {
            get => _package;
            private set
            {
                _package = value;
                MonitoredControls = null;
                if (value != null)
                {
                    ListCollectionView selected = new ListCollectionView(value.Controls) { Filter = row => ((ControlRow)row).IsSelected };
                    selected.LiveFilteringProperties.Add("IsSelected");
                    selected.IsLiveFiltering = true;
                    MonitoredControls = selected;
                }
                RaisePropertyChanged("Package");
                RaisePropertyChanged("HasPackage");
                RaisePropertyChanged("MonitoredControls");
                RefreshSummary();
            }
        }

        public bool HasPackage => _package != null;

        /// <summary>The controls in the control set, for the Monitor step.</summary>
        public ICollectionView MonitoredControls { get; private set; }

        private string _summary;
        public string Summary
        {
            get => _summary;
            private set
            {
                _summary = value;
                RaisePropertyChanged("Summary");
            }
        }

        private string _status;
        public string Status
        {
            get => _status;
            private set
            {
                _status = value;
                RaisePropertyChanged("Status");
            }
        }

        /// <summary>The systems controls can be inherited from.</summary>
        public List<string> OtherSystems => new[] { string.Empty }.Concat(Accreditations.Where(a => a.Group_ID != _package?.Group_ID).Select(a => a.GroupName)).ToList();

        private string _newContactFirstName;
        public string NewContactFirstName { get => _newContactFirstName; set => Set(ref _newContactFirstName, value); }

        private string _newContactLastName;
        public string NewContactLastName { get => _newContactLastName; set => Set(ref _newContactLastName, value); }

        private string _newContactEmail;
        public string NewContactEmail { get => _newContactEmail; set => Set(ref _newContactEmail, value); }

        private string _newContactPhone;
        public string NewContactPhone { get => _newContactPhone; set => Set(ref _newContactPhone, value); }

        public RmfViewModel()
        {
            LoadAccreditations();
            Messenger.Default.Register<NotificationMessage<string>>(this, MessengerToken.ModelUpdated, message =>
            {
                if (message.Sender == this) return;
                Action update = () => HandleModelUpdate(message.Notification);
                if (Application.Current == null || Application.Current.Dispatcher.CheckAccess()) update();
                else Application.Current.Dispatcher.BeginInvoke(update);
            });
        }

        // ----- Loading and leaving ------------------------------------------------------------------------------

        private void LoadAccreditations()
        {
            long? selected = _selectedAccreditation?.Group_ID;
            _reloading = true;
            try
            { Accreditations = RmfPackageEditor.Accreditations(); }
            catch (InvalidOperationException exception)
            {
                Status = exception.Message;
                return;
            }
            finally
            { _reloading = false; }
            _selectedAccreditation = Accreditations.FirstOrDefault(a => a.Group_ID == selected);
            RaisePropertyChanged("SelectedAccreditation");
            RaisePropertyChanged("OtherSystems");
            if (_selectedAccreditation == null) ShowHint();
        }

        private void ShowHint()
        {
            Status = Accreditations.Count == 0
                ? "There is no accreditation yet: under Configuration Management > Groups, turn on Is Accreditation for the system's group."
                : "Pick an accreditation at the top left.";
        }

        private void LoadPackage()
        {
            // Emptied first, so that no drop-down carries its old choice over to the new package.
            Package = null;
            _saved = null;
            if (_selectedAccreditation == null)
            {
                ShowHint();
                return;
            }
            try
            {
                RmfPackage package = RmfPackageEditor.Load(_selectedAccreditation.Group_ID);
                _saved = RmfPackageEditor.Snapshot(package);
                _database = DatabaseBuilder.databaseConnection;
                Package = package;
                RaisePropertyChanged("OtherSystems");
                Status = string.Empty;
            }
            catch (InvalidOperationException exception)
            { Status = exception.Message; }
        }

        private void HandleModelUpdate(string modelUpdated)
        {
            if (modelUpdated != "GroupsModel" && modelUpdated != "AllModels" && modelUpdated != "HardwareModel") return;
            // Another database was opened: what is on the page belongs to the old one.
            if (_package != null && _database != DatabaseBuilder.databaseConnection)
            {
                _selectedAccreditation = null;
                LoadPackage();
            }
            bool changed = HasChanges();
            LoadAccreditations();
            if (_package == null || changed && _selectedAccreditation != null) return;
            LoadPackage();
        }

        /// <summary>The page was opened: shows new groups, assets and findings, unless there are changes to save.</summary>
        public void Refresh()
        { HandleModelUpdate("AllModels"); }

        private bool HasChanges()
        { return _package != null && RmfPackageEditor.Snapshot(_package) != _saved; }

        /// <summary>Offers to save changes. False when the user wants to stay (or saving failed).</summary>
        public bool ConfirmLeave()
        {
            if (!HasChanges()) return true;
            switch (MessageBox.Show($"Save the changes to '{_selectedAccreditation?.GroupName}'?", Caption, MessageBoxButton.YesNoCancel, MessageBoxImage.Question))
            {
                case MessageBoxResult.Yes: return Save();
                case MessageBoxResult.No: return true;
                default: return false;
            }
        }

        // ----- Commands -----------------------------------------------------------------------------------------

        public RelayCommand SaveCommand => new RelayCommand(() => Save());

        private bool Save()
        {
            if (_package == null) return false;
            try
            {
                RmfPackageEditor.Save(_package);
                _saved = RmfPackageEditor.Snapshot(_package);
                LoadAccreditations();
                RefreshSummary();
                Status = $"Saved at {DateTime.Now:t}.";
                // The Groups list shows the name, acronym and eMASS ID.
                Messenger.Default.Send(new NotificationMessage<string>(this, "ModelUpdate", "GroupsModel"), MessengerToken.ModelUpdated);
                return true;
            }
            catch (InvalidOperationException exception)
            {
                Status = "Not saved: " + exception.Message;
                MessageBox.Show(exception.Message, Caption, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        public RelayCommand DiscardCommand => new RelayCommand(() =>
        {
            if (!HasChanges())
            {
                Status = "There are no changes to discard.";
                return;
            }
            if (MessageBox.Show($"Discard all changes to '{_selectedAccreditation?.GroupName}' since the last save?", Caption, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) !=
                MessageBoxResult.Yes) return;
            LoadPackage();
            Status = "Changes discarded.";
        });

        /// <summary>Adds an empty, ticked row to the list of this name.</summary>
        public RelayCommand<string> AddRowCommand => new RelayCommand<string>(list =>
        {
            if (_package == null) return;
            if (list == "InformationTypes")
            {
                InformationTypeRow type = new InformationTypeRow();
                _package.AddInformationType(type);
                type.IsChecked = true;
                return;
            }
            IList rows = (IList)typeof(RmfPackage).GetProperty(list).GetValue(_package, null);
            RmfRow row = (RmfRow)Activator.CreateInstance(rows.GetType().GetGenericArguments()[0]);
            row.IsChecked = true;
            rows.Add(row);
        });

        /// <summary>Takes the selected row out of its list.</summary>
        public RelayCommand<object> RemoveRowCommand => new RelayCommand<object>(parameter =>
        {
            RmfRow row = parameter as RmfRow;
            if (_package == null || row == null)
            {
                Status = "Select the row to remove first.";
                return;
            }
            try
            {
                if (RmfPackageEditor.IsUsedElsewhere(row, _package.Group_ID))
                {
                    MessageBox.Show("Another accreditation uses this entry. Untick it instead.", Caption, MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
            }
            catch (InvalidOperationException exception)
            {
                Status = exception.Message;
                return;
            }
            IList list = typeof(RmfPackage).GetProperties().Select(p => p.GetValue(_package, null)).OfType<IList>().First(l => !ReferenceEquals(l, _package.Removed) && l.Contains(row));
            list.Remove(row);
            if (row.Id != 0) _package.Removed.Add(row);
            if (row is InformationTypeRow) _package.UpdateCategory();
        });

        public RelayCommand AddContactCommand => new RelayCommand(() =>
        {
            if (_package == null) return;
            if (new[] { NewContactFirstName, NewContactLastName, NewContactEmail }.Any(string.IsNullOrWhiteSpace))
            {
                Status = "A contact needs a first name, a last name and an email address.";
                return;
            }
            RmfContact contact = new RmfContact
            {
                ContactFirstName = NewContactFirstName.Trim(), ContactLastName = NewContactLastName.Trim(), ContactEmail = NewContactEmail.Trim(), ContactPhone = (NewContactPhone ?? string.Empty).Trim()
            };
            _package.Contacts.Add(contact);
            NewContactFirstName = NewContactLastName = NewContactEmail = NewContactPhone = string.Empty;
            Status = $"{contact.ContactFirstName} {contact.ContactLastName} can be picked for the team now; Save stores the contact.";
        });

        /// <summary>Puts the controls the security category asks for in the control set; nothing is taken out.</summary>
        public RelayCommand ApplyBaselineCommand => new RelayCommand(() =>
        {
            if (_package == null) return;
            if (string.IsNullOrEmpty(_package.OverallConfidentiality + _package.OverallIntegrity + _package.OverallAvailability))
            {
                Status = "Set the Overall System Security Category in the Categorize step first.";
                return;
            }
            try
            {
                HashSet<long> baseline = RmfPackageEditor.Baseline(_package.OverallConfidentiality, _package.OverallIntegrity, _package.OverallAvailability, _package.IsNss);
                List<ControlRow> added = _package.Controls.Where(c => !c.IsSelected && baseline.Contains(c.Id)).ToList();
                foreach (ControlRow control in added) control.IsSelected = true;
                Status = $"{added.Count} baseline controls added; {_package.Controls.Count(c => c.IsSelected)} controls are in the control set.";
            }
            catch (InvalidOperationException exception)
            { Status = exception.Message; }
        });

        // ----- Bulk Process -------------------------------------------------------------------------------------

        public void ChangeControls(List<ControlRow> controls, BulkValues values)
        {
            foreach (ControlRow control in controls)
            {
                if (values.Text("IsSelected") != null) control.IsSelected = values.Text("IsSelected") == "True";
                if (values.Text("Inheritable") != null) control.Inheritable = values.Text("Inheritable") == "True";
                if (values.Text("IsInherited") != null) control.IsInherited = values.Text("IsInherited") == "True";
                control.InheritedFrom = values.Text("InheritedFrom") ?? control.InheritedFrom;
                control.ImplementationStatus = values.Text("ImplementationStatus") ?? control.ImplementationStatus;
                control.ImplementationDate = values.Date("ImplementationDate") ?? control.ImplementationDate;
                control.ImplementationNotes = values.Text("ImplementationNotes") ?? control.ImplementationNotes;
            }
            Status = $"{controls.Count} controls changed; Save stores the changes.";
        }

        public void ChangeAssetTests(List<AssetTestRow> tests, BulkValues values)
        {
            foreach (AssetTestRow test in tests)
            {
                if (values.Text("IsCompleted") != null) test.IsCompleted = values.Text("IsCompleted") == "True";
                test.CompletionDate = values.Date("CompletionDate") ?? test.CompletionDate;
            }
            Status = $"{tests.Count} rows changed; Save stores the changes.";
        }

        public void RefreshSummary()
        { Summary = _package?.Summary; }
    }
}
