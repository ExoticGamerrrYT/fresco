using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace Fresco
{
    public abstract class Notifier : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void Raise(params string[] names)
        {
            var h = PropertyChanged;
            if (h == null) return;
            foreach (var n in names) h(this, new PropertyChangedEventArgs(n));
        }

        protected static Visibility Vis(bool visible) { return visible ? Visibility.Visible : Visibility.Collapsed; }
    }

    public sealed class RelayCommand : ICommand
    {
        private readonly Action<object> _run;
        public RelayCommand(Action<object> run) { _run = run; }
        public bool CanExecute(object parameter) { return true; }
        public void Execute(object parameter) { _run(parameter); }
        public event EventHandler CanExecuteChanged { add { } remove { } }
    }

    public enum ApplyState { Unknown, NotApplied, Partial, Applied }

    /// <summary>Something the user can tick: an app to remove or a tweak to apply.</summary>
    public abstract class Selectable : Notifier
    {
        private bool _selected;
        private bool _matches = true;
        private bool _hiddenByFilter;

        public string Id { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public bool Recommended { get; set; }
        public Group Owner { get; set; }

        public bool IsSelected
        {
            get { return _selected; }
            set
            {
                if (_selected == value) return;
                _selected = value;
                Raise("IsSelected");
                if (Owner != null) Owner.Refresh();
                if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            }
        }

        public static event EventHandler SelectionChanged;

        /// <summary>Matches the search box.</summary>
        public bool MatchesSearch { get { return _matches; } set { _matches = value; Raise("CardVis"); } }

        /// <summary>Hidden by a page filter (e.g. "not installed").</summary>
        public bool HiddenByFilter { get { return _hiddenByFilter; } set { _hiddenByFilter = value; Raise("CardVis"); } }

        public bool IsShown { get { return _matches && !_hiddenByFilter; } }
        public Visibility CardVis { get { return Vis(IsShown); } }

        public virtual string SearchText { get { return (Title + " " + Description + " " + Id).ToLowerInvariant(); } }
    }

    public sealed class Tweak : Selectable
    {
        private ApplyState _state = ApplyState.Unknown;
        private string _imagePath;

        public Tweak()
        {
            Steps = new List<Step>();
            PickImageCommand = new RelayCommand(_ => PickImage());
        }

        public string Category { get; set; }
        public string Note { get; set; }
        public List<Step> Steps { get; private set; }
        public bool RestartExplorer { get; set; }
        public bool NeedsReboot { get; set; }
        private static readonly bool OnLaptop = SystemInfo.HasBattery();
        public bool IncludeInBulk
        {
            get { return Recommended && (Category != TweakCatalog.CatPower || LaptopOnly == OnLaptop); }
        }
        public bool LaptopOnly { get; set; }
        /// <summary>Optional manual follow-up shown after applying (for things Windows does not expose).</summary>
        public FollowUp FollowUp { get; set; }

        /// <summary>For tweaks that need an image (wallpapers).</summary>
        public bool NeedsImage { get; set; }
        public string ImagePath
        {
            get { return _imagePath; }
            set { _imagePath = value; Raise("ImagePath", "ImageName", "IsReady", "ImageButtonText"); }
        }
        public string ImageName { get { return string.IsNullOrEmpty(_imagePath) ? "No image selected" : Path.GetFileName(_imagePath); } }
        public string ImageButtonText { get { return string.IsNullOrEmpty(_imagePath) ? "Choose image" : "Change"; } }
        public ICommand PickImageCommand { get; private set; }
        public bool IsReady { get { return !NeedsImage || (!string.IsNullOrEmpty(_imagePath) && File.Exists(_imagePath)); } }

        public bool NeedsAdmin { get { return Steps.Any(s => s.NeedsAdmin); } }

        public ApplyState State
        {
            get { return _state; }
            set { _state = value; Raise("State", "StateVis", "StateText"); }
        }
        public Visibility StateVis { get { return Vis(_state == ApplyState.Applied || _state == ApplyState.Partial); } }
        public string StateText { get { return _state == ApplyState.Applied ? "Already set" : "Partly set"; } }

        public Visibility LaptopVis { get { return Vis(LaptopOnly); } }
        public Visibility NoteVis { get { return Vis(!string.IsNullOrEmpty(Note)); } }
        public Visibility ImageVis { get { return Vis(NeedsImage); } }

        public override string SearchText { get { return (base.SearchText + " " + Category).ToLowerInvariant(); } }

        /// <summary>Reads the current system state. Read-only: never changes anything.</summary>
        public ApplyState Detect()
        {
            int known = 0, ok = 0;
            foreach (var s in Steps)
            {
                bool? r;
                try { r = s.Check(); } catch { r = null; }
                if (!r.HasValue) continue;
                known++;
                if (r.Value) ok++;
            }
            ApplyState st;
            if (known == 0) st = ApplyState.Unknown;
            else if (ok == known) st = ApplyState.Applied;
            else if (ok > 0) st = ApplyState.Partial;
            else st = ApplyState.NotApplied;
            return st;
        }

        private void PickImage()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Choose an image for: " + Title,
                Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp|All files|*.*"
            };
            if (dlg.ShowDialog() == true)
            {
                ImagePath = dlg.FileName;
                IsSelected = true;
            }
        }
    }

    public enum RemovalKind { Appx, OneDrive }

    public sealed class AppEntry : Selectable
    {
        private bool _installed;

        /// <summary>All package names this entry covers (exact AppX names).</summary>
        public string[] Packages { get; set; }
        public RemovalKind Kind { get; set; }
        /// <summary>The group (section) this app belongs to.</summary>
        public string Tag { get; set; }
        /// <summary>Removing it is possible but can break things (Store, Terminal...).</summary>
        public bool Risky { get; set; }

        public bool Installed { get { return _installed; } set { _installed = value; Raise("Installed", "InstalledText", "NotInstalledVis"); } }
        public string InstalledText { get { return _installed ? "Installed" : "Not installed"; } }
        public Visibility NotInstalledVis { get { return Vis(!_installed); } }
        public Visibility RiskyVis { get { return Vis(Risky); } }
        public Visibility RecommendedVis { get { return Vis(Recommended && !Risky); } }

        public override string SearchText { get { return (base.SearchText + " " + string.Join(" ", Packages)).ToLowerInvariant(); } }
    }

    public sealed class Group : Notifier
    {
        public Group(string name, string glyph, string description)
        {
            Name = name;
            Glyph = glyph;
            Description = description;
            Items = new ObservableCollection<Selectable>();
            ToggleAllCommand = new RelayCommand(_ => ToggleAll());
        }

        public string Name { get; private set; }
        public string Glyph { get; private set; }
        public string Description { get; private set; }
        public ObservableCollection<Selectable> Items { get; private set; }
        public ICommand ToggleAllCommand { get; private set; }

        public void Add(Selectable item) { item.Owner = this; Items.Add(item); }

        private IEnumerable<Selectable> Shown { get { return Items.Where(i => i.IsShown); } }

        public string CountText
        {
            get { var shown = Shown.ToList(); return shown.Count(i => i.IsSelected) + " of " + shown.Count + " selected"; }
        }
        private IEnumerable<Selectable> BulkItems { get { return Shown.Where(i => !(i is Tweak) || ((Tweak)i).IncludeInBulk || i.IsSelected); } }
        public string ToggleText { get { return BulkItems.Any() && BulkItems.All(i => i.IsSelected) ? "Select none" : "Select all"; } }
        public Visibility GroupVis { get { return Vis(Shown.Any()); } }

        private void ToggleAll()
        {
            bool target = !BulkItems.All(i => i.IsSelected);
            foreach (var i in BulkItems.ToList())
                if (!target || !(i is Tweak) || ((Tweak)i).IncludeInBulk) i.IsSelected = target;
        }

        public void Refresh() { Raise("CountText", "ToggleText", "GroupVis"); }
    }

    /// <summary>A step Windows does not let programs do reliably; shown at the end with a shortcut.</summary>
    public sealed class FollowUp
    {
        public FollowUp(string text, string uri) { Text = text; Uri = uri; OpenCommand = new RelayCommand(_ => Open()); }
        public string Text { get; private set; }
        public string Uri { get; private set; }
        public ICommand OpenCommand { get; private set; }
        private void Open()
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Uri) { UseShellExecute = true }); }
            catch { }
        }
    }
}
