using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Media;
using System.Windows.Forms;

namespace StockNotice
{
    public class MainForm : Form
    {
        private const int StocksTabIndex = 0;
        private const int TradeTabIndex = 1;
        private const int IndustryTabIndex = 2;
        private const int NotificationsTabIndex = 3;

        private readonly AppState _state;
        private readonly JsonStateStore _store;
        private readonly MarketDataService _marketData;
        private readonly MonitorService _monitor;
        private readonly TradeLedger _tradeLedger;
        private readonly TradeStore _tradeStore;
        private readonly IndustryDataService _industryData;
        private readonly IndustrySnapshotStore _industryStore;
        private readonly NotificationStore _notificationStore;
        private readonly NotificationBook _notificationBook;
        private readonly bool _previewMode;
        private readonly bool _demoMode;
        private readonly StartupCheckResult _startupCheck;
        private readonly Icon _appIcon;
        private readonly Icon _trayIcon;

        private DataGridView _stockGrid;
        private DataGridView _tradeBatchGrid;
        private DataGridView _tradeBuyGrid;
        private DataGridView _tradeSellGrid;
        private ComboBox _tradeBuyStockFilter;
        private ComboBox _tradeSellStockFilter;
        private bool _updatingTradeStockFilters;
        private Label _tradePositionCountLabel;
        private Label _tradeBuyCountLabel;
        private Label _tradeSellCountLabel;
        private IndustryPage _industryPage;
        private DataGridView _notificationGrid;
        private ComboBox _notificationTypeFilter;
        private ComboBox _notificationDateFilter;
        private TextBox _notificationSearch;
        private Label _tradeSummaryLabel;
        private Panel _pageHost;
        private readonly List<Panel> _pagePanels = new List<Panel>();
        private readonly List<Button> _navButtons = new List<Button>();
        private int _selectedPageIndex;
        private Panel _emptyPanel;
        private Label _stockCountLabel;
        private Label _triggerCountLabel;
        private Label _updateLabel;
        private Control _updateMetric;
        private Label _providerLabel;
        private HeaderIndexStrip _indexStrip;
        private Label _stockListTitleLabel;
        private StatusPill _sessionLabel;
        private StatusPill _headerHealthPill;
        private Label _sessionHintLabel;
        private Label _statusLabel;
        private Button _monitorButton;
        private ToolTip _toolTip;
        private Label _detailNameLabel;
        private Label _detailCodeLabel;
        private StatusPill _detailStatusPill;
        private Label _detailPriceLabel;
        private Label _detailChangeLabel;
        private Label _detailChangeValueLabel;
        private QuoteSparkline _detailChart;
        private Label _detailBaseLabel;
        private Label _detailUpLabel;
        private TriggerTimeline _timeline;
        private Label _detailDownLabel;
        private Label _detailResetLabel;
        private Label _detailFreshnessLabel;
        private Label _detailCooldownLabel;
        private Label _detailQuietLabel;
        private Label _detailTodayLabel;
        private Button _detailEditButton;
        private NotifyIcon _tray;
        private ContextMenuStrip _trayMenu;
        private Timer _uiTimer;
        private bool _allowExit;
        private bool _trayHintShown;
        private bool _headerCompact;
        private string _pendingNotificationStockId;
        private string _pendingNotificationTradeStockId;
        private bool _pendingSummaryView;
        private string _alertBannerText;
        private DateTime _alertBannerUntil;

        public MainForm(
            AppState state,
            JsonStateStore store,
            MarketDataService marketData,
            MonitorService monitor,
            TradeLedger tradeLedger,
            TradeStore tradeStore,
            IndustryDataService industryData,
            IndustrySnapshotStore industryStore,
            NotificationStore notificationStore,
            NotificationBook notificationBook,
            bool demoMode,
            bool previewMode,
            StartupCheckResult startupCheck)
        {
            _state = state;
            _store = store;
            _marketData = marketData;
            _monitor = monitor;
            _tradeLedger = tradeLedger;
            _tradeStore = tradeStore;
            _industryData = industryData;
            _industryStore = industryStore;
            _notificationStore = notificationStore;
            _notificationBook = notificationBook;
            _demoMode = demoMode;
            _previewMode = previewMode;
            _startupCheck = startupCheck;
            _appIcon = AppResources.CreateAppIcon();
            _trayIcon = AppResources.CreateTrayIcon();
            _toolTip = new ToolTip();
            _toolTip.AutoPopDelay = 5000;
            _toolTip.InitialDelay = 350;
            _toolTip.ReshowDelay = 100;

            Text = "股票涨跌提醒";
            Icon = _appIcon;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = AppResources.SS(1180, 760);
            Size = AppResources.SS(1360, 840);
            BackColor = AppResources.Background;
            Font = AppResources.Font(9F, FontStyle.Regular);

            BuildInterface();
            BuildTray();

            Load += MainForm_Load;
            Shown += MainForm_Shown;
            FormClosing += MainForm_FormClosing;
            Resize += MainForm_Resize;

            _monitor.TriggerRaised += Monitor_TriggerRaised;
            _monitor.SnapshotUpdated += Monitor_SnapshotUpdated;
            _monitor.DailySummaryRaised += Monitor_DailySummaryRaised;
            _monitor.IndexQuotesUpdated += Monitor_IndexQuotesUpdated;
            _monitor.TradeReminderRaised += Monitor_TradeReminderRaised;
            _monitor.BuyTargetReminderRaised += Monitor_BuyTargetReminderRaised;

            _uiTimer = new Timer();
            _uiTimer.Interval = 1000;
            _uiTimer.Tick += UiTimer_Tick;
            _uiTimer.Start();
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            _monitor.RebuildStockIndex();
            if (!_demoMode) _monitor.Start();
            if (_industryPage != null) _industryPage.Start();
            if (_startupCheck != null && !_startupCheck.IsHealthy)
            {
                ShowAlertBanner(_startupCheck.Summary, 12);
            }
            UpdateHeaderDensity();
            RefreshAll();
            ReRegisterTrayIcon();
            if (_previewMode) SelectPage(StocksTabIndex);
        }

        private void MainForm_Shown(object sender, EventArgs e)
        {
            ReRegisterTrayIcon();
        }

