using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace StockNotice
{
    public class IndustryPage : UserControl
    {
        private readonly IndustryDataService _service;
        private readonly IndustrySnapshotStore _store;
        private readonly Timer _refreshTimer;
        private ComboBox _dateCombo;
        private Button _refreshButton;
        private Label _statusLabel;
        private FlowLayoutPanel _heatPanel;
        private DataGridView _grid;
        private IndustryHistoryBook _history;
        private IndustryMarketSnapshot _latest;
        private bool _refreshing;
        private bool _updatingDates;

        public IndustryPage(IndustryDataService service, IndustrySnapshotStore store)
        {
            _service = service;
            _store = store;
            _history = store.Load();
            _latest = _history.Snapshots.Count > 0 ? _history.Snapshots[0] : null;

            Dock = DockStyle.Fill;
            BackColor = AppResources.Background;
            BuildInterface();
            PopulateDates();
            ShowSnapshot(_latest);

            _refreshTimer = new Timer();
            _refreshTimer.Interval = 300000;
            _refreshTimer.Tick += RefreshTimer_Tick;
        }

        public void Start()
        {
            _refreshTimer.Start();
            BeginRefresh();
        }

        public void ActivatePage()
        {
            if (_latest == null && !_refreshing) BeginRefresh();
        }

        public async System.Threading.Tasks.Task RefreshNowAsync()
        {
            await RefreshAsync();
        }

        private void BuildInterface()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = AppResources.Background;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(50F)));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(158F)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            Controls.Add(root);

            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Fill;
            toolbar.BackColor = AppResources.Surface;
            toolbar.Padding = AppResources.SPad(12, 7, 12, 7);

            FlowLayoutPanel left = new FlowLayoutPanel();
            left.Dock = DockStyle.Left;
            left.AutoSize = true;
            left.WrapContents = false;
            Label title = new Label();
            title.Text = "申万一级行业";
            title.AutoSize = true;
            title.Font = AppResources.Font(11F, FontStyle.Bold);
            title.ForeColor = AppResources.Text;
            title.Margin = AppResources.SPad(0, 8, 14, 0);
            left.Controls.Add(title);

            _dateCombo = new ComboBox();
            _dateCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _dateCombo.Width = AppResources.S(150);
            _dateCombo.Font = AppResources.Font(9F, FontStyle.Regular);
            _dateCombo.Margin = AppResources.SPad(0, 3, 8, 0);
            _dateCombo.SelectedIndexChanged += DateCombo_SelectedIndexChanged;
            left.Controls.Add(_dateCombo);

            _refreshButton = CreateButton("立即刷新", 102, 32, true, AppGlyph.Refresh);
            _refreshButton.Click += delegate { BeginRefresh(); };
            left.Controls.Add(_refreshButton);
            toolbar.Controls.Add(left);

            _statusLabel = new Label();
            _statusLabel.Dock = DockStyle.Fill;
            _statusLabel.TextAlign = ContentAlignment.MiddleRight;
            _statusLabel.ForeColor = AppResources.Muted;
            _statusLabel.Font = AppResources.Font(8.5F, FontStyle.Regular);
            toolbar.Controls.Add(_statusLabel);
            _statusLabel.BringToFront();
            root.Controls.Add(toolbar, 0, 0);

            RoundedPanel heatCard = new RoundedPanel();
            heatCard.Dock = DockStyle.Fill;
            heatCard.BackColor = AppResources.Surface;
            heatCard.Margin = AppResources.SPad(0, 0, 0, 8);
            heatCard.Padding = new Padding(1);
            TableLayoutPanel heatLayout = new TableLayoutPanel();
            heatLayout.Dock = DockStyle.Fill;
            heatLayout.ColumnCount = 1;
            heatLayout.RowCount = 2;
            heatLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(30F)));
            heatLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            Label heatTitle = new Label();
            heatTitle.Text = "行业热力";
            heatTitle.Dock = DockStyle.Fill;
            heatTitle.TextAlign = ContentAlignment.MiddleLeft;
            heatTitle.Padding = AppResources.SPad(12, 0, 0, 0);
            heatTitle.Font = AppResources.Font(9F, FontStyle.Bold);
            heatTitle.ForeColor = AppResources.Text;
            heatLayout.Controls.Add(heatTitle, 0, 0);
            _heatPanel = new FlowLayoutPanel();
            _heatPanel.Dock = DockStyle.Fill;
            _heatPanel.AutoScroll = true;
            _heatPanel.WrapContents = true;
            _heatPanel.BackColor = AppResources.Surface;
            _heatPanel.Padding = AppResources.SPad(8, 0, 8, 5);
            heatLayout.Controls.Add(_heatPanel, 0, 1);
            heatCard.Controls.Add(heatLayout);
            root.Controls.Add(heatCard, 0, 1);

            RoundedPanel tableCard = new RoundedPanel();
            tableCard.Dock = DockStyle.Fill;
            tableCard.BackColor = AppResources.Surface;
            tableCard.Padding = new Padding(1);
            _grid = CreateGrid();
            AddGridColumn(_grid, "rank", "排名", 6f, true);
            AddGridColumn(_grid, "name", "行业", 14f, false);
            AddGridColumn(_grid, "change", "涨跌幅", 9f, true);
            AddGridColumn(_grid, "breadth", "上涨占比", 10f, true);
            AddGridColumn(_grid, "updown", "上涨 / 下跌", 11f, true);
            AddGridColumn(_grid, "turnover", "成交额", 12f, true);
            AddGridColumn(_grid, "share", "成交额占比", 10f, true);
            AddGridColumn(_grid, "inflow", "主力净流入", 13f, true);
            AddGridColumn(_grid, "signal", "信号", 15f, false);
            _grid.CellFormatting += Grid_CellFormatting;
            tableCard.Controls.Add(_grid);
            root.Controls.Add(tableCard, 0, 2);
        }

        private void RefreshTimer_Tick(object sender, EventArgs e)
        {
            BeginRefresh();
        }

        private async void BeginRefresh()
        {
            if (_refreshing) return;
            await RefreshAsync();
        }

        private async System.Threading.Tasks.Task RefreshAsync()
        {
            if (_refreshing) return;
            _refreshing = true;
            _refreshButton.Enabled = false;
            SetStatus("正在获取申万行业和成份股行情…", AppResources.Muted);
            try
            {
                IndustryMarketSnapshot snapshot = await _service.GetLatestAsync();
                _latest = snapshot;
                if (ShouldPersist(snapshot))
                {
                    _store.Upsert(snapshot, _history);
                }
                PopulateDates();
                ShowSnapshot(snapshot);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("Industry refresh failed: " + ex.Message);
                SetStatus("行业数据获取失败：" + ex.Message, AppResources.Up);
            }
            finally
            {
                _refreshButton.Enabled = true;
                _refreshing = false;
            }
        }

        private bool ShouldPersist(IndustryMarketSnapshot snapshot)
        {
            DateTime now = MarketClock.Now();
            if (!string.Equals(
                snapshot.TradeDate,
                now.ToString("yyyy-MM-dd"),
                StringComparison.Ordinal))
            {
                return true;
            }
            return now.TimeOfDay >= new TimeSpan(15, 5, 0);
        }

        private void PopulateDates()
        {
            _updatingDates = true;
            try
            {
                string selected = _dateCombo.SelectedItem == null
                    ? "最新数据"
                    : Convert.ToString(_dateCombo.SelectedItem);
                _dateCombo.Items.Clear();
                _dateCombo.Items.Add("最新数据");
                for (int i = 0; i < _history.Snapshots.Count; i++)
                {
                    string date = _history.Snapshots[i].TradeDate;
                    if (!_dateCombo.Items.Contains(date)) _dateCombo.Items.Add(date);
                }
                int index = _dateCombo.Items.IndexOf(selected);
                _dateCombo.SelectedIndex = index >= 0 ? index : 0;
            }
            finally
            {
                _updatingDates = false;
            }
        }

        private void DateCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_updatingDates || _dateCombo.SelectedItem == null) return;
            string selected = Convert.ToString(_dateCombo.SelectedItem);
            if (selected == "最新数据")
            {
                ShowSnapshot(_latest);
                return;
            }
            for (int i = 0; i < _history.Snapshots.Count; i++)
            {
                if (string.Equals(
                    _history.Snapshots[i].TradeDate,
                    selected,
                    StringComparison.Ordinal))
                {
                    ShowSnapshot(_history.Snapshots[i]);
                    return;
                }
            }
        }

        private void ShowSnapshot(IndustryMarketSnapshot snapshot)
        {
            _heatPanel.SuspendLayout();
            try
            {
                while (_heatPanel.Controls.Count > 0)
                {
                    Control control = _heatPanel.Controls[0];
                    _heatPanel.Controls.RemoveAt(0);
                    control.Dispose();
                }
                _grid.Rows.Clear();
                if (snapshot == null || snapshot.Sectors == null || snapshot.Sectors.Count == 0)
                {
                    SetStatus("暂无行业数据，点击“立即刷新”获取。", AppResources.Muted);
                    return;
                }
                for (int i = 0; i < snapshot.Sectors.Count; i++)
                {
                    IndustrySectorSnapshot sector = snapshot.Sectors[i];
                    Label tile = new Label();
                    tile.Text = sector.Rank.ToString()
                        + "  " + sector.Name + Environment.NewLine
                        + AppResources.FormatPercent(sector.ChangePercent);
                    tile.Width = AppResources.S(118);
                    tile.Height = AppResources.S(38);
                    tile.Margin = AppResources.SPad(2, 2, 2, 2);
                    tile.TextAlign = ContentAlignment.MiddleCenter;
                    tile.Font = AppResources.Font(8F, FontStyle.Bold);
                    tile.ForeColor = AppResources.ChangeColor(sector.ChangePercent);
                    tile.BackColor = AppResources.Surface;
                    tile.BorderStyle = BorderStyle.FixedSingle;
                    _heatPanel.Controls.Add(tile);

                    int row = _grid.Rows.Add(
                        sector.Rank.ToString(),
                        sector.Name,
                        AppResources.FormatPercent(sector.ChangePercent),
                        FormatBreadth(sector.Breadth),
                        sector.UpCount.ToString() + " / " + sector.DownCount.ToString(),
                        FormatAmount(sector.TurnoverAmount),
                        sector.TurnoverShare.HasValue
                            ? (sector.TurnoverShare.Value * 100m).ToString("0.00") + "%"
                            : "--",
                        sector.MainNetInflow.HasValue
                            ? FormatAmount(sector.MainNetInflow.Value)
                            : "数据不可用",
                        sector.Signals);
                    _grid.Rows[row].Tag = sector;
                }
                string text = snapshot.TradeDate
                    + " · " + snapshot.Source
                    + " · 共 " + snapshot.Sectors.Count.ToString() + " 个行业";
                if (!string.IsNullOrEmpty(snapshot.Warning)) text += " · " + snapshot.Warning;
                SetStatus(text, AppResources.Muted);
            }
            finally
            {
                _heatPanel.ResumeLayout(true);
            }
        }

        private void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string column = _grid.Columns[e.ColumnIndex].Name;
            if (column != "change" && column != "signal") return;
            IndustrySectorSnapshot sector = _grid.Rows[e.RowIndex].Tag as IndustrySectorSnapshot;
            if (sector == null) return;
            if (column == "change")
            {
                e.CellStyle.ForeColor = AppResources.ChangeColor(sector.ChangePercent);
            }
            else if (sector.Signals.IndexOf("假涨", StringComparison.Ordinal) >= 0
                || sector.Signals.IndexOf("分歧", StringComparison.Ordinal) >= 0)
            {
                e.CellStyle.ForeColor = AppResources.Down;
            }
            else if (sector.Signals.IndexOf("真涨", StringComparison.Ordinal) >= 0)
            {
                e.CellStyle.ForeColor = AppResources.Up;
            }
            e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
        }

        private static string FormatBreadth(decimal? breadth)
        {
            return breadth.HasValue
                ? (breadth.Value * 100m).ToString("0.0") + "%"
                : "--";
        }

        private static string FormatAmount(decimal amount)
        {
            decimal absolute = Math.Abs(amount);
            if (absolute >= 100000000m)
            {
                return (amount / 100000000m).ToString("0.00") + " 亿";
            }
            if (absolute >= 10000m)
            {
                return (amount / 10000m).ToString("0.00") + " 万";
            }
            return amount.ToString("0.00");
        }

        private void SetStatus(string text, Color color)
        {
            _statusLabel.Text = text;
            _statusLabel.ForeColor = color;
        }

        private static Button CreateButton(
            string text,
            int width,
            int height,
            bool primary,
            AppGlyph? glyph)
        {
            Button button = new Button();
            button.Text = text;
            button.Width = AppResources.S(width);
            button.Height = AppResources.S(height);
            button.Margin = AppResources.SPad(0, 2, 8, 0);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = AppResources.ButtonBorder;
            button.BackColor = primary ? AppResources.Accent : AppResources.Surface;
            button.ForeColor = primary ? AppResources.OnAccent : AppResources.Text;
            button.Font = AppResources.Font(9F, FontStyle.Bold);
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;
            button.TextImageRelation = TextImageRelation.ImageBeforeText;
            if (glyph.HasValue)
            {
                button.Image = UiIconFactory.Create(
                    glyph.Value,
                    primary ? AppResources.OnAccent : AppResources.Text);
            }
            return button;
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
            grid.ScrollBars = ScrollBars.Vertical;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.ReadOnly = true;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoGenerateColumns = false;
            grid.ColumnHeadersHeight = AppResources.S(36);
            grid.RowTemplate.Height = AppResources.S(38);
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = AppResources.GridHeaderBackground;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = AppResources.Muted;
            grid.ColumnHeadersDefaultCellStyle.Font = AppResources.Font(8.5F, FontStyle.Bold);
            grid.DefaultCellStyle.BackColor = AppResources.Surface;
            grid.DefaultCellStyle.ForeColor = AppResources.Text;
            grid.DefaultCellStyle.Font = AppResources.Font(9F, FontStyle.Regular);
            grid.DefaultCellStyle.SelectionBackColor = AppResources.GridRowSelection;
            grid.DefaultCellStyle.SelectionForeColor = AppResources.Text;
            grid.DefaultCellStyle.Padding = AppResources.SPad(6, 0, 6, 0);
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
            column.DefaultCellStyle.Alignment = numeric
                ? DataGridViewContentAlignment.MiddleRight
                : DataGridViewContentAlignment.MiddleLeft;
            column.HeaderCell.Style.Alignment = column.DefaultCellStyle.Alignment;
            grid.Columns.Add(column);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_refreshTimer != null)
                {
                    _refreshTimer.Stop();
                    _refreshTimer.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}
