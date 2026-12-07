using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("RAM Trace V2.1, Lightweight Windows Memory Monitor")]
[assembly: System.Reflection.AssemblyProduct("RAM Trace V2.1")]
[assembly: System.Reflection.AssemblyDescription("RAM Trace, Lightweight Windows Memory Monitor")]
[assembly: System.Reflection.AssemblyCompany("Tajud Din")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 Tajud Din")]
[assembly: System.Reflection.AssemblyVersion("2.1.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("2.1.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("2.1.0")]

namespace RamLight
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            StartupPerformance.Mark("Application entry");
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\RamLight.SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    Application.EnableVisualStyles();
                    try { OceanTheme.ShowMessage(null, "RAM Trace is already running. Check the system tray.", "RAM Trace", MessageBoxIcon.Information); } finally { OceanTheme.ReleaseFonts(); }
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                StartupPerformance.Mark("WinForms initialised");
                try { using (MainForm form = new MainForm()) Application.Run(form); }
                finally { OceanTheme.ReleaseFonts(); }
            }
        }
    }

    internal sealed class MainForm : Form
    {
        private Icon _ownedFormIcon, _ownedTrayIcon;
        private readonly Label _liveValue = new Label();
        private readonly Label _avgValue = new Label();
        private readonly Label _peakValue = new Label();
        private readonly Label _lowValue = new Label();
        private readonly Label _secondaryMetrics = new Label();
        private readonly Label _breakdownMetrics = new Label();
        private readonly Label _selfMetrics = new Label();
        private readonly ComboBox _memoryView = new ComboBox();
        private readonly Label _memoryViewExplanation = new Label();
        private DateTime _folderStabilisationUtc = DateTime.MinValue;
        private readonly DoubleBufferedDataGridView _processGrid = new DoubleBufferedDataGridView();
        private readonly Panel _contentHost = new Panel();
        private readonly DataGridView _historyGrid = new DataGridView();
        private readonly DoubleBufferedDataGridView _memoryBreakdownGrid = new DoubleBufferedDataGridView();
        private readonly RichTextBox _detailsBox = new RichTextBox();
        private readonly TextBox _processSearch = new TextBox();
        private readonly Label _filterCount = new Label();
        private bool _deliberateViewChange;
        private string _lastDetailsKey, _lastDetailsText;
        private readonly Label _memoryWindowsValue = new Label();
        private readonly Label _memoryMicrosoftValue = new Label();
        private readonly Label _memoryThirdPartyValue = new Label();
        private readonly Label _memoryUnclassifiedValue = new Label();
        private readonly Label _memorySystemSharedValue = new Label();
        private readonly Label _memoryProcessPrivateValue = new Label();
        private readonly Label _memoryTotalLiveValue = new Label();
        private readonly Label _memoryBreakdownExplanation = new Label();
        private readonly Label _memoryReconciliation = new Label();
        private readonly List<Label> _cardTitleLabels = new List<Label>();
        private readonly List<Label> _cardValueLabels = new List<Label>();
        private readonly List<Label> _memoryCardTitleLabels = new List<Label>();
        private readonly List<Label> _memoryCardValueLabels = new List<Label>();
        private TableLayoutPanel _rootLayout;
        private TableLayoutPanel _cardsLayout;
        private TableLayoutPanel _metricsLayout;
        private SplitContainer _processLayout;
        private TableLayoutPanel _footerLayout;
        private FlowLayoutPanel _footerActions;
        private bool? _footerWide, _statusWide;
        private bool _sizingColumns;
        private readonly HashSet<DataGridView> _manualColumnWidths = new HashSet<DataGridView>();
        private readonly Dictionary<Label, Label> _ownershipPercent = new Dictionary<Label, Label>();
        private readonly List<Label> _reconciliationTitles = new List<Label>();
        private int _splitDpi, _splitLogicalHeight = 210;
        private bool _sizingSplit;
        private int _layoutCount;
        private Size _lastResponsiveSize;
        private int _lastResponsiveTab=-1;
        private TableLayoutPanel _memoryBreakdownLayout;
        private TableLayoutPanel _memoryBreakdownCards;
        private TableLayoutPanel _memoryReconciliationLayout;
        private TabControl _tabs;
        private Label _detailsHeader;
        private Label _detailsLegend;
        private Label _footerHint;
        private Label _footerAuthor;
        private readonly ToolTip _themeTips = new ToolTip();
        private Button _folderButton;
        private Button _glossaryButton;
        private Button _diagnosticsButton;
        private readonly System.Windows.Forms.Timer _layoutDebounceTimer = new System.Windows.Forms.Timer();
        private int _lastLayoutDpi = -1;
        private FormWindowState _lastLayoutWindowState = FormWindowState.Normal;
        private Font _gridBoldFont;
        private Font _memoryBreakdownBoldFont;
        private readonly NotifyIcon _trayIcon = new NotifyIcon();
        private readonly System.Windows.Forms.Timer _systemTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer _processTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer _persistTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer _diagnosticHeartbeatTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer _processGridInteractionTimer = new System.Windows.Forms.Timer();
        private readonly PerformanceDiagnostics _diagnostics = new PerformanceDiagnostics();
        private readonly Stopwatch _applicationUptime = Stopwatch.StartNew();

        private readonly Dictionary<string, AggregateStat> _processStats = new Dictionary<string, AggregateStat>(StringComparer.OrdinalIgnoreCase);
        private readonly ExecutableMetadataCache _metadataCache = new ExecutableMetadataCache();
        private readonly ProcessInstanceCache _instanceCache = new ProcessInstanceCache();
        private DateTime _serviceMappingStartUtc;
        private Dictionary<int, string> _cachedServiceKeys = new Dictionary<int, string>();
        private readonly ProcessClassificationCache _processClassificationCache = new ProcessClassificationCache();
        private Dictionary<string, ProcessGroupSample> _lastGroups = new Dictionary<string, ProcessGroupSample>(StringComparer.OrdinalIgnoreCase);
        private MemoryBreakdownSnapshot _lastMemoryBreakdown = new MemoryBreakdownSnapshot();
        private readonly Queue<double> _cpuWindow = new Queue<double>();
        private readonly AutoResetEvent _processWorkSignal = new AutoResetEvent(false);
        private readonly object _processRequestSync = new object();
        private Thread _processWorkerThread;
        private ProcessScanRequest _pendingProcessRequest;
        private volatile bool _processWorkerStopping;
        private int _processCycleGate;
        private int _skippedProcessScansSinceLastSample;
        private int _totalSkippedProcessScans;
        private ProcessGuideForm _processGuideForm;

        private DateTime _statDate = DateTime.Today;
        private readonly List<HistoryRow> _pendingHistory = new List<HistoryRow>();
        private bool _stateWriteBlocked;
        private string _stateWarning = "", _historyWarning = "";
        private AccountingQuality _lastQuality;
        private DateTime _lastSystemUtc;
        private long _systemSamples;
        private double _systemSumBytes;
        private ulong _systemMinBytes = ulong.MaxValue;
        private ulong _systemPeakBytes;
        private ulong _totalPhysicalBytes;
        private DateTime _lastCpuWall = DateTime.UtcNow;
        private TimeSpan _lastCpuTime = TimeSpan.Zero;
        private bool _reallyExit;
        private bool _updatingProcessGrid;
        private bool _initialProcessSelectionDone;
        private int _metadataLookupsThisScan;
        private long _metadataLookupTicksThisScan;
        private int _lowCpuSeconds;
        private int _cpuAboveSoftSeconds;
        private int _cpuAboveHardSeconds;
        private int _normalProcessInterval = 3000;
        private Dictionary<int, List<string>> _cachedServicesByPid = new Dictionary<int, List<string>>();
        private Dictionary<int, string> _cachedServiceTextByPid = new Dictionary<int, string>();
        private DateTime _lastServiceRefreshUtc = DateTime.MinValue;
        private ulong _lastAccountingProcessPrivateBytes;
        private ulong _lastAccountingKernelBytes;
        private ulong _lastAccountingKernelPagedBytes;
        private ulong _lastAccountingKernelNonPagedBytes;
        private ulong _lastAccountingOtherBytes;
        private ulong _lastAccountingLiveBytes;
        private int _lastUnclassifiedProcessCount;
        private double _diagLastMemoryBreakdownMs;
        private DateTime _diagLastProcessRequestUtc = DateTime.MinValue;
        private int _diagLastProcessRequestIntervalMs;
        private DateTime _diagHeartbeatLastUtc = DateTime.MinValue;
        private double _diagLastSystemSampleMs;
        private double _diagLastGridPrepareMs;
        private double _diagLastGridUiMs;
        private double _diagLastDetailsMs;
        private double _diagLastFooterMs;
        private double _diagLastDataWriteMs;
        private bool _diagWasMinimized;
        private bool _diagLastThrottleState;
        private ulong _diagLastLiveSystemRamBytes;
        private int _diagGridRowsAdded;
        private int _diagGridRowsUpdated;
        private int _diagGridRowsRemoved;
        private int _diagFullGridRebuilds;
        private bool _startupProcessScanPending;
        private bool _startupReadyMarked;
        private bool _firstValidSystemSampleMarked;
        private readonly Dictionary<string, DataGridViewRow> _processRowsByKey = new Dictionary<string, DataGridViewRow>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, ProcessGroupSample> _pendingGridGroups;
        private bool _processGridInteractionActive;
        private bool _suppressProcessGridInteractionEvents;
        private int _diagGridStructuralChanges;
        private int _diagGridValueOnlyUpdates;
        private int _diagGridInteractionDeferredRefreshCount;
        private int _diagGridSnapshotsCoalesced;
        private int _diagGridDuplicateKeyCount;
        private double _diagLastGridSortMs;
        private readonly Dictionary<string, string> _classificationAuditFingerprints = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private readonly string _dataDir;
        private readonly string _statePath;
        private readonly string _historyPath;
        private readonly string _selfProcessStableKey;

        public MainForm()
        {
            StartupPerformance.Mark("Main window construction started");
            Text = "RAM Trace V2.1";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(940, 620);
            Size = new Size(1180, 760);
            AutoScaleMode = AutoScaleMode.None;
            Font = CreateUiFont(9.5F, FontStyle.Regular);
            BackColor = OceanTheme.Background;
            ForeColor = OceanTheme.Text;
            _ownedFormIcon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Icon = _ownedFormIcon ?? SystemIcons.Application;

            _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RamLight");
            _statePath = Path.Combine(_dataDir, "today_state.tsv");
            _historyPath = Path.Combine(_dataDir, "history.tsv");
            try { Directory.CreateDirectory(_dataDir); } catch (Exception ex) { _stateWarning = "Storage unavailable: " + ex.GetType().Name; }

            BuildUi();
            _themeTips.BackColor = OceanTheme.Secondary; _themeTips.ForeColor = OceanTheme.Text;
            _themeTips.SetToolTip(_footerAuthor, _footerAuthor.Text); _themeTips.SetToolTip(_footerHint, _footerHint.Text);
            StartupPerformance.Mark("Ocean Slate theme initialised");
            StartupPerformance.Mark("UI construction completed");
            ApplyDeterministicLayout(true);
            StartupPerformance.Mark("Initial layout completed");
            ConfigureTray();
            StartupPerformance.Mark("Tray configured");
            LoadState();
            StartupPerformance.Mark("State loading completed");
            RefreshHistoryGrid();
            StartupPerformance.Mark("History loading completed");

            using (Process me = Process.GetCurrentProcess())
            {
                _selfProcessStableKey = ProcessGroupIdentity.Key(SafeProcessName(me), ProcessGroupIdentity.PathKey(Application.ExecutablePath), "");
                _lastCpuTime = me.TotalProcessorTime;
            }

            StartProcessWorker();

            _systemTimer.Interval = 1000;
            _systemTimer.Tick += delegate { SystemTick(); };
            _systemTimer.Start();

            _processTimer.Interval = 3000;
            _processTimer.Tick += delegate { RequestProcessSnapshot(false); };
            _processTimer.Start();

            _persistTimer.Interval = 30000;
            _persistTimer.Tick += delegate { PersistState(); RefreshHistoryGrid(); };
            _persistTimer.Start();

            _diagnosticHeartbeatTimer.Interval = 1000;
            _diagnosticHeartbeatTimer.Tick += delegate { DiagnosticHeartbeatTick(); };

            _processGridInteractionTimer.Interval = 400;
            _processGridInteractionTimer.Tick += delegate { ProcessGridInteractionTimerTick(); };

            _layoutDebounceTimer.Interval = 125;
            _layoutDebounceTimer.Tick += delegate
            {
                _layoutDebounceTimer.Stop();
                if (WindowState != FormWindowState.Minimized) ApplyDeterministicLayout(false);
            };
            StartupPerformance.Mark("Monitoring timers configured");
            if(PerformanceDiagnostics.DefaultEnabled) StartDiagnostics(true);

            Shown += delegate
            {
                RecordStartupMilestone("Main window first shown");
                OceanTheme.TryChrome(this);
                ApplyDeterministicLayout(true);
                RecordStartupMilestone("Shown layout completed");
                SystemTick();
                _startupProcessScanPending = true;
                RequestProcessSnapshot(true);
            };
        }

        private void BuildUi()
        {
            _rootLayout = new TableLayoutPanel();
            _rootLayout.Dock = DockStyle.None;
            _rootLayout.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _rootLayout.ColumnCount = 1;
            _rootLayout.RowCount = 4;
            _rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 95F));
            _rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            _rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, OceanTheme.FooterHeight));
            _rootLayout.Padding = new Padding(12, 10, 12, 8);
            _rootLayout.BackColor = OceanTheme.Background;

            // All resizing now flows through native containers. Fixed design
            // constants are re-applied from the current DPI, while width is
            // handled by Dock/percentage columns rather than by persisted pixel
            // geometry from a previous window size.
            _contentHost.Dock = DockStyle.Fill;
            _contentHost.BackColor = BackColor;
            _contentHost.Controls.Add(_rootLayout);
            Controls.Add(_contentHost);

            _cardsLayout = new TableLayoutPanel();
            _cardsLayout.Dock = DockStyle.Fill;
            _cardsLayout.ColumnCount = 4;
            _cardsLayout.RowCount = 1;
            _cardsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _cardsLayout.BackColor = BackColor;
            for (int i = 0; i < 4; i++)
                _cardsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            _cardsLayout.Controls.Add(CreateCard("LIVE RAM", _liveValue), 0, 0);
            _cardsLayout.Controls.Add(CreateCard("TODAY AVERAGE", _avgValue), 1, 0);
            _cardsLayout.Controls.Add(CreateCard("TODAY PEAK", _peakValue), 2, 0);
            _cardsLayout.Controls.Add(CreateCard("TODAY LOW", _lowValue), 3, 0);
            _rootLayout.Controls.Add(_cardsLayout, 0, 0);

            _metricsLayout = new TableLayoutPanel();
            _metricsLayout.Dock = DockStyle.Fill;
            _metricsLayout.ColumnCount = 2;
            _metricsLayout.RowCount = 2;
            _metricsLayout.BackColor = BackColor;
            _metricsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64F));
            _metricsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
            _metricsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            _metricsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

            _secondaryMetrics.Dock = DockStyle.Fill;
            _secondaryMetrics.TextAlign = ContentAlignment.MiddleLeft;
            _secondaryMetrics.ForeColor = OceanTheme.SecondaryText;
            _selfMetrics.Dock = DockStyle.Fill;
            _selfMetrics.TextAlign = ContentAlignment.MiddleRight;
            _selfMetrics.ForeColor = OceanTheme.SecondaryText;
            _breakdownMetrics.Dock = DockStyle.Fill;
            _breakdownMetrics.TextAlign = ContentAlignment.MiddleLeft;
            _breakdownMetrics.ForeColor = OceanTheme.SecondaryText;

            _metricsLayout.Controls.Add(_secondaryMetrics, 0, 0);
            _metricsLayout.Controls.Add(_selfMetrics, 1, 0);
            _metricsLayout.Controls.Add(_breakdownMetrics, 0, 1);
            _metricsLayout.SetColumnSpan(_breakdownMetrics, 2);
            _rootLayout.Controls.Add(_metricsLayout, 0, 1);

            _tabs = new OceanTabs();
            _tabs.Dock = DockStyle.Fill;
            _tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            _tabs.Padding = new Point(12, 4);
            _tabs.AccessibleName = "RAM Trace sections";
            _tabs.SelectedIndexChanged += delegate { _tabs.Invalidate(); if (_rootLayout != null && _lastLayoutDpi > 0) QueueLayoutRefresh(); if (_diagnostics.IsEnabled && _tabs.SelectedTab != null) _diagnostics.LogEvent("Tab changed", _tabs.SelectedTab.Text, 0); };

            TabPage processes = new TabPage("Processes & Services");
            TabPage memoryBreakdown = new TabPage("Memory Breakdown");
            TabPage history = new TabPage("Daily History");
            processes.Padding = new Padding(6);
            memoryBreakdown.Padding = new Padding(6);
            history.Padding = new Padding(6);
            processes.BackColor = OceanTheme.Surface;
            memoryBreakdown.BackColor = OceanTheme.Surface;
            history.BackColor = OceanTheme.Surface;
            _tabs.TabPages.Add(processes);
            _tabs.TabPages.Add(memoryBreakdown);
            _tabs.TabPages.Add(history);
            _rootLayout.Controls.Add(_tabs, 0, 2);

            ConfigureProcessGrid();
            ConfigureMemoryBreakdownGrid();
            ConfigureHistoryGrid();

            _processLayout = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal,
                FixedPanel = FixedPanel.Panel2, BackColor = OceanTheme.Border, SplitterWidth = 7,
                AccessibleName = "Resize process information", TabStop = true };
            _processLayout.Panel1.BackColor = OceanTheme.Surface;
            _processLayout.Panel2.BackColor = OceanTheme.Surface;
            var processHost = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=2, BackColor=OceanTheme.Surface };
            processHost.RowStyles.Add(new RowStyle(SizeType.AutoSize)); processHost.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var viewBar = new FlowLayoutPanel { Dock=DockStyle.Fill, AutoSize=true, WrapContents=true, BackColor=OceanTheme.Secondary, Padding=new Padding(5,2,5,2) };
            viewBar.Controls.Add(new Label { Text="Memory view:", AutoSize=true, Margin=new Padding(3,6,4,3), Font=OceanTheme.Font(OceanTheme.Body,FontStyle.Regular), ForeColor=OceanTheme.Text });
            _memoryView.DropDownStyle=ComboBoxStyle.DropDownList; _memoryView.Font=OceanTheme.Font(OceanTheme.Body,FontStyle.Regular); _memoryView.BackColor=OceanTheme.Surface; _memoryView.ForeColor=OceanTheme.Text;
            _memoryView.Width=190; OceanTheme.StyleCombo(_memoryView); _memoryView.AccessibleName="Memory measurement view";
            _memoryView.Items.AddRange(new object[]{"Private RAM (PWS)","Private Bytes (Commit)","Working Set"}); _memoryView.SelectedIndex=0;
            viewBar.Controls.Add(_memoryView); _memoryViewExplanation.AutoSize=true; _memoryViewExplanation.Margin=new Padding(6,6,3,3); _memoryViewExplanation.ForeColor=OceanTheme.SecondaryText; _memoryViewExplanation.Font=OceanTheme.Font(OceanTheme.Small,FontStyle.Regular); _memoryViewExplanation.Text="PWS only; * partial"; viewBar.Controls.Add(_memoryViewExplanation);
            viewBar.Controls.Add(new Label { Text="Search:", AutoSize=true, Margin=new Padding(6,6,2,3), ForeColor=OceanTheme.Text });
            _processSearch.Width=180; _processSearch.Font=OceanTheme.Font(OceanTheme.Body,FontStyle.Regular); _processSearch.BackColor=OceanTheme.Surface; _processSearch.ForeColor=OceanTheme.Text; _processSearch.AccessibleName="Search processes or services";
            viewBar.Controls.Add(_processSearch);
            var clearSearch=new Button { Text="Clear", AutoSize=true }; OceanTheme.StyleButton(clearSearch,false); viewBar.Controls.Add(clearSearch);
            _filterCount.AutoSize=true; _filterCount.Margin=new Padding(6,6,3,3); _filterCount.ForeColor=OceanTheme.SecondaryText; viewBar.Controls.Add(_filterCount);
            clearSearch.Click+=delegate { _processSearch.Clear(); _processSearch.Focus(); };
            _processSearch.KeyDown+=delegate(object sender,KeyEventArgs e) { if(e.KeyCode==Keys.Escape) { _processSearch.Clear(); e.Handled=true; e.SuppressKeyPress=true; } };
            _processSearch.TextChanged+=delegate { if(_diagnostics.IsEnabled) _diagnostics.LogEvent("Process filter changed","Snapshot presentation only",0); _pendingGridGroups=null; UpdateProcessGrid(_lastGroups); };
            processHost.Controls.Add(viewBar,0,0); processHost.Controls.Add(_processGrid,0,1); _processLayout.Panel1.Controls.Add(processHost);
            _memoryView.SelectedIndexChanged += delegate { UpdateMemoryView(); };
            _processLayout.Panel2.Controls.Add(CreateDetailsPanel());
            _processLayout.SplitterMoved += delegate {
                if (_sizingSplit || _splitDpi == 0 || !_processLayout.Visible) return;
                _splitLogicalHeight = Math.Max(1, (int)Math.Round(_processLayout.Panel2.Height * 96.0 / _splitDpi));
                if (_diagnostics.IsEnabled) _diagnostics.LogEvent("Information splitter moved", "Height=" + _splitLogicalHeight, 0);
            };
            processes.Controls.Add(_processLayout);
            memoryBreakdown.Controls.Add(CreateMemoryBreakdownPanel());
            history.Controls.Add(_historyGrid);

            TableLayoutPanel footer = _footerLayout = new TableLayoutPanel();
            footer.ColumnCount = 2; footer.RowCount = 2;
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            footer.RowStyles.Add(new RowStyle(SizeType.Percent, 48F)); footer.RowStyles.Add(new RowStyle(SizeType.Percent, 52F));
            footer.Dock = DockStyle.Fill;
            footer.BackColor = OceanTheme.Secondary;
            footer.Padding = new Padding(2, 0, 2, 0);

            Label hint = new Label();
            hint.Text = "RAM Trace V2.1 | PWS accounting | Local only";
            hint.Dock = DockStyle.Fill;
            hint.AutoEllipsis = true;
            hint.TextAlign = ContentAlignment.MiddleLeft;
            hint.ForeColor = OceanTheme.SecondaryText;

            _folderButton = new Button();
            _folderButton.Text = "Open Data Folder";
            _folderButton.AutoSize = true;
            _folderButton.Dock = DockStyle.None;
            OceanTheme.StyleButton(_folderButton, false);
            _folderButton.Click += delegate
            {
                LogUiResources("Data folder before launch");
                try { using (Process launched = Process.Start(new ProcessStartInfo("explorer.exe", "\"" + _dataDir + "\"") { UseShellExecute = false })) { } if (_diagnostics.IsEnabled) _diagnostics.LogEvent("Data folder opened", "Explorer launch requested.", 0); }
                catch (Exception ex) { if (_diagnostics.IsEnabled) _diagnostics.LogException("Data folder launch failed", ex); }
                finally { LogUiResources("Data folder after launch"); if(_diagnostics.IsEnabled) _folderStabilisationUtc=DateTime.UtcNow.AddSeconds(10); }
            };

            _glossaryButton = new Button();
            _glossaryButton.Text = "Process Guide";
            _glossaryButton.AutoSize = true;
            _glossaryButton.Dock = DockStyle.None;
            OceanTheme.StyleButton(_glossaryButton, false);
            _glossaryButton.Click += delegate { OpenProcessGuide(); };

            _diagnosticsButton = new Button();
            _diagnosticsButton.Text = "Diagnostics: OFF";
            _diagnosticsButton.AutoSize = true;
            _diagnosticsButton.Dock = DockStyle.None;
            OceanTheme.StyleButton(_diagnosticsButton, false);
            _diagnosticsButton.Click += delegate { ToggleDiagnostics(); };

            Label author = new Label();
            author.Text = "Designed and developed by Tajud Din";
            author.Dock = DockStyle.Fill;
            author.AutoSize = false;
            author.Padding = new Padding(8, 0, 8, 0);
            author.TextAlign = ContentAlignment.MiddleRight;
            author.ForeColor = OceanTheme.SecondaryText;
            author.AutoEllipsis = true;

            _footerHint = hint;
            _footerAuthor = author;
            footer.Controls.Add(hint,0,0);
            footer.Controls.Add(author,1,0);
            FlowLayoutPanel actions = _footerActions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = Padding.Empty };
            actions.Controls.Add(_diagnosticsButton); actions.Controls.Add(_folderButton); actions.Controls.Add(_glossaryButton);
            foreach (Control action in actions.Controls) action.Margin = new Padding(3,0,3,0);
            footer.Controls.Add(actions,0,1); footer.SetColumnSpan(actions,2);
            _rootLayout.Controls.Add(footer, 0, 3);
        }

        private Control CreateCard(string title, Label valueLabel)
        {
            Panel outer = new OceanPanel();
            outer.Dock = DockStyle.Fill;
            outer.Margin = new Padding(OceanTheme.Gap);
            outer.BackColor = OceanTheme.Surface;

            Label titleLabel = new Label();
            titleLabel.Text = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(title.ToLowerInvariant()).Replace("Ram", "RAM");
            titleLabel.Dock = DockStyle.Top;
            titleLabel.Height = 30;
            titleLabel.Padding = new Padding(12, 9, 0, 0);
            titleLabel.Font = CreateUiFont(OceanTheme.Heading, FontStyle.Bold);
            titleLabel.ForeColor = OceanTheme.SecondaryText;
            _cardTitleLabels.Add(titleLabel);

            valueLabel.Text = "--";
            valueLabel.Dock = DockStyle.Fill;
            valueLabel.Padding = new Padding(11, 0, 5, 6);
            valueLabel.TextAlign = ContentAlignment.MiddleLeft;
            valueLabel.Font = CreateUiFont(valueLabel == _liveValue ? OceanTheme.LiveValue : OceanTheme.CardValue, FontStyle.Bold);
            if (valueLabel == _liveValue) ((OceanPanel)outer).AccentTop = true;
            valueLabel.ForeColor = OceanTheme.Text;
            valueLabel.AccessibleName = titleLabel.Text;
            _cardValueLabels.Add(valueLabel);

            outer.Controls.Add(valueLabel);
            outer.Controls.Add(titleLabel);
            return outer;
        }

        private Control CreateDetailsPanel()
        {
            Panel outer = new Panel();
            outer.Dock = DockStyle.Fill;
            outer.Padding = new Padding(0, 0, 0, 0);

            Panel card = new OceanPanel();
            card.Dock = DockStyle.Fill;
            card.BackColor = OceanTheme.Secondary;
            card.Padding = new Padding(8, 1, 8, 1);

            Label header = new Label();
            _detailsHeader = header;
            header.Text = "Process information";
            header.Dock = DockStyle.Top;
            header.Height = 27;
            header.Padding = new Padding(9, 7, 0, 0);
            header.Font = OceanTheme.Font(OceanTheme.Heading, FontStyle.Bold);
            header.ForeColor = OceanTheme.Text;

            Label legend = new OceanLegend();
            _detailsLegend = legend;
            legend.Text = "Selected counter: [1] 250+ MiB | [2] 500+ MiB | [3] 1+ GiB | [4] 2+ GiB";
            legend.Dock = DockStyle.Bottom;
            legend.Height = 23;
            legend.Padding = new Padding(9, 2, 0, 0);
            legend.ForeColor = OceanTheme.MutedText;

            _detailsBox.Dock = DockStyle.Fill;
            _detailsBox.Multiline = true;
            _detailsBox.ReadOnly = true;
            _detailsBox.BorderStyle = BorderStyle.None;
            _detailsBox.BackColor = OceanTheme.Surface;
            _detailsBox.ScrollBars = RichTextBoxScrollBars.Vertical; _detailsBox.DetectUrls=false; _detailsBox.WordWrap=true;
            _detailsBox.Font = OceanTheme.Font(OceanTheme.Body, FontStyle.Regular);
            _detailsBox.ForeColor = OceanTheme.Text;
            _detailsBox.AccessibleName = "Process information";
            _detailsBox.Text = "The largest RAM consumer will be selected automatically. Select any other row to see what it is and what it belongs to.";

            Panel textHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 5, 8, 5), BackColor = OceanTheme.Surface };
            textHost.Controls.Add(_detailsBox);
            card.Controls.Add(textHost);
            card.Controls.Add(legend);
            var guideLink = new LinkLabel { Text="Guide for selected process", AutoSize=true, Dock=DockStyle.Top, LinkColor=OceanTheme.Accent, Padding=new Padding(9,2,0,3) };
            guideLink.LinkClicked+=delegate { string key=_processGrid.SelectedRows.Count>0?Convert.ToString(_processGrid.SelectedRows[0].Tag):null; ProcessGroupSample selected; if(key!=null && _lastGroups.TryGetValue(key,out selected)) OpenProcessGuide(selected.TechnicalName); else OpenProcessGuide(); };
            card.Controls.Add(guideLink);
            card.Controls.Add(header);
            outer.Controls.Add(card);
            return outer;
        }

        private Control CreateMemoryBreakdownPanel()
        {
            _memoryBreakdownLayout = new TableLayoutPanel();
            _memoryBreakdownLayout.Dock = DockStyle.Fill;
            _memoryBreakdownLayout.ColumnCount = 1;
            _memoryBreakdownLayout.RowCount = 4;
            _memoryBreakdownLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
            _memoryBreakdownLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 88F));
            _memoryBreakdownLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 86F));
            _memoryBreakdownLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _memoryBreakdownLayout.BackColor = OceanTheme.Surface;

            _memoryBreakdownExplanation.Dock = DockStyle.Fill;
            _memoryBreakdownExplanation.Padding = new Padding(8, 5, 8, 4);
            _memoryBreakdownExplanation.TextAlign = ContentAlignment.MiddleLeft;
            _memoryBreakdownExplanation.ForeColor = OceanTheme.SecondaryText;
            _memoryBreakdownExplanation.Text =
                "Process-private RAM is classified by ownership. Kernel / system / shared memory remains separate because it cannot be attributed reliably to individual apps. Microsoft apps are separated from Windows system processes.";

            _memoryBreakdownCards = new TableLayoutPanel();
            _memoryBreakdownCards.Dock = DockStyle.Fill;
            _memoryBreakdownCards.ColumnCount = 4;
            _memoryBreakdownCards.RowCount = 1;
            _memoryBreakdownCards.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _memoryBreakdownCards.BackColor = OceanTheme.Surface;
            for (int i = 0; i < 4; i++) _memoryBreakdownCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            _memoryBreakdownCards.Controls.Add(CreateMemoryBreakdownCard("WINDOWS SYSTEM", _memoryWindowsValue), 0, 0);
            _memoryBreakdownCards.Controls.Add(CreateMemoryBreakdownCard("MICROSOFT APPS", _memoryMicrosoftValue), 1, 0);
            _memoryBreakdownCards.Controls.Add(CreateMemoryBreakdownCard("THIRD-PARTY APPS", _memoryThirdPartyValue), 2, 0);
            _memoryBreakdownCards.Controls.Add(CreateMemoryBreakdownCard("UNCLASSIFIED", _memoryUnclassifiedValue), 3, 0);

            Panel reconciliationCard = new OceanPanel();
            reconciliationCard.Dock = DockStyle.Fill;
            reconciliationCard.Margin = new Padding(5);
            reconciliationCard.Padding = new Padding(8, 6, 8, 5);
            reconciliationCard.BackColor = OceanTheme.Secondary;

            _memoryReconciliationLayout = new TableLayoutPanel();
            _memoryReconciliationLayout.Dock = DockStyle.Fill;
            _memoryReconciliationLayout.ColumnCount = 3;
            _memoryReconciliationLayout.RowCount = 2;
            _memoryReconciliationLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            _memoryReconciliationLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            _memoryReconciliationLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
            _memoryReconciliationLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 72F));
            _memoryReconciliationLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 28F));
            _memoryReconciliationLayout.Controls.Add(CreateReconciliationMetric("PROCESS-PRIVATE RAM", _memoryProcessPrivateValue), 0, 0);
            _memoryReconciliationLayout.Controls.Add(CreateReconciliationMetric("KERNEL / SYSTEM / SHARED", _memorySystemSharedValue), 1, 0);
            _memoryReconciliationLayout.Controls.Add(CreateReconciliationMetric("TOTAL LIVE RAM", _memoryTotalLiveValue), 2, 0);

            _memoryReconciliation.Dock = DockStyle.Fill;
            _memoryReconciliation.TextAlign = ContentAlignment.MiddleLeft;
            _memoryReconciliation.ForeColor = OceanTheme.SecondaryText;
            _memoryReconciliation.Text = "Process-private RAM + kernel / system / shared = total LIVE RAM";
            _memoryReconciliationLayout.Controls.Add(_memoryReconciliation, 0, 1);
            _memoryReconciliationLayout.SetColumnSpan(_memoryReconciliation, 3);
            reconciliationCard.Controls.Add(_memoryReconciliationLayout);

            _memoryBreakdownLayout.Controls.Add(_memoryBreakdownExplanation, 0, 0);
            _memoryBreakdownLayout.Controls.Add(_memoryBreakdownCards, 0, 1);
            _memoryBreakdownLayout.Controls.Add(reconciliationCard, 0, 2);
            _memoryBreakdownLayout.Controls.Add(_memoryBreakdownGrid, 0, 3);
            return _memoryBreakdownLayout;
        }

        private Control CreateMemoryBreakdownCard(string title, Label valueLabel)
        {
            Panel outer = new OceanPanel();
            outer.Dock = DockStyle.Fill;
            outer.Margin = new Padding(OceanTheme.Gap);
            outer.BackColor = OceanTheme.Surface;

            Label titleLabel = new Label();
            titleLabel.Text = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(title.ToLowerInvariant()).Replace("Ram", "RAM");
            titleLabel.Dock = DockStyle.Top;
            titleLabel.Height = 27;
            titleLabel.Padding = new Padding(11, 8, 0, 0);
            titleLabel.Font = CreateUiFont(OceanTheme.Small, FontStyle.Bold);
            titleLabel.ForeColor = OceanTheme.SecondaryText;
            _memoryCardTitleLabels.Add(titleLabel);

            valueLabel.Text = "--";
            valueLabel.Dock = DockStyle.Fill;
            valueLabel.Padding = new Padding(10, 0, 5, 5);
            valueLabel.TextAlign = ContentAlignment.MiddleLeft;
            valueLabel.Font = CreateUiFont(OceanTheme.SummaryValue, FontStyle.Bold);
            outer.BackColor = OceanTheme.Surface;
            valueLabel.ForeColor = OceanTheme.Text;
            valueLabel.AutoEllipsis = false;
            valueLabel.AccessibleName = titleLabel.Text;
            _memoryCardValueLabels.Add(valueLabel);

            Label percent = new Label { Dock = DockStyle.Bottom, Text = "-- live\r\n-- process", TextAlign = ContentAlignment.MiddleLeft,
                Font = OceanTheme.Font(OceanTheme.Small, FontStyle.Regular), ForeColor = OceanTheme.SecondaryText,
                AccessibleName = titleLabel.Text + " percentages" };
            _ownershipPercent.Add(valueLabel, percent);
            outer.Controls.Add(valueLabel);
            outer.Controls.Add(percent);
            outer.Controls.Add(titleLabel);
            return outer;
        }

        private Control CreateReconciliationMetric(string title, Label valueLabel)
        {
            Panel panel = new Panel();
            panel.Dock = DockStyle.Fill;
            panel.Padding = new Padding(7, 2, 7, 1);

            Label titleLabel = new Label();
            titleLabel.Text = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(title.ToLowerInvariant()).Replace("Ram", "RAM");
            titleLabel.Dock = DockStyle.Top;
            titleLabel.Height = 20;
            titleLabel.TextAlign = ContentAlignment.MiddleLeft;
            titleLabel.ForeColor = OceanTheme.SecondaryText;
            titleLabel.Font = CreateUiFont(OceanTheme.Small, FontStyle.Bold);
            _reconciliationTitles.Add(titleLabel);

            valueLabel.Text = "--";
            valueLabel.Dock = DockStyle.Fill;
            valueLabel.TextAlign = ContentAlignment.MiddleLeft;
            valueLabel.ForeColor = OceanTheme.Text;
            valueLabel.Font = CreateUiFont(10.5F, FontStyle.Bold);

            panel.Controls.Add(valueLabel);
            panel.Controls.Add(titleLabel);
            return panel;
        }

        private void ConfigureMemoryBreakdownGrid()
        {
            _memoryBreakdownGrid.Dock = DockStyle.Fill;
            _memoryBreakdownGrid.ReadOnly = true;
            _memoryBreakdownGrid.AllowUserToAddRows = false;
            _memoryBreakdownGrid.AllowUserToDeleteRows = false;
            _memoryBreakdownGrid.AllowUserToResizeRows = false;
            _memoryBreakdownGrid.RowHeadersVisible = false;
            _memoryBreakdownGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _memoryBreakdownGrid.MultiSelect = false;
            _memoryBreakdownGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            _memoryBreakdownGrid.Columns.Add("Category", "Category");
            _memoryBreakdownGrid.Columns.Add("Ram", "RAM");
            _memoryBreakdownGrid.Columns.Add("LivePercent", "% of total LIVE RAM");
            _memoryBreakdownGrid.Columns.Add("ProcessPercent", "% of process-private");
            _memoryBreakdownGrid.Columns.Add("Groups", "Process groups");
            _memoryBreakdownGrid.Columns.Add("Instances", "Instances");
            foreach (DataGridViewColumn column in _memoryBreakdownGrid.Columns)
                column.SortMode = DataGridViewColumnSortMode.NotSortable;

            _memoryBreakdownGrid.Rows.Add("Windows system processes", "--", "--", "--", "--", "--");
            _memoryBreakdownGrid.Rows.Add("Microsoft applications", "--", "--", "--", "--", "--");
            _memoryBreakdownGrid.Rows.Add("Third-party applications", "--", "--", "--", "--", "--");
            _memoryBreakdownGrid.Rows.Add("Unclassified process RAM", "--", "--", "--", "--", "--");
            _memoryBreakdownGrid.Rows.Add("Kernel / system / shared", "--", "--", "n/a", "n/a", "n/a");
            int totalRow = _memoryBreakdownGrid.Rows.Add("TOTAL LIVE RAM", "--", "100.0%", "n/a", "n/a", "n/a");
            _memoryBreakdownGrid.Rows[totalRow].DefaultCellStyle.BackColor = OceanTheme.Seafoam;
            for (int i = 1; i < _memoryBreakdownGrid.Columns.Count; i++) _memoryBreakdownGrid.Columns[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            ApplyGridProfessionalStyle(_memoryBreakdownGrid);
            _memoryBreakdownGrid.ColumnWidthChanged += delegate { if (!_sizingColumns && _lastLayoutDpi > 0) _manualColumnWidths.Add(_memoryBreakdownGrid); };
        }

        private void ApplyMemoryBreakdownSnapshot(MemoryBreakdownSnapshot breakdown)
        {
            _lastMemoryBreakdown = breakdown ?? new MemoryBreakdownSnapshot();
            RefreshMemoryBreakdownDisplay();
        }

        private void RefreshMemoryBreakdownDisplay()
        {
            MemoryBreakdownSnapshot b = _lastMemoryBreakdown;
            if (b == null) return;
            if (_lastQuality == null || !_lastQuality.SystemValid)
            {
                foreach (Label label in new Label[] {_memoryWindowsValue,_memoryMicrosoftValue,_memoryThirdPartyValue,_memoryUnclassifiedValue,_memoryProcessPrivateValue,_memorySystemSharedValue,_memoryTotalLiveValue}) label.Text="N/A";
                foreach (Label percent in _ownershipPercent.Values) percent.Text = "N/A";
                _memoryReconciliation.Text="System accounting sample unavailable.";
                foreach(DataGridViewRow row in _memoryBreakdownGrid.Rows) { row.Cells[1].Value="N/A"; row.Cells[2].Value="--"; row.Cells[3].Value="--"; row.Cells[4].Value="--"; row.Cells[5].Value="--"; }
                return;
            }

            ulong categoryDenominator = _lastQuality.Adjusted ? b.CategoryTotalBytes : b.ProcessPrivateTotalBytes;
            UpdateMemoryCard(_memoryWindowsValue, b.WindowsSystem.PrivateBytes, categoryDenominator, b.AccountingLiveBytes);
            UpdateMemoryCard(_memoryMicrosoftValue, b.MicrosoftApplications.PrivateBytes, categoryDenominator, b.AccountingLiveBytes);
            UpdateMemoryCard(_memoryThirdPartyValue, b.ThirdPartyApplications.PrivateBytes, categoryDenominator, b.AccountingLiveBytes);
            UpdateMemoryCard(_memoryUnclassifiedValue, b.Unclassified.PrivateBytes, categoryDenominator, b.AccountingLiveBytes);

            ulong nonProcessSystem = b.WindowsKernelBytes + b.WindowsSystemSharedBytes;
            UpdateReconciliationMetric(_memoryProcessPrivateValue, b.ProcessPrivateTotalBytes, b.AccountingLiveBytes);
            UpdateReconciliationMetric(_memorySystemSharedValue, nonProcessSystem, b.AccountingLiveBytes);
            UpdateReconciliationMetric(_memoryTotalLiveValue, b.AccountingLiveBytes, b.AccountingLiveBytes);

            _memoryReconciliation.Text =
                FormatBytes(b.ProcessPrivateTotalBytes) + " process-private"
                + "  +  " + FormatBytes(b.WindowsKernelBytes) + " Windows kernel"
                + "  +  " + FormatBytes(b.WindowsSystemSharedBytes) + " system/shared residual"
                + "  =  " + FormatBytes(b.AccountingLiveBytes) + " total LIVE RAM";

            UpdateMemoryBreakdownRow(0, b.WindowsSystem, categoryDenominator, b.AccountingLiveBytes);
            UpdateMemoryBreakdownRow(1, b.MicrosoftApplications, categoryDenominator, b.AccountingLiveBytes);
            UpdateMemoryBreakdownRow(2, b.ThirdPartyApplications, categoryDenominator, b.AccountingLiveBytes);
            UpdateMemoryBreakdownRow(3, b.Unclassified, categoryDenominator, b.AccountingLiveBytes);

            if (_memoryBreakdownGrid.Rows.Count >= 6)
            {
                DataGridViewRow system = _memoryBreakdownGrid.Rows[4];
                system.Cells[1].Value = FormatBytes(nonProcessSystem);
                system.Cells[2].Value = PercentText(nonProcessSystem, b.AccountingLiveBytes);
                system.Cells[3].Value = "n/a";
                system.Cells[4].Value = "n/a";
                system.Cells[5].Value = "n/a";

                DataGridViewRow total = _memoryBreakdownGrid.Rows[5];
                total.Cells[1].Value = FormatBytes(b.AccountingLiveBytes);
                total.Cells[2].Value = _lastQuality != null && _lastQuality.SystemValid && b.FullLiveBreakdownBytes == b.AccountingLiveBytes && !_lastQuality.Adjusted ? (b.AccountingLiveBytes > 0 ? "100.0%" : "--") : "See status";
                total.Cells[3].Value = "n/a";
                total.Cells[4].Value = "n/a";
                total.Cells[5].Value = "n/a";
            }
        }

        private void UpdateMemoryCard(Label label, ulong bytes, ulong processPrivate, ulong liveBytes)
        {
            if (label == null) return;
            string livePercent = liveBytes > 0 ? (bytes * 100.0 / liveBytes).ToString("0.0", CultureInfo.InvariantCulture) + "% live" : "-- live";
            string processPercent = processPrivate > 0 ? (bytes * 100.0 / processPrivate).ToString("0.0", CultureInfo.InvariantCulture) + "% process" : "-- process";
            label.Text = FormatBytes(bytes);
            _ownershipPercent[label].Text = livePercent + Environment.NewLine + processPercent;
        }

        private static void UpdateReconciliationMetric(Label label, ulong bytes, ulong liveBytes)
        {
            if (label == null) return;
            label.Text = FormatBytes(bytes) + "   " + PercentText(bytes, liveBytes) + " of live";
        }

        private static string PercentText(ulong bytes, ulong total)
        {
            return total > 0 ? (bytes * 100.0 / total).ToString("0.0", CultureInfo.InvariantCulture) + "%" : "--";
        }

        private void UpdateMemoryBreakdownRow(int rowIndex, MemoryCategoryBreakdown category, ulong processPrivate, ulong liveBytes)
        {
            if (category == null || rowIndex < 0 || rowIndex >= _memoryBreakdownGrid.Rows.Count) return;
            DataGridViewRow row = _memoryBreakdownGrid.Rows[rowIndex];
            row.Cells[1].Value = FormatBytes(category.PrivateBytes);
            row.Cells[2].Value = PercentText(category.PrivateBytes, liveBytes);
            row.Cells[3].Value = processPrivate > 0 ? (category.PrivateBytes * 100.0 / processPrivate).ToString("0.0", CultureInfo.InvariantCulture) + "%" : "--";
            row.Cells[4].Value = category.GroupCount.ToString(CultureInfo.InvariantCulture);
            row.Cells[5].Value = category.InstanceCount.ToString(CultureInfo.InvariantCulture);
        }

        private void ConfigureProcessGrid()
        {
            _processGrid.Dock = DockStyle.Fill;
            _processGrid.ReadOnly = true;
            _processGrid.AllowUserToAddRows = false;
            _processGrid.AllowUserToDeleteRows = false;
            _processGrid.AllowUserToResizeRows = false;
            _processGrid.RowHeadersVisible = false;
            _processGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _processGrid.MultiSelect = false;
            _processGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            _processGrid.BackgroundColor = OceanTheme.Surface;
            _processGrid.BorderStyle = BorderStyle.None;
            _processGrid.EnableHeadersVisualStyles = false;
            _processGrid.ColumnHeadersDefaultCellStyle.BackColor = OceanTheme.Ocean;
            _processGrid.ColumnHeadersDefaultCellStyle.Font = OceanTheme.Font(OceanTheme.Small, FontStyle.Bold);
            _gridBoldFont = OceanTheme.Font(OceanTheme.Body, FontStyle.Bold);

            _processGrid.Columns.Add("Friendly", "Familiar name");
            _processGrid.Columns.Add("Technical", "Technical name");
            _processGrid.Columns.Add("Type", "Type");
            _processGrid.Columns.Add("Count", "Instances");
            _processGrid.Columns.Add("Services", "Windows service(s)");
            _processGrid.Columns.Add("Live", "Private RAM");
            _processGrid.Columns.Add("Average", "Today avg");
            _processGrid.Columns.Add("Peak", "Today peak");

            _processGrid.Columns[0].ToolTipText = "A familiar/product description where Windows or RAM Trace can identify one reliably.";
            _processGrid.Columns[1].ToolTipText = "The actual Windows process/executable name used for diagnostics.";
            _processGrid.Columns[5].ToolTipText = "Measured private working set only. N/A = no PWS; * = subtotal with incomplete coverage. Use Memory view to see separate counters.";
            _processGrid.Columns[6].ToolTipText = "Average of complete PWS group samples in the current day; legacy mixed statistics excluded.";
            _processGrid.Columns[7].ToolTipText = "Peak of complete PWS group samples in the current day; legacy mixed statistics excluded.";

            // Familiar names are the primary user-facing identity, so give them
            // more room than the raw service list. Technical names remain visible
            // for diagnostics without dominating the table.

            _processGrid.SortCompare += delegate(object sender, DataGridViewSortCompareEventArgs e)
            {
                int index = e.Column.Index;
                if(index==3) { int av,bv; if(int.TryParse(Convert.ToString(e.CellValue1),out av) && int.TryParse(Convert.ToString(e.CellValue2),out bv)) {e.SortResult=av.CompareTo(bv); e.Handled=true;} return; }
                if (index < 5 || index > 7) return;
                object a = _processGrid.Rows[e.RowIndex1].Cells[index].Tag;
                object b = _processGrid.Rows[e.RowIndex2].Cells[index].Tag;
                e.SortResult = ProcessPresentation.CompareMemory(a,b);
                e.Handled = true;
            };
            _processGrid.SelectionChanged += delegate
            {
                if (!_updatingProcessGrid) UpdateDetailsPanel();
            };
            _processGrid.MouseWheel += delegate { MarkProcessGridInteraction(); };
            _processGrid.Scroll += delegate
            {
                if (!_updatingProcessGrid) MarkProcessGridInteraction();
            };
            _processGrid.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down || e.KeyCode == Keys.PageUp || e.KeyCode == Keys.PageDown || e.KeyCode == Keys.Home || e.KeyCode == Keys.End)
                    MarkProcessGridInteraction();
            };
            _processGrid.Columns[3].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            for (int i = 5; i <= 7; i++)
                _processGrid.Columns[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            ApplyGridProfessionalStyle(_processGrid);
            _processGrid.ColumnWidthChanged += delegate { if (!_sizingColumns && _lastLayoutDpi > 0) _manualColumnWidths.Add(_processGrid); };
        }

        private void ConfigureHistoryGrid()
        {
            _historyGrid.Dock = DockStyle.Fill;
            _historyGrid.ReadOnly = true;
            _historyGrid.AllowUserToAddRows = false;
            _historyGrid.AllowUserToDeleteRows = false;
            _historyGrid.AllowUserToResizeRows = false;
            _historyGrid.RowHeadersVisible = false;
            _historyGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _historyGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            _historyGrid.BackgroundColor = OceanTheme.Surface;
            _historyGrid.BorderStyle = BorderStyle.None;
            _historyGrid.EnableHeadersVisualStyles = false;
            _historyGrid.ColumnHeadersDefaultCellStyle.BackColor = OceanTheme.Ocean;
            _historyGrid.ColumnHeadersDefaultCellStyle.Font = OceanTheme.Font(OceanTheme.Small, FontStyle.Bold);

            _historyGrid.Columns.Add("Date", "Date");
            _historyGrid.Columns.Add("Average", "Average RAM");
            _historyGrid.Columns.Add("Low", "Lowest RAM");
            _historyGrid.Columns.Add("Peak", "Peak RAM");
            _historyGrid.Columns.Add("Samples", "Tracked");
            _historyGrid.Columns["Samples"].ToolTipText="Estimated duration: one second per valid system sample, not elapsed wall-clock time.";
            _historyGrid.Columns["Average"].ToolTipText="Arithmetic mean of valid system samples, not an elapsed-time-weighted average.";
            for (int i = 1; i <= 4; i++)
                _historyGrid.Columns[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            ApplyGridProfessionalStyle(_historyGrid);
            _historyGrid.ColumnWidthChanged += delegate { if (!_sizingColumns && _lastLayoutDpi > 0) _manualColumnWidths.Add(_historyGrid); };
        }

        private void ConfigureTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem show = new ToolStripMenuItem("Show RAM Trace");
            ToolStripMenuItem exit = new ToolStripMenuItem("Exit");
            show.Click += delegate { RestoreFromTray(); };
            exit.Click += delegate
            {
                _reallyExit = true;
                _trayIcon.Visible = false;
                Close();
            };
            menu.Items.Add(show);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exit);
            OceanTheme.StyleMenu(menu);

            _trayIcon.Text = "RAM Trace V2.1";
            _ownedTrayIcon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            _trayIcon.Icon = _ownedTrayIcon ?? SystemIcons.Application;
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { RestoreFromTray(); };
        }

        private void UpdateResponsiveLayout()
        {
            // Compatibility wrapper retained for internal validation and older
            // legacy validation callers. The implementation is deterministic.
            ApplyDeterministicLayout(false);
        }

        private void ApplyDeterministicLayout(bool force)
        {
            if (_rootLayout == null) return;

            int dpi = DeviceDpi > 0 ? DeviceDpi : 96;
            float scale = Math.Max(1F, dpi / 96F);
            bool dpiChanged = _lastLayoutDpi != dpi;
            int availableWidth = Math.Max(1, ClientSize.Width);
            int availableHeight = Math.Max(1, ClientSize.Height);
            Size responsiveSize=new Size(availableWidth,availableHeight);
            if(!force && !dpiChanged && responsiveSize==_lastResponsiveSize && _tabs.SelectedIndex==_lastResponsiveTab) return;

            if (_diagnostics.IsEnabled && (force || dpiChanged))
                _diagnostics.LogEvent(
                    "Deterministic layout applied",
                    "Client=" + availableWidth.ToString(CultureInfo.InvariantCulture)
                    + "x" + availableHeight.ToString(CultureInfo.InvariantCulture)
                    + " dpi=" + dpi.ToString(CultureInfo.InvariantCulture)
                    + " scale=" + scale.ToString("0.00", CultureInfo.InvariantCulture),
                    0);

            SuspendLayout();
            _rootLayout.SuspendLayout();
            if (_cardsLayout != null) _cardsLayout.SuspendLayout();
            if (_metricsLayout != null) _metricsLayout.SuspendLayout();
            if (_processLayout != null) _processLayout.SuspendLayout();
            if (_memoryBreakdownLayout != null) _memoryBreakdownLayout.SuspendLayout();
            try
            {
                // Geometry is always derived from fixed design constants and the
                // current effective DPI. No control is resized from its previous
                // bounds, which makes Normal -> Maximised/Wide -> Normal idempotent.
                _rootLayout.Padding = new Padding(ScalePx(12, scale), ScalePx(10, scale), ScalePx(12, scale), ScalePx(8, scale));
                _rootLayout.RowStyles[0].Height = ScalePx(106, scale);
                _tabs.Padding = new Point(ScalePx(12,scale), ScalePx(4,scale));
                // Native scrollbars are used when the physical display cannot fit the logical layout.
                int minimumContentWidth = ScalePx(900,scale), minimumContentHeight = ScalePx(690,scale);
                _contentHost.AutoScroll = true;
                _rootLayout.MinimumSize = new Size(minimumContentWidth, minimumContentHeight);
                _contentHost.AutoScrollMinSize = _rootLayout.MinimumSize;
                _rootLayout.Size = new Size(Math.Max(minimumContentWidth, _contentHost.ClientSize.Width), Math.Max(minimumContentHeight, _contentHost.ClientSize.Height));
                _rootLayout.RowStyles[1].Height = ScalePx(62, scale);
                _rootLayout.RowStyles[3].Height = ScalePx(OceanTheme.FooterHeight, scale);

                if (_memoryBreakdownLayout != null)
                {
                    _memoryBreakdownLayout.RowStyles[0].Height = ScalePx(64, scale);
                    _memoryBreakdownLayout.RowStyles[2].Height = ScalePx(102, scale);
                }

                foreach (Control cardControl in _cardsLayout.Controls)
                {
                    Panel card = cardControl as Panel;
                    if (card != null) card.Margin = new Padding(ScalePx(5, scale));
                }
                foreach (Control cardControl in _memoryBreakdownCards.Controls)
                {
                    Panel card = cardControl as Panel;
                    if (card != null) card.Margin = new Padding(ScalePx(5, scale));
                }

                foreach (Label title in _cardTitleLabels)
                {
                    title.Height = ScalePx(30, scale);
                    title.Padding = new Padding(ScalePx(12, scale), ScalePx(9, scale), 0, 0);
                }
                foreach (Label value in _cardValueLabels)
                    value.Padding = new Padding(ScalePx(11, scale), 0, ScalePx(5, scale), ScalePx(6, scale));

                foreach (Label title in _memoryCardTitleLabels)
                {
                    title.Height = ScalePx(29, scale);
                    title.Padding = new Padding(ScalePx(11, scale), ScalePx(8, scale), 0, 0);
                }
                foreach (Label value in _memoryCardValueLabels)
                    value.Padding = new Padding(ScalePx(10, scale), 0, ScalePx(5, scale), ScalePx(5, scale));

                foreach (TabPage page in _tabs.TabPages)
                    page.Padding = new Padding(ScalePx(6, scale));

                if (_detailsHeader != null)
                {
                    _detailsHeader.Height = ScalePx(30, scale);
                    _detailsHeader.Padding = new Padding(ScalePx(9, scale), ScalePx(6, scale), 0, 0);
                }
                if (_detailsLegend != null)
                {
                    _detailsLegend.Height = ScalePx(30, scale);
                    _detailsLegend.Padding = new Padding(ScalePx(9, scale), ScalePx(2, scale), 0, 0);
                }

                if (dpiChanged || _lastLayoutDpi < 0)
                {
                    ApplyGridGeometry(_processGrid, scale);
                    ApplyGridGeometry(_memoryBreakdownGrid, scale);
                    ApplyGridGeometry(_historyGrid, scale);
                }

                if (dpiChanged || _lastLayoutDpi < 0)
                {
                    ApplyDpiFonts(scale);
                    _lastLayoutDpi = dpi;
                }

                using (Graphics graphics = CreateGraphics())
                {
                    int main = 0, ownership = 0;
                    for (int i=0; i<_cardTitleLabels.Count; i++) {
                        Label title = _cardTitleLabels[i], value = _cardValueLabels[i];
                        title.Height = OceanTheme.LineHeight(graphics,title.Font,1) + title.Padding.Vertical + ScalePx(3,scale);
                        int cardWidth=(_rootLayout.Width-_rootLayout.Padding.Horizontal)/4-ScalePx(24,scale)-value.Padding.Horizontal;
                        int lines=value==_liveValue && OceanTheme.TextWidth(graphics,"1024.00 GiB  (100.0%)",value.Font)>cardWidth?2:1;
                        main = Math.Max(main, title.Height + OceanTheme.LineHeight(graphics,value.Font,lines) + value.Padding.Vertical + ScalePx(16,scale));
                    }
                    foreach (Label title in _memoryCardTitleLabels)
                        title.Height = OceanTheme.LineHeight(graphics,title.Font,1) + title.Padding.Vertical + ScalePx(3,scale);
                    for(int i=0;i<_memoryCardValueLabels.Count;i++) {
                        Label value=_memoryCardValueLabels[i], percent=_ownershipPercent[value];
                        percent.Padding=new Padding(ScalePx(10,scale),0,ScalePx(5,scale),ScalePx(5,scale));
                        percent.Height=OceanTheme.LineHeight(graphics,percent.Font,2)+percent.Padding.Vertical+ScalePx(3,scale);
                        ownership=Math.Max(ownership,_memoryCardTitleLabels[i].Height+OceanTheme.LineHeight(graphics,value.Font,1)+value.Padding.Vertical+percent.Height+ScalePx(16,scale));
                    }
                    _rootLayout.RowStyles[0].Height=main;
                    _memoryBreakdownLayout.RowStyles[1].Height=ownership;
                    foreach(Label title in _reconciliationTitles) title.Height=OceanTheme.LineHeight(graphics,title.Font,1)+ScalePx(5,scale);
                    int reconciliationLine=OceanTheme.LineHeight(graphics,_memoryReconciliation.Font,2)+ScalePx(7,scale);
                    _memoryReconciliationLayout.RowStyles[0].SizeType=SizeType.Percent;
                    _memoryReconciliationLayout.RowStyles[0].Height=100;
                    _memoryReconciliationLayout.RowStyles[1].SizeType=SizeType.Absolute;
                    _memoryReconciliationLayout.RowStyles[1].Height=reconciliationLine;
                    _memoryBreakdownLayout.RowStyles[2].Height=reconciliationLine+OceanTheme.LineHeight(graphics,_memoryProcessPrivateValue.Font,2)+OceanTheme.LineHeight(graphics,_reconciliationTitles[0].Font,1)+ScalePx(34,scale);
                    _memoryBreakdownLayout.RowStyles[0].Height=OceanTheme.LineHeight(graphics,_memoryBreakdownExplanation.Font,3)+ScalePx(16,scale);
                    ((OceanTabs)_tabs).MeasureTabs(graphics,dpi);
                    UpdateStatusLayout(scale,_rootLayout.Width-_rootLayout.Padding.Horizontal,graphics);
                    UpdateFooterLayout(scale, _rootLayout.Width-_rootLayout.Padding.Horizontal, graphics);
                }
                _lastLayoutWindowState = WindowState;
            }
            finally
            {
                if (_memoryBreakdownLayout != null) _memoryBreakdownLayout.ResumeLayout(true);
                if (_processLayout != null) _processLayout.ResumeLayout(true);
                if (_metricsLayout != null) _metricsLayout.ResumeLayout(true);
                if (_cardsLayout != null) _cardsLayout.ResumeLayout(true);
                _rootLayout.ResumeLayout(true);
                ResumeLayout(true);
            }
            ApplyResponsiveColumns(dpi, dpiChanged);
            ApplySplitterBounds(dpi);
            _lastResponsiveSize=responsiveSize; _lastResponsiveTab=_tabs.SelectedIndex;
            if (_diagnostics.IsEnabled) { _layoutCount++; _diagnostics.LogEvent("Responsive layout", "Count="+_layoutCount+" dpi="+dpi+" footerWide="+_footerWide, 0); }
        }

        private void UpdateStatusLayout(float scale,int availableWidth,Graphics graphics)
        {
            int left=OceanTheme.TextWidth(graphics,"Available: 1024.00 GiB    Cache: 1024.00 GiB    Total: 1024.00 GiB",_secondaryMetrics.Font)+ScalePx(16,scale);
            int right=OceanTheme.TextWidth(graphics,"RAM Trace V2.1: 1024.0 MiB private bytes    100.00% CPU    Budget: THROTTLED",_selfMetrics.Font)+ScalePx(16,scale);
            bool wide=availableWidth>=left+right;
            if(_statusWide!=wide) {
                _metricsLayout.Controls.Clear(); _metricsLayout.ColumnStyles.Clear(); _metricsLayout.RowStyles.Clear();
                _metricsLayout.ColumnCount=wide?2:1; _metricsLayout.RowCount=wide?2:3;
                _metricsLayout.ColumnStyles.Add(new ColumnStyle(wide?SizeType.Absolute:SizeType.Percent,wide?left:100));
                if(wide) _metricsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                _metricsLayout.Controls.Add(_secondaryMetrics,0,0); _metricsLayout.SetColumnSpan(_secondaryMetrics,1);
                _metricsLayout.Controls.Add(_selfMetrics,wide?1:0,wide?0:1); _metricsLayout.SetColumnSpan(_selfMetrics,1);
                _metricsLayout.Controls.Add(_breakdownMetrics,0,wide?1:2); _metricsLayout.SetColumnSpan(_breakdownMetrics,wide?2:1);
                _statusWide=wide;
            }
            if(wide) _metricsLayout.ColumnStyles[0].Width=left;
            _selfMetrics.TextAlign=wide?ContentAlignment.MiddleRight:ContentAlignment.MiddleLeft;
            int line=OceanTheme.LineHeight(graphics,_secondaryMetrics.Font,1)+ScalePx(6,scale);
            _metricsLayout.RowStyles.Clear();
            _metricsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,line));
            if(!wide) _metricsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,line));
            _metricsLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            _rootLayout.RowStyles[1].Height=line*(wide?3:4)+ScalePx(6,scale);
        }

        private void UpdateFooterLayout(float scale, int availableWidth, Graphics graphics)
        {
            if (_footerAuthor == null) return;
            int hint = OceanTheme.TextWidth(graphics,_footerHint.Text,_footerHint.Font)+ScalePx(16,scale);
            int author = OceanTheme.TextWidth(graphics,_footerAuthor.Text,_footerAuthor.Font)+ScalePx(24,scale);
            int actionWidth=0, buttonHeight=OceanTheme.LineHeight(graphics,_folderButton.Font,1)+ScalePx(14,scale);
            foreach (Button button in new Button[] { _diagnosticsButton, _folderButton, _glossaryButton }) {
                button.AutoSize=false;
                string text=button==_diagnosticsButton?"Diagnostics: ERROR":button.Text;
                int width=OceanTheme.TextWidth(graphics,text,button.Font)+ScalePx(26,scale);
                button.MinimumSize=Size.Empty; button.Size=new Size(width,buttonHeight);
                button.Margin=new Padding(ScalePx(3,scale),0,ScalePx(3,scale),0);
                actionWidth+=width+button.Margin.Horizontal;
            }
            bool wide=OceanTheme.FooterFits(availableWidth,hint,author,actionWidth,ScalePx(18,scale));
            if (_footerWide!=wide) {
                _footerLayout.SuspendLayout();
                _footerLayout.Controls.Clear(); _footerLayout.ColumnStyles.Clear(); _footerLayout.RowStyles.Clear();
                _footerLayout.ColumnCount=wide?3:2; _footerLayout.RowCount=wide?1:2;
                _footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,hint));
                _footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                if(wide) _footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,actionWidth));
                _footerLayout.Controls.Add(_footerHint,0,0); _footerLayout.SetColumnSpan(_footerHint,1);
                _footerLayout.Controls.Add(_footerAuthor,1,0); _footerLayout.SetColumnSpan(_footerAuthor,1);
                _footerLayout.Controls.Add(_footerActions,wide?2:0,wide?0:1); _footerLayout.SetColumnSpan(_footerActions,wide?1:2);
                _footerLayout.ResumeLayout(true); _footerWide=wide;
            }
            _footerLayout.ColumnStyles[0].Width=hint;
            if(wide) _footerLayout.ColumnStyles[2].Width=actionWidth;
            _footerLayout.RowStyles.Clear();
            int labelHeight=OceanTheme.LineHeight(graphics,_footerHint.Font,1)+ScalePx(8,scale);
            if(!wide) _footerLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,labelHeight));
            _footerLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,buttonHeight));
            _footerAuthor.TextAlign=wide?ContentAlignment.MiddleCenter:ContentAlignment.MiddleRight;
            _footerActions.Padding=Padding.Empty;
            _rootLayout.RowStyles[3].Height=buttonHeight+(wide?0:labelHeight)+ScalePx(9,scale);
        }

        private void ApplySplitterBounds(int dpi)
        {
            if(_processLayout==null || !_processLayout.Visible || _processLayout.Height<40) return;
            _sizingSplit=true;
            try {
                int gap=OceanTheme.Px(7,dpi), height=_processLayout.ClientSize.Height;
                _processLayout.Panel1MinSize=0; _processLayout.Panel2MinSize=0;
                _processLayout.SplitterWidth=gap;
                int usable=Math.Max(0,height-gap);
                int top=Math.Min(OceanTheme.Px(125,dpi),usable/3);
                int bottom=Math.Min(OceanTheme.Px(125,dpi),usable/3);
                if(usable>2) {
                    int distance=OceanTheme.SplitDistance(usable,top,bottom,OceanTheme.Px(_splitLogicalHeight,dpi));
                    if (_processLayout.SplitterDistance!=distance) _processLayout.SplitterDistance=distance;
                    _processLayout.Panel1MinSize=top; _processLayout.Panel2MinSize=bottom;
                }
                _splitDpi=dpi;
            } finally { _sizingSplit=false; }
        }

        private void ApplyResponsiveColumns(int dpi,bool dpiChanged)
        {
            _sizingColumns=true;
            try { using(Graphics graphics=CreateGraphics()) {
                foreach(DataGridView grid in new[]{_processGrid,_memoryBreakdownGrid,_historyGrid}) {
                    if(!grid.Visible && !dpiChanged) continue;
                    int[] preferred=grid==_processGrid?new[]{165,150,135,85,150,155,115,115}:grid==_memoryBreakdownGrid?new[]{225,120,155,155,120,100}:new[]{150,145,145,145,125};
                    
                    int[] minimum=new int[preferred.Length];
                    for(int i=0;i<preferred.Length;i++) {
                        DataGridViewColumn col=grid.Columns[i];
                        if(!col.Visible) { minimum[i]=0; continue; }
                        minimum[i]=Math.Max(OceanTheme.Px(preferred[i],dpi),OceanTheme.TextWidth(graphics,col.HeaderText,grid.ColumnHeadersDefaultCellStyle.Font)+OceanTheme.Px(36,dpi));
                        col.MinimumWidth=minimum[i];
                        col.HeaderCell.Style.Alignment=col.DefaultCellStyle.Alignment==DataGridViewContentAlignment.NotSet?DataGridViewContentAlignment.MiddleLeft:col.DefaultCellStyle.Alignment;
                    }
                    if(_manualColumnWidths.Contains(grid)) continue;
                    int width=grid.ClientSize.Width-OceanTheme.Px(20,dpi);
                    int[] weights=grid==_processGrid?new[]{3,3,2,1,2,2,2,2}:grid==_memoryBreakdownGrid?new[]{3,2,2,2,1,1}:new[]{2,2,2,2,2};
                    for(int i=0;i<weights.Length;i++) if(!grid.Columns[i].Visible) weights[i]=0;
                    int[] widths=OceanTheme.FillColumns(width,minimum,weights);
                    for(int i=0;i<widths.Length;i++) if(grid.Columns[i].Visible && grid.Columns[i].Width!=widths[i]) grid.Columns[i].Width=widths[i];
                }
            }} finally { _sizingColumns=false; }
        }

        private void LogUiResources(string action)
        {
            if(!_diagnostics.IsEnabled) return;
            try { using(Process me=Process.GetCurrentProcess()) { _diagnostics.LogEvent(action,"Handles="+me.HandleCount+"; GDI="+NativeMemory.GuiResources(me.Handle,0)+"; USER="+NativeMemory.GuiResources(me.Handle,1),0); } }
            catch(Exception ex) { _diagnostics.LogException("UI resource sample failed",ex); }
        }

        private void ApplyDpiFonts(float scale)
        {
            // Fonts use points, which GDI scales for the monitor. Only geometry is manually scaled.
            SetControlFont(_secondaryMetrics, OceanTheme.Small, FontStyle.Regular);
            SetControlFont(_selfMetrics, OceanTheme.Small, FontStyle.Regular);
            SetControlFont(_breakdownMetrics, OceanTheme.Small, FontStyle.Regular);
            SetControlFont(_tabs, OceanTheme.Body, FontStyle.Regular);
            SetControlFont(_detailsBox, OceanTheme.Body, FontStyle.Regular);
            SetControlFont(_processSearch,OceanTheme.Body,FontStyle.Regular); SetControlFont(_memoryView,OceanTheme.Body,FontStyle.Regular);
            _processSearch.Width=ScalePx(180,scale); _memoryView.Width=ScalePx(190,scale);
            if(_memoryView.DrawMode==DrawMode.OwnerDrawFixed) _memoryView.ItemHeight=Math.Max(_memoryView.Font.Height+ScalePx(4,scale),ScalePx(23,scale));
            SetControlFont(_footerHint, OceanTheme.Small, FontStyle.Regular);
            SetControlFont(_footerAuthor, OceanTheme.Small, FontStyle.Regular);
            SetControlFont(_memoryBreakdownExplanation, OceanTheme.Small, FontStyle.Regular);
            SetControlFont(_memoryReconciliation, OceanTheme.Small, FontStyle.Regular);
            foreach (Label title in _cardTitleLabels) SetControlFont(title, OceanTheme.Heading, FontStyle.Bold);
            foreach (Label value in _cardValueLabels) SetControlFont(value, value == _liveValue ? OceanTheme.LiveValue : OceanTheme.CardValue, FontStyle.Bold);
            foreach (Label title in _memoryCardTitleLabels) SetControlFont(title, OceanTheme.Small, FontStyle.Bold);
            foreach (Label value in _memoryCardValueLabels) SetControlFont(value, OceanTheme.SummaryValue, FontStyle.Bold);
            if (_detailsHeader != null) SetControlFont(_detailsHeader, OceanTheme.Heading, FontStyle.Bold);
            if (_detailsLegend != null) SetControlFont(_detailsLegend, OceanTheme.Small, FontStyle.Regular);
            ApplyGridFonts(_processGrid, scale); ApplyGridFonts(_memoryBreakdownGrid, scale); ApplyGridFonts(_historyGrid, scale);
        }

        private static int ScalePx(float value, float scale)
        {
            return Math.Max(1, (int)Math.Round(value * scale));
        }

        private static Font CreateUiFont(float size, FontStyle style) { return OceanTheme.Font(size, style); }
        private static void SetControlFont(Control control, float size, FontStyle style) { if (control != null) control.Font = OceanTheme.Font(size, style); }
        private void ApplyGridProfessionalStyle(DataGridView grid) { if (grid != null) OceanTheme.StyleGrid(grid); }

        private void ApplyGridGeometry(DataGridView grid, float scale)
        {
            if (grid == null) return;
            int rowHeight,headerHeight;
            using(Graphics graphics=CreateGraphics()) {
                rowHeight=Math.Max(ScalePx(OceanTheme.RowHeight,scale),OceanTheme.LineHeight(graphics,OceanTheme.Font(OceanTheme.Body,FontStyle.Regular),1)+ScalePx(8,scale));
                headerHeight=Math.Max(ScalePx(OceanTheme.HeaderHeight,scale),OceanTheme.LineHeight(graphics,OceanTheme.Font(OceanTheme.Small,FontStyle.Bold),1)+ScalePx(10,scale));
            }
            grid.RowTemplate.Height = rowHeight;
            grid.ColumnHeadersHeight = headerHeight;

            grid.DefaultCellStyle.Padding = new Padding(ScalePx(4, scale), ScalePx(1, scale), ScalePx(4, scale), ScalePx(1, scale));
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(ScalePx(4, scale), ScalePx(1, scale), ScalePx(4, scale), ScalePx(1, scale));
            foreach (DataGridViewRow row in grid.Rows) row.Height = rowHeight;
        }

        private void ApplyGridFonts(DataGridView grid, float scale)
        {
            grid.Font = OceanTheme.Font(OceanTheme.Body, FontStyle.Regular);
            grid.ColumnHeadersDefaultCellStyle.Font = OceanTheme.Font(OceanTheme.Small, FontStyle.Bold);
            if (grid == _processGrid) _gridBoldFont = OceanTheme.Font(OceanTheme.Body, FontStyle.Bold);
            if (grid == _memoryBreakdownGrid && grid.Rows.Count >= 6)
            {
                _memoryBreakdownBoldFont = OceanTheme.Font(OceanTheme.Body, FontStyle.Bold);
                grid.Rows[5].DefaultCellStyle.Font = _memoryBreakdownBoldFont;
            }
        }

        private void QueueLayoutRefresh()
        {
            if (WindowState == FormWindowState.Minimized) return;
            _layoutDebounceTimer.Stop();
            _layoutDebounceTimer.Start();
        }

        private void RestoreFromTray()
        {
            if (_diagnostics.IsEnabled) _diagnostics.LogEvent("Window restored", "RAM Trace restored from the notification area.", 0);
            _diagWasMinimized = false;
            _normalProcessInterval = 3000;
            if (_processTimer.Interval > 3000 && GetRollingCpu() < 0.8)
                SetProcessSamplingInterval(3000, "Window restored to normal sampling.");
            else
                RebaseProcessScheduleDiagnostics();
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized)
            {
                _layoutDebounceTimer.Stop();
                if (_diagnostics.IsEnabled && !_diagWasMinimized) _diagnostics.LogEvent("Window minimised", "RAM Trace moved to the notification area.", 0);
                _diagWasMinimized = true;
                _normalProcessInterval = 5000;
                if (_processTimer.Interval < 5000)
                    SetProcessSamplingInterval(5000, "Window minimised to tray.");
                else
                    RebaseProcessScheduleDiagnostics();
                Hide();
                return;
            }

            bool stateChanged = WindowState != _lastLayoutWindowState;
            if (stateChanged)
                ApplyDeterministicLayout(true);
            else
                QueueLayoutRefresh();

            if (_diagWasMinimized && _diagnostics.IsEnabled)
                _diagnostics.LogEvent("Window restored", "RAM Trace window restored from a minimised state.", 0);
            _diagWasMinimized = false;
        }

        protected override void OnResizeEnd(EventArgs e)
        {
            _layoutDebounceTimer.Stop();
            ApplyDeterministicLayout(true);
            base.OnResizeEnd(e);
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_DPICHANGED = 0x02E0;
            bool dpiChanged = m.Msg == WM_DPICHANGED;
            if (dpiChanged && _diagnostics.IsEnabled)
                _diagnostics.LogEvent("DPI change", "Windows reported a per-monitor DPI change.", 0);
            base.WndProc(ref m);
            if (dpiChanged && IsHandleCreated)
                BeginInvoke(new Action(delegate { ApplyDeterministicLayout(true); }));
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_reallyExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                _normalProcessInterval = 5000;
                if (_processTimer.Interval < 5000)
                    SetProcessSamplingInterval(5000, "Window closed to tray.");
                else
                    RebaseProcessScheduleDiagnostics();
                Hide();
                return;
            }
            _systemTimer.Stop();
            _persistTimer.Stop();
            _diagnosticHeartbeatTimer.Stop();
            _processTimer.Stop();
            _processGridInteractionTimer.Stop();
            _layoutDebounceTimer.Stop();
            StopProcessWorker();
            if (_diagnostics.IsEnabled)
            {
                _diagnostics.LogEvent("Application shutdown", "RAM Trace is closing normally.", 0);
                _diagnosticHeartbeatTimer.Stop();
                _diagnostics.StopSession("Application shutdown");
                if (_diagnosticsButton != null) _diagnosticsButton.Text = "Diagnostics: OFF";
            }
            PersistState();
            _trayIcon.Visible = false;
            _diagnostics.Dispose();
            ContextMenuStrip trayMenu = _trayIcon.ContextMenuStrip;
            _trayIcon.Dispose();
            if (trayMenu != null) trayMenu.Dispose();
            if (_ownedTrayIcon != null) { _ownedTrayIcon.Dispose(); _ownedTrayIcon = null; }
            _systemTimer.Dispose(); _persistTimer.Dispose(); _diagnosticHeartbeatTimer.Dispose();
            _processTimer.Dispose(); _processGridInteractionTimer.Dispose(); _layoutDebounceTimer.Dispose();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { _themeTips.Dispose(); if (_ownedFormIcon != null) { _ownedFormIcon.Dispose(); _ownedFormIcon = null; } }
        }

        private void RecordStartupMilestone(string name)
        {
            StartupPerformance.Mark(name);
            if (_diagnostics.IsEnabled)
            {
                StartupMarker latest = StartupPerformance.Snapshot().Last();
                _diagnostics.LogEvent("Startup", latest.Name, latest.ElapsedMs);
            }
        }

        private void SystemTick()
        {
            if (DateTime.Today != _statDate) Rollover(DateTime.Today);

            long diagSystemStart = _diagnostics.IsEnabled ? Stopwatch.GetTimestamp() : 0L;
            MemorySnapshot mem = NativeMemory.Read();
            if (_diagnostics.IsEnabled)
                _diagLastSystemSampleMs = (Stopwatch.GetTimestamp() - diagSystemStart) * 1000.0 / Stopwatch.Frequency;
            if (!mem.PhysicalValid) { _lastSystemUtc = DateTime.MinValue; _liveValue.Text = "N/A"; _secondaryMetrics.Text = "System sample unavailable"; UpdateAccountingStatus(); return; }
            _lastSystemUtc = mem.TimestampUtc;

            _totalPhysicalBytes = mem.TotalPhysical;
            ulong used = mem.TotalPhysical - mem.AvailablePhysical;
            _diagLastLiveSystemRamBytes = used;
            _systemSamples++;
            _systemSumBytes += used;
            if (used < _systemMinBytes) _systemMinBytes = used;
            if (used > _systemPeakBytes) _systemPeakBytes = used;

            double avg = _systemSamples > 0 ? _systemSumBytes / _systemSamples : 0;
            double percent = mem.TotalPhysical > 0 ? (used * 100.0 / mem.TotalPhysical) : 0;
            _liveValue.Text = FormatBytes(used) + "  (" + percent.ToString("0.0", CultureInfo.InvariantCulture) + "%)";
            _avgValue.Text = FormatBytes((ulong)Math.Max(0, avg));
            _peakValue.Text = FormatBytes(_systemPeakBytes);
            _lowValue.Text = _systemMinBytes == ulong.MaxValue ? "--" : FormatBytes(_systemMinBytes);

            _secondaryMetrics.Text = "Available: " + FormatBytes(mem.AvailablePhysical)
                + "    Cache: " + (mem.KernelValid ? FormatBytes(mem.SystemCache) : "N/A")
                + "    Total: " + FormatBytes(mem.TotalPhysical);

            UpdateAccountingStatus();

            long diagFooterStart = _diagnostics.IsEnabled ? Stopwatch.GetTimestamp() : 0L;
            UpdateSelfMetrics();
            UpdateTrayText(percent, used);
            if (_diagnostics.IsEnabled)
            {
                _diagLastFooterMs = (Stopwatch.GetTimestamp() - diagFooterStart) * 1000.0 / Stopwatch.Frequency;
                bool throttled = _processTimer.Interval > _normalProcessInterval;
                if (throttled != _diagLastThrottleState)
                {
                    _diagnostics.UpdateThrottleState(throttled);
                    _diagLastThrottleState = throttled;
                }
                _diagnostics.FlushIfDue();
            }
            if (!_firstValidSystemSampleMarked)
            {
                _firstValidSystemSampleMarked = true;
                RecordStartupMilestone("First RAM sample completed");
            }
        }

        private void UpdateSelfMetrics()
        {
            try
            {
                using (Process me = Process.GetCurrentProcess())
                {
                    DateTime now = DateTime.UtcNow;
                    TimeSpan cpu = me.TotalProcessorTime;
                    double elapsedMs = (now - _lastCpuWall).TotalMilliseconds;
                    double cpuMs = (cpu - _lastCpuTime).TotalMilliseconds;
                    double cpuPercent = 0;
                    if (elapsedMs > 0)
                        cpuPercent = cpuMs / (elapsedMs * Math.Max(1, Environment.ProcessorCount)) * 100.0;
                    if (cpuPercent < 0) cpuPercent = 0;

                    _lastCpuWall = now;
                    _lastCpuTime = cpu;
                    _cpuWindow.Enqueue(cpuPercent);
                    while (_cpuWindow.Count > 10) _cpuWindow.Dequeue();
                    double avgCpu = GetRollingCpu();
                    ProcessMemoryReading self = NativeMemory.ReadProcessMemory(me);
                    double selfMb = self.Basis == MemoryBasis.PrivateWorkingSet ? self.Bytes / 1048576.0 : 0;

                    // v1.2.6 real-user diagnostics showed five throttle transitions even
                    // though session CPU averaged about 0.30% and peaked around 0.80%.
                    // Keep throttling, but require sustained pressure before slowing the
                    // process sampler, and use a separate lower recovery threshold.
                    if (avgCpu > 1.0)
                    {
                        _cpuAboveHardSeconds++;
                        _cpuAboveSoftSeconds++;
                        _lowCpuSeconds = 0;
                    }
                    else if (avgCpu > 0.8)
                    {
                        _cpuAboveHardSeconds = 0;
                        _cpuAboveSoftSeconds++;
                        _lowCpuSeconds = 0;
                    }
                    else
                    {
                        _cpuAboveHardSeconds = 0;
                        _cpuAboveSoftSeconds = 0;
                        if (avgCpu < 0.45) _lowCpuSeconds++;
                        else _lowCpuSeconds = 0;
                    }

                    if (_cpuAboveHardSeconds >= 3)
                    {
                        SetProcessSamplingInterval(10000, "Sustained rolling CPU above 1.0%.");
                        _cpuAboveHardSeconds = 0;
                        _cpuAboveSoftSeconds = 0;
                    }
                    else if (_cpuAboveSoftSeconds >= 5)
                    {
                        SetProcessSamplingInterval(Math.Max(_normalProcessInterval, 5000), "Sustained rolling CPU above 0.8%.");
                        _cpuAboveSoftSeconds = 0;
                    }
                    else if (_lowCpuSeconds >= 15 && _processTimer.Interval != _normalProcessInterval)
                    {
                        SetProcessSamplingInterval(_normalProcessInterval, "Rolling CPU remained below the recovery threshold.");
                        _lowCpuSeconds = 0;
                    }

                    string budget = _processTimer.Interval > _normalProcessInterval ? "THROTTLED" : "OK";
                    if (selfMb > 80.0 && budget == "OK") budget = "RAM HIGH";

                    _selfMetrics.Text = "RAM Trace V2.1: " + (self.Basis == MemoryBasis.Unavailable ? "N/A" : FormatBytes(self.Bytes) + " " + (self.Basis == MemoryBasis.PrivateWorkingSet ? "PWS" : self.Basis == MemoryBasis.PrivateBytes ? "private bytes" : "WS"))
                        + "    " + avgCpu.ToString("0.00", CultureInfo.InvariantCulture)
                        + "% CPU    Budget: " + budget;
                }
            }
            catch
            {
                _selfMetrics.Text = "RAM Trace V2.1 resource reading unavailable";
            }
        }

        private double GetRollingCpu()
        {
            if (_cpuWindow.Count == 0) return 0.0;
            double total = 0.0;
            foreach (double value in _cpuWindow) total += value;
            return total / _cpuWindow.Count;
        }

        private void SetProcessSamplingInterval(int intervalMs, string reason)
        {
            intervalMs = Math.Max(_normalProcessInterval, intervalMs);
            if (_processTimer.Interval == intervalMs) return;
            _processTimer.Interval = intervalMs;
            RebaseProcessScheduleDiagnostics();
            if (_diagnostics.IsEnabled)
                _diagnostics.LogEvent("Process sampling interval changed", (reason ?? "Sampling policy update") + " Interval=" + intervalMs.ToString(CultureInfo.InvariantCulture) + " ms.", 0);
        }

        private void RebaseProcessScheduleDiagnostics()
        {
            _diagLastProcessRequestUtc = DateTime.MinValue;
            _diagLastProcessRequestIntervalMs = _processTimer.Interval;
        }

        private void UpdateTrayText(double percent, ulong used)
        {
            string text = "RAM Trace | " + percent.ToString("0.0", CultureInfo.InvariantCulture) + "% | " + FormatBytes(used);
            if (text.Length > 63) text = text.Substring(0, 63);
            _trayIcon.Text = text;
        }

        private void StartProcessWorker()
        {
            if (_processWorkerThread != null || _processWorkerStopping) return;
            _processWorkerThread = new Thread(ProcessWorkerLoop);
            _processWorkerThread.IsBackground = true;
            _processWorkerThread.Name = "RAM Trace process sampler";
            _processWorkerThread.Start();
        }

        private void StopProcessWorker()
        {
            _processWorkerStopping = true;
            try { _processWorkSignal.Set(); } catch { }
            Thread worker = _processWorkerThread;
            if (worker != null && worker.IsAlive && worker != Thread.CurrentThread)
            {
                try { if (!worker.Join(10000) && _diagnostics.IsEnabled) _diagnostics.LogWarning("Sampler shutdown timeout", "Sampler retains ownership of its signal until exit.", 0); } catch { }
            }
            // Worker owns the signal until it exits, even if the join timed out.
            Interlocked.Exchange(ref _processCycleGate, 0);
        }

        private void RequestProcessSnapshot(bool startupRequest)
        {
            if (_processWorkerStopping || IsDisposed || Disposing) return;

            DateTime nowUtc = DateTime.UtcNow;
            int expectedInterval = _processTimer.Interval;
            double actualIntervalMs = 0;
            double timerDriftMs = 0;
            if (_diagnostics.IsEnabled && _diagLastProcessRequestUtc != DateTime.MinValue
                && _diagLastProcessRequestIntervalMs == expectedInterval)
            {
                actualIntervalMs = (nowUtc - _diagLastProcessRequestUtc).TotalMilliseconds;
                timerDriftMs = Math.Max(0, actualIntervalMs - expectedInterval);
            }
            if (_diagnostics.IsEnabled)
            {
                _diagLastProcessRequestUtc = nowUtc;
                _diagLastProcessRequestIntervalMs = expectedInterval;
            }

            if (Interlocked.CompareExchange(ref _processCycleGate, 1, 0) != 0)
            {
                Interlocked.Increment(ref _skippedProcessScansSinceLastSample);
                Interlocked.Increment(ref _totalSkippedProcessScans);
                return;
            }

            ProcessScanRequest request = new ProcessScanRequest();
            request.RequestedUtc = nowUtc;
            request.RequestTimestamp = Stopwatch.GetTimestamp();
            request.ExpectedIntervalMs = expectedInterval;
            request.ActualIntervalMs = actualIntervalMs;
            request.TimerDriftMs = timerDriftMs;
            request.IsStartup = startupRequest;
            request.DiagnosticsEnabledAtRequest = _diagnostics.IsEnabled;
            request.DiagnosticGeneration = _diagnostics.SessionGeneration;

            lock (_processRequestSync)
            {
                _pendingProcessRequest = request;
            }
            _processWorkSignal.Set();
        }

        private void ProcessWorkerLoop()
        {
            try { while (!_processWorkerStopping)
            {
                try { _processWorkSignal.WaitOne(); }
                catch { break; }
                if (_processWorkerStopping) break;

                ProcessScanRequest request = null;
                lock (_processRequestSync)
                {
                    request = _pendingProcessRequest;
                    _pendingProcessRequest = null;
                }
                if (request == null)
                {
                    Interlocked.Exchange(ref _processCycleGate, 0);
                    continue;
                }

                ProcessScanSnapshot snapshot = null;
                try
                {
                    snapshot = BuildProcessSnapshot(request);
                }
                catch (Exception ex)
                {
                    if (_diagnostics.IsEnabled && request.DiagnosticGeneration == _diagnostics.SessionGeneration) _diagnostics.LogException("Process scan exception", ex);
                }

                if (_processWorkerStopping)
                {
                    Interlocked.Exchange(ref _processCycleGate, 0);
                    break;
                }

                if (snapshot == null)
                {
                    Interlocked.Exchange(ref _processCycleGate, 0);
                    continue;
                }

                try
                {
                    BeginInvoke(new Action<ProcessScanSnapshot>(ApplyProcessSnapshot), snapshot);
                }
                catch
                {
                    Interlocked.Exchange(ref _processCycleGate, 0);
                }
            } }
            finally { _processWorkSignal.Dispose(); }
        }

        private ProcessScanSnapshot BuildProcessSnapshot(ProcessScanRequest request)
        {
            bool diagEnabled = request.DiagnosticsEnabledAtRequest && _diagnostics.IsEnabled && request.DiagnosticGeneration == _diagnostics.SessionGeneration;
            Stopwatch scanTotal = Stopwatch.StartNew();
            double diagServiceMs = 0;
            double diagEnumerationMs = 0;
            double diagMemoryMs = 0;
            double diagGroupingMs = 0;
            double diagMetadataMs = 0;
            double diagAccountingMs = 0;
            int diagMetadataHits = 0;
            int diagMetadataMisses = 0;
            int diagMetadataDeferred = 0;

            DateTime nowUtc = DateTime.UtcNow;
            int[] failureCounts = new int[6];
            ScanCounters counters = new ScanCounters { MeasureTiming = diagEnabled };
            _instanceCache.Begin();
            long cacheStart = diagEnabled ? Stopwatch.GetTimestamp() : 0;
            _metadataCache.Trim(nowUtc, counters);
            if (diagEnabled) counters.CacheMaintenanceMs += (Stopwatch.GetTimestamp()-cacheStart)*1000.0/Stopwatch.Frequency;
            if (_lastServiceRefreshUtc == DateTime.MinValue || (nowUtc - _lastServiceRefreshUtc).TotalSeconds >= 30.0)
            {
                long diagServiceStart = diagEnabled ? Stopwatch.GetTimestamp() : 0L;

                counters.ServiceRefreshes++;
                DateTime mappingStart = DateTime.UtcNow;
                Dictionary<int, List<string>> serviceKeys;
                Dictionary<int, List<string>> refreshed = ServiceEnumerator.GetServicesByProcess(counters, out serviceKeys);
                _cachedServiceKeys = new Dictionary<int, string>();
                foreach (KeyValuePair<int,List<string>> entry in serviceKeys) {
                    entry.Value.Sort(StringComparer.OrdinalIgnoreCase);
                    _cachedServiceKeys[entry.Key] = string.Join("|", entry.Value.Select(v => v.Length.ToString(CultureInfo.InvariantCulture) + ":" + v));
                }
                _serviceMappingStartUtc = counters.ServiceError == 0 ? mappingStart : DateTime.MinValue;
                Dictionary<int, string> serviceText = new Dictionary<int, string>(refreshed.Count);
                foreach (KeyValuePair<int, List<string>> item in refreshed)
                {
                    item.Value.Sort(StringComparer.OrdinalIgnoreCase);
                    serviceText[item.Key] = item.Value.Count == 0 ? string.Empty : string.Join(", ", item.Value);
                }
                _cachedServicesByPid = refreshed;
                _cachedServiceTextByPid = serviceText;
                _lastServiceRefreshUtc = nowUtc;
                if (diagEnabled)
                {
                    diagServiceMs = (Stopwatch.GetTimestamp() - diagServiceStart) * 1000.0 / Stopwatch.Frequency;

                }
            }

            Dictionary<int, List<string>> servicesByPid = _cachedServicesByPid;
            Dictionary<int, string> serviceTextByPid = _cachedServiceTextByPid;
            _metadataLookupsThisScan = 0;
            _metadataLookupTicksThisScan = 0;
            Dictionary<string, ProcessGroupSample> groups = new Dictionary<string, ProcessGroupSample>(StringComparer.OrdinalIgnoreCase);
            ulong reliablePrivateTotal = 0;
            int unclassifiedProcessCount = 0;

            long diagEnumerationStart = diagEnabled ? Stopwatch.GetTimestamp() : 0L;
            Process[] processes = Process.GetProcesses();
            if (diagEnabled)
                diagEnumerationMs = (Stopwatch.GetTimestamp() - diagEnumerationStart) * 1000.0 / Stopwatch.Frequency;

            HashSet<int> activePids = new HashSet<int>();
            foreach (Process p in processes)
            {
                try
                {
                    if (_processWorkerStopping) continue;
                    activePids.Add(p.Id);
                    long diagMemoryStart = diagEnabled ? Stopwatch.GetTimestamp() : 0L;
                    ProcessInstance instance;
                    ProcessMemoryReading reading = NativeMemory.ReadProcessMemory(p, _instanceCache, counters, nowUtc, out instance);
                    bool reliablePrivate = reading.Basis == MemoryBasis.PrivateWorkingSet;
                    bool countsTowardAccounting = reliablePrivate && p.Id != 0 && p.Id != 4;
                    failureCounts[(int)reading.Failure]++;
                    if (!reliablePrivate) unclassifiedProcessCount++;
                    if (diagEnabled)
                        diagMemoryMs += (Stopwatch.GetTimestamp() - diagMemoryStart) * 1000.0 / Stopwatch.Frequency;

                    string procName = SafeProcessName(p);
                    List<string> services;
                    services = null;
                    bool validServiceMapping = !string.IsNullOrEmpty(instance.PathKey) && ProcessGroupIdentity.CanUseServiceMapping(instance.Creation, _serviceMappingStartUtc);
                    if (validServiceMapping) servicesByPid.TryGetValue(p.Id, out services);
                    else if (servicesByPid.ContainsKey(p.Id)) {
                        counters.ServiceInvalidations++;
                        // A newer creation time disproves the cached PID association.
                        if (instance.Verified && !ProcessGroupIdentity.CanUseServiceMapping(instance.Creation, _serviceMappingStartUtc)) {
                            servicesByPid.Remove(p.Id); serviceTextByPid.Remove(p.Id); _cachedServiceKeys.Remove(p.Id);
                        }
                    }
                    int hostedServiceCount = services == null ? 0 : services.Count;
                    string serviceText = string.Empty;
                    if (hostedServiceCount > 0 && !serviceTextByPid.TryGetValue(p.Id, out serviceText)) serviceText = string.Empty;

                    int diagHitsBefore = counters.MetadataHits;
                    int diagLookupBefore = _metadataLookupsThisScan;
                    long diagMetadataStart = diagEnabled ? Stopwatch.GetTimestamp() : 0L;
                    ProcessIdentity identity = ResolveProcessIdentity(instance, procName, hostedServiceCount > 0, nowUtc, counters);
                    if (diagEnabled)
                    {
                        double elapsedMeta = (Stopwatch.GetTimestamp() - diagMetadataStart) * 1000.0 / Stopwatch.Frequency;
                        diagMetadataMs += elapsedMeta;
                        if (counters.MetadataHits > diagHitsBefore) diagMetadataHits++;
                        else if (_metadataLookupsThisScan > diagLookupBefore) diagMetadataMisses++;
                        else diagMetadataDeferred++;

                    }

                    string type = hostedServiceCount > 0 ? "Service" : identity.Type;
                    string displayName = identity.FriendlyName;
                    if (procName.Equals("svchost", StringComparison.OrdinalIgnoreCase) && hostedServiceCount > 0)
                    {
                        if (hostedServiceCount == 1) displayName = "Service Host: " + services[0];
                        else displayName = "Service Host: " + services[0] + " +" + (hostedServiceCount - 1).ToString(CultureInfo.InvariantCulture);
                    }
                    if (procName.Equals("System", StringComparison.OrdinalIgnoreCase) || p.Id == 0 || p.Id == 4)
                        type = "System";

                    long diagGroupingStart = diagEnabled ? Stopwatch.GetTimestamp() : 0L;
                    string serviceKey;
                    if (hostedServiceCount == 0 || !_cachedServiceKeys.TryGetValue(p.Id, out serviceKey)) serviceKey = string.Empty;
                    string key = ProcessGroupIdentity.Key(procName, instance.PathKey, serviceKey);
                    ProcessGroupSample group;
                    if (!groups.TryGetValue(key, out group))
                    {
                        group = new ProcessGroupSample();
                        group.Key = key;
                        group.Name = displayName;
                        group.TechnicalName = procName;
                        group.Type = type;
                        group.Services = serviceText;
                        group.Company = identity.Company;
                        group.BelongsTo = identity.BelongsTo;
                        group.Purpose = identity.Purpose;
                        group.IdentityEvaluated = true;
                        group.IdentityVerified = instance.Verified && !string.IsNullOrEmpty(instance.PathKey);
                        group.ExecutablePath = instance.Path;
                        group.KernelIdentity = p.Id == 0 || p.Id == 4;
                        groups[key] = group;
                    }
                    if (string.IsNullOrWhiteSpace(group.Company) && !string.IsNullOrWhiteSpace(identity.Company)) group.Company = identity.Company;
                    if (string.IsNullOrWhiteSpace(group.BelongsTo) && !string.IsNullOrWhiteSpace(identity.BelongsTo)) group.BelongsTo = identity.BelongsTo;
                    MeasurementIntegrity.AddReading(group, reading, countsTowardAccounting);
                    if (diagEnabled)
                        diagGroupingMs += (Stopwatch.GetTimestamp() - diagGroupingStart) * 1000.0 / Stopwatch.Frequency;
                }
                catch { }
                finally { p.Dispose(); }
            }
            foreach (int pid in servicesByPid.Keys.Where(pid => !activePids.Contains(pid)).ToArray()) {
                servicesByPid.Remove(pid); serviceTextByPid.Remove(pid); _cachedServiceKeys.Remove(pid); counters.ServiceInvalidations++;
            }
            long cacheEndStart = diagEnabled ? Stopwatch.GetTimestamp() : 0;
            _instanceCache.End(counters);
            if (diagEnabled) counters.CacheMaintenanceMs += (Stopwatch.GetTimestamp()-cacheEndStart)*1000.0/Stopwatch.Frequency;
            counters.InstanceCount = _instanceCache.Count;
            counters.MetadataCount = _metadataCache.Count;


            long diagAccountingStart = diagEnabled ? Stopwatch.GetTimestamp() : 0L;
            DateTime completedUtc = DateTime.UtcNow;
            int pws = 0, priv = 0, ws = 0, complete = 0, partial = 0, failed = 0;
            foreach (ProcessGroupSample group in groups.Values)
            {
                reliablePrivateTotal = MeasurementIntegrity.Add(reliablePrivateTotal, group.AccountingPrivateBytes);
                pws += group.PwsCount; priv += group.PrivateBytesCount; ws += group.WorkingSetCount;
                if (group.PwsCount == group.InstanceCount) complete++; else if (group.PwsCount > 0) partial++; else failed++;
            }
            AccountingQuality quality = AccountingQuality.Calculate(NativeMemory.Read(), reliablePrivateTotal);
            quality.ProcessStartedUtc = nowUtc; quality.ProcessCompletedUtc = completedUtc; quality.CalculatedUtc = DateTime.UtcNow;
            quality.Seen = processes.Length; quality.Pws = pws; quality.PrivateBytes = priv; quality.WorkingSet = ws;
            quality.Unavailable = Math.Max(0, processes.Length-pws-priv-ws); quality.CompleteGroups=complete; quality.PartialGroups=partial; quality.NoPwsGroups=failed;
            Array.Copy(failureCounts, quality.Failures, failureCounts.Length);
            if (diagEnabled)
                diagAccountingMs = (Stopwatch.GetTimestamp() - diagAccountingStart) * 1000.0 / Stopwatch.Frequency;

            int serviceCount = 0;
            foreach (List<string> serviceList in servicesByPid.Values) serviceCount += serviceList.Count;
            int svchostGroups = 0;
            foreach (ProcessGroupSample g in groups.Values)
            {
                if (g.TechnicalName.Equals("svchost", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(g.Services)) svchostGroups++;
            }

            scanTotal.Stop();
            ProcessScanSnapshot snapshot = new ProcessScanSnapshot();
            snapshot.Request = request;
            snapshot.Counters = counters;
            snapshot.Quality = quality;
            snapshot.Groups = groups;
            snapshot.WindowsProcessCount = processes.Length;
            snapshot.ServiceCount = serviceCount;
            snapshot.SvchostServiceGroupCount = svchostGroups;
            snapshot.UnclassifiedProcessCount = unclassifiedProcessCount;
            snapshot.AccountingProcessPrivateBytes = quality.Process;
            snapshot.AccountingKernelBytes = quality.Kernel;
            snapshot.AccountingKernelPagedBytes = quality.RawPaged;
            snapshot.AccountingKernelNonPagedBytes = quality.RawNonPaged;
            snapshot.AccountingOtherBytes = quality.Residual;
            snapshot.AccountingLiveBytes = quality.Live;
            snapshot.ProcessEnumerationMs = diagEnumerationMs;
            snapshot.ProcessMemoryCollectionMs = diagMemoryMs;
            snapshot.ProcessGroupingMs = diagGroupingMs;
            snapshot.ServiceDiscoveryMs = diagServiceMs;
            snapshot.MetadataLookupMs = diagMetadataMs;
            snapshot.MetadataCacheHits = diagMetadataHits;
            snapshot.MetadataCacheMisses = diagMetadataMisses;
            snapshot.MetadataLookupsAttempted = _metadataLookupsThisScan;
            snapshot.MetadataLookupsDeferred = diagMetadataDeferred;
            snapshot.RamAccountingMs = diagAccountingMs;
            snapshot.BackgroundScanMs = scanTotal.Elapsed.TotalMilliseconds;
            snapshot.ScanCompletedTimestamp = Stopwatch.GetTimestamp();
            return snapshot;
        }

        private void ApplyProcessSnapshot(ProcessScanSnapshot snapshot)
        {
            if (snapshot == null)
            {
                Interlocked.Exchange(ref _processCycleGate, 0);
                return;
            }

            try
            {
                if (_processWorkerStopping || IsDisposed || Disposing) return;

                long uiApplyStart = Stopwatch.GetTimestamp();
                double uiMarshalDelayMs = (uiApplyStart - snapshot.ScanCompletedTimestamp) * 1000.0 / Stopwatch.Frequency;
                long diagStatsStart = _diagnostics.IsEnabled ? Stopwatch.GetTimestamp() : 0L;

                if (DateTime.Today != _statDate) Rollover(DateTime.Today);
                _lastQuality = snapshot.Quality;
                _lastUnclassifiedProcessCount = snapshot.UnclassifiedProcessCount;
                _lastAccountingProcessPrivateBytes = snapshot.AccountingProcessPrivateBytes;
                _lastAccountingKernelBytes = snapshot.AccountingKernelBytes;
                _lastAccountingKernelPagedBytes = snapshot.AccountingKernelPagedBytes;
                _lastAccountingKernelNonPagedBytes = snapshot.AccountingKernelNonPagedBytes;
                _lastAccountingOtherBytes = snapshot.AccountingOtherBytes;
                _lastAccountingLiveBytes = snapshot.AccountingLiveBytes;

                long memoryBreakdownStart = Stopwatch.GetTimestamp();
                MemoryBreakdownSnapshot memoryBreakdown = MemoryBreakdownCalculator.Calculate(
                    snapshot.Groups,
                    snapshot.AccountingProcessPrivateBytes,
                    snapshot.AccountingKernelBytes,
                    snapshot.AccountingOtherBytes,
                    snapshot.AccountingLiveBytes,
                    _processClassificationCache, _diagnostics.IsEnabled);
                _diagLastMemoryBreakdownMs = (Stopwatch.GetTimestamp() - memoryBreakdownStart) * 1000.0 / Stopwatch.Frequency;
                ApplyMemoryBreakdownSnapshot(memoryBreakdown);
                UpdateAccountingStatus();
                if (_diagnostics.IsEnabled)
                {
                    AccountingQuality q = snapshot.Quality;
                    _diagnostics.LogEvent("Measurement coverage", string.Format(CultureInfo.InvariantCulture,
                        "Seen={0}; PWS={1}; PrivateBytes={2}; WorkingSet={3}; Unavailable={4}; CompleteGroups={5}; PartialGroups={6}; NoPwsGroups={7}; FailureCounts=None/Unsupported/Denied/Gone/Native/Invalid:{8}; RawProcess={9}; AcceptedProcess={10}; RawKernel={11}; AcceptedKernel={12}; Residual={13}; SystemValid={14}; KernelValid={15}; ProcessStart={16:o}; ProcessEnd={17:o}; AccountingSystem={18:o}; Calculated={19:o}; Adjusted={20}; RawPaged={21}; RawNonPaged={22}; AgeMs={23:0.0}; LatestUiSystem={24:o}; Reason={25}",
                        q.Seen,q.Pws,q.PrivateBytes,q.WorkingSet,q.Unavailable,q.CompleteGroups,q.PartialGroups,q.NoPwsGroups,string.Join("/",q.Failures),q.RawProcess,q.Process,q.RawKernel,q.Kernel,q.Residual,q.SystemValid,q.KernelValid,q.ProcessStartedUtc,q.ProcessCompletedUtc,q.SystemUtc,q.CalculatedUtc,q.Adjusted,q.RawPaged,q.RawNonPaged,(DateTime.UtcNow-q.ProcessCompletedUtc).TotalMilliseconds,_lastSystemUtc,q.Adjusted?"Raw values above accounting budget":"None"), 0);
                }
                if (memoryBreakdown.ProcessReconciliationMismatch && _diagnostics.IsEnabled)
                    _diagnostics.LogWarning(
                        "PROCESS MEMORY BREAKDOWN RECONCILIATION MISMATCH",
                        "Ownership category total differs from process-private accounting by " + FormatBytes(memoryBreakdown.ProcessReconciliationDifferenceBytes) + ".",
                        _diagLastMemoryBreakdownMs);
                if (memoryBreakdown.TotalLiveReconciliationMismatch && _diagnostics.IsEnabled)
                    _diagnostics.LogWarning(
                        "TOTAL LIVE MEMORY BREAKDOWN RECONCILIATION MISMATCH",
                        "Ownership categories plus kernel/system/shared differ from total LIVE RAM by " + FormatBytes(memoryBreakdown.TotalLiveReconciliationDifferenceBytes) + ".",
                        _diagLastMemoryBreakdownMs);
                if (_diagnostics.IsEnabled)
                    RecordClassificationAudit(memoryBreakdown);

                foreach (KeyValuePair<string, ProcessGroupSample> item in snapshot.Groups)
                {
                    // Unknown basename groups are useful for live viewing but cannot own persistent statistics.
                    if (!item.Value.IdentityVerified) continue;
                    AggregateStat stat;
                    if (!_processStats.TryGetValue(item.Key, out stat))
                    {
                        if (item.Value.InstanceCount<=0 || item.Value.PwsCount!=item.Value.InstanceCount) continue;
                        stat = new AggregateStat();
                        stat.Key = item.Key;
                        stat.Name = item.Value.Name;
                        stat.Type = item.Value.Type;
                        stat.Services = item.Value.Services;
                        _processStats[item.Key] = stat;
                    }
                    stat.Name = item.Value.Name;
                    stat.Type = item.Value.Type;
                    stat.Services = item.Value.Services;
                    if (snapshot.Quality.ProcessStartedUtc.ToLocalTime().Date == _statDate && snapshot.Quality.ProcessCompletedUtc.ToLocalTime().Date == _statDate) MeasurementIntegrity.AddCompleteSample(stat, item.Value);
                }
                double diagStatsMs = _diagnostics.IsEnabled ? (Stopwatch.GetTimestamp() - diagStatsStart) * 1000.0 / Stopwatch.Frequency : 0;

                _lastGroups = snapshot.Groups;
                _diagLastGridPrepareMs = 0;
                _diagLastGridUiMs = 0;
                _diagLastDetailsMs = 0;
                _diagLastGridSortMs = 0;
                if (Visible)
                {
                    if (_processGridInteractionActive)
                    {
                        if (_pendingGridGroups != null) _diagGridSnapshotsCoalesced++;
                        _pendingGridGroups = snapshot.Groups;
                        _diagGridInteractionDeferredRefreshCount++;
                    }
                    else
                    {
                        _pendingGridGroups = null;
                        UpdateProcessGrid(snapshot.Groups);
                    }
                }

                long uiApplyEnd = Stopwatch.GetTimestamp();
                double snapshotUiApplyMs = (uiApplyEnd - uiApplyStart) * 1000.0 / Stopwatch.Frequency;

                if (_startupProcessScanPending && !_startupReadyMarked && _firstValidSystemSampleMarked && snapshot.Quality.SystemValid && snapshot.Quality.Seen > 0)
                {
                    _startupProcessScanPending = false;
                    _startupReadyMarked = true;
                    RecordStartupMilestone("First process scan completed");
                    RecordStartupMilestone("Application ready");
                }

                if (_diagnostics.IsEnabled && snapshot.Request.DiagnosticsEnabledAtRequest && snapshot.Request.DiagnosticGeneration == _diagnostics.SessionGeneration)
                {
                    if (snapshot.Counters != null) _diagnostics.LogEvent("Process query and identity coverage", snapshot.Counters.ToString(), 0);
                    using (Process me = Process.GetCurrentProcess())
                    {
                        DiagnosticCycleSample sample = new DiagnosticCycleSample();
                        sample.TimestampUtc = DateTime.UtcNow;
                        sample.ApplicationUptimeSeconds = _applicationUptime.Elapsed.TotalSeconds;
                        sample.ExpectedSamplingIntervalMs = snapshot.Request.ExpectedIntervalMs;
                        sample.ActualSamplingIntervalMs = snapshot.Request.ActualIntervalMs;
                        sample.TimerDriftMs = snapshot.Request.TimerDriftMs;
                        sample.MainRefreshCycleMs = snapshot.BackgroundScanMs;
                        sample.BackgroundProcessScanMs = snapshot.BackgroundScanMs;
                        sample.UiMarshalDelayMs = uiMarshalDelayMs;
                        sample.SnapshotUiApplyMs = snapshotUiApplyMs;
                        sample.TotalRamSamplingMs = _diagLastSystemSampleMs;
                        sample.ProcessEnumerationMs = snapshot.ProcessEnumerationMs;
                        sample.ProcessMemoryCollectionMs = snapshot.ProcessMemoryCollectionMs;
                        sample.ProcessGroupingMs = snapshot.ProcessGroupingMs;
                        sample.ServiceMappingMs = snapshot.ServiceDiscoveryMs;
                        sample.ServiceDiscoveryMs = snapshot.ServiceDiscoveryMs;
                        sample.MetadataLookupMs = snapshot.MetadataLookupMs;
                        sample.MetadataCacheHits = snapshot.MetadataCacheHits;
                        sample.MetadataCacheMisses = snapshot.MetadataCacheMisses;
                        sample.RamAccountingMs = snapshot.RamAccountingMs;
                        sample.HistoricalStatsUpdateMs = diagStatsMs;
                        sample.GridDataPreparationMs = _diagLastGridPrepareMs;
                        sample.GridUiRefreshMs = _diagLastGridUiMs;
                        sample.ProcessInformationPanelMs = _diagLastDetailsMs;
                        sample.FooterStatusUpdateMs = _diagLastFooterMs;
                        sample.LocalDataHistoryWriteMs = _diagLastDataWriteMs;
                        sample.TotalCompleteCycleMs = (uiApplyEnd - snapshot.Request.RequestTimestamp) * 1000.0 / Stopwatch.Frequency;
                        sample.WindowsProcessCount = snapshot.WindowsProcessCount;
                        sample.GroupedRowCount = snapshot.Groups.Count;
                        sample.ServiceCount = snapshot.ServiceCount;
                        sample.SvchostServiceGroupCount = snapshot.SvchostServiceGroupCount;
                        sample.MetadataLookupsAttempted = snapshot.MetadataLookupsAttempted;
                        sample.MetadataLookupsDeferred = snapshot.MetadataLookupsDeferred;
                        sample.WorkingSetBytes = me.WorkingSet64;
                        sample.PrivateBytes = me.PrivateMemorySize64;
                        sample.ManagedHeapBytes = GC.GetTotalMemory(false);
                        sample.CpuPercent = GetRollingCpu();
                        sample.ProcessCpuTimeMs = me.TotalProcessorTime.TotalMilliseconds;
                        sample.ThreadCount = me.Threads.Count;
                        sample.HandleCount = me.HandleCount;
                        _diagnostics.LogEvent("GUI resource counts", "GDI=" + NativeMemory.GuiResources(me.Handle,0) + "; USER=" + NativeMemory.GuiResources(me.Handle,1), 0);
                        sample.GcGen0 = GC.CollectionCount(0);
                        sample.GcGen1 = GC.CollectionCount(1);
                        sample.GcGen2 = GC.CollectionCount(2);
                        sample.CpuThrottled = _processTimer.Interval > _normalProcessInterval;
                        sample.LiveSystemRamBytes = _diagLastLiveSystemRamBytes;
                        sample.ProcessPrivateRamBytes = _lastAccountingProcessPrivateBytes;
                        sample.KernelPoolRamBytes = _lastAccountingKernelBytes;
                        sample.SystemSharedRamBytes = _lastAccountingOtherBytes;
                        sample.MemoryBreakdownCalculationMs = _diagLastMemoryBreakdownMs;
                        sample.WindowsSystemPrivateMB = _lastMemoryBreakdown.WindowsSystem.PrivateBytes / 1048576.0;
                        sample.MicrosoftAppsPrivateMB = _lastMemoryBreakdown.MicrosoftApplications.PrivateBytes / 1048576.0;
                        sample.ThirdPartyPrivateMB = _lastMemoryBreakdown.ThirdPartyApplications.PrivateBytes / 1048576.0;
                        sample.UnclassifiedPrivateMB = _lastMemoryBreakdown.Unclassified.PrivateBytes / 1048576.0;
                        sample.WindowsSystemGroups = _lastMemoryBreakdown.WindowsSystem.GroupCount;
                        sample.MicrosoftAppGroups = _lastMemoryBreakdown.MicrosoftApplications.GroupCount;
                        sample.ThirdPartyGroups = _lastMemoryBreakdown.ThirdPartyApplications.GroupCount;
                        sample.UnclassifiedGroups = _lastMemoryBreakdown.Unclassified.GroupCount;
                        sample.MemoryBreakdownMismatchCount = _lastMemoryBreakdown.ProcessReconciliationMismatch ? 1 : 0;
                        sample.ProcessBreakdownMismatchCount = _lastMemoryBreakdown.ProcessReconciliationMismatch ? 1 : 0;
                        sample.TotalLiveBreakdownMismatchCount = _lastMemoryBreakdown.TotalLiveReconciliationMismatch ? 1 : 0;
                        sample.SelectedProcess = GetSelectedProcessForDiagnostics();
                        sample.WindowState = WindowState.ToString();
                        sample.ProcessGridRowCount = _processGrid.Rows.Count;
                        sample.SkippedProcessScans = Interlocked.Exchange(ref _skippedProcessScansSinceLastSample, 0);
                        sample.GridRowsAdded = _diagGridRowsAdded;
                        sample.GridRowsUpdated = _diagGridRowsUpdated;
                        sample.GridRowsRemoved = _diagGridRowsRemoved;
                        sample.FullGridRebuildCount = _diagFullGridRebuilds;
                        sample.GridStructuralChanges = _diagGridStructuralChanges;
                        sample.GridValueOnlyUpdates = _diagGridValueOnlyUpdates;
                        sample.GridSortDurationMs = _diagLastGridSortMs;
                        sample.GridInteractionDeferredRefreshCount = _diagGridInteractionDeferredRefreshCount;
                        sample.GridSnapshotsCoalesced = _diagGridSnapshotsCoalesced;
                        sample.GridDuplicateKeyCount = _diagGridDuplicateKeyCount;
                        sample.DiagnosticQueueSize = _diagnostics.QueueSize;
                        _diagnostics.RecordCycle(sample);
                        ResetGridDiagnosticCounters();
                    }
                }
                else
                {
                    Interlocked.Exchange(ref _skippedProcessScansSinceLastSample, 0);
                    ResetGridDiagnosticCounters();
                }
            }
            catch (Exception ex)
            {
                if (_diagnostics.IsEnabled) _diagnostics.LogException("Snapshot UI application exception", ex);
            }
            finally
            {
                Interlocked.Exchange(ref _processCycleGate, 0);
            }
        }

        private void MarkProcessGridInteraction()
        {
            if (_updatingProcessGrid || _suppressProcessGridInteractionEvents || IsDisposed || Disposing) return;
            _processGridInteractionActive = true;
            _processGridInteractionTimer.Stop();
            _processGridInteractionTimer.Start();
        }

        private void ProcessGridInteractionTimerTick()
        {
            _processGridInteractionTimer.Stop();
            _processGridInteractionActive = false;
            if (!Visible || _pendingGridGroups == null || IsDisposed || Disposing) return;

            Dictionary<string, ProcessGroupSample> latest = _pendingGridGroups;
            _pendingGridGroups = null;
            UpdateProcessGrid(latest);
        }

        private void ResetGridDiagnosticCounters()
        {
            _diagGridRowsAdded = 0;
            _diagGridRowsUpdated = 0;
            _diagGridRowsRemoved = 0;
            _diagFullGridRebuilds = 0;
            _diagGridStructuralChanges = 0;
            _diagGridValueOnlyUpdates = 0;
            _diagGridInteractionDeferredRefreshCount = 0;
            _diagGridSnapshotsCoalesced = 0;
            _diagGridDuplicateKeyCount = 0;
        }

        private void UpdateProcessGrid(Dictionary<string, ProcessGroupSample> groups)
        {
            if (groups == null) return;
            int totalGroups=groups.Count;
            string query=_processSearch.Text.Trim();
            groups=ProcessPresentation.Filter(groups,query);
            string countText=groups.Count==0?"No matching groups (0 of "+totalGroups+")":"Showing "+groups.Count+" of "+totalGroups+" groups";
            if(_filterCount.Text!=countText) _filterCount.Text=countText;
            DataGridViewColumn sortColumn=_processGrid.SortedColumn;
            SortOrder sortOrder=_processGrid.SortOrder;
            if(_deliberateViewChange || (sortColumn!=null && !sortColumn.Visible)) { sortColumn=_processGrid.Columns[5]; sortOrder=SortOrder.Descending; }
            string selectedKey = null;
            if (_processGrid.SelectedRows.Count > 0)
                selectedKey = Convert.ToString(_processGrid.SelectedRows[0].Tag, CultureInfo.InvariantCulture);

            int firstVisibleIndex = -1;
            string firstVisibleKey = null;
            int horizontalOffset = 0;
            try
            {
                firstVisibleIndex = _processGrid.FirstDisplayedScrollingRowIndex;
                if (firstVisibleIndex >= 0 && firstVisibleIndex < _processGrid.Rows.Count)
                    firstVisibleKey = Convert.ToString(_processGrid.Rows[firstVisibleIndex].Tag, CultureInfo.InvariantCulture);
                horizontalOffset = _processGrid.HorizontalScrollingOffset;
            }
            catch { }

            long prepareStart = _diagnostics.IsEnabled ? Stopwatch.GetTimestamp() : 0L;
            List<ProcessGroupSample> ordered = new List<ProcessGroupSample>(groups.Values);
            ordered.Sort(delegate(ProcessGroupSample a, ProcessGroupSample b)
            {
                int valid = (ViewCount(b)>0).CompareTo(ViewCount(a)>0); if(valid!=0)return valid;
                int byRam = ViewBytes(b).CompareTo(ViewBytes(a));
                if (byRam != 0) return byRam;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            if (_diagnostics.IsEnabled)
                _diagLastGridPrepareMs = (Stopwatch.GetTimestamp() - prepareStart) * 1000.0 / Stopwatch.Frequency;

            long uiStart = _diagnostics.IsEnabled ? Stopwatch.GetTimestamp() : 0L;
            int rowsAdded = 0;
            int rowsUpdated = 0;
            int rowsRemoved = 0;
            bool usedFallbackRebuild = false;

            _updatingProcessGrid = true;
            _processGrid.SuspendLayout();
            try
            {
                if (!ProcessGridIndexIsConsistent())
                {
                    int previousRows = _processGrid.Rows.Count;
                    RebuildProcessGrid(ordered);
                    rowsAdded = ordered.Count;
                    rowsRemoved = previousRows;
                    usedFallbackRebuild = true;
                }
                else
                {
                    List<string> disappearedKeys = new List<string>();
                    foreach (string key in _processRowsByKey.Keys)
                    {
                        if (!groups.ContainsKey(key)) disappearedKeys.Add(key);
                    }

                    foreach (string key in disappearedKeys)
                    {
                        DataGridViewRow row;
                        if (_processRowsByKey.TryGetValue(key, out row))
                        {
                            try { _processGrid.Rows.Remove(row); } catch { }
                            _processRowsByKey.Remove(key);
                            rowsRemoved++;
                        }
                    }

                    foreach (ProcessGroupSample group in ordered)
                    {
                        DataGridViewRow row;
                        if (_processRowsByKey.TryGetValue(group.Key, out row))
                        {
                            if (UpdateProcessGridRow(row, group)) rowsUpdated++;
                        }
                        else
                        {
                            row = CreateProcessGridRow(group);
                            _processGrid.Rows.Add(row);
                            _processRowsByKey[group.Key] = row;
                            rowsAdded++;
                        }
                    }

                    long sortStart = _diagnostics.IsEnabled ? Stopwatch.GetTimestamp() : 0L;
                    if (_processGrid.Rows.Count > 1) {
                        if(sortColumn!=null && sortOrder!=SortOrder.None) _processGrid.Sort(sortColumn,sortOrder==SortOrder.Ascending?System.ComponentModel.ListSortDirection.Ascending:System.ComponentModel.ListSortDirection.Descending);
                        else _processGrid.Sort(new ProcessGridRowComparer(groups));
                    }
                    if (_diagnostics.IsEnabled)
                        _diagLastGridSortMs = (Stopwatch.GetTimestamp() - sortStart) * 1000.0 / Stopwatch.Frequency;
                }
            }
            catch (Exception ex)
            {
                if (_diagnostics.IsEnabled) _diagnostics.LogException("Incremental process-grid update failed", ex);
                try
                {
                    int previousRows = _processGrid.Rows.Count;
                    RebuildProcessGrid(ordered);
                    rowsAdded = ordered.Count;
                    rowsUpdated = 0;
                    rowsRemoved = previousRows;
                    usedFallbackRebuild = true;
                }
                catch (Exception rebuildEx)
                {
                    if (_diagnostics.IsEnabled) _diagnostics.LogException("Process-grid fallback rebuild failed", rebuildEx);
                }
            }
            finally
            {
                _processGrid.ResumeLayout();
                _updatingProcessGrid = false;
            }

            _diagGridRowsAdded += rowsAdded;
            _diagGridRowsUpdated += rowsUpdated;
            _diagGridRowsRemoved += rowsRemoved;
            _diagGridStructuralChanges += rowsAdded + rowsRemoved;
            if (!usedFallbackRebuild && rowsAdded == 0 && rowsRemoved == 0 && rowsUpdated > 0)
                _diagGridValueOnlyUpdates++;
            if (usedFallbackRebuild) _diagFullGridRebuilds++;

            if (!_initialProcessSelectionDone && _processGrid.Rows.Count > 0)
            {
                _processGrid.ClearSelection();
                _processGrid.Rows[0].Selected = true;
                selectedKey = Convert.ToString(_processGrid.Rows[0].Tag, CultureInfo.InvariantCulture);
                _initialProcessSelectionDone = true;
            }
            else if (!string.IsNullOrEmpty(selectedKey))
            {
                DataGridViewRow selectedRow;
                if (_processRowsByKey.TryGetValue(selectedKey, out selectedRow) && !selectedRow.Selected)
                {
                    _processGrid.ClearSelection();
                    selectedRow.Selected = true;
                }
            }

            int restoreIndex = -1;
            if (!_deliberateViewChange && !string.IsNullOrEmpty(firstVisibleKey))
            {
                DataGridViewRow visibleRow;
                if (_processRowsByKey.TryGetValue(firstVisibleKey, out visibleRow)) restoreIndex = visibleRow.Index;
            }
            if (_deliberateViewChange && _processGrid.Rows.Count>0) { DataGridViewRow chosen; restoreIndex=selectedKey!=null && _processRowsByKey.TryGetValue(selectedKey,out chosen)?chosen.Index:0; }
            if (restoreIndex < 0 && firstVisibleIndex >= 0 && _processGrid.Rows.Count > 0)
                restoreIndex = Math.Min(firstVisibleIndex, _processGrid.Rows.Count - 1);

            _suppressProcessGridInteractionEvents = true;
            try
            {
                if (restoreIndex >= 0)
                {
                    try { _processGrid.FirstDisplayedScrollingRowIndex = restoreIndex; }
                    catch { }
                }
                try { _processGrid.HorizontalScrollingOffset = horizontalOffset; }
                catch { }
            }
            finally
            {
                _suppressProcessGridInteractionEvents = false;
            }

            ValidateProcessGridConsistency(groups);

            long detailsStart = _diagnostics.IsEnabled ? Stopwatch.GetTimestamp() : 0L;
            UpdateDetailsPanel();
            if (_diagnostics.IsEnabled)
            {
                _diagLastDetailsMs = (Stopwatch.GetTimestamp() - detailsStart) * 1000.0 / Stopwatch.Frequency;
                _diagLastGridUiMs = (Stopwatch.GetTimestamp() - uiStart) * 1000.0 / Stopwatch.Frequency;
            }
        }

        private bool ProcessGridIndexIsConsistent()
        {
            if (_processRowsByKey.Count != _processGrid.Rows.Count) return false;
            HashSet<string> keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataGridViewRow row in _processGrid.Rows)
            {
                string key = Convert.ToString(row.Tag, CultureInfo.InvariantCulture);
                if (string.IsNullOrEmpty(key) || !keys.Add(key)) return false;
                DataGridViewRow mapped;
                if (!_processRowsByKey.TryGetValue(key, out mapped) || !Object.ReferenceEquals(mapped, row)) return false;
            }
            return true;
        }

        private void RebuildProcessGrid(List<ProcessGroupSample> ordered)
        {
            _processGrid.Rows.Clear();
            _processRowsByKey.Clear();
            foreach (ProcessGroupSample group in ordered)
            {
                DataGridViewRow row = CreateProcessGridRow(group);
                _processGrid.Rows.Add(row);
                _processRowsByKey[group.Key] = row;
            }
        }

        private DataGridViewRow CreateProcessGridRow(ProcessGroupSample group)
        {
            DataGridViewRow row = new DataGridViewRow();
            row.CreateCells(_processGrid);
            row.Tag = group.Key;
            row.Height = _processGrid.RowTemplate.Height;
            UpdateProcessGridRow(row, group);
            return row;
        }

        private int ViewCount(ProcessGroupSample g) { return _memoryView.SelectedIndex==1?g.CommitCount:_memoryView.SelectedIndex==2?g.ResidentCount:g.PwsCount; }
        private ulong ViewBytes(ProcessGroupSample g) { return _memoryView.SelectedIndex==1?g.CommitBytes:_memoryView.SelectedIndex==2?g.ResidentBytes:g.LiveBytes; }
        private void UpdateMemoryView() {
            bool pws=ProcessPresentation.ShowHistory(_memoryView.SelectedIndex);
            _memoryViewExplanation.Text=pws?"PWS only; * partial":"Live only; * partial";
            _processGrid.Columns[5].HeaderText=pws?"Private RAM":_memoryView.SelectedIndex==1?"Private Bytes (Commit)":"Working Set";
            _processGrid.Columns[5].ToolTipText=pws?"Genuine PWS only; * partial; N/A unavailable.":_memoryView.SelectedIndex==1?"Private committed bytes, not physical RAM; * partial.":"Resident working set, including shared pages; * partial.";
            _processGrid.Columns[6].ToolTipText=_processGrid.Columns[7].ToolTipText=pws?"Complete verified PWS samples only.":"N/A: no historical series for this measurement basis.";
            _sizingColumns=true;
            try {
                if(!pws && _processGrid.CurrentCell!=null && _processGrid.CurrentCell.ColumnIndex>=6)
                    _processGrid.CurrentCell=_processGrid.Rows[_processGrid.CurrentCell.RowIndex].Cells[5];
                _processGrid.Columns[6].Visible=pws; _processGrid.Columns[7].Visible=pws;
            } finally { _sizingColumns=false; }
            _manualColumnWidths.Remove(_processGrid);
            _deliberateViewChange=true;
            try { _pendingGridGroups=null; UpdateProcessGrid(_lastGroups); } finally { _deliberateViewChange=false; }
            if(_diagnostics.IsEnabled) _diagnostics.LogEvent("Memory view changed",_memoryView.Text,0);
            ApplyDeterministicLayout(true);
        }
        private bool UpdateProcessGridRow(DataGridViewRow row, ProcessGroupSample group)
        {
            AggregateStat stat;
            _processStats.TryGetValue(group.Key, out stat);
            ulong avg = 0;
            ulong peak = group.LiveBytes;
            if (stat != null && stat.Samples > 0)
            {
                avg = (ulong)Math.Max(0, stat.SumBytes / stat.Samples);
                peak = stat.PeakBytes;
            }

            bool pwsView=_memoryView.SelectedIndex==0;
            int viewCount=ViewCount(group); ulong viewBytes=ViewBytes(group);
            bool hasStats=pwsView && stat != null && stat.Samples > 0;
            string[] values = new string[]
            {
                group.Name,
                group.TechnicalName,
                group.Type,
                group.InstanceCount.ToString(CultureInfo.InvariantCulture),
                string.IsNullOrEmpty(group.Services) ? string.Empty : group.Services,
                viewCount==0 ? "N/A" : FormatBytes(viewBytes)+(viewCount<group.InstanceCount?" *":"")+SeveritySuffix(viewBytes),
                hasStats ? FormatBytes(avg) : "N/A",
                hasStats ? FormatBytes(peak) : "N/A"
            };

            bool changed = false;
            for (int i = 0; i < values.Length; i++)
            {
                string current = Convert.ToString(row.Cells[i].Value, CultureInfo.InvariantCulture) ?? string.Empty;
                if (!string.Equals(current, values[i], StringComparison.Ordinal))
                {
                    row.Cells[i].Value = values[i];
                    changed = true;
                }
            }

            ulong previousLive = 0;
            object previousTag = row.Cells[5].Tag;
            if (previousTag is ulong) previousLive = (ulong)previousTag;
            SetMemoryTag(row.Cells[5], viewCount>0 ? (object)viewBytes : null);
            SetMemoryTag(row.Cells[6], hasStats ? (object)avg : null);
            SetMemoryTag(row.Cells[7], hasStats ? (object)peak : null);
            
            string historyTip=pwsView?"Complete verified PWS daily statistics only.":"N/A: no historical series for this measurement basis.";
            SetCellTip(row.Cells[6],historyTip); SetCellTip(row.Cells[7],historyTip);
            SetCellTip(row.Cells[5],viewCount+"/"+group.InstanceCount+" members measured. * partial. [1]-[4] are selected-counter magnitude bands, not safety or physical-pressure ratings. PWS unavailable reasons: "+FailureText(group)+". Private Bytes available: "+group.CommitCount+"; Working Set available: "+group.ResidentCount+". See Process Information.");
            SetCellTip(row.Cells[1],string.IsNullOrEmpty(group.ExecutablePath)?"Executable path unavailable; identity conservative.":group.ExecutablePath);
            if (!row.Cells[5].HasStyle || (previousTag is ulong) != (viewCount>0) || GetRamColourBand(previousLive) != GetRamColourBand(viewCount>0?viewBytes:0))
                ApplyRamColour(row, viewCount>0?viewBytes:0);

            ApplyProcessRowEmphasis(row, group);

            return changed;
        }

        private static void SetMemoryTag(DataGridViewCell cell, object value)
        { if (!Object.Equals(cell.Tag,value)) cell.Tag=value; }
        private static void SetCellTip(DataGridViewCell cell, string value)
        { if (!string.Equals(cell.ToolTipText,value,StringComparison.Ordinal)) cell.ToolTipText=value; }

        private void ApplyProcessRowEmphasis(DataGridViewRow row, ProcessGroupSample group)
        {
            if (row == null) return;
            Font desired = group != null && string.Equals(group.Key, _selfProcessStableKey, StringComparison.OrdinalIgnoreCase) && _gridBoldFont != null ? _gridBoldFont : null;
            if (!Object.ReferenceEquals(row.DefaultCellStyle.Font,desired)) row.DefaultCellStyle.Font=desired;
        }

        private static string SeveritySuffix(ulong bytes) { int band=GetRamColourBand(bytes); return band==0?"":" ["+band.ToString(CultureInfo.InvariantCulture)+"]"; }
        private static int GetRamColourBand(ulong bytes)
        {
            const ulong MB = 1024UL * 1024UL;
            if (bytes >= 2UL * 1024UL * MB) return 4;
            if (bytes >= 1024UL * MB) return 3;
            if (bytes >= 500UL * MB) return 2;
            if (bytes >= 250UL * MB) return 1;
            return 0;
        }

        private void ValidateProcessGridConsistency(Dictionary<string, ProcessGroupSample> groups)
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int duplicateCount = 0;
            string firstDuplicate = null;
            foreach (DataGridViewRow row in _processGrid.Rows)
            {
                string key = Convert.ToString(row.Tag, CultureInfo.InvariantCulture);
                if (string.IsNullOrEmpty(key) || !keys.Add(key))
                {
                    duplicateCount++;
                    if (firstDuplicate == null) firstDuplicate = string.IsNullOrEmpty(key) ? "<empty>" : key;
                }
            }

            _diagGridDuplicateKeyCount += duplicateCount;
            if (!_diagnostics.IsEnabled) return;

            if (duplicateCount > 0)
            {
                _diagnostics.LogWarning("GRID DUPLICATE KEY",
                    "Duplicate stable process-grid key detected. Key=" + firstDuplicate
                    + ", rows=" + _processGrid.Rows.Count.ToString(CultureInfo.InvariantCulture)
                    + ", unique=" + keys.Count.ToString(CultureInfo.InvariantCulture)
                    + ", expected=" + groups.Count.ToString(CultureInfo.InvariantCulture) + ".", 0);
            }
            else if (_processGrid.Rows.Count != groups.Count || keys.Count != groups.Count)
            {
                _diagnostics.LogWarning("GRID CONSISTENCY MISMATCH",
                    "Process-grid row count does not match the latest snapshot. rows=" + _processGrid.Rows.Count.ToString(CultureInfo.InvariantCulture)
                    + ", unique=" + keys.Count.ToString(CultureInfo.InvariantCulture)
                    + ", expected=" + groups.Count.ToString(CultureInfo.InvariantCulture) + ".", 0);
            }
        }

        private void ApplyRamColour(DataGridViewRow row, ulong bytes)
        {
            Color colour = OceanTheme.Threshold(GetRamColourBand(bytes));

            if (row.Cells.Count > 5)
            {
                row.Cells[0].Style.BackColor = Color.Empty;
                row.Cells[5].Style.BackColor = colour;
                row.Cells[5].Style.ForeColor = OceanTheme.ThresholdText(GetRamColourBand(bytes));
                row.Cells[5].Style.SelectionForeColor = OceanTheme.SelectionText;
                if (_gridBoldFont != null) row.Cells[5].Style.Font = _gridBoldFont;
            }
        }

        private void UpdateDetailsPanel()
        {
            if (_updatingProcessGrid) return;
            if (_processGrid.SelectedRows.Count == 0)
            {
                string message=_processGrid.Rows.Count==0?"No matching process groups. Clear or change the search.":"Select a process to see its identity and measurements.";
                if(_detailsBox.Text!=message) _detailsBox.Text=message; _lastDetailsKey=null; _lastDetailsText=null;
                return;
            }

            string key = Convert.ToString(_processGrid.SelectedRows[0].Tag, CultureInfo.InvariantCulture);
            ProcessGroupSample group;
            if (string.IsNullOrEmpty(key) || !_lastGroups.TryGetValue(key, out group)) return;

            AggregateStat stat;
            _processStats.TryGetValue(key, out stat);
            ulong avg = group.LiveBytes;
            ulong peak = group.LiveBytes;
            if (stat != null && stat.Samples > 0)
            {
                avg = (ulong)Math.Max(0, stat.SumBytes / stat.Samples);
                peak = stat.PeakBytes;
            }

            StringBuilder sb = new StringBuilder();

            // Keep the information panel human-readable rather than presenting it
            // as a single diagnostic line. The technical identity is still retained.
            sb.AppendLine("PROCESS IDENTITY");
            sb.AppendLine("Familiar name: "+group.Name);
            sb.AppendLine("Application group: "+group.Name);
            sb.AppendLine();
            sb.Append("Technical name: ");
            sb.AppendLine(group.TechnicalName);
            sb.AppendLine("Executable: "+(string.IsNullOrEmpty(group.ExecutablePath)?"Unavailable":group.ExecutablePath));
            sb.Append("Type: ");
            sb.AppendLine(group.Type);
            if (group.IdentityEvaluated && !group.IdentityVerified) sb.AppendLine("Ownership and executable identity are unverified.");

            if (!string.IsNullOrWhiteSpace(group.Company))
            {
                sb.Append("Company metadata: ");
                sb.AppendLine(group.Company);
            }

            if (!string.IsNullOrWhiteSpace(group.BelongsTo))
            {
                sb.Append("Belongs to: ");
                sb.AppendLine(group.BelongsTo);
            }

            sb.Append("Instances: ");
            sb.AppendLine(group.InstanceCount.ToString(CultureInfo.InvariantCulture));

            if (!string.IsNullOrWhiteSpace(group.Services))
            {
                sb.AppendLine(); sb.AppendLine("SERVICE INFORMATION");
                if (group.TechnicalName.Equals("svchost", StringComparison.OrdinalIgnoreCase))
                {
                    string[] hostedServices = SplitHostedServices(group.Services);
                    sb.Append("Hosted services: ");
                    if (hostedServices.Length == 1)
                    {
                        sb.AppendLine(hostedServices[0]);
                    }
                    else if (hostedServices.Length > 1)
                    {
                        sb.Append(hostedServices[0]);
                        sb.Append(" and ");
                        sb.Append(hostedServices.Length - 1);
                        sb.AppendLine((hostedServices.Length - 1) == 1 ? " other Windows service" : " other Windows services");
                        sb.AppendLine("All hosted services:");
                        foreach (string serviceName in hostedServices)
                        {
                            sb.Append("  - ");
                            sb.AppendLine(serviceName);
                        }
                    }
                }
                else
                {
                    sb.Append("Windows service(s): ");
                    sb.AppendLine(group.Services);
                }
            }

            sb.AppendLine();
            sb.AppendLine("DESCRIPTION");
            sb.AppendLine("Purpose:");
            sb.AppendLine(string.IsNullOrWhiteSpace(group.Purpose) ? "Running Windows application or background component." : group.Purpose);

            string virtualisationHint = GetVirtualisationHint(group);
            if (!string.IsNullOrWhiteSpace(virtualisationHint))
            {
                sb.AppendLine();
                sb.Append("Possible source: ");
                sb.AppendLine(virtualisationHint);
                sb.AppendLine("This is inferred from related processes currently running; vmmem itself does not identify one exact owner.");
            }

            string measurementNote = GetMeasurementNote(group);
            if (!string.IsNullOrWhiteSpace(measurementNote))
            {
                sb.AppendLine();
                sb.AppendLine("Measurement note:");
                sb.AppendLine(measurementNote);
            }

            sb.AppendLine();
            sb.AppendLine("MEMORY MEASUREMENTS");
            sb.Append("Private Working Set: ");
            sb.AppendLine(PwsDisplay(group));
            sb.AppendLine("PWS coverage: " + group.PwsCount + "/" + group.InstanceCount + " members. Only complete, identity-verified groups enter PWS daily statistics.");
            if (!group.IdentityVerified) sb.AppendLine("Executable identity unavailable: grouped by technical name for live display only. Service mapping and daily statistics are not attributed without reliable identity.");
            sb.AppendLine("PWS unavailable reasons: " + FailureText(group));
            sb.AppendLine("Private Bytes (commit): "+(group.CommitCount>0?FormatBytes(group.CommitBytes)+" across "+group.CommitCount+"/"+group.InstanceCount+" members":"N/A"));
            sb.AppendLine("Working Set (resident, may include shared): "+(group.ResidentCount>0?FormatBytes(group.ResidentBytes)+" across "+group.ResidentCount+"/"+group.InstanceCount+" members":"N/A"));
            if (group.PrivateBytesCount > 0) sb.AppendLine("Private Bytes fallback (commit): " + FormatBytes(group.FallbackPrivateBytes) + " across " + group.PrivateBytesCount + " members");
            if (group.WorkingSetCount > 0) sb.AppendLine("Working Set fallback (includes shared): " + FormatBytes(group.FallbackWorkingSet) + " across " + group.WorkingSetCount + " members");
            if (group.UnavailableCount > 0) sb.AppendLine("No memory reading: " + group.UnavailableCount + " members");
            sb.Append("Today average (complete PWS): "); sb.AppendLine(stat != null && stat.Samples > 0 ? FormatBytes(avg) : "N/A");
            sb.Append("Today peak (complete PWS): "); sb.Append(stat != null && stat.Samples > 0 ? FormatBytes(peak) : "N/A");

            string detailText = sb.ToString().Replace("\r\n","\n");
            if (_lastDetailsText != detailText || _lastDetailsKey != key) {
                GuideRendering.SetContent(_detailsBox,detailText,false,_lastDetailsKey==key);
                _lastDetailsText=detailText; _lastDetailsKey=key;
            }
        }

        private static string[] SplitHostedServices(string serviceText)
        {
            if (string.IsNullOrWhiteSpace(serviceText)) return new string[0];
            return serviceText.Split(new string[] { ", " }, StringSplitOptions.RemoveEmptyEntries);
        }

        private string GetVirtualisationHint(ProcessGroupSample group)
        {
            if (group == null || !(group.TechnicalName.Equals("vmmem", StringComparison.OrdinalIgnoreCase)
                || group.TechnicalName.Equals("vmmemWSL", StringComparison.OrdinalIgnoreCase)))
                return "";

            List<string> hints = new List<string>();
            foreach (ProcessGroupSample g in _lastGroups.Values)
            {
                string t = g.TechnicalName ?? "";
                string n = g.Name ?? "";
                if (t.Equals("crosvm", StringComparison.OrdinalIgnoreCase)
                    || n.IndexOf("Google Play", StringComparison.OrdinalIgnoreCase) >= 0)
                    AddUnique(hints, "Google Play Games / Android virtualisation");
                if (t.Equals("wsl", StringComparison.OrdinalIgnoreCase)
                    || t.Equals("wslhost", StringComparison.OrdinalIgnoreCase)
                    || t.Equals("wslservice", StringComparison.OrdinalIgnoreCase)
                    || t.Equals("vmmemWSL", StringComparison.OrdinalIgnoreCase))
                    AddUnique(hints, "Windows Subsystem for Linux (WSL2)");
                if (t.IndexOf("docker", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Docker", StringComparison.OrdinalIgnoreCase) >= 0
                    || t.Equals("com.docker.backend", StringComparison.OrdinalIgnoreCase))
                    AddUnique(hints, "Docker Desktop");
                if (t.IndexOf("WindowsSandbox", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Windows Sandbox", StringComparison.OrdinalIgnoreCase) >= 0)
                    AddUnique(hints, "Windows Sandbox");
            }

            if (group.TechnicalName.Equals("vmmemWSL", StringComparison.OrdinalIgnoreCase))
                AddUnique(hints, "Windows Subsystem for Linux (WSL2)");

            return hints.Count == 0 ? "No related virtualisation application identified from the current process list" : string.Join(", ", hints.ToArray());
        }

        private static void AddUnique(List<string> items, string value)
        {
            if (!items.Any(x => x.Equals(value, StringComparison.OrdinalIgnoreCase))) items.Add(value);
        }

        private static string GetMeasurementNote(ProcessGroupSample group)
        {
            if (group == null) return "";
            string technical = group.TechnicalName ?? "";
            string type = group.Type ?? "";

            if (technical.Equals("dwm", StringComparison.OrdinalIgnoreCase))
                return "Desktop Window Manager uses shared and GPU-backed surfaces. Task Manager can present a different figure depending on the view and refresh moment; RAM Trace shows process Private Working Set.";

            if (technical.Equals("Secure System", StringComparison.OrdinalIgnoreCase)
                || technical.Equals("System", StringComparison.OrdinalIgnoreCase)
                || type.IndexOf("security", StringComparison.OrdinalIgnoreCase) >= 0
                || technical.StartsWith("mc-", StringComparison.OrdinalIgnoreCase))
                return "Windows and security components can use protected/shared memory or multiple helper processes, so their row may not map one-for-one to a single Task Manager entry.";

            if (technical.Equals("vmmem", StringComparison.OrdinalIgnoreCase)
                || technical.Equals("vmmemWSL", StringComparison.OrdinalIgnoreCase))
                return "Virtual-machine memory is managed partly by Windows/Hyper-V. Use this as the RAM attributed to the VM host, while the whole-system LIVE figure remains the authoritative total.";

            return "";
        }

        private ProcessIdentity ResolveProcessIdentity(ProcessInstance instance, string procName, bool isService, DateTime now, ScanCounters counters)
        {
            ExecutableMetadata meta = GetExecutableMetadata(instance.Path, now, counters);
            KnownProcessInfo known;
            bool familiar = ProcessKnowledge.TryGet(procName, out known);
            bool contradiction = familiar && !string.IsNullOrWhiteSpace(meta.Company) && !string.IsNullOrWhiteSpace(known.Company)
                && meta.Company.IndexOf(known.Company, StringComparison.OrdinalIgnoreCase) < 0;
            ProcessIdentity identity = new ProcessIdentity();
            identity.FriendlyName = familiar && !contradiction ? known.FriendlyName : ChooseFriendlyName(procName, meta);
            identity.Type = familiar && !contradiction && !string.IsNullOrWhiteSpace(known.Type) ? known.Type : (isService ? "Service" : "App / process");
            identity.Company = meta.Company; // file version metadata, not a verified signature
            identity.BelongsTo = !string.IsNullOrWhiteSpace(meta.Product) ? meta.Product : meta.Company;
            identity.Purpose = familiar && !contradiction ? known.Purpose : isService ? "Hosts the Windows service(s) shown." : "Running Windows application or background component.";
            return identity;
        }

        private ExecutableMetadata GetExecutableMetadata(string path, DateTime now, ScanCounters counters)
        {
            ExecutableMetadata cached;
            if (string.IsNullOrEmpty(path)) return new ExecutableMetadata();
            if (_metadataCache.TryGet(path, now, out cached)) { counters.MetadataHits++; return cached; }
            if (!MetadataLookupBudget.CanStart(_metadataLookupsThisScan, _metadataLookupTicksThisScan)) return new ExecutableMetadata();
            _metadataLookupsThisScan++; counters.MetadataMisses++;
            ExecutableMetadata meta = new ExecutableMetadata(); bool success = false;
            long metadataStarted = Stopwatch.GetTimestamp();
            try
            {
                // Do not initiate remote UNC file lookups from the sampling worker.
                if (path.StartsWith(@"\\", StringComparison.Ordinal)) throw new IOException("Remote executable metadata deferred");
                FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);
                meta.Description = CleanMetadata(info.FileDescription);
                meta.Product = CleanMetadata(info.ProductName);
                meta.Company = CleanMetadata(info.CompanyName);
                success = !string.IsNullOrEmpty(meta.Description) || !string.IsNullOrEmpty(meta.Product) || !string.IsNullOrEmpty(meta.Company);
            }
            catch { }
            _metadataCache.Put(path, meta, success, now, counters);
            _metadataLookupTicksThisScan += Stopwatch.GetTimestamp() - metadataStarted;
            return meta;
        }

        private static string CleanMetadata(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            return text.Trim().Replace("\r", " ").Replace("\n", " ");
        }

        private static string ChooseFriendlyName(string procName, ExecutableMetadata meta)
        {
            string description = meta.Description;
            if (!string.IsNullOrWhiteSpace(description) && !description.Equals(procName, StringComparison.OrdinalIgnoreCase)) return description;
            if (!string.IsNullOrWhiteSpace(meta.Product) && !meta.Product.Equals(procName, StringComparison.OrdinalIgnoreCase)) return meta.Product;
            return procName;
        }

        private string SafeProcessName(Process p)
        {
            try { return p.ProcessName; }
            catch { return "PID " + p.Id.ToString(CultureInfo.InvariantCulture); }
        }

        private void OpenProcessGuide(string technicalName=null)
        {
            try
            {
                if (_processGuideForm == null || _processGuideForm.IsDisposed)
                {
                    _processGuideForm = new ProcessGuideForm(technicalName);
                    _processGuideForm.FormClosed += delegate { _processGuideForm = null; LogUiResources("Process Guide closed"); };
                }
                else _processGuideForm.Navigate(technicalName??"");
                if (!_processGuideForm.Visible) _processGuideForm.Show(this);
                else _processGuideForm.BringToFront();
                _processGuideForm.Activate();
                if (_diagnostics.IsEnabled) _diagnostics.LogEvent("Process guide opened", "User opened the embedded RAM Trace process guide.", 0);
                LogUiResources("Process Guide opened resources");
            }
            catch (Exception ex)
            {
                if (_diagnostics.IsEnabled) _diagnostics.LogException("Process guide open failed", ex);
                OceanTheme.ShowMessage(this, "RAM Trace could not open the Process guide.\r\n\r\n" + ex.Message, "RAM Trace", MessageBoxIcon.Error);
            }
        }

        private void RecordClassificationAudit(MemoryBreakdownSnapshot breakdown)
        {
            if (!_diagnostics.IsEnabled || breakdown == null || breakdown.ClassificationAudit == null) return;
            List<ClassificationAuditRecord> changed = new List<ClassificationAuditRecord>();
            HashSet<string> active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (ClassificationAuditRecord record in breakdown.ClassificationAudit)
            {
                if (record == null) continue;
                string key = record.StableGroupKey ?? string.Empty;
                active.Add(key);
                string fingerprint = string.Join("|", new string[]
                {
                    record.FamiliarName ?? string.Empty,
                    record.TechnicalName ?? string.Empty,
                    record.Type ?? string.Empty,
                    record.Publisher ?? string.Empty,
                    record.ProductName ?? string.Empty,
                    record.AssignedCategory.ToString(),
                    record.ClassificationRule ?? string.Empty,
                    record.Evidence ?? string.Empty
                });

                string previous;
                if (!_classificationAuditFingerprints.TryGetValue(key, out previous)
                    || !string.Equals(previous, fingerprint, StringComparison.Ordinal))
                {
                    _classificationAuditFingerprints[key] = fingerprint;
                    changed.Add(record);
                }
            }

            List<string> stale = new List<string>();
            foreach (string key in _classificationAuditFingerprints.Keys)
                if (!active.Contains(key)) stale.Add(key);
            foreach (string key in stale) _classificationAuditFingerprints.Remove(key);

            if (changed.Count > 0) _diagnostics.RecordClassificationAudit(changed);
        }

        private void ToggleDiagnostics()
        {
            if (_diagnostics.IsEnabled)
            {
                _diagnosticHeartbeatTimer.Stop();
                _diagnostics.StopSession("Disabled by user");
                _diagnosticsButton.Text = _diagnostics.StopRequired?(_diagnostics.StopReason.StartsWith("Session size",StringComparison.Ordinal)?"Diagnostics: LIMIT":"Diagnostics: ERROR"):"Diagnostics: OFF";
                _themeTips.SetToolTip(_diagnosticsButton,_diagnostics.StopRequired?_diagnostics.StopReason:"Local recording stopped; click to start.");
                OceanTheme.StyleButton(_diagnosticsButton, false);
                _diagHeartbeatLastUtc = DateTime.MinValue;
                return;
            }

            StartDiagnostics(false);
        }

        private void StartDiagnostics(bool startup)
        {
            string session;
            try { session = _diagnostics.StartSession(_dataDir,startup); }
            catch (Exception ex) { _diagnosticsButton.Text="Diagnostics: ERROR"; _themeTips.SetToolTip(_diagnosticsButton,ex.Message); OceanTheme.StyleButton(_diagnosticsButton,false); if(!startup) OceanTheme.ShowMessage(this, ex.Message, "Diagnostics unavailable", MessageBoxIcon.Warning); return; }
            _classificationAuditFingerprints.Clear();
            _diagnosticsButton.Text = "Diagnostics: ON";
            OceanTheme.StyleButton(_diagnosticsButton, true);
            _diagHeartbeatLastUtc = DateTime.UtcNow;
            RebaseProcessScheduleDiagnostics();
            _diagLastThrottleState = _processTimer.Interval > _normalProcessInterval;
            _diagnostics.UpdateThrottleState(_diagLastThrottleState);
            _diagnostics.LogEvent("Application startup context", startup?"Diagnostics enabled automatically at startup.":"Diagnostics were enabled after application startup. Startup milestones were retained in memory and copied into this session.", 0);
            _diagnostics.LogEvent("Diagnostic storage", "Session folder: " + Path.GetFileName(session), 0);
            _diagnostics.LogEvent("Environment", "OS="+Environment.OSVersion+"; CLR="+Environment.Version+"; 64-bit process="+Environment.Is64BitProcess,0);
            _themeTips.SetToolTip(_diagnosticsButton,"Local recording active; click to stop.");
            _diagnosticHeartbeatTimer.Start();
        }

        private void DiagnosticHeartbeatTick()
        {
            if (!_diagnostics.IsEnabled) return;
            DateTime now = DateTime.UtcNow;
            if(_diagnostics.StopRequired) {
                string reason=_diagnostics.StopReason; _diagnostics.StopSession(reason); reason=_diagnostics.StopReason; _diagnosticHeartbeatTimer.Stop();
                _diagnosticsButton.Text="Diagnostics: "+(reason.StartsWith("Session size")?"LIMIT":"ERROR");
                OceanTheme.StyleButton(_diagnosticsButton,false); _themeTips.SetToolTip(_diagnosticsButton,reason+". Click to start a new session."); return;
            }
            if(_folderStabilisationUtc!=DateTime.MinValue && now>=_folderStabilisationUtc) { _folderStabilisationUtc=DateTime.MinValue; LogUiResources("Data folder stabilised (10s or later)"); }
            if (_diagHeartbeatLastUtc == DateTime.MinValue)
            {
                _diagHeartbeatLastUtc = now;
                return;
            }
            double actual = (now - _diagHeartbeatLastUtc).TotalMilliseconds;
            _diagHeartbeatLastUtc = now;
            double delay = Math.Max(0, actual - _diagnosticHeartbeatTimer.Interval);
            _diagnostics.RecordUiHeartbeat(_diagnosticHeartbeatTimer.Interval, actual, delay);
            _diagnostics.FlushIfDue();
        }

        private string GetSelectedProcessForDiagnostics()
        {
            try
            {
                if (_processGrid.SelectedRows.Count == 0) return string.Empty;
                DataGridViewRow row = _processGrid.SelectedRows[0];
                if (row.Cells.Count > 1) return Convert.ToString(row.Cells[1].Value, CultureInfo.InvariantCulture) ?? string.Empty;
            }
            catch { }
            return string.Empty;
        }

        private void Rollover(DateTime date)
        {
            // Save the latest completed day before attempting to switch the active date.
            PersistState();
            if (_systemSamples > 0 && !_pendingHistory.Any(r => r.Date == _statDate))
                _pendingHistory.Add(new HistoryRow { Date = _statDate, Average = (ulong)Math.Max(0,_systemSumBytes/_systemSamples), Low = _systemMinBytes == ulong.MaxValue ? 0 : _systemMinBytes, Peak = _systemPeakBytes, Samples = _systemSamples });
            _statDate=date.Date; _systemSamples=0; _systemSumBytes=0; _systemMinBytes=ulong.MaxValue; _systemPeakBytes=0; _processStats.Clear();
            // Pending completed-day rows are journalled in the replacement state before archiving.
            PersistState(); RefreshHistoryGrid();
        }
        private void PersistState()
        {
            Stopwatch watch = _diagnostics.IsEnabled ? Stopwatch.StartNew() : null;
            if (_stateWriteBlocked) return;
            try
            {
                Directory.CreateDirectory(_dataDir);
                List<string> lines = new List<string> { "FORMAT\t3", "DATE\t" + _statDate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture), "SYSTEM\t"+_systemSamples.ToString(CultureInfo.InvariantCulture)+"\t"+_systemSumBytes.ToString("R",CultureInfo.InvariantCulture)+"\t"+(_systemMinBytes==ulong.MaxValue?0UL:_systemMinBytes).ToString(CultureInfo.InvariantCulture)+"\t"+_systemPeakBytes.ToString(CultureInfo.InvariantCulture) };
                foreach (AggregateStat stat in _processStats.Values)
                    if(stat.Samples>0) lines.Add("PROCESS_PWS\t"+Encode(stat.Key)+"\t"+Encode(stat.Name)+"\t"+Encode(stat.Type)+"\t"+Encode(stat.Services)+"\t"+stat.Samples.ToString(CultureInfo.InvariantCulture)+"\t"+stat.SumBytes.ToString("R",CultureInfo.InvariantCulture)+"\t"+stat.PeakBytes.ToString(CultureInfo.InvariantCulture));
                foreach(HistoryRow row in _pendingHistory) lines.Add("PENDING\t"+StateIntegrity.HistoryLine(row));
                StateIntegrity.Replace(_statePath,StateIntegrity.Seal(lines),StateIntegrity.ValidState);
                _stateWarning="";
                if(_diagnostics.IsEnabled) _diagnostics.LogEvent("State persisted","Pending days="+_pendingHistory.Count,0);
                if(_pendingHistory.Count>0) FlushPendingHistory();
            }
            catch(Exception ex) { _stateWarning="State not saved: "+ex.GetType().Name; if(_diagnostics.IsEnabled) _diagnostics.LogException("Local data save error",ex); }
            if(watch!=null) _diagLastDataWriteMs=watch.Elapsed.TotalMilliseconds;
        }
        private void FlushPendingHistory()
        {
            try
            {
                string origin; string existing=StateIntegrity.ReadRecoverable(_historyPath,StateIntegrity.ValidHistory,out origin)??string.Empty;
                string merged=StateIntegrity.MergeHistory(existing,_pendingHistory);
                if(merged!=existing || origin!=_historyPath) StateIntegrity.Replace(_historyPath,merged,StateIntegrity.ValidHistory);
                int count=_pendingHistory.Count; _pendingHistory.Clear(); _historyWarning="";
                if(_diagnostics.IsEnabled) _diagnostics.LogEvent("History archive complete","Resolved pending days="+count+"; existing dates retained",0);
            }
            catch(Exception ex) { _historyWarning="History awaiting save: "+ex.GetType().Name; if(_diagnostics.IsEnabled) _diagnostics.LogException("History archive deferred",ex); }
        }
        private static string PriorPwsRecords(string content)
        {
            return string.Join("\n", StateIntegrity.Lines(content).Where(line => line.StartsWith("PROCESS_PWS\t",StringComparison.Ordinal) && Decode(line.Split('\t')[1]).StartsWith("pws2:",StringComparison.OrdinalIgnoreCase)).OrderBy(line => line,StringComparer.Ordinal));
        }
        private void LoadState()
        {
            try
            {
                string origin; string content=StateIntegrity.ReadRecoverable(_statePath,StateIntegrity.ValidState,out origin);
                if(content==null) return;
                bool modern=content.StartsWith("FORMAT\t3",StringComparison.Ordinal);
                if(!modern)
                {
                    // Preserve original mixed-counter state before replacement; never merge it into the new PWS series.
                    string legacy=Path.Combine(_dataDir,"legacy-process-statistics-"+StateIntegrity.Hash(content)+".tsv");
                    if(!File.Exists(legacy)) File.Copy(origin,legacy,false);
                    if(File.ReadAllText(legacy,Encoding.UTF8)!=content) throw new IOException("Legacy state preservation failed");
                }
                // Archive prior basename-keyed process statistics without relabelling them.
                // Hash only those records, so restarts and system samples cannot create
                // additional archives of the same old statistics.
                if (modern)
                {
                    string priorRecords = PriorPwsRecords(content);
                    if (!string.IsNullOrEmpty(priorRecords))
                    {
                        string preserved=Path.Combine(_dataDir,"v2.0.1-pws-statistics-"+StateIntegrity.Hash(priorRecords)+".tsv");
                        if (!File.Exists(preserved)) File.Copy(origin,preserved,false);
                        string archived=File.ReadAllText(preserved,Encoding.UTF8);
                        if (!StateIntegrity.ValidState(archived) || PriorPwsRecords(archived)!=priorRecords)
                            throw new IOException("Prior PWS state preservation failed");
                    }
                }
                foreach(string line in StateIntegrity.Lines(content))
                {
                    string[] p=line.Split('\t');
                    if(p[0]=="DATE") _statDate=DateTime.ParseExact(p[1],"yyyy-MM-dd",CultureInfo.InvariantCulture);
                    else if(p[0]=="SYSTEM") { _systemSamples=long.Parse(p[1],CultureInfo.InvariantCulture); _systemSumBytes=double.Parse(p[2],CultureInfo.InvariantCulture); _systemMinBytes=_systemSamples==0?ulong.MaxValue:ulong.Parse(p[3],CultureInfo.InvariantCulture); _systemPeakBytes=ulong.Parse(p[4],CultureInfo.InvariantCulture); }
                    else if(modern && p[0]=="PROCESS_PWS") { AggregateStat stat=new AggregateStat { Key=Decode(p[1]),Name=Decode(p[2]),Type=Decode(p[3]),Services=Decode(p[4]),Samples=long.Parse(p[5],CultureInfo.InvariantCulture),SumBytes=double.Parse(p[6],CultureInfo.InvariantCulture),PeakBytes=ulong.Parse(p[7],CultureInfo.InvariantCulture) }; _processStats[stat.Key]=stat; }
                    else if(modern && p[0]=="PENDING") { HistoryRow row; if(StateIntegrity.TryHistory(string.Join("\t",p.Skip(1)),out row)) _pendingHistory.Add(row); }
                }
                if(origin!=_statePath) _stateWarning="Recovered state from backup or temporary file";
                if(_statDate!=DateTime.Today) Rollover(DateTime.Today); else if(_pendingHistory.Count>0) PersistState();
            }
            catch(Exception ex)
            {
                // Preserve unreadable files; continue monitoring in memory without replacing them.
                _stateWriteBlocked=true; _stateWarning="State protected; recovery needed: "+ex.GetType().Name;
                _statDate=DateTime.Today; _systemSamples=0; _systemSumBytes=0; _systemMinBytes=ulong.MaxValue; _systemPeakBytes=0; _processStats.Clear(); _pendingHistory.Clear();
            }
        }

        private void RefreshHistoryGrid()
        {
            _historyGrid.Rows.Clear();
            List<HistoryRow> rows = new List<HistoryRow>();

            {
                try
                {
                    string origin; string saved=StateIntegrity.ReadRecoverable(_historyPath,StateIntegrity.ValidHistory,out origin)??string.Empty;
                    foreach (string line in StateIntegrity.Lines(saved))
                    {
                        string[] p = line.Split('\t');
                        if (p.Length < 5) continue;
                        DateTime d;
                        ulong avg, low, peak;
                        long samples;
                        if (!DateTime.TryParseExact(p[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) continue;
                        if (!ulong.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out avg)) continue;
                        ulong.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out low);
                        ulong.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out peak);
                        long.TryParse(p[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out samples);
                        rows.Add(new HistoryRow { Date = d, Average = avg, Low = low, Peak = peak, Samples = samples });
                    }
                }
                catch(Exception ex) { _historyWarning="History unreadable: "+ex.GetType().Name; }
            }
            foreach(HistoryRow pending in _pendingHistory) if(!rows.Any(r=>r.Date==pending.Date)) rows.Add(pending);

            if (_systemSamples > 0)
            {
                rows.RemoveAll(r => r.Date.Date == _statDate.Date);
                rows.Add(new HistoryRow
                {
                    Date = _statDate,
                    Average = (ulong)Math.Max(0, _systemSumBytes / _systemSamples),
                    Low = _systemMinBytes == ulong.MaxValue ? 0 : _systemMinBytes,
                    Peak = _systemPeakBytes,
                    Samples = _systemSamples
                });
            }

            foreach (HistoryRow row in rows.OrderByDescending(r => r.Date).Take(365))
            {
                int index = _historyGrid.Rows.Add(
                    row.Date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture),
                    FormatBytes(row.Average),
                    FormatBytes(row.Low),
                    FormatBytes(row.Peak),
                    FormatTracked(row.Samples));
                if (row.Date.Date == _statDate.Date) { _historyGrid.Rows[index].DefaultCellStyle.BackColor = OceanTheme.Seafoam; _historyGrid.Rows[index].DefaultCellStyle.Font = OceanTheme.Font(OceanTheme.Body, FontStyle.Bold); _historyGrid.Rows[index].Cells[0].ToolTipText = "Current day"; }
            }
        }

        private static string Encode(string value)
        {
            if (value == null) value = "";
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
        }

        private static string Decode(string value)
        {
            try { return Encoding.UTF8.GetString(Convert.FromBase64String(value)); }
            catch { return ""; }
        }

        private static string FormatTracked(long samples)
        {
            if (samples <= 0) return "--";
            TimeSpan span = TimeSpan.FromSeconds(samples);
            if (span.TotalHours >= 24)
                return ((int)span.TotalHours).ToString(CultureInfo.InvariantCulture) + "h " + span.Minutes.ToString("00", CultureInfo.InvariantCulture) + "m";
            if (span.TotalHours >= 1)
                return ((int)span.TotalHours).ToString(CultureInfo.InvariantCulture) + "h " + span.Minutes.ToString("00", CultureInfo.InvariantCulture) + "m";
            return span.Minutes.ToString(CultureInfo.InvariantCulture) + "m " + span.Seconds.ToString("00", CultureInfo.InvariantCulture) + "s";
        }

        private static string FailureText(ProcessGroupSample group) {
            var parts=new List<string>(); for(int i=1;i<group.PwsFailures.Length;i++) if(group.PwsFailures[i]>0) parts.Add(((PwsFailure)i).ToString()+": "+group.PwsFailures[i]);
            return parts.Count==0?"None":string.Join(", ",parts);
        }
        private static string PwsDisplay(ProcessGroupSample group)
        {
            return group.PwsCount == 0 ? "N/A" : FormatBytes(group.LiveBytes) + (group.PwsCount < group.InstanceCount ? " *" : "");
        }
        private void UpdateAccountingStatus()
        {
            AccountingQuality q = _lastQuality;
            string status = q == null ? "Measurement unavailable" : q.Status(DateTime.UtcNow, _processTimer.Interval);
            string coverage = q == null ? "" : " | PWS " + q.Pws + "/" + q.Seen + " enumerated | " + Math.Max(0,(DateTime.UtcNow-q.ProcessCompletedUtc).TotalSeconds).ToString("0.0",CultureInfo.InvariantCulture) + "s old";
            if (q != null && q.SystemValid && (_lastMemoryBreakdown.CategoryTotalBytes != q.RawProcess || _lastMemoryBreakdown.TotalLiveReconciliationMismatch)) status += " | Category discrepancy";
            if (_lastSystemUtc == DateTime.MinValue) status += " | Live sample unavailable";
            string warning = string.Join(" | ",new string[] {_stateWarning,_historyWarning,_pendingHistory.Count>0?"History pending: "+_pendingHistory.Count:""}.Where(x=>!string.IsNullOrEmpty(x)));
            _breakdownMetrics.Text = "Accounting: " + status + coverage + (warning.Length==0?"":" | "+warning);
            _breakdownMetrics.ForeColor = q == null || !q.SystemValid || q.Adjusted || q.Pws < q.Seen || warning.Length > 0 ? OceanTheme.Warning : OceanTheme.SecondaryText;
            _breakdownMetrics.AutoEllipsis = true;
            _memoryBreakdownExplanation.Text = status + coverage + (q==null?"":q.KernelValid?" | Kernel measured":" | Kernel unavailable") + Environment.NewLine + "Ownership is heuristic; system/shared is calculated residual. * = partial PWS group. See Process Guide.";
            if (q!=null && q.Adjusted) _memoryReconciliation.Text = "Adjusted: raw PWS " + FormatBytes(q.RawProcess) + " / accepted " + FormatBytes(q.Process) + "; raw kernel " + FormatBytes(q.RawKernel) + " / accepted " + FormatBytes(q.Kernel) + "; residual " + FormatBytes(q.Residual) + ". Category rows retain raw readings.";
        }
        private static string FormatBytes(ulong bytes)
        {
            const double KB = 1024.0;
            const double MB = KB * 1024.0;
            const double GB = MB * 1024.0;
            if (bytes >= GB) return (bytes / GB).ToString("0.00", CultureInfo.InvariantCulture) + " GiB";
            if (bytes >= MB) return (bytes / MB).ToString("0.0", CultureInfo.InvariantCulture) + " MiB";
            if (bytes >= KB) return (bytes / KB).ToString("0", CultureInfo.InvariantCulture) + " KiB";
            return bytes.ToString(CultureInfo.InvariantCulture) + " B";
        }
    }

    internal sealed class ProcessScanRequest
    {
        public DateTime RequestedUtc;
        public long RequestTimestamp;
        public int ExpectedIntervalMs;
        public double ActualIntervalMs;
        public double TimerDriftMs;
        public bool IsStartup;
        public bool DiagnosticsEnabledAtRequest;
        public long DiagnosticGeneration;
    }

    internal sealed class ProcessScanSnapshot
    {
        public ScanCounters Counters;
        public ProcessScanRequest Request;
        public AccountingQuality Quality;
        public Dictionary<string, ProcessGroupSample> Groups;
        public int WindowsProcessCount;
        public int ServiceCount;
        public int SvchostServiceGroupCount;
        public int UnclassifiedProcessCount;
        public ulong AccountingProcessPrivateBytes;
        public ulong AccountingKernelBytes;
        public ulong AccountingKernelPagedBytes;
        public ulong AccountingKernelNonPagedBytes;
        public ulong AccountingOtherBytes;
        public ulong AccountingLiveBytes;
        public double ProcessEnumerationMs;
        public double ProcessMemoryCollectionMs;
        public double ProcessGroupingMs;
        public double ServiceDiscoveryMs;
        public double MetadataLookupMs;
        public int MetadataCacheHits;
        public int MetadataCacheMisses;
        public int MetadataLookupsAttempted;
        public int MetadataLookupsDeferred;
        public double RamAccountingMs;
        public double BackgroundScanMs;
        public long ScanCompletedTimestamp;
    }

    internal static class ProcessPresentation
    {
        internal static bool ShowHistory(int view) { return view==0; }
        internal static Dictionary<string,ProcessGroupSample> Filter(Dictionary<string,ProcessGroupSample> groups,string query) {
            if(string.IsNullOrWhiteSpace(query)) return groups;
            var result=new Dictionary<string,ProcessGroupSample>(StringComparer.OrdinalIgnoreCase);
            foreach(KeyValuePair<string,ProcessGroupSample> item in groups) if(ProcessGuideContent.MatchesGroup(item.Value,query)) result.Add(item.Key,item.Value);
            return result;
        }
        internal static int CompareMemory(object a,object b) { return a is ulong?(b is ulong?((ulong)a).CompareTo((ulong)b):1):(b is ulong?-1:0); }
    }
    internal static class GuideRendering
    {
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam);
        internal static void SetContent(RichTextBox box,string body,bool guide,bool preserve)
        {
            int selection=box.SelectionStart,length=box.SelectionLength;
            int first=box.IsHandleCreated?(int)SendMessage(box.Handle,0x00CE,IntPtr.Zero,IntPtr.Zero):0;
            bool redraw=box.IsHandleCreated && box.Visible;
            if(redraw) SendMessage(box.Handle,0x000B,IntPtr.Zero,IntPtr.Zero);
            box.SuspendLayout();
            try {
                box.Text=ProcessGuideContent.WindowsLines(body);
                box.SelectAll(); box.SelectionFont=OceanTheme.Font(10F,FontStyle.Regular); box.SelectionColor=OceanTheme.Text;
                string text=box.Text; int offset=0;
                foreach(string line in text.Split('\n')) {
                    string clean=line.TrimEnd('\r');
                    bool heading=clean=="PROCESS IDENTITY"||clean=="SERVICE INFORMATION"||clean=="DESCRIPTION"||clean=="MEMORY MEASUREMENTS"||clean=="Purpose"||clean=="Memory interpretation"||clean=="Important notes"||(guide&&offset==0);
                    int colon=clean.IndexOf(':');
                    if(heading || (colon>0 && colon<35)) {
                        box.Select(offset,heading?clean.Length:colon+1);
                        box.SelectionFont=OceanTheme.Font(heading?11F:10F,FontStyle.Bold); box.SelectionColor=heading?OceanTheme.Accent:OceanTheme.Text;
                    }
                    offset+=line.Length+1;
                }
                box.Select(preserve?Math.Min(selection,box.TextLength):0,preserve?Math.Min(length,Math.Max(0,box.TextLength-selection)):0);
                if(box.IsHandleCreated) {
                    int current=(int)SendMessage(box.Handle,0x00CE,IntPtr.Zero,IntPtr.Zero);
                    SendMessage(box.Handle,0x00B6,IntPtr.Zero,(IntPtr)((preserve?first:0)-current));
                }
            } finally { box.ResumeLayout(); if(redraw && box.IsHandleCreated) { SendMessage(box.Handle,0x000B,(IntPtr)1,IntPtr.Zero); box.Invalidate(); } }
        }
    }
    internal sealed class ProcessGuideForm : Form
    {
        private Icon _ownedIcon;
        private readonly TreeView _navigation=new TreeView();
        private readonly RichTextBox _content=new RichTextBox();
        private readonly TextBox _search=new TextBox();
        private readonly Label _result=new Label();
        private readonly Label _section=new Label();
        private bool _loading, _settingSearch;
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if(disposing && _ownedIcon!=null) { _ownedIcon.Dispose(); _ownedIcon=null; }
        }
        public ProcessGuideForm(string initialTechnicalName = null)
        {
            Text="RAM Trace V2.1 Process Guide";
            StartPosition=FormStartPosition.CenterParent; Size=new Size(1000,740); MinimumSize=new Size(650,450);
            AutoScaleMode=AutoScaleMode.Dpi; AutoScaleDimensions=new SizeF(96,96);
            Font=OceanTheme.Font(10F,FontStyle.Regular); BackColor=OceanTheme.Background; ForeColor=OceanTheme.Text;
            try { _ownedIcon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); Icon=_ownedIcon??SystemIcons.Application; } catch { Icon=SystemIcons.Application; }
            var root=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=3, Padding=new Padding(12) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Percent,100)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var top=new TableLayoutPanel { Dock=DockStyle.Fill, AutoSize=true, ColumnCount=1, RowCount=3, Padding=new Padding(0,0,0,8) };
            top.Controls.Add(new Label { Text="Process Guide", AutoSize=true, Font=OceanTheme.Font(16F,FontStyle.Bold), ForeColor=OceanTheme.Text },0,0);
            top.Controls.Add(new Label { Text="Offline reference for processes, memory measurements and local diagnostics.", AutoSize=true, ForeColor=OceanTheme.SecondaryText },0,1);
            var searchBar=new FlowLayoutPanel { Dock=DockStyle.Fill, AutoSize=true, WrapContents=true };
            searchBar.Controls.Add(new Label { Text="Search:", AutoSize=true, Margin=new Padding(3,6,3,3) });
            _search.Width=300; _search.AccessibleName="Search guide"; _search.BackColor=OceanTheme.Surface; _search.ForeColor=OceanTheme.Text; searchBar.Controls.Add(_search);
            var clear=new Button { Text="Clear", AutoSize=true }; OceanTheme.StyleButton(clear,false); searchBar.Controls.Add(clear);
            _result.AutoSize=true; _result.Margin=new Padding(6,6,3,3); _result.ForeColor=OceanTheme.SecondaryText; searchBar.Controls.Add(_result); top.Controls.Add(searchBar,0,2);
            var split=new SplitContainer { Dock=DockStyle.Fill, Orientation=Orientation.Vertical, BackColor=OceanTheme.Border, SplitterWidth=6 };
            _navigation.Dock=DockStyle.Fill; _navigation.BackColor=OceanTheme.Secondary; _navigation.ForeColor=OceanTheme.Text; _navigation.BorderStyle=BorderStyle.None; _navigation.HideSelection=false; _navigation.AccessibleName="Guide categories and entries"; split.Panel1.Controls.Add(_navigation);
            var contentHost=new Panel { Dock=DockStyle.Fill, BackColor=OceanTheme.Surface, Padding=new Padding(14) };
            _section.Dock=DockStyle.Top; _section.Height=42; _section.Font=OceanTheme.Font(12F,FontStyle.Bold); _section.ForeColor=OceanTheme.Accent;
            _content.Dock=DockStyle.Fill; _content.ReadOnly=true; _content.WordWrap=true; _content.DetectUrls=false; _content.BorderStyle=BorderStyle.None; _content.BackColor=OceanTheme.Surface; _content.ForeColor=OceanTheme.Text; _content.AccessibleName="Guide entry content";
            contentHost.Controls.Add(_content); contentHost.Controls.Add(_section); split.Panel2.Controls.Add(contentHost);
            var footer=new FlowLayoutPanel { Dock=DockStyle.Fill, AutoSize=true, FlowDirection=FlowDirection.RightToLeft, WrapContents=false, BackColor=OceanTheme.Secondary };
            var close=new Button { Text="Close", AutoSize=true }; OceanTheme.StyleButton(close,false); close.Click+=delegate { Close(); }; footer.Controls.Add(close);
            footer.Controls.Add(new Label { Text="RAM Trace V2.1 | Local reference", AutoSize=true, Margin=new Padding(8,8,8,3), ForeColor=OceanTheme.SecondaryText });
            root.Controls.Add(top,0,0); root.Controls.Add(split,0,1); root.Controls.Add(footer,0,2); Controls.Add(root);
            clear.Click+=delegate { _search.Clear(); _search.Focus(); };
            _search.KeyDown+=delegate(object sender,KeyEventArgs e) { if(e.KeyCode==Keys.Escape && _search.TextLength>0) { _search.Clear(); e.SuppressKeyPress=true; } };
            _search.TextChanged+=delegate { if (!_settingSearch) LoadEntries(_search.Text.Trim(),null); };
            _navigation.AfterSelect+=delegate { if(!_loading) RenderSelected(); };
            CancelButton=close;
            Shown+=delegate { OceanTheme.TryChrome(this); int w=split.ClientSize.Width; if(w>300) split.SplitterDistance=Math.Min(w/2,OceanTheme.Px(260,DeviceDpi)); };
            Navigate(initialTechnicalName);
        }
        internal string DisplayedGuideText { get { return _content.Text; } }
        internal int MatchingEntryCount { get { return _navigation.Nodes.Cast<TreeNode>().Sum(n=>n.Nodes.Count); } }
        internal void Navigate(string technicalName) { string q=(technicalName??"").Trim(); if(q.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) q=q.Substring(0,q.Length-4); _settingSearch=true; try { _search.Text=q; } finally { _settingSearch=false; } LoadEntries(q,q); }
        private void LoadEntries(string query,string exact)
        {
            _loading=true; _navigation.BeginUpdate();
            try {
                _navigation.Nodes.Clear(); TreeNode first=null,preferred=null; int count=0;
                foreach(var category in ProcessGuideContent.Entries.Where(e=>e.Matches(query)).GroupBy(e=>e.Category)) {
                    TreeNode parent=_navigation.Nodes.Add(category.Key);
                    foreach(GuideEntry entry in category) { TreeNode node=parent.Nodes.Add(entry.Title); node.Tag=entry; if(first==null) first=node; if(exact!=null&&entry.Exact(exact)) preferred=node; count++; }
                    if(query.Length>0) parent.Expand();
                }
                _result.Text=count==0?"No matching reference entries":count+" reference entries";
                if(preferred!=null||first!=null) { _navigation.SelectedNode=preferred??first; _navigation.SelectedNode.EnsureVisible(); }
            } finally { _navigation.EndUpdate(); _loading=false; }
            RenderSelected();
        }
        private void RenderSelected()
        {
            TreeNode node=_navigation.SelectedNode;
            if(node!=null && node.Tag==null && node.Nodes.Count>0) { node=node.Nodes[0]; }
            GuideEntry entry=node==null?null:node.Tag as GuideEntry;
            _section.Text=entry==null?"No reference found":entry.Category;
            GuideRendering.SetContent(_content,entry==null?"No matching reference is available. Try a technical name, service or memory term. An unfamiliar name is not evidence of malicious activity.":entry.Title+"\n\n"+entry.Body,true,false);
        }
    }

    internal sealed class AggregateStat
    {
        public string Key;
        public string Name;
        public string Type;
        public string Services;
        public long Samples;
        public double SumBytes;
        public ulong PeakBytes;
    }

    internal sealed class ProcessGroupSample
    {
        public string Key;
        public string Name;
        public string TechnicalName;
        public string Type;
        public string Services;
        public string Company;
        public string BelongsTo;
        public string Purpose;
        public bool IdentityEvaluated, IdentityVerified, KernelIdentity;
        public string ExecutablePath;
        public int InstanceCount;
        public ulong LiveBytes;
        public int PwsCount, PrivateBytesCount, WorkingSetCount, UnavailableCount;
        public ulong FallbackPrivateBytes, FallbackWorkingSet;
        public ulong CommitBytes, ResidentBytes; public int CommitCount, ResidentCount;
        public readonly int[] PwsFailures=new int[6];
        public int AccountingInstanceCount;
        public ulong AccountingPrivateBytes;
    }

    internal sealed class ProcessIdentity
    {
        public string FriendlyName;
        public string Type;
        public string Company;
        public string BelongsTo;
        public string Purpose;
    }

    internal sealed class ExecutableMetadata
    {
        public string Description = "";
        public string Product = "";
        public string Company = "";
    }

    internal sealed class KnownProcessInfo
    {
        public string FriendlyName;
        public string Type;
        public string Company;
        public string BelongsTo;
        public string Purpose;

        public KnownProcessInfo(string friendlyName, string type, string company, string belongsTo, string purpose)
        {
            FriendlyName = friendlyName;
            Type = type;
            Company = company;
            BelongsTo = belongsTo;
            Purpose = purpose;
        }
    }

    internal static class ProcessKnowledge
    {
        private static readonly Dictionary<string, KnownProcessInfo> Items = new Dictionary<string, KnownProcessInfo>(StringComparer.OrdinalIgnoreCase)
        {
            { "vmmem", new KnownProcessInfo("Windows Virtual Machine Memory", "Virtual machine", "Microsoft", "Windows virtualisation / Hyper-V", "Represents physical RAM allocated to Hyper-V based virtual environments such as WSL2, Docker Desktop, Windows Sandbox or Android/Google Play virtualisation. It does not identify one exact app by itself.") },
            { "vmmemWSL", new KnownProcessInfo("Windows Subsystem for Linux Memory", "Virtual machine", "Microsoft", "Windows Subsystem for Linux (WSL2)", "Represents memory being used by the WSL2 virtual machine and Linux workloads running inside it.") },
            { "crosvm", new KnownProcessInfo("Google Play Virtual Machine", "Virtual machine", "Google", "Google Play Games / Android virtualisation", "Virtual-machine monitor used by Google's Android/ChromeOS virtualised environment. Memory can fall sharply when Google Play Games is closed.") },
            { "dwm", new KnownProcessInfo("Desktop Window Manager", "Windows system", "Microsoft", "Windows desktop graphics", "Composes and renders desktop windows, visual effects and GPU-accelerated desktop surfaces.") },
            { "svchost", new KnownProcessInfo("Windows Service Host", "Service", "Microsoft", "Windows services", "Generic Windows host process. One instance can contain one or several services; see the Windows service(s) column for the actual services hosted by this row.") },
            { "RuntimeBroker", new KnownProcessInfo("Runtime Broker", "Windows system", "Microsoft", "Windows app permissions", "Broker used by Windows to manage permissions and background behaviour for Store/UWP and some modern Windows applications.") },
            { "explorer", new KnownProcessInfo("Windows Explorer", "Windows shell", "Microsoft", "Windows desktop / File Explorer", "Provides the Windows desktop shell, taskbar integration and File Explorer windows.") },
            { "SearchIndexer", new KnownProcessInfo("Windows Search Indexer", "Service", "Microsoft", "Windows Search", "Indexes files, email and other content so Windows searches can return results quickly.") },
            { "SearchHost", new KnownProcessInfo("Windows Search", "Windows system", "Microsoft", "Windows Search", "User-interface and background component for Windows Search.") },
            { "SearchApp", new KnownProcessInfo("Windows Search", "Windows system", "Microsoft", "Windows Search", "Windows Search interface/background component used on some Windows versions.") },
            { "StartMenuExperienceHost", new KnownProcessInfo("Windows Start Menu", "Windows system", "Microsoft", "Windows Start menu", "Hosts the Windows Start menu user interface.") },
            { "ShellExperienceHost", new KnownProcessInfo("Windows Shell Experience Host", "Windows system", "Microsoft", "Windows shell", "Hosts parts of the Windows shell and visual user-interface experience.") },
            { "sihost", new KnownProcessInfo("Shell Infrastructure Host", "Windows system", "Microsoft", "Windows shell", "Core Windows shell process responsible for several desktop interface elements.") },
            { "Taskmgr", new KnownProcessInfo("Task Manager", "Application", "Microsoft", "Windows Task Manager", "Windows utility for inspecting and managing processes, performance and services.") },
            { "lsass", new KnownProcessInfo("Local Security Authority", "Windows security", "Microsoft", "Windows security", "Core Windows security process responsible for sign-in validation, security policy and credentials. Do not terminate it.") },
            { "csrss", new KnownProcessInfo("Client Server Runtime Process", "Windows system", "Microsoft", "Windows core", "Essential Windows subsystem process used for core user-session functions. Do not terminate it.") },
            { "smss", new KnownProcessInfo("Windows Session Manager", "Windows system", "Microsoft", "Windows core", "Creates and manages Windows user sessions during startup. Essential system process.") },
            { "wininit", new KnownProcessInfo("Windows Start-up Application", "Windows system", "Microsoft", "Windows core", "Starts important Windows background services and system processes during boot.") },
            { "winlogon", new KnownProcessInfo("Windows Logon Application", "Windows system", "Microsoft", "Windows sign-in", "Handles parts of interactive Windows sign-in, lock and secure attention functions.") },
            { "services", new KnownProcessInfo("Windows Service Control Manager", "Windows system", "Microsoft", "Windows services", "Starts, stops and manages Windows services.") },
            { "Registry", new KnownProcessInfo("Windows Registry", "Windows system", "Microsoft", "Windows registry", "Represents memory used by the Windows registry and its in-memory data structures.") },
            { "Memory Compression", new KnownProcessInfo("Windows Memory Compression", "Windows memory", "Microsoft", "Windows memory manager", "Compressed memory kept in RAM to reduce paging to disk. This is normal and can improve responsiveness under memory pressure.") },
            { "Secure System", new KnownProcessInfo("Windows Secure System", "Windows security", "Microsoft", "Virtualisation-based security", "Protected Windows process used by virtualisation-based security features such as Credential Guard and Memory Integrity.") },
            { "System", new KnownProcessInfo("Windows System", "Windows system", "Microsoft", "Windows kernel / drivers", "Represents kernel and driver activity that is not owned by a normal user application.") },
            { "WmiPrvSE", new KnownProcessInfo("WMI Provider Host", "Windows system", "Microsoft", "Windows Management Instrumentation", "Hosts WMI providers used by Windows and management software to query system information.") },
            { "conhost", new KnownProcessInfo("Console Window Host", "Windows system", "Microsoft", "Windows console", "Hosts console windows for Command Prompt, PowerShell and other command-line applications.") },
            { "dllhost", new KnownProcessInfo("COM Surrogate", "Windows system", "Microsoft", "Windows COM components", "Hosts COM components outside their calling application so a component failure is less likely to crash the parent app.") },
            { "fontdrvhost", new KnownProcessInfo("Usermode Font Driver Host", "Windows system", "Microsoft", "Windows font rendering", "Protected host used by Windows font drivers and font rendering components.") },
            { "audiodg", new KnownProcessInfo("Windows Audio Device Graph Isolation", "Windows audio", "Microsoft", "Windows audio", "Hosts Windows audio processing and effects outside the main audio service.") },
            { "spoolsv", new KnownProcessInfo("Print Spooler", "Service", "Microsoft", "Windows printing", "Queues and manages print jobs for Windows printers.") },
            { "OfficeClickToRun", new KnownProcessInfo("Microsoft Office Click-to-Run", "Service", "Microsoft", "Microsoft 365 / Office", "Manages Microsoft 365 and Office streaming, updates, repair and installation services.") },
            { "OneDrive", new KnownProcessInfo("Microsoft OneDrive", "Application", "Microsoft", "Microsoft OneDrive", "Synchronises files between this PC and Microsoft OneDrive cloud storage.") },
            { "brave", new KnownProcessInfo("Brave Browser", "Application", "Brave Software", "Brave Browser", "Web browser. Multiple processes are normal because tabs, extensions, renderers and GPU work are isolated into separate processes.") },
            { "msedgewebview2", new KnownProcessInfo("Microsoft Edge WebView2", "Application component", "Microsoft", "Microsoft Edge WebView2 Runtime", "Embedded web-rendering engine used inside many Windows applications. Several processes are normal because applications isolate renderers, GPU and utility work.") },
            { "Microsoft.CmdPal.UI", new KnownProcessInfo("Microsoft Command Palette", "Application", "Microsoft", "Microsoft PowerToys / Command Palette", "Command Palette user interface used to quickly search for and launch commands, applications and actions.") },
            { "appmodel", new KnownProcessInfo("Windows App Model", "Windows system", "Microsoft", "Windows application infrastructure", "Windows component involved in application model, package and modern app infrastructure.") },
            { "ublockdns", new KnownProcessInfo("uBlock DNS", "Service", "", "Local DNS filtering", "Local/background DNS filtering service. The exact filtering rules and provider depend on the installed uBlock DNS configuration.") },
            { "Dropbox", new KnownProcessInfo("Dropbox", "Application", "Dropbox", "Dropbox", "Synchronises files between this PC and Dropbox cloud storage.") },
            { "ShareX", new KnownProcessInfo("ShareX", "Application", "ShareX Team", "ShareX", "Screenshot, screen-capture and productivity utility.") },
            { "mc-fw-host", new KnownProcessInfo("McAfee Framework Host", "Service", "McAfee", "McAfee security", "McAfee framework/security service used by the installed McAfee protection suite.") },
            { "mc-web-view", new KnownProcessInfo("McAfee Web View", "Application component", "McAfee", "McAfee security", "User-interface or web-rendering component used by McAfee security software.") },
            { "mc-neo-host", new KnownProcessInfo("McAfee Neo Host", "Application component", "McAfee", "McAfee security", "Background component belonging to the installed McAfee security suite.") },
            { "PowerToys.Run", new KnownProcessInfo("PowerToys Run", "Application", "Microsoft", "Microsoft PowerToys", "Quick launcher and search component of Microsoft PowerToys.") },
            { "PowerToys.MouseWithoutBorders", new KnownProcessInfo("PowerToys Mouse Without Borders", "Application", "Microsoft", "Microsoft PowerToys", "Lets one keyboard and mouse control multiple Windows PCs.") },
            { "PowerToys.ColorPickerUI", new KnownProcessInfo("PowerToys Color Picker", "Application", "Microsoft", "Microsoft PowerToys", "Colour picker component of Microsoft PowerToys.") },
            { "PowerToys.Awake", new KnownProcessInfo("PowerToys Awake", "Application", "Microsoft", "Microsoft PowerToys", "Keeps the PC awake without changing the normal Windows power-plan settings.") },
            { "PowerToys.QuickAccess", new KnownProcessInfo("PowerToys Quick Access", "Application", "Microsoft", "Microsoft PowerToys", "PowerToys background/user-interface component used for quick access to PowerToys features.") },
            { "SecurityHealthSystray", new KnownProcessInfo("Windows Security notification icon", "Windows security", "Microsoft", "Windows Security", "Displays Windows Security status and notifications in the system tray.") },
            { "SecurityHealthService", new KnownProcessInfo("Windows Security Service", "Service", "Microsoft", "Windows Security", "Background Windows Security health and status service.") },
            { "smartscreen", new KnownProcessInfo("Windows Defender SmartScreen", "Windows security", "Microsoft", "Windows security", "Checks downloaded files, applications and web content against reputation and safety information.") },
            { "RAM-Trace-V2.0.1", new KnownProcessInfo("RAM Trace", "Application", "Tajud Din", "RAM Trace", "This lightweight Windows memory monitoring application.") },
            { "RAM-Trace-V2.0.3", new KnownProcessInfo("RAM Trace", "Application", "Tajud Din", "RAM Trace", "This lightweight Windows memory monitoring application.") },
            { "RAM-Trace-V2.0.4", new KnownProcessInfo("RAM Trace", "Application", "Tajud Din", "RAM Trace", "This lightweight Windows memory monitoring application.") },
            { "RAM-Trace-V2.0.5", new KnownProcessInfo("RAM Trace", "Application", "Tajud Din", "RAM Trace", "This lightweight Windows memory monitoring application.") },
            { "RAM-Trace-V2.0.6", new KnownProcessInfo("RAM Trace", "Application", "Tajud Din", "RAM Trace", "This lightweight Windows memory monitoring application.") },
            { "RAM-Trace-V2.0.7", new KnownProcessInfo("RAM Trace", "Application", "Tajud Din", "RAM Trace", "This lightweight Windows memory monitoring application.") },
            { "RAM-Trace-V2.0.2", new KnownProcessInfo("RAM Trace", "Application", "Tajud Din", "RAM Trace", "This lightweight Windows memory monitoring application.") },
            { "RAM-Trace-V2.1", new KnownProcessInfo("RAM Trace", "Application", "Tajud Din", "RAM Trace", "This lightweight Windows memory monitoring application.") },
            { "RAM-Trace", new KnownProcessInfo("RAM Trace", "Application", "Tajud Din", "RAM Trace", "This lightweight Windows memory monitoring application.") },
            { "RamLight", new KnownProcessInfo("RamLight", "Application", "Local legacy build", "RamLight", "Legacy pre-rebrand build of this RAM monitoring application.") }
        };

        public static bool TryGet(string processName, out KnownProcessInfo info)
        {
            return Items.TryGetValue(processName, out info);
        }
    }

    internal sealed class ProcessGridRowComparer : System.Collections.IComparer
    {
        private readonly Dictionary<string, ProcessGroupSample> _groups;

        public ProcessGridRowComparer(Dictionary<string, ProcessGroupSample> groups)
        {
            _groups = groups ?? new Dictionary<string, ProcessGroupSample>(StringComparer.OrdinalIgnoreCase);
        }

        public int Compare(object x, object y)
        {
            DataGridViewRow a = x as DataGridViewRow;
            DataGridViewRow b = y as DataGridViewRow;
            if (a == null || b == null) return 0;

            string keyA = Convert.ToString(a.Tag, CultureInfo.InvariantCulture);
            string keyB = Convert.ToString(b.Tag, CultureInfo.InvariantCulture);
            ProcessGroupSample groupA = null;
            ProcessGroupSample groupB = null;
            bool hasA = !string.IsNullOrEmpty(keyA) && _groups.TryGetValue(keyA, out groupA);
            bool hasB = !string.IsNullOrEmpty(keyB) && _groups.TryGetValue(keyB, out groupB);
            if (hasA && hasB)
            {
                object av=a.Cells[5].Tag,bv=b.Cells[5].Tag;
                int valid=(bv is ulong).CompareTo(av is ulong); if(valid!=0)return valid;
                int byRam=(av is ulong && bv is ulong)?((ulong)bv).CompareTo((ulong)av):0;
                if (byRam != 0) return byRam;
                int byName = string.Compare(groupA.Name, groupB.Name, StringComparison.OrdinalIgnoreCase);
                if (byName != 0) return byName;
            }
            else if (hasA) return -1;
            else if (hasB) return 1;

            return string.Compare(keyA, keyB, StringComparison.OrdinalIgnoreCase);
        }
    }

    internal sealed class DoubleBufferedDataGridView : DataGridView
    {
        public DoubleBufferedDataGridView()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            UpdateStyles();
        }
    }

    internal sealed class HistoryRow
    {
        public DateTime Date;
        public ulong Average;
        public ulong Low;
        public ulong Peak;
        public long Samples;
    }

    internal sealed class MemorySnapshot
    {
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong SystemCache;
        public ulong KernelTotal;
        public ulong KernelPaged;
        public ulong KernelNonPaged;
        public bool PhysicalValid, KernelValid;
        public DateTime TimestampUtc;
    }

    internal static class NativeMemory
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private sealed class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;

            public MEMORYSTATUSEX()
            {
                dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PERFORMANCE_INFORMATION
        {
            public uint cb;
            public UIntPtr CommitTotal;
            public UIntPtr CommitLimit;
            public UIntPtr CommitPeak;
            public UIntPtr PhysicalTotal;
            public UIntPtr PhysicalAvailable;
            public UIntPtr SystemCache;
            public UIntPtr KernelTotal;
            public UIntPtr KernelPaged;
            public UIntPtr KernelNonpaged;
            public UIntPtr PageSize;
            public uint HandleCount;
            public uint ProcessCount;
            public uint ThreadCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_MEMORY_COUNTERS_EX2
        {
            public uint cb;
            public uint PageFaultCount;
            public UIntPtr PeakWorkingSetSize;
            public UIntPtr WorkingSetSize;
            public UIntPtr QuotaPeakPagedPoolUsage;
            public UIntPtr QuotaPagedPoolUsage;
            public UIntPtr QuotaPeakNonPagedPoolUsage;
            public UIntPtr QuotaNonPagedPoolUsage;
            public UIntPtr PagefileUsage;
            public UIntPtr PeakPagefileUsage;
            public UIntPtr PrivateUsage;
            public UIntPtr PrivateWorkingSetSize;
            public ulong SharedCommitUsage;
        }

        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool GetPerformanceInfo(out PERFORMANCE_INFORMATION pPerformanceInformation, uint cb);

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool GetProcessMemoryInfo(IntPtr hProcess, ref PROCESS_MEMORY_COUNTERS_EX2 ppsmemCounters, uint cb);

        [DllImport("user32.dll", EntryPoint="GetGuiResources", SetLastError=true)]
        private static extern uint GetGuiResources(IntPtr process, uint flags);
        public static string GuiResources(IntPtr process, uint flags)
        { try { uint value=GetGuiResources(process,flags); return value==0 && Marshal.GetLastWin32Error()!=0 ? "N/A" : value.ToString(CultureInfo.InvariantCulture); } catch { return "N/A"; } }
        private static int _platformUnsupported;
        private static long _lastProbe;
        private static bool SizeFailure(int error) { return error==87 || error==24 || error==122 || error==50 || error==120; }
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref uint size);

        private static PwsFailure ReadPws(Process process, ProcessInstanceCache cache, ScanCounters counters, DateTime now, out ProcessInstance instance, out ulong bytes, out int error, out ulong commit, out ulong resident)
        {
            bytes=0; commit=0; resident=0; error=0; instance = new ProcessInstance();
            if(process==null) return PwsFailure.ProcessUnavailable;
            IntPtr handle=IntPtr.Zero;
            long started = counters == null || !counters.MeasureTiming ? 0 : Stopwatch.GetTimestamp();
            PwsFailure failure = PwsFailure.NativeFailure;
            try {
                if(counters != null) counters.Opens++;
                handle=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,false,process.Id);
                if(handle==IntPtr.Zero) {
                    error=Marshal.GetLastWin32Error();
                    if(cache != null) instance=cache.Observe(process.Id,0,counters);
                    if(counters != null && error==5) counters.OpenDenied++;
                    return failure=error==5?PwsFailure.AccessDenied:error==87?PwsFailure.ProcessUnavailable:PwsFailure.NativeFailure;
                }
                if(cache != null) {
                    long creation, exit, kernel, user;
                    if(!GetProcessTimes(handle,out creation,out exit,out kernel,out user)) { creation=0; exit=0; }
                    // An instance born after this scan began may be a reused PID rather than
                    // the object in GetProcesses' earlier enumeration. Do not mix the readings.
                    if(creation>now.ToFileTimeUtc() || exit!=0) {
                        instance=cache.Observe(process.Id,0,counters);
                        return failure=PwsFailure.ProcessUnavailable;
                    }
                    instance=cache.Observe(process.Id,creation,counters);
                    if(instance.Verified && string.IsNullOrEmpty(instance.Path) && now>=instance.PathRetryUtc) {
                        counters.PathQueries++;
                        StringBuilder path=new StringBuilder(1024); uint length=(uint)path.Capacity;
                        bool found=QueryFullProcessImageName(handle,0,path,ref length);
                        if(!found && Marshal.GetLastWin32Error()==122) { path=new StringBuilder(32768); length=(uint)path.Capacity; found=QueryFullProcessImageName(handle,0,path,ref length); }
                        if(found) {
                            instance.Path=path.ToString(); instance.PathKey=ProcessGroupIdentity.PathKey(instance.Path);
                        } else { counters.PathFailures++; instance.PathRetryUtc=now.AddSeconds(30); }
                    }
                    if(ProcessInstanceCache.ShouldSkip(instance,now)) { counters.CachedFailures++; return failure=instance.CachedFailure; }
                    if(instance.CachedFailure!=PwsFailure.None) counters.Retries++;
                }
                if(Volatile.Read(ref _platformUnsupported)!=0) return failure=PwsFailure.Unsupported;
                if(counters!=null) counters.NativeQueries++;
                PROCESS_MEMORY_COUNTERS_EX2 c=new PROCESS_MEMORY_COUNTERS_EX2(); c.cb=(uint)Marshal.SizeOf(typeof(PROCESS_MEMORY_COUNTERS_EX2));
                if(!GetProcessMemoryInfo(handle,ref c,c.cb)) {
                    error=Marshal.GetLastWin32Error(); failure=error==5?PwsFailure.AccessDenied:PwsFailure.NativeFailure;
                    if(counters!=null) { counters.NativeFailure++; if(error==5) counters.NativeDenied++; ProcessInstanceCache.RecordFailure(instance,failure,now); }
                    return failure;
                }
                bytes=c.PrivateWorkingSetSize.ToUInt64(); commit=c.PrivateUsage.ToUInt64(); resident=c.WorkingSetSize.ToUInt64();
                if(bytes>c.WorkingSetSize.ToUInt64()) { bytes=0; if(counters!=null) counters.NativeFailure++; return failure=PwsFailure.InvalidValue; }
                if(counters!=null) { counters.NativeSuccess++; if(instance.CachedFailure!=PwsFailure.None) counters.Recoveries++; instance.CachedFailure=PwsFailure.None; }
                return failure=PwsFailure.None;
            } catch(InvalidOperationException) { return failure=PwsFailure.ProcessUnavailable; } catch { return failure=PwsFailure.NativeFailure; }
            finally {
                if(handle!=IntPtr.Zero) { try { CloseHandle(handle); } catch {} }
                if(counters!=null && counters.MeasureTiming) { double ms=(Stopwatch.GetTimestamp()-started)*1000.0/Stopwatch.Frequency; counters.NativeMs+=ms; if(failure!=PwsFailure.None) counters.FailedNativeMs+=ms; }
            }
        }
        public static ProcessMemoryReading ReadProcessMemory(Process process)
        {
            ProcessInstance ignored; return ReadProcessMemory(process,null,null,DateTime.UtcNow,out ignored);
        }
        public static ProcessMemoryReading ReadProcessMemory(Process process, ProcessInstanceCache cache, ScanCounters counters, DateTime now, out ProcessInstance instance)
        {
            ulong bytes,commit,resident; int error;
            PwsFailure failure=ReadPws(process,cache,counters,now,out instance,out bytes,out error,out commit,out resident);
            if(failure==PwsFailure.None) return new ProcessMemoryReading(MemoryBasis.PrivateWorkingSet,bytes,failure) { PrivateCommit=commit, ResidentSet=resident };
            if(failure==PwsFailure.NativeFailure && SizeFailure(error)) {
                long ticks=DateTime.UtcNow.Ticks,last=Interlocked.Read(ref _lastProbe);
                if(ticks-last>TimeSpan.TicksPerMinute && Interlocked.CompareExchange(ref _lastProbe,ticks,last)==last) {
                    using(Process self=Process.GetCurrentProcess()) { ulong ignored,ignoredCommit,ignoredResident; int probeError; ProcessInstance probe; if(ReadPws(self,null,null,now,out probe,out ignored,out probeError,out ignoredCommit,out ignoredResident)==PwsFailure.NativeFailure && SizeFailure(probeError)) { Volatile.Write(ref _platformUnsupported,1); failure=PwsFailure.Unsupported; } }
                }
            }
            if(process!=null) {
                // GetProcesses already carries the enumeration's process snapshot. Refresh would discard
                // it and may repeat a system-wide query for every fallback. Self reads remain fresh.
                if(cache==null) { try { process.Refresh(); } catch {} }
                ulong? pb=null, ws=null;
                try { long v=process.PrivateMemorySize64; if(v>=0) pb=(ulong)v; } catch {}
                try { long v=process.WorkingSet64; if(v>=0) ws=(ulong)v; } catch {}
                if(pb.HasValue) return new ProcessMemoryReading(MemoryBasis.PrivateBytes,pb.Value,failure) { ResidentSet=ws };
                if(ws.HasValue) return new ProcessMemoryReading(MemoryBasis.WorkingSet,ws.Value,failure);
            }
            return new ProcessMemoryReading(MemoryBasis.Unavailable,0,failure);
        }
        public static MemorySnapshot Read()
        {
            MemorySnapshot result = new MemorySnapshot();
            MEMORYSTATUSEX status = new MEMORYSTATUSEX();
            if (GlobalMemoryStatusEx(status) && status.ullTotalPhys > 0 && status.ullAvailPhys <= status.ullTotalPhys)
            {
                result.TotalPhysical = status.ullTotalPhys;
                result.AvailablePhysical = status.ullAvailPhys; result.PhysicalValid = true;
            }

            PERFORMANCE_INFORMATION pi = new PERFORMANCE_INFORMATION();
            pi.cb = (uint)Marshal.SizeOf(typeof(PERFORMANCE_INFORMATION));
            if (GetPerformanceInfo(out pi, pi.cb))
            {
                ulong pageSize = pi.PageSize.ToUInt64();
                result.KernelValid=MeasurementIntegrity.Multiply(pi.SystemCache.ToUInt64(),pageSize,out result.SystemCache)
                    && MeasurementIntegrity.Multiply(pi.KernelTotal.ToUInt64(),pageSize,out result.KernelTotal)
                    && MeasurementIntegrity.Multiply(pi.KernelPaged.ToUInt64(),pageSize,out result.KernelPaged)
                    && MeasurementIntegrity.Multiply(pi.KernelNonpaged.ToUInt64(),pageSize,out result.KernelNonPaged);
            }
            result.TimestampUtc=DateTime.UtcNow;
            return result;
        }
    }

    internal static class ServiceEnumerator
    {
        private const uint SC_MANAGER_ENUMERATE_SERVICE = 0x0004;
        private const int SC_ENUM_PROCESS_INFO = 0;
        private const uint SERVICE_WIN32 = 0x00000030;
        private const uint SERVICE_STATE_ALL = 0x00000003;
        private const int ERROR_MORE_DATA = 234;

        [StructLayout(LayoutKind.Sequential)]
        private struct SERVICE_STATUS_PROCESS
        {
            public uint dwServiceType;
            public uint dwCurrentState;
            public uint dwControlsAccepted;
            public uint dwWin32ExitCode;
            public uint dwServiceSpecificExitCode;
            public uint dwCheckPoint;
            public uint dwWaitHint;
            public uint dwProcessId;
            public uint dwServiceFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ENUM_SERVICE_STATUS_PROCESS
        {
            public IntPtr lpServiceName;
            public IntPtr lpDisplayName;
            public SERVICE_STATUS_PROCESS ServiceStatusProcess;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenSCManager(string machineName, string databaseName, uint dwDesiredAccess);

        [DllImport("advapi32.dll", EntryPoint = "EnumServicesStatusExW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool EnumServicesStatusEx(
            IntPtr hSCManager,
            int infoLevel,
            uint dwServiceType,
            uint dwServiceState,
            IntPtr lpServices,
            uint cbBufSize,
            out uint pcbBytesNeeded,
            out uint lpServicesReturned,
            ref uint lpResumeHandle,
            string pszGroupName);

        [DllImport("advapi32.dll")]
        private static extern bool CloseServiceHandle(IntPtr hSCObject);

        public static Dictionary<int, List<string>> GetServicesByProcess(ScanCounters counters, out Dictionary<int,List<string>> serviceKeys)
        {
            serviceKeys = new Dictionary<int,List<string>>();
            Dictionary<int, List<string>> result = new Dictionary<int, List<string>>();
            IntPtr scm = OpenSCManager(null, null, SC_MANAGER_ENUMERATE_SERVICE);
            if (scm == IntPtr.Zero) { counters.ServiceError=Marshal.GetLastWin32Error(); if(counters.ServiceError==0) counters.ServiceError=-1; return result; }
            IntPtr buffer = IntPtr.Zero;
            try
            {
                const uint capacity = 256 * 1024;
                buffer = Marshal.AllocHGlobal((int)capacity);
                uint resume = 0;
                int structSize = Marshal.SizeOf(typeof(ENUM_SERVICE_STATUS_PROCESS));
                for(int page=0; page<128; page++)
                {
                    uint previous=resume, bytesNeeded, returned;
                    bool ok=EnumServicesStatusEx(scm,SC_ENUM_PROCESS_INFO,SERVICE_WIN32,SERVICE_STATE_ALL,buffer,capacity,out bytesNeeded,out returned,ref resume,null);
                    int error=ok?0:Marshal.GetLastWin32Error(); counters.ServicePages++;
                    if ((!ok && error!=ERROR_MORE_DATA) || returned>capacity/(uint)structSize) { counters.ServiceError=error!=0?error:-1; break; }
                    for(uint i=0;i<returned;i++) {
                        IntPtr ptr=new IntPtr(buffer.ToInt64()+(long)i*structSize);
                        ENUM_SERVICE_STATUS_PROCESS item=(ENUM_SERVICE_STATUS_PROCESS)Marshal.PtrToStructure(ptr,typeof(ENUM_SERVICE_STATUS_PROCESS));
                        int pid=unchecked((int)item.ServiceStatusProcess.dwProcessId);
                        // STOPPED and pending transitions need not have a valid process id.
                        if(pid<=0 || item.ServiceStatusProcess.dwCurrentState==1 || item.ServiceStatusProcess.dwCurrentState==2 || item.ServiceStatusProcess.dwCurrentState==3) continue;
                        string stableName=Marshal.PtrToStringUni(item.lpServiceName);
                        if(string.IsNullOrWhiteSpace(stableName)) continue;
                        string name=Marshal.PtrToStringUni(item.lpDisplayName);
                        if(string.IsNullOrWhiteSpace(name)) name=stableName;
                        List<string> keys;
                        if(!serviceKeys.TryGetValue(pid,out keys)) { keys=new List<string>(); serviceKeys[pid]=keys; }
                        if(keys.Contains(stableName,StringComparer.OrdinalIgnoreCase)) continue;
                        keys.Add(stableName);
                        List<string> list;
                        if(!result.TryGetValue(pid,out list)) { list=new List<string>(); result[pid]=list; }
                        list.Add(name);
                    }
                    if(ok) return result;
                    if(!ServicePageProgress(previous,resume,returned)) { counters.ServiceError=ERROR_MORE_DATA; break; }
                }
                if(counters.ServiceError==0) counters.ServiceError=ERROR_MORE_DATA;
            }
            catch { counters.ServiceError=-1; }
            finally { if(buffer!=IntPtr.Zero) Marshal.FreeHGlobal(buffer); CloseServiceHandle(scm); }
            result.Clear(); serviceKeys.Clear(); // never publish an incomplete enumeration as complete
            return result;
        }
        internal static bool ServicePageProgress(uint previous, uint resume, uint returned)
        { return returned>0 && resume!=0 && resume!=previous; }

    }
}

