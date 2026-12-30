using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Fresco
{
    public sealed class ReviewSection
    {
        public string Header { get; set; }
        public string Body { get; set; }
        public Brush HeaderBrush { get; set; }
    }

    public enum Page { Apps, Tweaks }
    public enum OverlayMode { None, Review, Running, Done }

    public sealed class MainViewModel : Notifier
    {
        private Page _page = Page.Apps;
        private string _search = "";
        private bool _showNotInstalled;
        private double _cardWidth = 320;
        private bool _compact;
        private bool _dryRun;
        private OverlayMode _overlay;
        private string _log = "";
        private double _progress;
        private bool _restorePoint = true;
        private string _overlayTitle, _overlaySubtitle, _confirmText, _doneNote, _profileHint;
        private Profile _currentProfile;

        public MainViewModel()
        {
            AppGroups = new ObservableCollection<Group>();
            TweakGroups = new ObservableCollection<Group>();
            Profiles = new ObservableCollection<Profile>();
            Review = new ObservableCollection<ReviewSection>();
            FollowUps = new ObservableCollection<FollowUp>();
            Apps = new List<AppEntry>();
            Tweaks = new List<Tweak>();
        }

        public List<AppEntry> Apps { get; private set; }
        public List<Tweak> Tweaks { get; private set; }
        public ObservableCollection<Group> AppGroups { get; private set; }
        public ObservableCollection<Group> TweakGroups { get; private set; }
        public ObservableCollection<Profile> Profiles { get; private set; }
        public ObservableCollection<ReviewSection> Review { get; private set; }
        public ObservableCollection<FollowUp> FollowUps { get; private set; }
        public ICommand LoadProfileCommand { get; set; }

        // ------------------------------------------------------------ environment

        public bool DryRunForced { get; set; }
        public string SystemText { get; set; }
        public string VersionText { get; set; }

        public bool DryRun
        {
            get { return _dryRun; }
            set { _dryRun = value; Raise("DryRun", "DryRunBannerVis", "ApplyButtonText"); }
        }
        public bool DryRunEditable { get { return !DryRunForced; } }
        public Visibility DryRunBannerVis { get { return Vis(_dryRun); } }

        // ------------------------------------------------------------ layout

        public double CardWidth { get { return _cardWidth; } set { if (Math.Abs(_cardWidth - value) > 0.5) { _cardWidth = value; Raise("CardWidth"); } } }
        public bool Compact { get { return _compact; } set { if (_compact != value) { _compact = value; Raise("LabelsVis", "SearchWidth"); } } }
        public Visibility LabelsVis { get { return Vis(!_compact); } }
        public double SearchWidth { get { return _compact ? 200 : 280; } }

        // ------------------------------------------------------------ pages

        public Page Page
        {
            get { return _page; }
            set { _page = value; Raise("PageTitle", "PageSubtitle", "AppsVis", "TweaksVis", "AppsOnlyVis", "SmartText", "NoAppsVis", "NoTweaksVis"); }
        }
        public Visibility AppsVis { get { return Vis(_page == Page.Apps); } }
        public Visibility TweaksVis { get { return Vis(_page == Page.Tweaks); } }
        public Visibility AppsOnlyVis { get { return Vis(_page == Page.Apps); } }
        public string PageTitle { get { return _page == Page.Apps ? "Remove apps" : "Tweaks"; } }
        public string PageSubtitle
        {
            get
            {
                return _page == Page.Apps
                    ? "Pick the preinstalled apps you don't want. Only apps found on this PC are shown."
                    : "Pick the settings to apply. \"Already set\" means this PC already has it.";
            }
        }
        public string SmartText { get { return _page == Page.Apps ? "Recommended" : "Only what's not set"; } }

        public string Search
        {
            get { return _search; }
            set { _search = value ?? ""; ApplyFilters(); Raise("SearchHintVis"); }
        }
        public Visibility SearchHintVis { get { return Vis(_search.Length == 0); } }

        public bool ShowNotInstalled
        {
            get { return _showNotInstalled; }
            set { _showNotInstalled = value; ApplyFilters(); Raise("ShowNotInstalled"); }
        }

        public Visibility NoAppsVis { get { return Vis(_page == Page.Apps && !Apps.Any(a => a.IsShown)); } }
        public Visibility NoTweaksVis { get { return Vis(_page == Page.Tweaks && !Tweaks.Any(t => t.IsShown)); } }

        public void ApplyFilters()
        {
            string q = _search.Trim().ToLowerInvariant();
            var terms = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var a in Apps)
            {
                a.MatchesSearch = terms.All(t => a.SearchText.Contains(t));
                a.HiddenByFilter = !_showNotInstalled && !a.Installed;
            }
            foreach (var t in Tweaks) t.MatchesSearch = terms.All(x => t.SearchText.Contains(x));
            foreach (var g in AppGroups) g.Refresh();
            foreach (var g in TweakGroups) g.Refresh();
            Raise("NoAppsVis", "NoTweaksVis");
            UpdateSummary();
        }

        // ------------------------------------------------------------ selection

        /// <summary>Apps that will actually be removed: selected and present on this PC.</summary>
        public List<AppEntry> EffectiveApps { get { return Apps.Where(a => a.IsSelected && (a.Installed || _showNotInstalled)).ToList(); } }
        public List<Tweak> EffectiveTweaks { get
            {
                bool removingBar = EffectiveApps.Any(a => a.Id == "Microsoft.XboxGamingOverlay");
                return Tweaks.Where(t => t.IsSelected || (removingBar && t.Id == "notify.gamebar")).ToList();
            } }

        public string Summary
        {
            get
            {
                int a = EffectiveApps.Count, t = EffectiveTweaks.Count;
                return a + (a == 1 ? " app" : " apps") + " to remove  ·  " + t + (t == 1 ? " tweak" : " tweaks") + " to apply";
            }
        }
        public string ApplyButtonText { get { return _dryRun ? "Review & simulate" : "Review & apply"; } }

        public void UpdateSummary() { Raise("Summary"); }

        public Profile CurrentProfile
        {
            get { return _currentProfile; }
            set { _currentProfile = value; ProfileHint = value == null ? "" : "Loaded: " + value.Name; }
        }
        public string ProfileHint { get { return _profileHint; } set { _profileHint = value; Raise("ProfileHint"); } }

        // ------------------------------------------------------------ overlay

        public OverlayMode Overlay
        {
            get { return _overlay; }
            set { _overlay = value; Raise("OverlayVis", "ReviewVis", "LogVis", "DoneVis", "FollowVis"); }
        }
        public Visibility OverlayVis { get { return Vis(_overlay != OverlayMode.None); } }
        public Visibility ReviewVis { get { return Vis(_overlay == OverlayMode.Review); } }
        public Visibility LogVis { get { return Vis(_overlay == OverlayMode.Running || _overlay == OverlayMode.Done); } }
        public Visibility DoneVis { get { return Vis(_overlay == OverlayMode.Done); } }
        public Visibility FollowVis { get { return Vis(_overlay == OverlayMode.Done && FollowUps.Count > 0); } }

        public string OverlayTitle { get { return _overlayTitle; } set { _overlayTitle = value; Raise("OverlayTitle"); } }
        public string OverlaySubtitle { get { return _overlaySubtitle; } set { _overlaySubtitle = value; Raise("OverlaySubtitle"); } }
        public string ConfirmText { get { return _confirmText; } set { _confirmText = value; Raise("ConfirmText"); } }
        public string DoneNote { get { return _doneNote; } set { _doneNote = value; Raise("DoneNote"); } }
        public bool CreateRestorePoint { get { return _restorePoint; } set { _restorePoint = value; Raise("CreateRestorePoint"); } }
        public string LogText { get { return _log; } }
        public double Progress { get { return _progress; } set { _progress = value; Raise("Progress"); } }

        public void ClearLog() { _log = ""; Raise("LogText"); }
        public void AppendLog(string line) { _log += line + Environment.NewLine; Raise("LogText"); }
    }
}