        private void BuildInterface()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(70F)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(32F)));
            Controls.Add(root);

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildMainBody(), 0, 1);
            root.Controls.Add(BuildStatusBar(), 0, 2);
        }

        private Control BuildMainBody()
        {
            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill;
            body.ColumnCount = 2;
            body.RowCount = 1;
            body.BackColor = AppResources.Background;
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, AppResources.SF(196F)));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            body.Controls.Add(BuildSidebar(), 0, 0);
            body.Controls.Add(BuildContent(), 1, 0);
            return body;
        }

        private Control BuildSidebar()
        {
            Panel sidebar = new Panel();
            sidebar.Dock = DockStyle.Fill;
            sidebar.BackColor = AppResources.Header;
            sidebar.Padding = AppResources.SPad(12, 16, 12, 14);

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 4;
            layout.BackColor = AppResources.Header;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(34F)));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(248F)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(92F)));
            sidebar.Controls.Add(layout);

            Label caption = new Label();
            caption.Text = "功能导航";
            caption.ForeColor = AppResources.HeaderMuted;
            caption.Font = AppResources.Font(8.5F, FontStyle.Bold);
            caption.TextAlign = ContentAlignment.MiddleLeft;
            caption.Dock = DockStyle.Fill;
            layout.Controls.Add(caption, 0, 0);

            FlowLayoutPanel nav = new FlowLayoutPanel();
            nav.Dock = DockStyle.Fill;
            nav.FlowDirection = FlowDirection.TopDown;
            nav.WrapContents = false;
            nav.BackColor = AppResources.Header;
            string[] navText = new string[]
            {
                "行情总览",
                "交易台账",
                "行业板块",
                "通知中心"
            };
            for (int i = 0; i < navText.Length; i++)
            {
                int pageIndex = i;
                Button button = new Button();
                button.Text = navText[i];
                button.Tag = i;
                button.Width = AppResources.S(170);
                button.Height = AppResources.S(46);
                button.Margin = AppResources.SPad(0, 0, 0, 7);
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 0;
                button.TextAlign = ContentAlignment.MiddleLeft;
                button.Padding = AppResources.SPad(14, 0, 0, 0);
                button.Font = AppResources.Font(9.5F, FontStyle.Bold);
                button.Cursor = Cursors.Hand;
                button.UseVisualStyleBackColor = false;
                button.Click += delegate { SelectPage(pageIndex); };
                nav.Controls.Add(button);
                _navButtons.Add(button);
            }
            layout.Controls.Add(nav, 0, 1);

            Label spacer = new Label();
            spacer.Dock = DockStyle.Fill;
            spacer.BackColor = AppResources.Header;
            layout.Controls.Add(spacer, 0, 2);

            RoundedPanel footer = new RoundedPanel();
            footer.Dock = DockStyle.Fill;
            footer.CornerRadius = AppResources.S(7);
            footer.DrawBorder = true;
            footer.BorderColor = AppResources.HeaderLine;
            footer.BackColor = Color.FromArgb(30, 41, 59);
            Label footerText = new Label();
            footerText.Dock = DockStyle.Fill;
            footerText.Text = "后台运行\n关闭后隐藏到托盘\n再次打开恢复当前页面";
            footerText.ForeColor = AppResources.HeaderMuted;
            footerText.Padding = AppResources.SPad(12, 9, 8, 8);
            footerText.Font = AppResources.Font(8F, FontStyle.Regular);
            footer.Controls.Add(footerText);
            layout.Controls.Add(footer, 0, 3);
            return sidebar;
        }

        private void SelectPage(int pageIndex)
        {
            if (pageIndex < 0 || pageIndex >= _pagePanels.Count) return;
            _selectedPageIndex = pageIndex;
            for (int i = 0; i < _pagePanels.Count; i++)
            {
                _pagePanels[i].Visible = i == pageIndex;
            }
            for (int i = 0; i < _navButtons.Count; i++)
            {
                Button button = _navButtons[i];
                bool selected = i == pageIndex;
                button.BackColor = selected ? AppResources.Accent : AppResources.Header;
                button.ForeColor = selected ? AppResources.OnAccent : AppResources.HeaderMuted;
                button.FlatAppearance.MouseOverBackColor = selected
                    ? AppResources.Accent
                    : AppResources.HeaderLine;
            }
            if (pageIndex == IndustryTabIndex && _industryPage != null)
            {
                _industryPage.ActivatePage();
            }
        }

        private Control BuildHeader()
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Fill;
            header.BackColor = AppResources.Header;
            header.Padding = AppResources.SPad(22, 0, 22, 0);

            TableLayoutPanel bar = new TableLayoutPanel();
            bar.Dock = DockStyle.Fill;
            bar.BackColor = AppResources.Header;
            bar.ColumnCount = 5;
            bar.RowCount = 1;
            bar.Margin = Padding.Empty;
            bar.Padding = Padding.Empty;
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, AppResources.SF(390F)));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            header.Controls.Add(bar);

            Panel brand = new Panel();
            brand.BackColor = AppResources.Header;
            brand.Anchor = AnchorStyles.Left;
            brand.Margin = Padding.Empty;
            brand.Size = AppResources.SS(200, 70);

            RoundedPanel logo = new RoundedPanel();
            logo.DrawBorder = false;
            logo.CornerRadius = AppResources.S(17);
            logo.BackColor = AppResources.HeaderText;
            logo.Location = AppResources.SP(0, 18);
            logo.Size = AppResources.SS(34, 34);
            Label logoText = new Label();
            logoText.Text = "A";
            logoText.Dock = DockStyle.Fill;
            logoText.TextAlign = ContentAlignment.MiddleCenter;
            logoText.ForeColor = AppResources.Header;
            logoText.Font = AppResources.Font(12F, FontStyle.Bold);
            logo.Controls.Add(logoText);
            brand.Controls.Add(logo);

            Label title = new Label();
            title.Text = "A股涨跌提醒";
            title.ForeColor = AppResources.HeaderText;
            title.Font = AppResources.Font(17F, FontStyle.Bold);
            title.AutoSize = false;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.Location = AppResources.SP(45, 18);
            title.Size = AppResources.SS(160, 34);
            brand.Controls.Add(title);
            bar.Controls.Add(brand, 0, 0);

            FlowLayoutPanel metrics = new FlowLayoutPanel();
            metrics.AutoSize = true;
            metrics.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            metrics.WrapContents = false;
            metrics.FlowDirection = FlowDirection.LeftToRight;
            metrics.BackColor = AppResources.Header;
            metrics.Anchor = AnchorStyles.Left;
            metrics.Margin = Padding.Empty;
            metrics.Controls.Add(CreateHeaderMetric("监控股票", out _stockCountLabel, true));
            metrics.Controls.Add(CreateHeaderMetric("今日触发", out _triggerCountLabel, true));
            _updateMetric = CreateHeaderMetric("行情时间", out _updateLabel, false);
            metrics.Controls.Add(_updateMetric);
            bar.Controls.Add(metrics, 1, 0);

            _indexStrip = new HeaderIndexStrip();
            _indexStrip.Anchor = AnchorStyles.Left;
            _indexStrip.Margin = Padding.Empty;
            _indexStrip.Size = AppResources.SS(390, 44);
            bar.Controls.Add(_indexStrip, 2, 0);

            FlowLayoutPanel right = new FlowLayoutPanel();
            right.AutoSize = true;
            right.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            right.WrapContents = false;
            right.FlowDirection = FlowDirection.RightToLeft;
            right.BackColor = AppResources.Header;
            right.Anchor = AnchorStyles.Right;
            right.Margin = Padding.Empty;

            Button settings = CreateHeaderButton(string.Empty, 34, 34, AppGlyph.Settings);
            settings.Name = "settingsButton";
            settings.AccessibleName = "设置";
            settings.Margin = Padding.Empty;
            _toolTip.SetToolTip(settings, "打开运行设置");
            settings.Click += SettingsButton_Click;
            right.Controls.Add(settings);

            _monitorButton = CreateHeaderButton("暂停监控", 112, 34, AppGlyph.Pause);
            _monitorButton.Margin = AppResources.SPad(0, 0, 8, 0);
            _monitorButton.Click += MonitorButton_Click;
            right.Controls.Add(_monitorButton);

            _headerHealthPill = new StatusPill();
            _headerHealthPill.Text = "等待行情";
            _headerHealthPill.PillColor = Color.FromArgb(31, 41, 55);
            _headerHealthPill.ForeColor = AppResources.HeaderMuted;
            _headerHealthPill.DrawPillBorder = true;
            _headerHealthPill.PillBorderColor = Color.FromArgb(55, 65, 81);
            _headerHealthPill.Margin = AppResources.SPad(0, 5, 8, 0);
            right.Controls.Add(_headerHealthPill);

            _sessionLabel = new StatusPill();
            _sessionLabel.Text = "交易中 · --:--:--";
            _sessionLabel.PillColor = Color.FromArgb(30, 77, 61);
            _sessionLabel.ForeColor = Color.FromArgb(126, 240, 184);
            _sessionLabel.Margin = AppResources.SPad(0, 5, 16, 0);
            right.Controls.Add(_sessionLabel);

            bar.Controls.Add(right, 4, 0);
            return header;
        }

        private Control CreateHeaderMetric(string caption, out Label valueLabel, bool divider)
        {
            TableLayoutPanel block = new TableLayoutPanel();
            block.ColumnCount = 1;
            block.RowCount = 2;
            block.AutoSize = true;
            block.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            block.BackColor = AppResources.Header;
            block.Margin = AppResources.SPad(0, 0, divider ? 22 : 0, 0);
            block.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            block.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            valueLabel = new Label();
            valueLabel.Text = "--";
            valueLabel.AutoSize = true;
            valueLabel.ForeColor = AppResources.HeaderText;
            valueLabel.Font = AppResources.Font(14F, FontStyle.Bold);
            valueLabel.Margin = Padding.Empty;
            block.Controls.Add(valueLabel, 0, 0);

            Label captionLabel = new Label();
            captionLabel.Text = caption;
            captionLabel.ForeColor = AppResources.HeaderMuted;
            captionLabel.Font = AppResources.Font(8.5F, FontStyle.Regular);
            captionLabel.AutoSize = true;
            captionLabel.Margin = AppResources.SPad(0, 1, 0, 0);
            block.Controls.Add(captionLabel, 0, 1);
            return block;
        }

        private Control BuildToolbar()
        {
            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Fill;
            toolbar.BackColor = AppResources.Surface;
            toolbar.Padding = AppResources.SPad(22, 8, 22, 8);

            FlowLayoutPanel left = new FlowLayoutPanel();
            left.Dock = DockStyle.Left;
            left.AutoSize = true;
            left.WrapContents = false;
            left.FlowDirection = FlowDirection.LeftToRight;

            Button add = CreateButton("添加股票", 106, 34, true, AppGlyph.Add);
            add.Click += AddButton_Click;
            left.Controls.Add(add);

            Button refresh = CreateButton("立即刷新", 106, 34, false, AppGlyph.Refresh);
            refresh.Click += RefreshButton_Click;
            left.Controls.Add(refresh);

            Button edit = CreateButton(string.Empty, 34, 34, false, AppGlyph.Edit);
            edit.AccessibleName = "编辑";
            _toolTip.SetToolTip(edit, "编辑当前股票");
            edit.Click += EditButton_Click;
            left.Controls.Add(edit);

            Button delete = CreateButton(string.Empty, 34, 34, false, AppGlyph.Delete);
            delete.AccessibleName = "删除";
            _toolTip.SetToolTip(delete, "删除当前股票");
            delete.Click += DeleteButton_Click;
            left.Controls.Add(delete);

            toolbar.Controls.Add(left);

            Label hint = new Label();
            hint.Dock = DockStyle.Right;
            hint.Width = AppResources.S(210);
            hint.TextAlign = ContentAlignment.MiddleRight;
            hint.ForeColor = AppResources.Muted;
            hint.Text = "双击编辑 · 右键更多操作";
            hint.Font = AppResources.Font(8F, FontStyle.Regular);
            toolbar.Controls.Add(hint);

            return toolbar;
        }

        private Control BuildContent()
        {
            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.Padding = AppResources.SPad(22, 18, 24, 14);
            content.BackColor = AppResources.Background;

            _pageHost = new Panel();
            _pageHost.Dock = DockStyle.Fill;
            _pageHost.BackColor = AppResources.Background;
            content.Controls.Add(_pageHost);

            Panel stocksPage = CreatePagePanel();
            stocksPage.Controls.Add(BuildStockWorkspace());
            AddPage(stocksPage);

            Panel tradePage = CreatePagePanel();
            tradePage.Controls.Add(BuildTradeWorkspace());
            AddPage(tradePage);

            Panel industryPage = CreatePagePanel();
            _industryPage = new IndustryPage(_industryData, _industryStore);
            industryPage.Controls.Add(_industryPage);
            AddPage(industryPage);

            Panel notificationsPage = CreatePagePanel();
            notificationsPage.Controls.Add(BuildNotificationWorkspace());
            AddPage(notificationsPage);

            SelectPage(StocksTabIndex);
            return content;
        }

        private Panel CreatePagePanel()
        {
            Panel page = new Panel();
            page.Dock = DockStyle.Fill;
            page.BackColor = AppResources.Background;
            page.Visible = false;
            return page;
        }

        private void AddPage(Panel page)
        {
            _pagePanels.Add(page);
            _pageHost.Controls.Add(page);
        }

        private Control BuildTradeWorkspace()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = AppResources.Background;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(30F)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 34F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 66F));

            _tradeSummaryLabel = new Label();
            _tradeSummaryLabel.Dock = DockStyle.Fill;
            _tradeSummaryLabel.TextAlign = ContentAlignment.MiddleLeft;
            _tradeSummaryLabel.Padding = AppResources.SPad(12, 0, 0, 0);
            _tradeSummaryLabel.BackColor = AppResources.Background;
            _tradeSummaryLabel.ForeColor = AppResources.Muted;
            _tradeSummaryLabel.Font = AppResources.Font(8.5F, FontStyle.Regular);
            root.Controls.Add(_tradeSummaryLabel, 0, 0);

            RoundedPanel positionCard = new RoundedPanel();
            positionCard.Dock = DockStyle.Fill;
            positionCard.BackColor = AppResources.Surface;
            positionCard.Margin = AppResources.SPad(0, 0, 0, 7);
            positionCard.Padding = new Padding(1);
            positionCard.Controls.Add(BuildTradePositionGrid());
            root.Controls.Add(positionCard, 0, 1);

            TableLayoutPanel pairedTrades = new TableLayoutPanel();
            pairedTrades.Dock = DockStyle.Fill;
            pairedTrades.BackColor = AppResources.Background;
            pairedTrades.ColumnCount = 2;
            pairedTrades.RowCount = 1;
            pairedTrades.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            pairedTrades.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            pairedTrades.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            RoundedPanel buyCard = new RoundedPanel();
            buyCard.Dock = DockStyle.Fill;
            buyCard.BackColor = AppResources.Surface;
            buyCard.Margin = AppResources.SPad(0, 0, 7, 0);
            buyCard.Padding = new Padding(1);
            buyCard.Controls.Add(BuildTradeBuyGrid());
            pairedTrades.Controls.Add(buyCard, 0, 0);

            RoundedPanel sellCard = new RoundedPanel();
            sellCard.Dock = DockStyle.Fill;
            sellCard.BackColor = AppResources.Surface;
            sellCard.Padding = new Padding(1);
            sellCard.Controls.Add(BuildTradeSellGrid());
            pairedTrades.Controls.Add(sellCard, 1, 0);
            root.Controls.Add(pairedTrades, 0, 2);
            return root;
        }

        private Control BuildNotificationWorkspace()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = AppResources.Background;
            root.ColumnCount = 1;
            root.RowCount = 2;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(50F)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Panel filters = new Panel();
            filters.Dock = DockStyle.Fill;
            filters.BackColor = AppResources.Surface;
            filters.Padding = AppResources.SPad(12, 8, 12, 8);

            FlowLayoutPanel left = new FlowLayoutPanel();
            left.Dock = DockStyle.Left;
            left.AutoSize = true;
            left.WrapContents = false;

            _notificationTypeFilter = CreateFilterCombo(
                new string[] { "全部类型", "股票阈值", "卖出目标", "买入目标", "收盘汇总" },
                128);
            _notificationTypeFilter.SelectedIndexChanged += NotificationFilter_Changed;
            left.Controls.Add(WithFilterLabel("类型", _notificationTypeFilter));

            _notificationDateFilter = CreateFilterCombo(
                new string[] { "全部日期", "今天", "近 7 天", "近 30 天" },
                112);
            _notificationDateFilter.SelectedIndexChanged += NotificationFilter_Changed;
            left.Controls.Add(WithFilterLabel("日期", _notificationDateFilter));

            _notificationSearch = new TextBox();
            _notificationSearch.Width = AppResources.S(180);
            _notificationSearch.Font = AppResources.Font(9F, FontStyle.Regular);
            _notificationSearch.TextChanged += NotificationFilter_Changed;
            left.Controls.Add(WithFilterLabel("股票", _notificationSearch));
            filters.Controls.Add(left);

            Label hint = new Label();
            hint.Dock = DockStyle.Right;
            hint.Width = AppResources.S(250);
            hint.TextAlign = ContentAlignment.MiddleRight;
            hint.ForeColor = AppResources.Muted;
            hint.Font = AppResources.Font(8F, FontStyle.Regular);
            hint.Text = "仅记录实际发出的通知";
            filters.Controls.Add(hint);
            root.Controls.Add(filters, 0, 0);

            RoundedPanel card = new RoundedPanel();
            card.Dock = DockStyle.Fill;
            card.BackColor = AppResources.Surface;
            card.Padding = new Padding(1);
            _notificationGrid = CreateGrid();
            _notificationGrid.RowTemplate.Height = AppResources.S(46);
            AddGridColumn(_notificationGrid, "time", "通知时间", 15f, false);
            AddGridColumn(_notificationGrid, "type", "类型", 10f, false);
            AddGridColumn(_notificationGrid, "stock", "股票", 16f, false);
            AddGridColumn(_notificationGrid, "price", "触发价", 9f, true);
            AddGridColumn(_notificationGrid, "target", "目标价", 9f, true);
            AddGridColumn(_notificationGrid, "quantity", "建议数量", 9f, true);
            AddGridColumn(_notificationGrid, "content", "通知内容", 40f, false);
            _notificationGrid.CellFormatting += NotificationGrid_CellFormatting;
            _notificationGrid.CellMouseDown += NotificationGrid_CellMouseDown;
            card.Controls.Add(_notificationGrid);
            root.Controls.Add(card, 0, 1);
            return root;
        }

        private static ComboBox CreateFilterCombo(string[] items, int width)
        {
            ComboBox combo = new ComboBox();
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.Font = AppResources.Font(9F, FontStyle.Regular);
            combo.Width = AppResources.S(width);
            combo.Items.AddRange(items);
            combo.SelectedIndex = 0;
            return combo;
        }

        private static Control WithFilterLabel(string caption, Control input)
        {
            FlowLayoutPanel row = new FlowLayoutPanel();
            row.AutoSize = true;
            row.WrapContents = false;
            row.Margin = AppResources.SPad(0, 0, 12, 0);
            Label label = new Label();
            label.Text = caption;
            label.AutoSize = true;
            label.ForeColor = AppResources.Muted;
            label.Margin = AppResources.SPad(0, 7, 6, 0);
            row.Controls.Add(label);
            row.Controls.Add(input);
            return row;
        }

        private Control BuildTradePositionGrid()
        {
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 2;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(40F)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Button opening = CreateButton("+ 新增期初", 116, 28, true);
            opening.Click += AddOpeningButton_Click;
            layout.Controls.Add(
                BuildTradeSectionHead(
                    "持仓情况",
                    out _tradePositionCountLabel,
                    opening),
                0,
                0);

            _tradeBatchGrid = CreateGrid();
            _tradeBatchGrid.RowTemplate.Height = AppResources.S(36);
            AddGridColumn(_tradeBatchGrid, "name", "股票", 17f, false);
            AddGridColumn(_tradeBatchGrid, "buyTime", "建仓时间", 15f, false);
            AddGridColumn(_tradeBatchGrid, "buyPrice", "持仓成本", 10f, true);
            AddGridColumn(_tradeBatchGrid, "quantity", "持仓 / 初始数量", 14f, true);
            AddGridColumn(_tradeBatchGrid, "target", "目标价 / 涨幅", 14f, true);
            AddGridColumn(_tradeBatchGrid, "price", "现价", 9f, true);
            AddGridColumn(_tradeBatchGrid, "profit", "浮动盈亏", 11f, true);
            AddGridColumn(_tradeBatchGrid, "status", "状态", 10f, false);
            _tradeBatchGrid.CellDoubleClick += TradeBatchGrid_CellDoubleClick;
            _tradeBatchGrid.CellMouseDown += TradeBatchGrid_CellMouseDown;
            _tradeBatchGrid.CellFormatting += TradeBatchGrid_CellFormatting;
            layout.Controls.Add(_tradeBatchGrid, 0, 1);
            return layout;
        }

        private Control BuildTradeBuyGrid()
        {
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 2;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(40F)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Button buy = CreateButton("+ 新增买入", 116, 28, true);
            buy.Click += AddBuyButton_Click;
            _tradeBuyStockFilter = CreateTradeStockFilter();
            layout.Controls.Add(
                BuildTradeSectionHead(
                    "买入情况",
                    out _tradeBuyCountLabel,
                    buy,
                    _tradeBuyStockFilter),
                0,
                0);

            _tradeBuyGrid = CreateGrid();
            _tradeBuyGrid.RowTemplate.Height = AppResources.S(36);
            AddGridColumn(_tradeBuyGrid, "time", "时间", 18f, false);
            AddGridColumn(_tradeBuyGrid, "name", "股票", 23f, false);
            AddGridColumn(_tradeBuyGrid, "price", "价格", 12f, true);
            AddGridColumn(_tradeBuyGrid, "quantity", "数量", 10f, true);
            AddGridColumn(_tradeBuyGrid, "amount", "成交额", 16f, true);
            AddGridColumn(_tradeBuyGrid, "fee", "费用", 10f, true);
            AddGridColumn(_tradeBuyGrid, "result", "剩余持仓", 22f, false);
            _tradeBuyGrid.CellDoubleClick += TradeBuyGrid_CellDoubleClick;
            _tradeBuyGrid.CellMouseDown += TradeBuyGrid_CellMouseDown;
            _tradeBuyGrid.CellFormatting += TradeBuyGrid_CellFormatting;
            layout.Controls.Add(_tradeBuyGrid, 0, 1);
            return layout;
        }

        private Control BuildTradeSellGrid()
        {
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 2;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(40F)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Button sell = CreateButton("+ 新增卖出", 116, 28, true);
            sell.Click += AddSellButton_Click;
            _tradeSellStockFilter = CreateTradeStockFilter();
            layout.Controls.Add(
                BuildTradeSectionHead(
                    "卖出情况",
                    out _tradeSellCountLabel,
                    sell,
                    _tradeSellStockFilter),
                0,
                0);

            _tradeSellGrid = CreateGrid();
            _tradeSellGrid.RowTemplate.Height = AppResources.S(36);
            AddGridColumn(_tradeSellGrid, "time", "时间", 18f, false);
            AddGridColumn(_tradeSellGrid, "name", "股票", 23f, false);
            AddGridColumn(_tradeSellGrid, "price", "价格", 12f, true);
            AddGridColumn(_tradeSellGrid, "quantity", "数量", 10f, true);
            AddGridColumn(_tradeSellGrid, "amount", "成交额", 16f, true);
            AddGridColumn(_tradeSellGrid, "fee", "费用", 10f, true);
            AddGridColumn(_tradeSellGrid, "result", "利润 / 回补", 22f, false);
            _tradeSellGrid.CellDoubleClick += TradeSellGrid_CellDoubleClick;
            _tradeSellGrid.CellMouseDown += TradeSellGrid_CellMouseDown;
            _tradeSellGrid.CellFormatting += TradeSellGrid_CellFormatting;
            layout.Controls.Add(_tradeSellGrid, 0, 1);
            return layout;
        }

        private Control BuildTradeSectionHead(
            string titleText,
            out Label countLabel,
            params Control[] actionControls)
        {
            TableLayoutPanel head = new TableLayoutPanel();
            head.Dock = DockStyle.Fill;
            head.ColumnCount = 1;
            head.RowCount = 1;
            head.BackColor = AppResources.Surface;
            head.Padding = AppResources.SPad(0, 0, 0, 0);
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            head.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen line = new Pen(AppResources.Border))
                {
                    e.Graphics.DrawLine(line, 0, head.Height - 1, head.Width, head.Height - 1);
                }
            };

            FlowLayoutPanel left = new FlowLayoutPanel();
            left.Dock = DockStyle.Fill;
            left.FlowDirection = FlowDirection.LeftToRight;
            left.WrapContents = false;
            left.BackColor = AppResources.Surface;
            left.Padding = AppResources.SPad(12, 0, 0, 0);

            Label title = new Label();
            title.Text = titleText;
            title.AutoSize = true;
            title.Margin = AppResources.SPad(0, 9, 12, 0);
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.ForeColor = AppResources.Text;
            title.Font = AppResources.Font(9.5F, FontStyle.Bold);
            left.Controls.Add(title);

            countLabel = new Label();
            countLabel.Text = "0 笔";
            countLabel.AutoSize = true;
            countLabel.Margin = AppResources.SPad(0, 9, 10, 0);
            countLabel.TextAlign = ContentAlignment.MiddleLeft;
            countLabel.ForeColor = AppResources.Muted;
            countLabel.Font = AppResources.Font(8.5F, FontStyle.Bold);
            left.Controls.Add(countLabel);

            for (int i = 0; i < actionControls.Length; i++)
            {
                Control control = actionControls[i];
                control.Margin = AppResources.SPad(0, 5, 8, 0);
                left.Controls.Add(control);
            }
            head.Controls.Add(left, 0, 0);
            return head;
        }

        private ComboBox CreateTradeStockFilter()
        {
            ComboBox filter = new ComboBox();
            filter.DropDownStyle = ComboBoxStyle.DropDownList;
            filter.Width = AppResources.S(150);
            filter.Font = AppResources.Font(8.5F, FontStyle.Regular);
            filter.SelectedIndexChanged += delegate { TradeStockFilter_Changed(); };
            filter.Items.Add(new TradeStockFilterOption(string.Empty, "全部股票"));
            filter.SelectedIndex = 0;
            return filter;
        }

        private void TradeStockFilter_Changed()
        {
            if (_updatingTradeStockFilters) return;
            RefreshTradeGrids();
        }

        private void RefreshTradeStockFilters()
        {
            if (_tradeBuyStockFilter == null || _tradeSellStockFilter == null) return;

            string buyStockId = SelectedTradeStockId(_tradeBuyStockFilter);
            string sellStockId = SelectedTradeStockId(_tradeSellStockFilter);
            Dictionary<string, string> stocks = new Dictionary<string, string>();
            for (int i = 0; i < _tradeLedger.Book.Batches.Count; i++)
            {
                TradeBatch batch = _tradeLedger.Book.Batches[i];
                if (batch == null || string.IsNullOrEmpty(batch.StockId)) continue;
                stocks[batch.StockId] = BuildTradeStockFilterText(batch.Name, batch.Code);
            }
            for (int i = 0; i < _tradeLedger.Book.Transactions.Count; i++)
            {
                TradeTransaction item = _tradeLedger.Book.Transactions[i];
                if (item == null || string.IsNullOrEmpty(item.StockId)) continue;
                stocks[item.StockId] = BuildTradeStockFilterText(item.Name, item.Code);
            }

            List<TradeStockFilterOption> options = new List<TradeStockFilterOption>();
            foreach (KeyValuePair<string, string> item in stocks)
            {
                options.Add(new TradeStockFilterOption(item.Key, item.Value));
            }
            options.Sort(delegate(TradeStockFilterOption a, TradeStockFilterOption b)
            {
                return string.Compare(a.Display, b.Display, StringComparison.CurrentCulture);
            });
            options.Insert(0, new TradeStockFilterOption(string.Empty, "全部股票"));

            _updatingTradeStockFilters = true;
            try
            {
                PopulateTradeStockFilter(_tradeBuyStockFilter, options, buyStockId);
                PopulateTradeStockFilter(_tradeSellStockFilter, options, sellStockId);
            }
            finally
            {
                _updatingTradeStockFilters = false;
            }
        }

        private static void PopulateTradeStockFilter(
            ComboBox filter,
            List<TradeStockFilterOption> options,
            string selectedStockId)
        {
            filter.BeginUpdate();
            try
            {
                filter.Items.Clear();
                int selectedIndex = 0;
                for (int i = 0; i < options.Count; i++)
                {
                    filter.Items.Add(options[i]);
                    if (!string.IsNullOrEmpty(selectedStockId)
                        && string.Equals(
                            options[i].StockId,
                            selectedStockId,
                            StringComparison.Ordinal))
                    {
                        selectedIndex = i;
                    }
                }
                filter.SelectedIndex = selectedIndex;
            }
            finally
            {
                filter.EndUpdate();
            }
        }

        private static string SelectedTradeStockId(ComboBox filter)
        {
            TradeStockFilterOption option = filter == null
                ? null
                : filter.SelectedItem as TradeStockFilterOption;
            return option == null ? string.Empty : option.StockId;
        }

        private static bool MatchesTradeStockFilter(string selectedStockId, string stockId)
        {
            return string.IsNullOrEmpty(selectedStockId)
                || string.Equals(selectedStockId, stockId, StringComparison.Ordinal);
        }

        private static string BuildTradeStockFilterText(string name, string code)
        {
            if (string.IsNullOrEmpty(code)) return name;
            if (string.IsNullOrEmpty(name)) return code;
            return name + " " + code;
        }

        private Control BuildStockWorkspace()
        {
            TableLayoutPanel workspace = new TableLayoutPanel();
            workspace.Dock = DockStyle.Fill;
            workspace.ColumnCount = 1;
            workspace.RowCount = 2;
            workspace.BackColor = AppResources.Background;
            workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(54F)));
            workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            workspace.Controls.Add(BuildToolbar(), 0, 0);

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.BackColor = AppResources.Background;

            RoundedPanel tableCard = new RoundedPanel();
            tableCard.Dock = DockStyle.Fill;
            tableCard.BackColor = AppResources.Surface;
            tableCard.Padding = new Padding(1);

            TableLayoutPanel tableLayout = new TableLayoutPanel();
            tableLayout.Dock = DockStyle.Fill;
            tableLayout.ColumnCount = 1;
            tableLayout.RowCount = 2;
            tableLayout.BackColor = AppResources.Surface;
            tableLayout.Margin = Padding.Empty;
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(34F)));
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tableLayout.Controls.Add(BuildStockCardHead(), 0, 0);
            tableCard.Controls.Add(tableLayout);

            Panel tableHost = new Panel();
            tableHost.Dock = DockStyle.Fill;
            tableHost.BackColor = AppResources.Surface;
            tableHost.Controls.Add(BuildStockGrid());
            tableHost.Controls.Add(BuildEmptyPanel());
            tableLayout.Controls.Add(tableHost, 0, 1);

            TableLayoutPanel stack = new TableLayoutPanel();
            stack.Dock = DockStyle.Fill;
            stack.ColumnCount = 1;
            stack.RowCount = 2;
            stack.BackColor = AppResources.Background;
            stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(168F)));
            tableCard.Margin = Padding.Empty;
            stack.Controls.Add(tableCard, 0, 0);
            stack.Controls.Add(BuildTimelineCard(), 0, 1);
            stack.Dock = DockStyle.Fill;
            Control detail = BuildDetailPanel();
            detail.Dock = DockStyle.None;
            Panel gap = new Panel();
            gap.Dock = DockStyle.None;
            gap.BackColor = AppResources.Background;
            Panel mainHost = new Panel();
            mainHost.Dock = DockStyle.None;
            mainHost.Controls.Add(stack);
            body.Controls.Add(mainHost);
            body.Controls.Add(gap);
            body.Controls.Add(detail);
            body.Resize += delegate
            {
                int detailWidth = AppResources.S(312);
                int gapWidth = AppResources.S(12);
                int mainWidth = Math.Max(0, body.ClientSize.Width - detailWidth - gapWidth);
                mainHost.Bounds = new Rectangle(0, 0, mainWidth, body.ClientSize.Height);
                gap.Bounds = new Rectangle(mainWidth, 0, gapWidth, body.ClientSize.Height);
                detail.Bounds = new Rectangle(
                    mainWidth + gapWidth,
                    0,
                    detailWidth,
                    body.ClientSize.Height);
            };
            workspace.Controls.Add(body, 0, 1);
            return workspace;
        }

        private Control BuildTimelineCard()
        {
            RoundedPanel card = new RoundedPanel();
            card.Dock = DockStyle.Fill;
            card.BackColor = AppResources.Surface;
            card.BorderColor = AppResources.Border;
            card.Margin = AppResources.SPad(0, 8, 0, 0);
            card.Padding = new Padding(1);

            _timeline = new TriggerTimeline();
            _timeline.Dock = DockStyle.Fill;
            _timeline.RowActivated += delegate(object sender, TriggerRowEventArgs e)
            {
                SelectStock(e.StockId);
            };
            _timeline.ViewAllClicked += delegate
            {
                SelectPage(NotificationsTabIndex);
            };
            card.Controls.Add(_timeline);
            return card;
        }

        private Control BuildStockCardHead()
        {
            Panel head = new Panel();
            head.Dock = DockStyle.Fill;
            head.BackColor = AppResources.Surface;
            head.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen line = new Pen(AppResources.Border))
                {
                    e.Graphics.DrawLine(line, 0, head.Height - 1, head.Width, head.Height - 1);
                }
            };

            TableLayoutPanel row = new TableLayoutPanel();
            row.Dock = DockStyle.Fill;
            row.ColumnCount = 3;
            row.RowCount = 1;
            row.BackColor = AppResources.Surface;
            row.Margin = Padding.Empty;
            row.Padding = AppResources.SPad(14, 0, 12, 0);
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            head.Controls.Add(row);

            _stockListTitleLabel = new Label();
            _stockListTitleLabel.Text = "自选 0 只";
            _stockListTitleLabel.AutoSize = true;
            _stockListTitleLabel.Anchor = AnchorStyles.Left;
            _stockListTitleLabel.ForeColor = AppResources.Text;
            _stockListTitleLabel.Font = AppResources.Font(9F, FontStyle.Bold);
            _stockListTitleLabel.Margin = Padding.Empty;
            row.Controls.Add(_stockListTitleLabel, 0, 0);

            Label hint = new Label();
            hint.Text = "表头固定 · 列表内滚动";
            hint.AutoSize = true;
            hint.Anchor = AnchorStyles.Left;
            hint.ForeColor = AppResources.Muted;
            hint.Font = AppResources.Font(8F, FontStyle.Regular);
            hint.Margin = AppResources.SPad(10, 0, 0, 0);
            row.Controls.Add(hint, 1, 0);

            Label shortcut = new Label();
            shortcut.Text = "双击编辑";
            shortcut.AutoSize = true;
            shortcut.Anchor = AnchorStyles.Right;
            shortcut.ForeColor = AppResources.Muted;
            shortcut.Font = AppResources.Font(8F, FontStyle.Regular);
            shortcut.Margin = Padding.Empty;
            row.Controls.Add(shortcut, 2, 0);
            return head;
        }

        private Control BuildDetailPanel()
        {
            RoundedPanel detail = new RoundedPanel();
            detail.Dock = DockStyle.Fill;
            detail.BackColor = AppResources.Surface;
            detail.Padding = AppResources.SPad(16, 15, 16, 14);

            _detailNameLabel = new Label();
            _detailNameLabel.Text = "请选择股票";
            _detailNameLabel.AutoSize = true;
            _detailNameLabel.ForeColor = AppResources.Text;
            _detailNameLabel.Font = AppResources.Font(15F, FontStyle.Bold);
            _detailNameLabel.Location = AppResources.SP(16, 15);
            detail.Controls.Add(_detailNameLabel);

            _detailStatusPill = new StatusPill();
            _detailStatusPill.Text = "等待行情";
            _detailStatusPill.PillColor = AppResources.FieldBackground;
            _detailStatusPill.ForeColor = AppResources.Muted;
            _detailStatusPill.Location = AppResources.SP(210, 16);
            detail.Controls.Add(_detailStatusPill);

            _detailCodeLabel = new Label();
            _detailCodeLabel.Text = "--";
            _detailCodeLabel.AutoSize = true;
            _detailCodeLabel.ForeColor = AppResources.Muted;
            _detailCodeLabel.Font = AppResources.Font(8.5F, FontStyle.Regular);
            _detailCodeLabel.Location = AppResources.SP(16, 44);
            detail.Controls.Add(_detailCodeLabel);

            _detailPriceLabel = new Label();
            _detailPriceLabel.Text = "--";
            _detailPriceLabel.AutoSize = true;
            _detailPriceLabel.ForeColor = AppResources.Muted;
            _detailPriceLabel.Font = new Font("Cascadia Mono", 24F, FontStyle.Bold, GraphicsUnit.Point);
            _detailPriceLabel.Location = AppResources.SP(16, 65);
            detail.Controls.Add(_detailPriceLabel);

            _detailChangeLabel = new Label();
            _detailChangeLabel.Text = "--";
            _detailChangeLabel.AutoSize = true;
            _detailChangeLabel.ForeColor = AppResources.Muted;
            _detailChangeLabel.Font = AppResources.Font(9.5F, FontStyle.Bold);
            _detailChangeLabel.Location = AppResources.SP(17, 105);
            detail.Controls.Add(_detailChangeLabel);

            _detailChart = new QuoteSparkline();
            _detailChart.Location = AppResources.SP(16, 132);
            _detailChart.Size = AppResources.SS(270, 92);
            _detailChart.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            detail.Controls.Add(_detailChart);

            AddDetailValue(detail, "基准价", out _detailBaseLabel, 16, 238);
            AddDetailValue(detail, "当前涨跌", out _detailChangeValueLabel, 16, 273);
            AddDetailValue(detail, "上涨阈值", out _detailUpLabel, 16, 308);
            AddDetailValue(detail, "下跌阈值", out _detailDownLabel, 154, 238);
            AddDetailValue(detail, "重置幅度", out _detailResetLabel, 154, 273);
            AddDetailValue(detail, "提醒间隔", out _detailCooldownLabel, 154, 308);

            Panel divider = new Panel();
            divider.BackColor = AppResources.Border;
            divider.Height = 1;
            divider.Location = AppResources.SP(16, 354);
            divider.Width = AppResources.S(270);
            divider.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            detail.Controls.Add(divider);

            AddDetailLine(detail, "数据新鲜度", out _detailFreshnessLabel, 370);
            AddDetailLine(detail, "免打扰", out _detailQuietLabel, 397);

            Label todayCaption = new Label();
            todayCaption.Text = "今日汇总";
            todayCaption.ForeColor = AppResources.Muted;
            todayCaption.Font = AppResources.Font(8.5F, FontStyle.Regular);
            todayCaption.AutoSize = true;
            todayCaption.Location = AppResources.SP(16, 430);
            detail.Controls.Add(todayCaption);

            _detailTodayLabel = new Label();
            _detailTodayLabel.Text = "--";
            _detailTodayLabel.ForeColor = AppResources.Text;
            _detailTodayLabel.Font = AppResources.Font(8.5F, FontStyle.Regular);
            _detailTodayLabel.AutoSize = false;
            _detailTodayLabel.Location = AppResources.SP(16, 448);
            _detailTodayLabel.Size = AppResources.SS(268, 34);
            _detailTodayLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            detail.Controls.Add(_detailTodayLabel);

            _detailEditButton = CreateButton("编辑设置", 118, 34, true, AppGlyph.Edit);
            _detailEditButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _detailEditButton.Location = AppResources.SP(16, 490);
            _detailEditButton.Click += EditButton_Click;
            detail.Controls.Add(_detailEditButton);

            Button more = CreateButton(string.Empty, 34, 34, false, AppGlyph.More);
            _toolTip.SetToolTip(more, "更多操作");
            more.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            more.Location = AppResources.SP(144, 490);
            more.Click += delegate
            {
                ContextMenuStrip menu = new ContextMenuStrip();
                menu.Items.Add("编辑", null, delegate { EditSelectedStock(); });
                menu.Items.Add("删除", null, delegate { DeleteSelectedStock(); });
                menu.Show(more, new Point(0, more.Height));
            };
            detail.Controls.Add(more);

            detail.Resize += delegate
            {
                _detailStatusPill.Left = Math.Max(
                    AppResources.S(16),
                    detail.ClientSize.Width - _detailStatusPill.Width - AppResources.S(16));
                _detailChart.Width = Math.Max(
                    AppResources.S(120),
                    detail.ClientSize.Width - AppResources.S(32));
                divider.Width = _detailChart.Width;
                _detailEditButton.Top = detail.ClientSize.Height - AppResources.S(50);
                more.Top = _detailEditButton.Top;
            };
            return detail;
        }

        private void AddDetailValue(Control parent, string caption, out Label value, int x, int y)
        {
            Label captionLabel = new Label();
            captionLabel.Text = caption;
            captionLabel.AutoSize = true;
            captionLabel.ForeColor = AppResources.Muted;
            captionLabel.Font = AppResources.Font(7.5F, FontStyle.Regular);
            captionLabel.Location = AppResources.SP(x, y);
            parent.Controls.Add(captionLabel);

            value = new Label();
            value.Text = "--";
            value.AutoSize = true;
            value.ForeColor = AppResources.Text;
            value.Font = AppResources.Font(8.5F, FontStyle.Bold);
            value.Location = AppResources.SP(x, y + 17);
            parent.Controls.Add(value);
        }

        private void AddDetailLine(Control parent, string caption, out Label value, int y)
        {
            Label captionLabel = new Label();
            captionLabel.Text = caption;
            captionLabel.AutoSize = true;
            captionLabel.ForeColor = AppResources.Muted;
            captionLabel.Font = AppResources.Font(8F, FontStyle.Regular);
            captionLabel.Location = AppResources.SP(16, y);
            parent.Controls.Add(captionLabel);

            value = new Label();
            value.Text = "--";
            value.AutoSize = false;
            value.TextAlign = ContentAlignment.MiddleRight;
            value.ForeColor = AppResources.Text;
            value.Font = AppResources.Font(8.5F, FontStyle.Bold);
            value.Location = AppResources.SP(126, y - 3);
            value.Size = AppResources.SS(160, 24);
            value.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            parent.Controls.Add(value);
        }

        private Control BuildStockGrid()
        {
            _stockGrid = CreateGrid();
            AddGridColumn(_stockGrid, "name", "股票", 235F, false);
            AddGridColumn(_stockGrid, "price", "最新价", 88F, true);
            AddGridColumn(_stockGrid, "change", "涨跌幅", 88F, true);
            AddGridColumn(_stockGrid, "open", "开盘价", 86F, true);
            AddGridColumn(_stockGrid, "base", "昨收", 86F, true);
            AddGridColumn(_stockGrid, "state", "状态", 150F, false);
            AddGridColumn(_stockGrid, "time", "更新", 84F, true);

            _stockGrid.CellDoubleClick += StockGrid_CellDoubleClick;
            _stockGrid.CellFormatting += StockGrid_CellFormatting;
            _stockGrid.CellMouseDown += StockGrid_CellMouseDown;
            _stockGrid.SelectionChanged += delegate { RefreshDetailPanel(); };
            return _stockGrid;
        }

        private Panel BuildEmptyPanel()
        {
            _emptyPanel = new Panel();
            _emptyPanel.Dock = DockStyle.Fill;
            _emptyPanel.BackColor = AppResources.Surface;

            Label title = new Label();
            title.Text = "还没有监控股票";
            title.Font = AppResources.Font(14F, FontStyle.Bold);
            title.ForeColor = AppResources.Text;
            title.AutoSize = true;
            title.Location = new Point(0, 0);
            title.Name = "emptyTitle";
            _emptyPanel.Controls.Add(title);

            Label hint = new Label();
            hint.Text = "点击“添加股票”，设置各自的上涨、下跌阈值和重置幅度。";
            hint.Font = AppResources.Font(9F, FontStyle.Regular);
            hint.ForeColor = AppResources.Muted;
            hint.AutoSize = true;
            hint.Name = "emptyHint";
            _emptyPanel.Controls.Add(hint);

            Button emptyAdd = CreateButton("添加股票", 106, 34, true, AppGlyph.Add);
            emptyAdd.Name = "emptyAdd";
            emptyAdd.Click += AddButton_Click;
            _emptyPanel.Controls.Add(emptyAdd);

            _emptyPanel.Resize += delegate
            {
                Label titleLabel = _emptyPanel.Controls["emptyTitle"] as Label;
                Label hintLabel = _emptyPanel.Controls["emptyHint"] as Label;
                Button addLabel = _emptyPanel.Controls["emptyAdd"] as Button;
                if (titleLabel == null || hintLabel == null || addLabel == null) return;
                int centerX = Math.Max(0, (_emptyPanel.ClientSize.Width - AppResources.S(360)) / 2);
                titleLabel.Location = new Point(
                    centerX,
                    Math.Max(AppResources.S(60), _emptyPanel.ClientSize.Height / 2 - AppResources.S(32)));
                hintLabel.Location = new Point(centerX, titleLabel.Bottom + AppResources.S(10));
                addLabel.Location = new Point(centerX, hintLabel.Bottom + AppResources.S(18));
            };

            return _emptyPanel;
        }

        private Control BuildStatusBar()
        {
            Panel status = new Panel();
            status.Dock = DockStyle.Fill;
            status.BackColor = AppResources.Header;
            status.Padding = AppResources.SPad(22, 0, 22, 0);

            _sessionHintLabel = new Label();
            _sessionHintLabel.Text = "下一时段：--";
            _sessionHintLabel.ForeColor = AppResources.HeaderMuted;
            _sessionHintLabel.Font = AppResources.Font(8F, FontStyle.Regular);
            _sessionHintLabel.AutoSize = true;
            _sessionHintLabel.Location = AppResources.SP(22, 8);
            status.Controls.Add(_sessionHintLabel);

            _statusLabel = new Label();
            _statusLabel.Text = "正在初始化";
            _statusLabel.TextAlign = ContentAlignment.MiddleRight;
            _statusLabel.Dock = DockStyle.Right;
            _statusLabel.Width = AppResources.S(560);
            _statusLabel.ForeColor = AppResources.HeaderMuted;
            _statusLabel.Font = AppResources.Font(8.5F, FontStyle.Regular);
            status.Controls.Add(_statusLabel);

            _providerLabel = new Label();
            _providerLabel.Text = "--";
            _providerLabel.TextAlign = ContentAlignment.MiddleRight;
            _providerLabel.Dock = DockStyle.Right;
            _providerLabel.Width = AppResources.S(190);
            _providerLabel.ForeColor = Color.FromArgb(140, 154, 179);
            _providerLabel.Font = AppResources.Font(8F, FontStyle.Regular);
            status.Controls.Add(_providerLabel);

            _statusLabel.BringToFront();
            return status;
        }

        private static DataGridView CreateGrid()
        {
            DataGridView grid = new BufferedDataGridView();
            grid.Dock = DockStyle.Fill;
            grid.BackgroundColor = AppResources.Surface;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = AppResources.Border;
            grid.RowHeadersVisible = false;
            // The column header stays pinned while the rows scroll; only the
            // vertical scrollbar is needed because the columns fill the width.
            grid.ScrollBars = ScrollBars.Vertical;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.ReadOnly = true;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoGenerateColumns = false;
            grid.ColumnHeadersHeight = AppResources.S(38);
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.RowTemplate.Height = AppResources.S(46);
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = AppResources.GridHeaderBackground;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = AppResources.Muted;
            grid.ColumnHeadersDefaultCellStyle.Font = AppResources.Font(9F, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = AppResources.GridHeaderBackground;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = AppResources.Muted;
            grid.DefaultCellStyle.BackColor = AppResources.Surface;
            grid.DefaultCellStyle.ForeColor = AppResources.Text;
            grid.DefaultCellStyle.Font = AppResources.Font(9.5F, FontStyle.Regular);
            grid.DefaultCellStyle.SelectionBackColor = AppResources.GridRowSelection;
            grid.DefaultCellStyle.SelectionForeColor = AppResources.Text;
            grid.DefaultCellStyle.Padding = AppResources.SPad(8, 0, 8, 0);
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.AlternatingRowsDefaultCellStyle.BackColor = AppResources.GridAltRow;
            return grid;
        }

        private static void AddGridColumn(
            DataGridView grid,
            string name,
            string title,
            float weight,
            bool numeric)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
            column.Name = name;
            column.HeaderText = title;
            column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            column.FillWeight = weight;
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            DataGridViewContentAlignment alignment = numeric
                ? DataGridViewContentAlignment.MiddleRight
                : DataGridViewContentAlignment.MiddleLeft;
            column.DefaultCellStyle.Alignment = alignment;
            column.HeaderCell.Style.Alignment = alignment;
            grid.Columns.Add(column);
        }

        private void BuildTray()
        {
            _trayMenu = new ContextMenuStrip();
            _trayMenu.Font = AppResources.Font(9F, FontStyle.Regular);
            _trayMenu.Items.Add("打开主窗口", null, delegate { ShowFromTray(); });
            _trayMenu.Items.Add("立即刷新", null, async delegate { await RefreshNowAsync(); });
            _trayMenu.Items.Add("暂停 / 继续监控", null, delegate { ToggleMonitoring(); });
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add("退出", null, delegate { ExitApplication(); });

            _tray = new NotifyIcon();
            _tray.Icon = _trayIcon;
            _tray.Text = "股票涨跌提醒";
            _tray.Visible = true;
            _tray.ContextMenuStrip = _trayMenu;
            _tray.DoubleClick += delegate { ShowFromTray(); };
            _tray.BalloonTipClicked += Tray_BalloonTipClicked;
        }

        private Button CreateButton(string text, int width, int height, bool primary)
        {
            return CreateButton(text, width, height, primary, null);
        }

        private Button CreateButton(string text, int width, int height, bool primary, AppGlyph? glyph)
        {
            Button button = new Button();
            button.Text = text;
            button.Width = AppResources.S(width);
            button.Height = AppResources.S(height);
            button.Margin = AppResources.SPad(0, 0, 8, 0);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = AppResources.ButtonBorder;
            button.BackColor = primary ? AppResources.Accent : AppResources.Surface;
            button.ForeColor = primary ? AppResources.OnAccent : AppResources.Text;
            button.Font = AppResources.Font(9F, FontStyle.Bold);
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;
            button.TextImageRelation = TextImageRelation.ImageBeforeText;
            button.ImageAlign = string.IsNullOrEmpty(text) ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft;
            button.TextAlign = ContentAlignment.MiddleCenter;
            button.AutoEllipsis = true;
            button.Padding = string.IsNullOrEmpty(text)
                ? Padding.Empty
                : AppResources.SPad(8, 0, 9, 0);
            if (glyph.HasValue)
            {
                button.Image = UiIconFactory.Create(
                    glyph.Value,
                    primary ? AppResources.OnAccent : AppResources.Text);
            }
            return button;
        }

        private Button CreateHeaderButton(string text, int width, int height, AppGlyph glyph)
        {
            Button button = new Button();
            button.Text = text;
            button.Width = AppResources.S(width);
            button.Height = AppResources.S(height);
            button.Margin = AppResources.SPad(0, 0, 8, 0);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = Color.FromArgb(55, 65, 81);
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(31, 41, 55);
            button.BackColor = Color.FromArgb(24, 32, 46);
            button.ForeColor = AppResources.HeaderText;
            button.Font = AppResources.Font(8.5F, FontStyle.Bold);
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;
            button.TextImageRelation = TextImageRelation.ImageBeforeText;
            button.ImageAlign = string.IsNullOrEmpty(text) ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft;
            button.TextAlign = ContentAlignment.MiddleCenter;
            button.AutoEllipsis = true;
            button.Padding = string.IsNullOrEmpty(text)
                ? Padding.Empty
                : AppResources.SPad(8, 0, 9, 0);
            button.Image = UiIconFactory.Create(glyph, AppResources.HeaderText);
            return button;
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_allowExit) return;

            // Windows shutdown/logoff must not be blocked by the tray behavior.
            if (e.CloseReason == CloseReason.WindowsShutDown
                || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                _allowExit = true;
                _uiTimer.Stop();
                _monitor.Stop();
                _tray.Visible = false;
                return;
            }

            AppLogger.Info("Main window closing (" + e.CloseReason + "); hiding to system tray.");
            e.Cancel = true;
            BeginInvoke(new MethodInvoker(delegate
            {
                Hide();
                ReRegisterTrayIcon();
            }));
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                _tray.ShowBalloonTip(
                    3500,
                    "股票涨跌提醒已隐藏到系统托盘",
                    "行情监控继续运行。双击托盘图标，或再次双击桌面快捷方式即可打开。",
                    ToolTipIcon.Info);
            }
        }

        private void MainForm_Resize(object sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized) return;
            UpdateHeaderDensity();
        }

        private void MonitorButton_Click(object sender, EventArgs e)
        {
            ToggleMonitoring();
        }

        private void SettingsButton_Click(object sender, EventArgs e)
        {
            using (SettingsForm form = new SettingsForm(_state, _store, ShowTestNotification))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    _tray.Text = _state.Settings.MonitoringEnabled ? "股票涨跌提醒 · 监控中" : "股票涨跌提醒 · 已暂停";
                    RefreshAll();
                }
            }
        }

        private void ShowTestNotification()
        {
            _pendingNotificationStockId = null;
            _pendingNotificationTradeStockId = null;
            _tray.ShowBalloonTip(
                5000,
                "贵州茅台 上涨 3.20%",
                "当前价格 1588.00",
                ToolTipIcon.Info);
            if (_state.Settings.SoundEnabled) SystemSounds.Exclamation.Play();
            _tray.Text = "股票涨跌提醒 · 测试通知";
            ShowAlertBanner("测试通知 · 贵州茅台上涨 3.20% · 当前价格 1588.00", 12);
        }

        private void AddBuyButton_Click(object sender, EventArgs e)
        {
            AddBuyLike(TradeKinds.Buy);
        }

        private void AddOpeningButton_Click(object sender, EventArgs e)
        {
            AddBuyLike(TradeKinds.Opening);
        }

        private void AddBuyLike(string kind)
        {
            using (TradeEntryForm form = new TradeEntryForm(
                _marketData,
                _state,
                _tradeLedger,
                kind,
                null))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;

                StockConfig stock = FindTradeStock(form.ResolvedStock);
                bool stockAdded = stock == null;
                if (stock == null) stock = form.ResolvedStock;
                form.Execution.StockId = stock.Id;
                form.Execution.Name = stock.Name;

                TradeOperationResult result;
                lock (_tradeLedger.SyncRoot)
                {
                    result = kind == TradeKinds.Opening
                        ? _tradeLedger.AddOpeningPosition(form.Execution, form.TargetPercent)
                        : _tradeLedger.AddBuy(
                            form.Execution,
                            form.TargetPercent,
                            form.RebuyTargetId);
                }
                if (!result.Success)
                {
                    ShowTradeError(result.Error);
                    return;
                }

                if (stockAdded)
                {
                    _state.Stocks.Add(stock);
                    _state.Runtime.Remove(stock.Id);
                    _monitor.RebuildStockIndex();
                    SaveState();
                }
                SaveTradeBook();
                RefreshAll();
            }
        }

        private void AddSellButton_Click(object sender, EventArgs e)
        {
            string batchId = SelectedTradeBatchId();
            if (_tradeLedger.GetOpenBatches().Count == 0)
            {
                MessageBox.Show(
                    this,
                    "当前没有可卖出的买入批次，请先新增买入或期初持仓。",
                    "新增卖出",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            using (TradeSellForm form = new TradeSellForm(
                _tradeLedger,
                null,
                batchId,
                _state.Settings.TradeDefaultBuyTargetPercent))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                TradeOperationResult result;
                lock (_tradeLedger.SyncRoot)
                {
                    result = _tradeLedger.AddSell(
                        form.BatchId,
                        form.Execution,
                        form.RebuyEnabled,
                        form.RebuyTargetPercent);
                }
                if (!result.Success)
                {
                    ShowTradeError(result.Error);
                    return;
                }
                SaveTradeBook();
                RefreshAll();
            }
        }

        private void EditSelectedTradeFromGrid(DataGridView grid)
        {
            EditTradeTransaction(GetSelectedTradeTransaction(grid));
        }

        private void EditTradeTransaction(TradeTransaction selected)
        {
            if (selected == null) return;
            if (selected.Kind == TradeKinds.Sell)
            {
                using (TradeSellForm form = new TradeSellForm(
                    _tradeLedger,
                    selected,
                    selected.BatchId,
                    _state.Settings.TradeDefaultBuyTargetPercent))
                {
                    if (form.ShowDialog(this) != DialogResult.OK) return;
                    TradeOperationResult result;
                    lock (_tradeLedger.SyncRoot)
                    {
                        result = _tradeLedger.UpdateSell(
                            selected.Id,
                            form.BatchId,
                            form.Execution,
                            form.RebuyEnabled,
                            form.RebuyTargetPercent);
                    }
                    if (!result.Success)
                    {
                        ShowTradeError(result.Error);
                        return;
                    }
                }
            }
            else
            {
                using (TradeEntryForm form = new TradeEntryForm(
                    _marketData,
                    _state,
                    _tradeLedger,
                    selected.Kind,
                    selected))
                {
                    if (form.ShowDialog(this) != DialogResult.OK) return;
                    form.Execution.StockId = selected.StockId;
                    form.Execution.Code = selected.Code;
                    form.Execution.Market = selected.Market;
                    form.Execution.Name = selected.Name;
                    TradeOperationResult result;
                    lock (_tradeLedger.SyncRoot)
                    {
                        result = _tradeLedger.UpdateBuyWithRebuyTarget(
                            selected.Id,
                            form.Execution,
                            form.TargetPercent,
                            form.RebuyTargetId);
                    }
                    if (!result.Success)
                    {
                        ShowTradeError(result.Error);
                        return;
                    }
                }
            }

            SaveTradeBook();
            RefreshAll();
        }

        private void DeleteSelectedTradeFromGrid(DataGridView grid, string recordName)
        {
            DeleteTradeTransaction(GetSelectedTradeTransaction(grid), recordName);
        }

        private void DeleteTradeTransaction(TradeTransaction selected, string recordName)
        {
            if (selected == null) return;
            DialogResult answer = MessageBox.Show(
                this,
                "确定删除这条" + recordName + "记录吗？",
                "删除" + recordName,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;

            TradeOperationResult result;
            lock (_tradeLedger.SyncRoot)
            {
                result = _tradeLedger.DeleteTransaction(selected.Id);
            }
            if (!result.Success)
            {
                ShowTradeError(result.Error);
                return;
            }
            SaveTradeBook();
            RefreshAll();
        }

        private StockConfig FindTradeStock(StockConfig requested)
        {
            for (int i = 0; i < _state.Stocks.Count; i++)
            {
                StockConfig existing = _state.Stocks[i];
                if (existing != null
                    && string.Equals(existing.Code, requested.Code, StringComparison.Ordinal)
                    && string.Equals(existing.Market, requested.Market, StringComparison.Ordinal))
                {
                    return existing;
                }
            }
            return null;
        }

        private TradeTransaction GetSelectedTradeTransaction(DataGridView grid)
        {
            if (grid == null || grid.SelectedRows.Count == 0)
            {
                return null;
            }
            string id = Convert.ToString(grid.SelectedRows[0].Tag);
            return _tradeLedger.GetTransaction(id);
        }

        private TradeTransaction GetBuyTransactionForBatch(string batchId)
        {
            if (string.IsNullOrEmpty(batchId)) return null;
            for (int i = 0; i < _tradeLedger.Book.Transactions.Count; i++)
            {
                TradeTransaction item = _tradeLedger.Book.Transactions[i];
                if (item != null
                    && item.Kind != TradeKinds.Sell
                    && string.Equals(item.BatchId, batchId, StringComparison.Ordinal))
                {
                    return item;
                }
            }
            return null;
        }

        private string SelectedTradeBatchId()
        {
            if (_tradeBatchGrid == null || _tradeBatchGrid.SelectedRows.Count == 0) return null;
            return Convert.ToString(_tradeBatchGrid.SelectedRows[0].Tag);
        }

        private void TradeBatchGrid_CellMouseDown(
            object sender,
            DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
            _tradeBatchGrid.ClearSelection();
            _tradeBatchGrid.Rows[e.RowIndex].Selected = true;

            string batchId = Convert.ToString(_tradeBatchGrid.Rows[e.RowIndex].Tag);
            TradeBatch batch = _tradeLedger.GetBatch(batchId);
            TradeTransaction transaction = GetBuyTransactionForBatch(batchId);
            ContextMenuStrip menu = CreateTradeContextMenu();
            if (batch != null && batch.RemainingQuantity > 0)
            {
                menu.Items.Add("卖出该持仓", null, delegate { SellTradeBatch(batchId); });
            }
            if (transaction != null)
            {
                menu.Items.Add("修改持仓", null, delegate { EditTradeTransaction(transaction); });
                menu.Items.Add("删除持仓", null, delegate { DeleteTradeTransaction(transaction, "持仓"); });
            }
            else
            {
                menu.Items.Add("找不到对应买入记录").Enabled = false;
            }
            menu.Show(new Point(
                Cursor.Position.X + AppResources.S(8),
                Cursor.Position.Y + 4));
        }

        private void TradeBuyGrid_CellMouseDown(
            object sender,
            DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
            _tradeBuyGrid.ClearSelection();
            _tradeBuyGrid.Rows[e.RowIndex].Selected = true;
            TradeTransaction transaction = GetSelectedTradeTransaction(_tradeBuyGrid);
            if (transaction == null) return;
            string name = transaction.Kind == TradeKinds.Opening ? "期初持仓" : "买入";
            ContextMenuStrip menu = CreateTradeContextMenu();
            menu.Items.Add("修改" + name, null, delegate { EditTradeTransaction(transaction); });
            menu.Items.Add("删除" + name, null, delegate { DeleteTradeTransaction(transaction, name); });
            menu.Show(new Point(
                Cursor.Position.X + AppResources.S(8),
                Cursor.Position.Y + 4));
        }

        private void TradeSellGrid_CellMouseDown(
            object sender,
            DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
            _tradeSellGrid.ClearSelection();
            _tradeSellGrid.Rows[e.RowIndex].Selected = true;
            TradeTransaction transaction = GetSelectedTradeTransaction(_tradeSellGrid);
            if (transaction == null) return;
            ContextMenuStrip menu = CreateTradeContextMenu();
            menu.Items.Add("修改卖出", null, delegate { EditTradeTransaction(transaction); });
            menu.Items.Add("删除卖出", null, delegate { DeleteTradeTransaction(transaction, "卖出"); });
            menu.Show(new Point(
                Cursor.Position.X + AppResources.S(8),
                Cursor.Position.Y + 4));
        }

        private static ContextMenuStrip CreateTradeContextMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = AppResources.Font(9F, FontStyle.Regular);
            return menu;
        }

        private void TradeBatchGrid_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            string batchId = Convert.ToString(_tradeBatchGrid.Rows[e.RowIndex].Tag);
            EditTradeTransaction(GetBuyTransactionForBatch(batchId));
        }

        private void SellTradeBatch(string batchId)
        {
            using (TradeSellForm form = new TradeSellForm(
                _tradeLedger,
                null,
                batchId,
                _state.Settings.TradeDefaultBuyTargetPercent))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                TradeOperationResult result;
                lock (_tradeLedger.SyncRoot)
                {
                    result = _tradeLedger.AddSell(
                        form.BatchId,
                        form.Execution,
                        form.RebuyEnabled,
                        form.RebuyTargetPercent);
                }
                if (!result.Success)
                {
                    ShowTradeError(result.Error);
                    return;
                }
                SaveTradeBook();
                RefreshAll();
            }
        }

        private void TradeBuyGrid_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0) EditSelectedTradeFromGrid(_tradeBuyGrid);
        }

        private void TradeSellGrid_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0) EditSelectedTradeFromGrid(_tradeSellGrid);
        }

        private void TradeBatchGrid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string column = _tradeBatchGrid.Columns[e.ColumnIndex].Name;
            if (column == "profit")
            {
                decimal profit;
                if (decimal.TryParse(Convert.ToString(e.Value), out profit))
                {
                    e.CellStyle.ForeColor = AppResources.ChangeColor(profit);
                    e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
                }
            }
            else if (column == "status")
            {
                string status = Convert.ToString(e.Value);
                if (status == "达到目标")
                {
                    e.CellStyle.ForeColor = AppResources.Up;
                    e.CellStyle.SelectionForeColor = AppResources.Up;
                }
            }
        }

        private void TradeBuyGrid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string column = _tradeBuyGrid.Columns[e.ColumnIndex].Name;
            if (column != "result") return;
            string status = Convert.ToString(e.Value);
            e.CellStyle.ForeColor = status.IndexOf("已全部卖出", StringComparison.Ordinal) >= 0
                ? AppResources.Muted
                : AppResources.Up;
            e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
        }

        private void TradeSellGrid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string column = _tradeSellGrid.Columns[e.ColumnIndex].Name;
            if (column == "result")
            {
                decimal profit;
                string text = Convert.ToString(e.Value);
                int separator = text.IndexOf(" / ", StringComparison.Ordinal);
                string profitText = separator >= 0 ? text.Substring(0, separator) : text;
                if (decimal.TryParse(profitText, out profit))
                {
                    e.CellStyle.ForeColor = AppResources.ChangeColor(profit);
                    e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
                }
            }
        }

        private void SaveTradeBook()
        {
            try
            {
                lock (_tradeLedger.SyncRoot)
                {
                    _tradeStore.Save(_tradeLedger.Book);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    "交易记录保存失败：" + ex.Message,
                    "交易记录",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        private void ShowTradeError(string message)
        {
            MessageBox.Show(
                this,
                message,
                "交易记录",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        private void AddButton_Click(object sender, EventArgs e)
        {
            using (StockEditForm form = new StockEditForm(_marketData, null))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;

                _state.Stocks.Add(form.Stock);
                _monitor.RebuildStockIndex();
                _monitor.ResetRuntimeForStock(form.Stock.Id);
                SaveState();
                SelectPage(StocksTabIndex);
                RefreshAll();
                SelectStock(form.Stock.Id);
            }
        }

        private void EditButton_Click(object sender, EventArgs e)
        {
            EditSelectedStock();
        }

        private void DeleteButton_Click(object sender, EventArgs e)
        {
            DeleteSelectedStock();
        }

        private void RefreshButton_Click(object sender, EventArgs e)
        {
            RefreshNowButtonAsync();
        }

        private async void RefreshNowButtonAsync()
        {
            await RefreshNowAsync();
        }

        private async System.Threading.Tasks.Task RefreshNowAsync()
        {
            try
            {
                await _monitor.RefreshNowAsync();
                RefreshAll();
            }
            catch (Exception ex)
            {
                _statusLabel.Text = "刷新失败：" + ex.Message;
            }
        }

        private void StockGrid_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0) EditSelectedStock();
        }

        private void StockGrid_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
            _stockGrid.ClearSelection();
            _stockGrid.Rows[e.RowIndex].Selected = true;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("编辑", null, delegate { EditSelectedStock(); });
            menu.Items.Add("删除", null, delegate { DeleteSelectedStock(); });
            menu.Show(_stockGrid, e.Location);
        }

        private void EditSelectedStock()
        {
            StockConfig selected = GetSelectedStock();
            if (selected == null)
            {
                MessageBox.Show(this, "请先选择一只股票。", "股票涨跌提醒", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (StockEditForm form = new StockEditForm(_marketData, CloneStock(selected)))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;

                StockConfig edited = form.Stock;
                selected.Code = edited.Code;
                selected.Market = edited.Market;
                selected.Name = edited.Name;
                selected.Enabled = edited.Enabled;
                selected.UpThreshold = edited.UpThreshold;
                selected.DownThreshold = edited.DownThreshold;
                selected.ResetMargin = edited.ResetMargin;
                selected.CustomBaseEnabled = edited.CustomBaseEnabled;
                selected.CustomBasePrice = edited.CustomBasePrice;
                selected.CustomBaseDate = edited.CustomBaseDate;

                _monitor.RebuildStockIndex();
                _monitor.ResetRuntimeForStock(selected.Id);
                SaveState();
                RefreshAll();
                SelectStock(selected.Id);
            }
        }

        private void DeleteSelectedStock()
        {
            StockConfig selected = GetSelectedStock();
            if (selected == null)
            {
                MessageBox.Show(this, "请先选择一只股票。", "股票涨跌提醒", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            List<TradeBatch> openBatches = _tradeLedger.GetOpenBatches();
            for (int i = 0; i < openBatches.Count; i++)
            {
                if (!string.Equals(
                    openBatches[i].StockId,
                    selected.Id,
                    StringComparison.Ordinal))
                {
                    continue;
                }
                MessageBox.Show(
                    this,
                    "这只股票还有未卖完的交易批次。请先在“交易记录”中处理持仓，不能直接删除监控股票。",
                    "删除股票",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            DialogResult answer = MessageBox.Show(
                this,
                "确定删除“" + selected.Name + "（" + selected.Code + "）”吗？",
                "删除股票",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;

            _state.Stocks.Remove(selected);
            _state.Runtime.Remove(selected.Id);
            _monitor.ClearQuoteHistory(selected.Id);
            _monitor.RebuildStockIndex();
            SaveState();
            RefreshAll();
        }

        private StockConfig GetSelectedStock()
        {
            if (_stockGrid == null || _stockGrid.SelectedRows.Count == 0) return null;
            string id = Convert.ToString(_stockGrid.SelectedRows[0].Tag);
            return _state.Stocks.FirstOrDefault(delegate(StockConfig item) { return item.Id == id; });
        }

        private void ToggleMonitoring()
        {
            _state.Settings.MonitoringEnabled = !_state.Settings.MonitoringEnabled;
            SaveState();
            RefreshAll();
        }

        private void SaveState()
        {
            try
            {
                _store.Save(_state);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "配置保存失败：" + ex.Message, "股票涨跌提醒", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void RefreshAll()
        {
            RefreshStockGrid();
            RefreshTimeline();
            RefreshNotificationGrid();
            lock (_tradeLedger.SyncRoot)
            {
                RefreshTradeGrids();
            }
            RefreshStats();
        }

        private void RefreshTradeGrids()
        {
            if (_tradeBatchGrid == null || _tradeBuyGrid == null || _tradeSellGrid == null) return;
            RefreshTradeStockFilters();
            string buyStockId = SelectedTradeStockId(_tradeBuyStockFilter);
            string sellStockId = SelectedTradeStockId(_tradeSellStockFilter);

            _tradeBatchGrid.Rows.Clear();
            _tradeBuyGrid.Rows.Clear();
            _tradeSellGrid.Rows.Clear();

            List<TradeBatch> batches = new List<TradeBatch>(_tradeLedger.Book.Batches);
            batches.Sort(delegate(TradeBatch a, TradeBatch b)
            {
                if (a == null || b == null) return 0;
                return b.BoughtAt.CompareTo(a.BoughtAt);
            });

            int openCount = 0;
            int holdingQuantity = 0;
            int openRebuyQuantity = 0;
            decimal totalProfit = 0m;
            decimal totalFees = 0m;
            decimal totalFloatingProfit = 0m;
            for (int i = 0; i < batches.Count; i++)
            {
                TradeBatch batch = batches[i];
                if (batch == null) continue;
                decimal profit = _tradeLedger.GetRealizedProfit(batch.Id);
                totalProfit += profit;
                if (batch.RemainingQuantity <= 0) continue;

                openCount++;
                holdingQuantity += batch.RemainingQuantity;

                Quote quote = _monitor.GetQuote(batch.StockId);
                string status;
                string currentPriceText = "--";
                string floatingProfitText = "--";
                if (quote != null && quote.IsValid && quote.Price >= batch.TargetPrice)
                {
                    status = "达到目标";
                }
                else
                {
                    status = "持仓中";
                }
                if (quote != null && quote.IsValid)
                {
                    decimal floatingProfit =
                        (quote.Price - batch.BuyPrice) * batch.RemainingQuantity;
                    totalFloatingProfit += floatingProfit;
                    currentPriceText = AppResources.FormatPrice(quote.Price);
                    floatingProfitText = floatingProfit.ToString("0.00");
                }

                int rowIndex = _tradeBatchGrid.Rows.Add(
                    BuildTradeStockText(batch.Name, batch.Code),
                    batch.BoughtAt.ToString("yyyy-MM-dd HH:mm"),
                    AppResources.FormatPrice(batch.BuyPrice),
                    batch.RemainingQuantity.ToString()
                        + " / " + batch.BuyQuantity.ToString(),
                    AppResources.FormatPrice(batch.TargetPrice)
                        + " / " + batch.TargetPercent.ToString("0.##") + "%",
                    currentPriceText,
                    floatingProfitText,
                    status);
                _tradeBatchGrid.Rows[rowIndex].Tag = batch.Id;
            }
            for (int i = 0; i < _tradeLedger.Book.RebuyTargets.Count; i++)
            {
                RebuyTarget target = _tradeLedger.Book.RebuyTargets[i];
                if (target != null && target.Enabled && target.RemainingQuantity > 0)
                {
                    openRebuyQuantity += target.RemainingQuantity;
                }
            }

            List<TradeTransaction> transactions =
                new List<TradeTransaction>(_tradeLedger.Book.Transactions);
            transactions.Sort(delegate(TradeTransaction a, TradeTransaction b)
            {
                if (a == null || b == null) return 0;
                return b.TradedAt.CompareTo(a.TradedAt);
            });

            int soldQuantity = 0;
            int buyRecordCount = 0;
            int sellRecordCount = 0;
            for (int i = 0; i < transactions.Count; i++)
            {
                TradeTransaction item = transactions[i];
                if (item == null) continue;
                totalFees += item.Fee;
                TradeBatch batch = _tradeLedger.GetBatch(item.BatchId);
                if (item.Kind == TradeKinds.Sell)
                {
                    soldQuantity += item.Quantity;
                    if (!MatchesTradeStockFilter(sellStockId, item.StockId)) continue;
                    sellRecordCount++;
                    string realizedProfitText = batch == null
                        ? "--"
                        : ((item.Price - batch.BuyPrice) * item.Quantity).ToString("0.00");
                    RebuyTarget target = _tradeLedger.GetRebuyTargetForSell(item.Id);
                    string rebuyText;
                    if (target == null || !target.Enabled)
                    {
                        rebuyText = "未启用";
                    }
                    else if (target.RemainingQuantity <= 0)
                    {
                        rebuyText = "已完成";
                    }
                    else
                    {
                        rebuyText = "待回补 " + target.RemainingQuantity.ToString() + " 股";
                    }

                    int sellRowIndex = _tradeSellGrid.Rows.Add(
                        item.TradedAt.ToString("yyyy-MM-dd HH:mm"),
                        BuildTradeStockText(item.Name, item.Code),
                        AppResources.FormatPrice(item.Price),
                        item.Quantity.ToString(),
                        AppResources.FormatPrice(item.Amount),
                        AppResources.FormatPrice(item.Fee),
                        realizedProfitText + " / " + rebuyText);
                    _tradeSellGrid.Rows[sellRowIndex].Tag = item.Id;
                }
                else if (item.Kind == TradeKinds.Buy)
                {
                    if (!MatchesTradeStockFilter(buyStockId, item.StockId)) continue;
                    buyRecordCount++;
                    string statusText;
                    if (batch == null)
                    {
                        statusText = "对应持仓缺失";
                    }
                    else if (batch.RemainingQuantity <= 0)
                    {
                        statusText = "已全部卖出";
                    }
                    else
                    {
                        statusText = "剩余 " + batch.RemainingQuantity.ToString() + " 股";
                    }
                    if (item.RebuyAppliedQuantity > 0)
                    {
                        statusText += " · 已回补 " + item.RebuyAppliedQuantity.ToString() + " 股";
                    }

                    int buyRowIndex = _tradeBuyGrid.Rows.Add(
                        item.TradedAt.ToString("yyyy-MM-dd HH:mm"),
                        BuildTradeStockText(item.Name, item.Code),
                        AppResources.FormatPrice(item.Price),
                        item.Quantity.ToString(),
                        AppResources.FormatPrice(item.Amount),
                        AppResources.FormatPrice(item.Fee),
                        statusText);
                    _tradeBuyGrid.Rows[buyRowIndex].Tag = item.Id;
                }
            }

            if (_tradePositionCountLabel != null)
            {
                _tradePositionCountLabel.Text = openCount.ToString() + " 笔持仓";
            }
            if (_tradeBuyCountLabel != null)
            {
                _tradeBuyCountLabel.Text = buyRecordCount.ToString() + " 笔买入";
            }
            if (_tradeSellCountLabel != null)
            {
                _tradeSellCountLabel.Text = sellRecordCount.ToString() + " 笔卖出";
            }
            if (_tradeSummaryLabel != null)
            {
                _tradeSummaryLabel.Text = _tradeLedger.Book.Batches.Count == 0
                    ? "还没有交易记录。可在持仓、买入或卖出区域左上角新增记录。"
                    : "持仓 "
                        + openCount.ToString()
                        + " 笔 / "
                        + holdingQuantity.ToString()
                        + " 股 · 浮动盈亏 "
                        + totalFloatingProfit.ToString("0.00")
                        + " · 累计卖出 "
                        + soldQuantity.ToString()
                        + " 股 · 已实现 "
                        + totalProfit.ToString("0.00")
                        + " · 累计费用 "
                        + totalFees.ToString("0.00")
                        + " · 待回补 "
                        + openRebuyQuantity.ToString()
                        + " 股";
            }
        }

        private void RefreshNotificationGrid()
        {
            if (_notificationGrid == null || _notificationBook == null) return;
            _notificationBook.Normalize();
            _notificationGrid.Rows.Clear();

            string kind = SelectedNotificationType();
            DateTime today = MarketClock.Now().Date;
            int days = SelectedNotificationDays();
            string search = _notificationSearch == null
                ? string.Empty
                : _notificationSearch.Text.Trim();
            List<NotificationRecord> records =
                new List<NotificationRecord>(_notificationBook.Records);
            records.Sort(delegate(NotificationRecord a, NotificationRecord b)
            {
                if (a == null || b == null) return 0;
                return b.TriggeredAt.CompareTo(a.TriggeredAt);
            });

            for (int i = 0; i < records.Count; i++)
            {
                NotificationRecord item = records[i];
                if (item == null) continue;
                if (!string.IsNullOrEmpty(kind)
                    && !string.Equals(item.Type, kind, StringComparison.Ordinal))
                {
                    continue;
                }
                if (days > 0 && item.TriggeredAt.Date < today.AddDays(-(days - 1))) continue;
                if (days > 0 && item.TriggeredAt.Date > today) continue;
                if (search.Length > 0
                    && (item.Code ?? string.Empty).IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0
                    && (item.Name ?? string.Empty).IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                string stock = string.IsNullOrEmpty(item.Name)
                    ? item.Code
                    : item.Name + Environment.NewLine + item.Code;
                string content = item.Title;
                if (!string.IsNullOrEmpty(item.Body))
                {
                    content += " · " + item.Body.Replace(Environment.NewLine, "；");
                }
                int rowIndex = _notificationGrid.Rows.Add(
                    item.TriggeredAt.ToString("yyyy-MM-dd HH:mm:ss"),
                    NotificationTypes.Display(item.Type),
                    stock,
                    item.Price > 0m ? AppResources.FormatPrice(item.Price) : "--",
                    item.TargetPrice > 0m ? AppResources.FormatPrice(item.TargetPrice) : "--",
                    item.Quantity > 0 ? item.Quantity.ToString() : "--",
                    content);
                _notificationGrid.Rows[rowIndex].Tag = item.Id;
            }
        }

        private void NotificationGrid_CellMouseDown(
            object sender,
            DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
            _notificationGrid.ClearSelection();
            _notificationGrid.Rows[e.RowIndex].Selected = true;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = AppResources.Font(9F, FontStyle.Regular);
            menu.Items.Add("删除记录", null, delegate
            {
                DeleteNotificationRecord(
                    Convert.ToString(_notificationGrid.Rows[e.RowIndex].Tag));
            });
            menu.Show(
                new Point(Cursor.Position.X + AppResources.S(8), Cursor.Position.Y + 4));
        }

        private void DeleteNotificationRecord(string recordId)
        {
            if (string.IsNullOrEmpty(recordId)
                || _notificationBook == null
                || _notificationStore == null)
            {
                return;
            }

            int removed = 0;
            for (int i = _notificationBook.Records.Count - 1; i >= 0; i--)
            {
                NotificationRecord item = _notificationBook.Records[i];
                if (item != null
                    && string.Equals(item.Id, recordId, StringComparison.Ordinal))
                {
                    _notificationBook.Records.RemoveAt(i);
                    removed++;
                }
            }
            if (removed == 0) return;

            try
            {
                _notificationStore.Save(_notificationBook);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    "通知记录删除失败：" + ex.Message,
                    "通知记录",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            RefreshNotificationGrid();
        }

        private string SelectedNotificationType()
        {
            if (_notificationTypeFilter == null || _notificationTypeFilter.SelectedIndex <= 0)
            {
                return string.Empty;
            }
            if (_notificationTypeFilter.SelectedIndex == 1) return NotificationTypes.StockThreshold;
            if (_notificationTypeFilter.SelectedIndex == 2) return NotificationTypes.SellTarget;
            if (_notificationTypeFilter.SelectedIndex == 3) return NotificationTypes.BuyTarget;
            if (_notificationTypeFilter.SelectedIndex == 4) return NotificationTypes.DailySummary;
            return string.Empty;
        }

        private int SelectedNotificationDays()
        {
            if (_notificationDateFilter == null) return 0;
            if (_notificationDateFilter.SelectedIndex == 1) return 1;
            if (_notificationDateFilter.SelectedIndex == 2) return 7;
            if (_notificationDateFilter.SelectedIndex == 3) return 30;
            return 0;
        }

        private void NotificationFilter_Changed(object sender, EventArgs e)
        {
            RefreshNotificationGrid();
        }

        private void NotificationGrid_CellFormatting(
            object sender,
            DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string column = _notificationGrid.Columns[e.ColumnIndex].Name;
            if (column != "type") return;
            string type = Convert.ToString(e.Value);
            e.CellStyle.ForeColor = type == "卖出目标"
                ? AppResources.Down
                : type == "买入目标"
                    ? AppResources.Accent
                    : type == "股票阈值"
                        ? AppResources.Up
                        : AppResources.Text;
            e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
        }

        private void RecordDeliveredNotification(NotificationRecord record)
        {
            if (record == null || _notificationStore == null || _notificationBook == null) return;
            _notificationBook.Normalize();
            _notificationBook.Records.Insert(0, record);
            while (_notificationBook.Records.Count > 5000)
            {
                _notificationBook.Records.RemoveAt(_notificationBook.Records.Count - 1);
            }
            try
            {
                _notificationStore.Save(_notificationBook);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("Notification history save failed: " + ex.Message);
            }
            RefreshNotificationGrid();
        }

        private static string BuildTradeStockText(string name, string code)
        {
            string display = string.IsNullOrEmpty(name) ? code : name;
            return display + Environment.NewLine + code;
        }

        private void RefreshTimeline()
        {
            if (_timeline == null) return;

            DateTime today = MarketClock.Now().Date;
            List<TriggerRecord> todayRecords = new List<TriggerRecord>();
            for (int i = 0; i < _state.History.Count; i++)
            {
                TriggerRecord item = _state.History[i];
                if (item != null && item.TriggeredAt.Date == today) todayRecords.Add(item);
            }
            todayRecords.Sort(delegate(TriggerRecord a, TriggerRecord b)
            {
                return b.TriggeredAt.CompareTo(a.TriggeredAt);
            });
            _timeline.SetItems(todayRecords, todayRecords.Count);
        }

        private void RefreshStockGrid()
        {
            string selectedId = null;
            if (_stockGrid.SelectedRows.Count > 0)
            {
                selectedId = Convert.ToString(_stockGrid.SelectedRows[0].Tag);
            }

            _stockGrid.Rows.Clear();
            for (int i = 0; i < _state.Stocks.Count; i++)
            {
                StockConfig stock = _state.Stocks[i];
                Quote quote = _monitor.GetQuote(stock.Id);
                StockRuntimeState runtime = _state.GetRuntime(stock.Id, MarketClock.TodayKey());

                decimal change = quote != null && quote.IsValid
                    ? CalculateChange(stock, quote)
                    : (quote != null ? quote.ChangePercent : 0m);
                decimal basePrice = ResolveDisplayBase(stock, quote);

                int index = _stockGrid.Rows.Add(
                    BuildStockName(stock),
                    quote == null || !quote.IsValid ? "--" : AppResources.FormatPrice(quote.Price),
                    quote == null || !quote.IsValid ? "--" : AppResources.FormatPercent(change),
                    quote == null || quote.Open <= 0m ? "--" : AppResources.FormatPrice(quote.Open),
                    basePrice > 0m ? AppResources.FormatPrice(basePrice) : "--",
                    BuildRuntimeStatus(stock, quote, change, runtime),
                    quote == null ? "--" : AppResources.FormatTime(quote.Timestamp));

                _stockGrid.Rows[index].Tag = stock.Id;
            }

            bool empty = _state.Stocks.Count == 0;
            _emptyPanel.Visible = empty;
            _stockGrid.Visible = !empty;
            if (empty) _emptyPanel.BringToFront();

            if (!string.IsNullOrEmpty(selectedId))
            {
                SelectStock(selectedId);
            }
            else if (_stockGrid.Rows.Count > 0)
            {
                SelectStock(Convert.ToString(_stockGrid.Rows[0].Tag));
            }
            RefreshDetailPanel();
        }

        private void RefreshDetailPanel()
        {
            if (_detailNameLabel == null) return;

            StockConfig stock = GetSelectedStock();
            if (stock == null)
            {
                _detailNameLabel.Text = "请选择股票";
                _detailCodeLabel.Text = "--";
                _detailPriceLabel.Text = "--";
                _detailPriceLabel.ForeColor = AppResources.Muted;
                _detailChangeLabel.Text = "--";
                _detailChangeLabel.ForeColor = AppResources.Muted;
                _detailStatusPill.Text = "等待行情";
                _detailStatusPill.PillColor = AppResources.FieldBackground;
                _detailStatusPill.ForeColor = AppResources.Muted;
                _detailBaseLabel.Text = "--";
                _detailChangeValueLabel.Text = "--";
                _detailUpLabel.Text = "--";
                _detailDownLabel.Text = "--";
                _detailResetLabel.Text = "--";
                _detailFreshnessLabel.Text = "--";
                _detailCooldownLabel.Text = "--";
                _detailQuietLabel.Text = "--";
                _detailChart.SetQuotes(null, 0m);
                LayoutDetailStatus();
                return;
            }

            Quote quote = _monitor.GetQuote(stock.Id);
            StockRuntimeState runtime = _state.GetRuntime(stock.Id, MarketClock.TodayKey());
            decimal change = quote != null && quote.IsValid
                ? CalculateChange(stock, quote)
                : 0m;
            decimal basePrice = ResolveDisplayBase(stock, quote);
            string status = BuildRuntimeStatus(stock, quote, change, runtime);
            Color statusColor = ResolveDetailStatusColor(stock, quote, change, status);

            _detailNameLabel.Text = string.IsNullOrEmpty(stock.Name) ? stock.Code : stock.Name;
            _detailCodeLabel.Text = stock.Symbol + " · " + MarketNames.Display(stock.Market);
            _detailStatusPill.Text = status;
            _detailStatusPill.PillColor = BlendColor(statusColor, AppResources.Surface, 0.13f);
            _detailStatusPill.ForeColor = statusColor;
            LayoutDetailStatus();

            if (quote != null && quote.IsValid)
            {
                _detailPriceLabel.Text = AppResources.FormatPrice(quote.Price);
                _detailPriceLabel.ForeColor = AppResources.ChangeColor(change);
                decimal amount = basePrice > 0m ? quote.Price - basePrice : 0m;
                string arrow = change > 0m ? "↑ +" : (change < 0m ? "↓ " : string.Empty);
                _detailChangeLabel.Text = amount == 0m
                    ? AppResources.FormatPercent(change)
                    : arrow + amount.ToString("0.00") + "   " + AppResources.FormatPercent(change);
                _detailChangeLabel.ForeColor = AppResources.ChangeColor(change);
            }
            else
            {
                _detailPriceLabel.Text = "--";
                _detailPriceLabel.ForeColor = AppResources.Muted;
                _detailChangeLabel.Text = quote == null ? "等待行情" : (quote.Error ?? "行情异常");
                _detailChangeLabel.ForeColor = AppResources.Muted;
            }

            _detailBaseLabel.Text = basePrice > 0m ? AppResources.FormatPrice(basePrice) : "--";
            _detailChangeValueLabel.Text = quote != null && quote.IsValid
                ? AppResources.FormatPercent(change)
                : "--";
            _detailChangeValueLabel.ForeColor = AppResources.ChangeColor(change);
            _detailUpLabel.Text = "+" + stock.UpThreshold.ToString("0.00") + "%";
            _detailUpLabel.ForeColor = AppResources.Up;
            _detailDownLabel.Text = "-" + stock.DownThreshold.ToString("0.00") + "%";
            _detailDownLabel.ForeColor = AppResources.Down;
            _detailResetLabel.Text = stock.ResetMargin.ToString("0.00") + "%";
            _detailCooldownLabel.Text = _state.Settings.AlertCooldownSeconds.ToString() + " 秒";
            _detailQuietLabel.Text = _state.Settings.QuietHoursEnabled
                ? _state.Settings.QuietHoursStart + "–" + _state.Settings.QuietHoursEnd
                : "未启用";

            int todayCount = 0;
            TriggerRecord latest = null;
            DateTime today = MarketClock.Now().Date;
            for (int i = 0; i < _state.History.Count; i++)
            {
                TriggerRecord item = _state.History[i];
                if (item.TriggeredAt.Date != today) continue;
                todayCount++;
                if (latest == null || item.TriggeredAt > latest.TriggeredAt) latest = item;
            }
            _detailTodayLabel.Text = latest == null
                ? "今天还没有触发记录"
                : "今日触发 " + todayCount.ToString() + " 次 · 最近 "
                    + latest.TriggeredAt.ToString("HH:mm") + " "
                    + latest.StockName + " " + AppResources.FormatPercent(latest.ChangePercent);

            if (quote == null || quote.Timestamp == DateTime.MinValue)
            {
                _detailFreshnessLabel.Text = "等待行情";
                _detailFreshnessLabel.ForeColor = AppResources.Muted;
            }
            else
            {
                DateTime now = MarketClock.Now();
                int age = Math.Max(0, (int)(now - quote.Timestamp).TotalSeconds);
                bool fresh = MarketClock.IsQuoteFresh(
                    quote,
                    now,
                    TimeSpan.FromSeconds(_state.Settings.StaleQuoteSeconds));

                if (!fresh && !MarketClock.IsTradingSession(now))
                {
                    // Outside the session every quote is "stale" by design; the
                    // useful information is the market state, not a huge age.
                    _detailFreshnessLabel.Text = MarketClock.GetSessionText(now)
                        + " · " + AppResources.FormatTime(quote.Timestamp);
                    _detailFreshnessLabel.ForeColor = AppResources.Muted;
                }
                else
                {
                    _detailFreshnessLabel.Text = age.ToString() + " 秒";
                    _detailFreshnessLabel.ForeColor = fresh ? AppResources.Text : AppResources.Up;
                }
            }

            _detailChart.SetQuotes(_monitor.GetQuoteHistory(stock.Id), basePrice);
        }

        private void LayoutDetailStatus()
        {
            if (_detailStatusPill == null) return;
            Control parent = _detailStatusPill.Parent;
            if (parent == null) return;
            _detailStatusPill.Left = Math.Max(
                AppResources.S(16),
                parent.ClientSize.Width - _detailStatusPill.Width - AppResources.S(16));
        }

        private Color ResolveDetailStatusColor(
            StockConfig stock,
            Quote quote,
            decimal change,
            string status)
        {
            if (!stock.Enabled) return AppResources.Muted;
            if (quote == null) return AppResources.Muted;
            if (!quote.IsValid) return AppResources.Up;
            if (status.StartsWith("行情陈旧", StringComparison.Ordinal)) return AppResources.Up;
            if (change > stock.UpThreshold) return AppResources.Up;
            if (change < -stock.DownThreshold) return AppResources.Down;
            return AppResources.Down;
        }

        private static Color BlendColor(Color foreground, Color background, float foregroundAmount)
        {
            float amount = Math.Max(0f, Math.Min(1f, foregroundAmount));
            return Color.FromArgb(
                (int)Math.Round(foreground.R * amount + background.R * (1f - amount)),
                (int)Math.Round(foreground.G * amount + background.G * (1f - amount)),
                (int)Math.Round(foreground.B * amount + background.B * (1f - amount)));
        }

        private void RefreshStats()
        {
            _stockCountLabel.Text = _state.Stocks.Count.ToString();
            int todayTriggers = _state.History.Count(delegate(TriggerRecord item)
            {
                return item.TriggeredAt.Date == MarketClock.Now().Date;
            });
            _triggerCountLabel.Text = todayTriggers.ToString();
            _updateLabel.Text = _monitor.LastFetchAt == DateTime.MinValue
                ? "--"
                : AppResources.FormatTime(_monitor.LastFetchAt);
            if (_stockListTitleLabel != null)
            {
                _stockListTitleLabel.Text = "自选 " + _state.Stocks.Count.ToString() + " 只";
            }
            if (_indexStrip != null)
            {
                _indexStrip.SetQuotes(_monitor.GetIndexQuotes());
            }
            _providerLabel.Text = _monitor.ProviderName;
            RefreshDataHealth();
            _monitorButton.Text = _state.Settings.MonitoringEnabled ? "暂停监控" : "继续监控";
            SetButtonGlyph(
                _monitorButton,
                _state.Settings.MonitoringEnabled ? AppGlyph.Pause : AppGlyph.Play,
                AppResources.HeaderText);

            DateTime now = MarketClock.Now();
            UpdateSessionPill(now);
            UpdateSessionHint(now);
            UpdateStatusDisplay(_monitor.StatusMessage);
            _tray.Text = _state.Settings.MonitoringEnabled ? "股票涨跌提醒 · 监控中" : "股票涨跌提醒 · 已暂停";
        }

        private void UpdateSessionPill(DateTime now)
        {
            if (_sessionLabel == null) return;

            bool session = MarketClock.IsTradingSession(now);
            bool quiet = AlertPolicy.IsQuietTime(_state.Settings, now);
            string clock = _headerCompact ? string.Empty : " · " + now.ToString("HH:mm:ss");

            if (quiet)
            {
                _sessionLabel.Text = "免打扰" + clock;
            }
            else if (session)
            {
                _sessionLabel.Text = (_state.Settings.MonitoringEnabled ? "交易中" : "已暂停") + clock;
            }
            else
            {
                _sessionLabel.Text = MarketClock.GetSessionText(now);
            }

            _sessionLabel.PillColor = quiet
                ? Color.FromArgb(82, 61, 26)
                : (session && _state.Settings.MonitoringEnabled
                    ? Color.FromArgb(30, 77, 61)
                    : Color.FromArgb(31, 41, 55));
            _sessionLabel.ForeColor = quiet
                ? Color.FromArgb(245, 196, 108)
                : (session && _state.Settings.MonitoringEnabled
                    ? Color.FromArgb(126, 240, 184)
                    : AppResources.HeaderMuted);
        }

        // The update clock moves into the status bar when the header runs in
        // compact mode, so narrowing the window never hides it completely.
        private void UpdateSessionHint(DateTime now)
        {
            if (_sessionHintLabel == null) return;

            string text = "下一时段：" + MarketClock.GetNextSessionText(now);
            if (_headerCompact)
            {
                string update = _monitor.LastFetchAt == DateTime.MinValue
                    ? "--"
                    : AppResources.FormatTime(_monitor.LastFetchAt);
                text += " · 行情 " + update;
            }
            _sessionHintLabel.Text = text;
        }

        private void UpdateHeaderDensity()
        {
            if (_updateMetric == null) return;

            float scale = AppResources.ScaleFactor > 0f ? AppResources.ScaleFactor : 1f;
            int logicalWidth = (int)Math.Round(ClientSize.Width / scale);
            bool compact = logicalWidth < 1340;
            if (compact == _headerCompact) return;

            _headerCompact = compact;
            _updateMetric.Visible = !compact;
            UpdateSessionPill(MarketClock.Now());
            RefreshDataHealth();
            UpdateSessionHint(MarketClock.Now());
        }

        private static void SetButtonGlyph(Button button, AppGlyph glyph, Color color)
        {
            Image old = button.Image;
            button.Image = UiIconFactory.Create(glyph, color);
            if (old != null) old.Dispose();
        }

        private void RefreshDataHealth()
        {
            if (_headerHealthPill == null) return;

            if (_state.Stocks.Count == 0)
            {
                SetHeaderHealthNeutral("暂无监控");
                _toolTip.SetToolTip(_headerHealthPill, "没有监控股票，添加后开始获取行情");
                return;
            }

            if (_monitor.LastFetchAt == DateTime.MinValue)
            {
                SetHeaderHealthNeutral("等待行情");
                _toolTip.SetToolTip(_headerHealthPill, "尚未取得行情");
                return;
            }

            string provider = ShortProviderName(_monitor.ProviderName);
            string text;
            string full;
            bool healthy;

            if (_monitor.ConsecutiveFailures > 0)
            {
                string failed = "行情异常 · " + _monitor.ConsecutiveFailures.ToString() + " 次失败";
                text = _headerCompact ? "行情异常" : failed;
                full = failed;
                healthy = false;
            }
            else if (_monitor.IsDataStale)
            {
                DateTime now = MarketClock.Now();
                if (!MarketClock.IsTradingSession(now))
                {
                    string closed = MarketClock.GetSessionText(now);
                    text = _headerCompact
                        ? closed
                        : closed + " · " + AppResources.FormatTime(_monitor.LastFetchAt);
                    full = text;
                    healthy = true;
                }
                else
                {
                    int age = Math.Max(0, _monitor.DataAgeSeconds);
                    string stale = "数据陈旧 · " + age.ToString() + " 秒前";
                    text = _headerCompact ? "数据陈旧" : stale;
                    full = stale;
                    healthy = false;
                }
            }
            else
            {
                int age = Math.Max(0, _monitor.DataAgeSeconds);
                text = provider + " · 正常" + (_headerCompact ? string.Empty : " · " + age.ToString() + " 秒前");
                full = provider + " · 正常 · " + age.ToString() + " 秒前";
                healthy = true;
            }

            SetHeaderHealth(text, healthy);
            string tip = full;
            if (!string.IsNullOrEmpty(_monitor.StatusMessage))
            {
                tip += Environment.NewLine + _monitor.StatusMessage;
            }
            _toolTip.SetToolTip(_headerHealthPill, tip);
        }

        private void SetHeaderHealthNeutral(string text)
        {
            _headerHealthPill.Text = text;
            _headerHealthPill.PillColor = Color.FromArgb(31, 41, 55);
            _headerHealthPill.ForeColor = AppResources.HeaderMuted;
            _headerHealthPill.PillBorderColor = Color.FromArgb(55, 65, 81);
            _headerHealthPill.DrawPillBorder = true;
        }

        private static string ShortProviderName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "行情";
            if (name.StartsWith("AKShare", StringComparison.Ordinal)) return "AKShare";
            if (name == "免费公开行情源") return "公开行情";
            if (name == "演示数据") return "演示";
            if (name == "腾讯行情") return "腾讯";
            return name;
        }

        private void SetHeaderHealth(string text, bool healthy)
        {
            _headerHealthPill.Text = text;
            _headerHealthPill.PillColor = healthy
                ? Color.FromArgb(28, 48, 42)
                : Color.FromArgb(58, 35, 39);
            _headerHealthPill.ForeColor = healthy
                ? Color.FromArgb(126, 240, 184)
                : Color.FromArgb(255, 142, 142);
            _headerHealthPill.PillBorderColor = healthy
                ? Color.FromArgb(45, 76, 63)
                : Color.FromArgb(91, 51, 58);
            _headerHealthPill.DrawPillBorder = true;
        }

        private static decimal CalculateChange(StockConfig stock, Quote quote)
        {
            decimal basePrice = ResolveDisplayBase(stock, quote);
            if (basePrice <= 0m) return quote.ChangePercent;
            return (quote.Price / basePrice - 1m) * 100m;
        }

        private static decimal ResolveDisplayBase(StockConfig stock, Quote quote)
        {
            if (stock.CustomBaseEnabled
                && stock.CustomBasePrice > 0m
                && stock.CustomBaseDate == MarketClock.TodayKey())
            {
                return stock.CustomBasePrice;
            }
            if (quote != null && quote.PreviousClose > 0m) return quote.PreviousClose;
            return 0m;
        }

        private static string BuildStockName(StockConfig stock)
        {
            string name = string.IsNullOrEmpty(stock.Name) ? stock.Code : stock.Name;
            return name + Environment.NewLine + stock.Symbol;
        }

        private string BuildRuntimeStatus(StockConfig stock, Quote quote, decimal change, StockRuntimeState runtime)
        {
            if (!stock.Enabled) return "已停用";
            if (quote == null) return "等待行情";
            if (!quote.IsValid) return string.IsNullOrEmpty(quote.Error) ? "行情异常" : quote.Error;
            DateTime now = MarketClock.Now();
            if (!MarketClock.IsQuoteFresh(
                quote,
                now,
                TimeSpan.FromSeconds(_state.Settings.StaleQuoteSeconds)))
            {
                if (!MarketClock.IsTradingSession(now))
                {
                    return MarketClock.GetSessionText(now);
                }
                int age = quote.Timestamp == DateTime.MinValue
                    ? -1
                    : Math.Max(0, (int)(now - quote.Timestamp).TotalSeconds);
                return age < 0 ? "行情时间未知" : "行情陈旧 " + age.ToString() + " 秒";
            }
            if (change > stock.UpThreshold)
            {
                return "上涨已通知 " + runtime.Up.NotificationCount.ToString() + " 次";
            }
            if (change < -stock.DownThreshold)
            {
                return "下跌已通知 " + runtime.Down.NotificationCount.ToString() + " 次";
            }
            return "监控中";
        }

        private static string ReasonText(TriggerRecord item)
        {
            string reason = item == null ? string.Empty : item.Reason;
            string text;
            if (reason == "threshold") text = "首次突破";
            else if (reason == "level") text = "新增 1% 档位";
            else if (reason == "startup") text = "启动即时检查";
            else text = reason;

            if (item == null || string.IsNullOrEmpty(item.SuppressedReason)) return text;
            if (item.SuppressedReason == AlertPolicy.QuietHoursReason) return text + "（免打扰）";
            if (item.SuppressedReason == AlertPolicy.CooldownReason) return text + "（冷却中）";
            return text + "（" + item.SuppressedReason + "）";
        }

        private void StockGrid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string column = _stockGrid.Columns[e.ColumnIndex].Name;
            if (column != "change" && column != "price") return;

            DataGridViewRow row = _stockGrid.Rows[e.RowIndex];
            string priceText = Convert.ToString(row.Cells["price"].Value);
            decimal price;
            if (!decimal.TryParse(priceText, out price))
            {
                e.CellStyle.ForeColor = AppResources.Muted;
                return;
            }

            string changeText = Convert.ToString(row.Cells["change"].Value).Replace("%", string.Empty).Replace("+", string.Empty);
            decimal change;
            if (!decimal.TryParse(changeText, out change))
            {
                return;
            }
            e.CellStyle.ForeColor = AppResources.ChangeColor(change);
            e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
        }

        private void Monitor_TriggerRaised(object sender, TriggerEventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new MethodInvoker(delegate { Monitor_TriggerRaised(sender, e); }));
                return;
            }

            TriggerRecord record = e.Record;
            _pendingNotificationStockId = record.StockId;
            _pendingNotificationTradeStockId = null;
            _pendingSummaryView = false;
            string title = record.StockName + " " + AppResources.DirectionText(record.Direction)
                + " " + record.ChangePercent.ToString("0.00") + "%";
            string body = "当前价格 " + AppResources.FormatPrice(record.Price);

            _tray.ShowBalloonTip(6000, title, body, ToolTipIcon.Info);
            NotificationRecord notification = new NotificationRecord();
            notification.Type = NotificationTypes.StockThreshold;
            notification.Title = title;
            notification.Body = body;
            notification.StockId = record.StockId;
            notification.Code = record.StockCode;
            notification.Name = record.StockName;
            notification.Price = record.Price;
            notification.TriggeredAt = record.TriggeredAt;
            RecordDeliveredNotification(notification);
            if (_state.Settings.SoundEnabled)
            {
                SystemSounds.Exclamation.Play();
            }

            _tray.Text = "股票涨跌提醒 · 刚刚触发";
            EnsureTrayIconVisible();
            ShowAlertBanner(title + " · " + body, 30);
            AppLogger.Info("Notification shown: " + title + " " + body);
            RefreshAll();
        }

        private void Monitor_DailySummaryRaised(object sender, DailySummaryEventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new MethodInvoker(delegate { Monitor_DailySummaryRaised(sender, e); }));
                return;
            }

            DailySummaryReport report = e.Report;
            _pendingNotificationStockId = null;
            _pendingNotificationTradeStockId = null;
            _pendingSummaryView = true;

            _tray.ShowBalloonTip(8000, report.Title, report.Body, ToolTipIcon.Info);
            NotificationRecord notification = new NotificationRecord();
            notification.Type = NotificationTypes.DailySummary;
            notification.Title = report.Title;
            notification.Body = report.Body;
            notification.TriggeredAt = MarketClock.Now();
            RecordDeliveredNotification(notification);
            if (_state.Settings.SoundEnabled)
            {
                SystemSounds.Exclamation.Play();
            }

            _tray.Text = "股票涨跌提醒 · 收盘汇总";
            EnsureTrayIconVisible();
            ShowAlertBanner(report.ShortText, 60);
            RefreshAll();
        }

        private void Monitor_SnapshotUpdated(object sender, MonitorSnapshotEventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new MethodInvoker(delegate { Monitor_SnapshotUpdated(sender, e); }));
                return;
            }

            UpdateStatusDisplay(e.IsFetching ? "正在刷新行情..." : e.StatusMessage);
            if (!e.IsFetching)
            {
                RefreshAll();
            }
        }

        private void Monitor_IndexQuotesUpdated(object sender, EventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new MethodInvoker(delegate { Monitor_IndexQuotesUpdated(sender, e); }));
                return;
            }

            if (_indexStrip != null)
            {
                _indexStrip.SetQuotes(_monitor.GetIndexQuotes());
            }
        }

        private void Monitor_TradeReminderRaised(object sender, TradeReminderEventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new MethodInvoker(delegate { Monitor_TradeReminderRaised(sender, e); }));
                return;
            }

            TradeReminderGroup group = e.Group;
            string title = group.Name + " 达到卖出目标";
            string body = BuildTradeReminderBody(group);
            _pendingNotificationStockId = null;
            _pendingNotificationTradeStockId = group.StockId;
            _pendingSummaryView = false;

            _tray.ShowBalloonTip(8000, title, body, ToolTipIcon.Info);
            NotificationRecord notification = new NotificationRecord();
            notification.Type = NotificationTypes.SellTarget;
            notification.Title = title;
            notification.Body = body;
            notification.StockId = group.StockId;
            notification.Code = group.Code;
            notification.Name = group.Name;
            notification.Price = group.Price;
            notification.TargetPrice = group.Decisions.Count > 0
                ? group.Decisions[0].TargetPrice
                : 0m;
            notification.Quantity = group.TotalQuantity;
            notification.TriggeredAt = e.Record.TriggeredAt;
            RecordDeliveredNotification(notification);
            if (_state.Settings.SoundEnabled) SystemSounds.Exclamation.Play();
            _tray.Text = "股票涨跌提醒 · 卖出目标";
            ShowAlertBanner(title + " · " + body.Replace(Environment.NewLine, "；"), 45);
            AppLogger.Info("Trade target notification: " + title + " " + body.Replace(Environment.NewLine, " | "));
            RefreshAll();
        }

        private void Monitor_BuyTargetReminderRaised(
            object sender,
            BuyTargetReminderEventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new MethodInvoker(delegate
                {
                    Monitor_BuyTargetReminderRaised(sender, e);
                }));
                return;
            }

            BuyTargetReminderGroup group = e.Group;
            string title = group.Name + " 达到买入目标";
            string body = BuildBuyTargetReminderBody(group);
            _pendingNotificationStockId = null;
            _pendingNotificationTradeStockId = group.StockId;
            _pendingSummaryView = false;

            _tray.ShowBalloonTip(8000, title, body, ToolTipIcon.Info);
            NotificationRecord notification = new NotificationRecord();
            notification.Type = NotificationTypes.BuyTarget;
            notification.Title = title;
            notification.Body = body;
            notification.StockId = group.StockId;
            notification.Code = group.Code;
            notification.Name = group.Name;
            notification.Price = group.Price;
            notification.TargetPrice = group.Decisions.Count > 0
                ? group.Decisions[0].TargetPrice
                : 0m;
            notification.Quantity = group.TotalQuantity;
            notification.TriggeredAt = e.Record.TriggeredAt;
            RecordDeliveredNotification(notification);

            if (_state.Settings.SoundEnabled) SystemSounds.Exclamation.Play();
            _tray.Text = "股票涨跌提醒 · 买入目标";
            ShowAlertBanner(title + " · " + body.Replace(Environment.NewLine, "；"), 45);
            AppLogger.Info("Buy target notification: " + title + " "
                + body.Replace(Environment.NewLine, " | "));
            RefreshAll();
        }

        private static string BuildBuyTargetReminderBody(BuyTargetReminderGroup group)
        {
            string body = "现价 " + AppResources.FormatPrice(group.Price)
                + " · 建议合计买回 " + group.TotalQuantity.ToString() + " 股";
            int count = Math.Min(3, group.Decisions.Count);
            for (int i = 0; i < count; i++)
            {
                RebuyTarget target = group.Decisions[i].Target;
                body += Environment.NewLine
                    + "卖出 " + AppResources.FormatPrice(target.SellPrice)
                    + " · 回补 " + target.TargetPercent.ToString("0.##") + "%"
                    + " · 剩余 " + target.RemainingQuantity.ToString() + " 股";
            }
            if (group.Decisions.Count > count)
            {
                body += Environment.NewLine + "另 "
                    + (group.Decisions.Count - count).ToString() + " 个目标";
            }
            return body;
        }

        private static string BuildTradeReminderBody(TradeReminderGroup group)
        {
            string body = "现价 " + AppResources.FormatPrice(group.Price)
                + " · 建议合计卖出 " + group.TotalQuantity.ToString() + " 股";
            int count = Math.Min(3, group.Decisions.Count);
            for (int i = 0; i < count; i++)
            {
                TradeBatch batch = group.Decisions[i].Batch;
                body += Environment.NewLine
                    + "买入 " + AppResources.FormatPrice(batch.BuyPrice)
                    + " · " + batch.TargetPercent.ToString("0.##") + "%"
                    + " · 剩余 " + batch.RemainingQuantity.ToString() + " 股";
            }
            if (group.Decisions.Count > count)
            {
                body += Environment.NewLine + "另 " + (group.Decisions.Count - count).ToString() + " 个批次";
            }
            return body;
        }

        private void Tray_BalloonTipClicked(object sender, EventArgs e)
        {
            string pendingStockId = _pendingNotificationStockId;
            string pendingTradeStockId = _pendingNotificationTradeStockId;
            bool pendingSummary = _pendingSummaryView;

            _pendingNotificationStockId = null;
            _pendingNotificationTradeStockId = null;
            _pendingSummaryView = false;

            ShowFromTray();
            if (!string.IsNullOrEmpty(pendingStockId))
            {
                SelectPage(StocksTabIndex);
                SelectStock(pendingStockId);
            }
            else if (!string.IsNullOrEmpty(pendingTradeStockId))
            {
                SelectTradeStock(pendingTradeStockId);
            }
            else if (pendingSummary)
            {
                SelectPage(NotificationsTabIndex);
            }
        }

        private void UiTimer_Tick(object sender, EventArgs e)
        {
            DateTime now = MarketClock.Now();
            UpdateSessionPill(now);
            UpdateSessionHint(now);
            if (DateTime.Now >= _alertBannerUntil)
            {
                UpdateStatusDisplay(_monitor.StatusMessage);
                if (_state.Settings.MonitoringEnabled)
                {
                    _tray.Text = "股票涨跌提醒 · 监控中";
                }
            }
        }

        private void ShowAlertBanner(string text, int seconds)
        {
            _alertBannerText = text;
            _alertBannerUntil = DateTime.Now.AddSeconds(seconds);
            UpdateStatusDisplay(_monitor.StatusMessage);
        }

        private void UpdateStatusDisplay(string fallback)
        {
            if (DateTime.Now < _alertBannerUntil && !string.IsNullOrEmpty(_alertBannerText))
            {
                _statusLabel.Text = _alertBannerText;
                _statusLabel.ForeColor = AppResources.HeaderText;
                return;
            }

            _statusLabel.Text = fallback;
            _statusLabel.ForeColor = _monitor.ConsecutiveFailures > 0 || _monitor.IsDataStale
                ? AppResources.Up
                : AppResources.HeaderMuted;
        }

        public void SelectStock(string stockId)
        {
            if (string.IsNullOrEmpty(stockId)) return;
            for (int i = 0; i < _stockGrid.Rows.Count; i++)
            {
                if (Convert.ToString(_stockGrid.Rows[i].Tag) != stockId) continue;
                SelectGridRow(_stockGrid, i, "name");
                break;
            }
        }

        private void SelectTradeStock(string stockId)
        {
            if (string.IsNullOrEmpty(stockId) || _tradeBatchGrid == null) return;
            SelectPage(TradeTabIndex);
            for (int i = 0; i < _tradeBatchGrid.Rows.Count; i++)
            {
                string batchId = Convert.ToString(_tradeBatchGrid.Rows[i].Tag);
                TradeBatch batch = _tradeLedger.GetBatch(batchId);
                if (batch == null
                    || !string.Equals(batch.StockId, stockId, StringComparison.Ordinal))
                {
                    continue;
                }
                SelectGridRow(_tradeBatchGrid, i, "name");
                break;
            }
        }

        private static void SelectGridRow(DataGridView grid, int rowIndex, string cellName)
        {
            if (grid == null
                || grid.IsDisposed
                || rowIndex < 0
                || rowIndex >= grid.Rows.Count)
            {
                return;
            }

            try
            {
                grid.ClearSelection();
                grid.Rows[rowIndex].Selected = true;
                grid.CurrentCell = grid.Rows[rowIndex].Cells[cellName];
                if (grid.IsHandleCreated
                    && grid.Visible
                    && grid.Rows[rowIndex].Visible)
                {
                    grid.FirstDisplayedScrollingRowIndex = rowIndex;
                }
            }
            catch (InvalidOperationException ex)
            {
                // The selected row can be unavailable during tab/DPI layout transitions.
                AppLogger.Warn("Grid row selection skipped: " + ex.Message);
            }
        }

        public void ShowFromTray()
        {
            ReRegisterTrayIcon();
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        private void EnsureTrayIconVisible()
        {
            if (_tray == null || _trayIcon == null) return;
            _tray.Icon = _trayIcon;
            _tray.Text = _state.Settings.MonitoringEnabled
                ? "股票涨跌提醒 · 后台监控中"
                : "股票涨跌提醒 · 已暂停";
            _tray.Visible = true;
        }

        private void ReRegisterTrayIcon()
        {
            if (_tray == null || _trayIcon == null) return;
            try
            {
                _tray.Icon = _trayIcon;
                _tray.Text = _state.Settings.MonitoringEnabled
                    ? "股票涨跌提醒 · 后台监控中"
                    : "股票涨跌提醒 · 已暂停";
                _tray.Visible = true;
                AppLogger.Info("Tray icon registered. Visible=" + _tray.Visible);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("Tray icon registration failed: " + ex.Message);
            }
        }

        private void ExitApplication()
        {
            _allowExit = true;
            _uiTimer.Stop();
            _monitor.Stop();
            _tray.Visible = false;
            Close();
            Application.Exit();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_uiTimer != null) _uiTimer.Dispose();
                if (_tray != null) _tray.Dispose();
                if (_trayMenu != null) _trayMenu.Dispose();
                if (_appIcon != null) _appIcon.Dispose();
                if (_trayIcon != null) _trayIcon.Dispose();
                if (_toolTip != null) _toolTip.Dispose();
                if (_marketData != null) _marketData.Dispose();
                if (_industryData != null) _industryData.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class TradeStockFilterOption
        {
            public string StockId { get; private set; }
            public string Display { get; private set; }

            public TradeStockFilterOption(string stockId, string display)
            {
                StockId = stockId;
                Display = display;
            }

            public override string ToString()
            {
                return Display;
            }
        }

        private static StockConfig CloneStock(StockConfig source)
        {
            StockConfig item = new StockConfig();
            item.Id = source.Id;
            item.Code = source.Code;
            item.Market = source.Market;
            item.Name = source.Name;
            item.Enabled = source.Enabled;
            item.UpThreshold = source.UpThreshold;
            item.DownThreshold = source.DownThreshold;
            item.ResetMargin = source.ResetMargin;
            item.CustomBaseEnabled = source.CustomBaseEnabled;
            item.CustomBasePrice = source.CustomBasePrice;
            item.CustomBaseDate = source.CustomBaseDate;
            item.CreatedAt = source.CreatedAt;
            return item;
        }
    }
}
