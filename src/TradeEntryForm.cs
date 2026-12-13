using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace StockNotice
{
    public class TradeEntryForm : Form
    {
        private readonly MarketDataService _marketData;
        private readonly AppState _state;
        private readonly TradeLedger _ledger;
        private readonly TradeTransaction _existing;
        private readonly string _kind;
        private TextBox _stockTextBox;
        private Label _identifiedLabel;
        private Label _statusLabel;
        private Button _lookupButton;
        private DateTimePicker _tradedAt;
        private NumericUpDown _price;
        private NumericUpDown _quantity;
        private NumericUpDown _fee;
        private NumericUpDown _targetPercent;
        private Label _targetPriceLabel;
        private ComboBox _rebuyTargetCombo;
        private Label _amountLabel;
        private string _identifiedName;
        private string _identifiedCode;

        public TradeExecution Execution { get; private set; }
        public decimal TargetPercent { get; private set; }
        public StockConfig ResolvedStock { get; private set; }
        public string RebuyTargetId { get; private set; }

        public TradeEntryForm(
            MarketDataService marketData,
            AppState state,
            TradeLedger ledger,
            string kind,
            TradeTransaction existing)
        {
            _marketData = marketData;
            _state = state;
            _ledger = ledger;
            _kind = kind;
            _existing = existing;

            Text = GetTitle();
            Icon = AppResources.CreateAppIcon();
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = AppResources.SS(620, 720);
            BackColor = AppResources.Surface;
            Font = AppResources.Font(9F, FontStyle.Regular);

            BuildInterface();
            LoadExisting();
        }

        private void BuildInterface()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(74F)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(62F)));
            Controls.Add(root);

            root.Controls.Add(DialogUi.CreateHeader(
                GetTitle(),
                _kind == TradeKinds.Opening
                    ? "期初持仓用于录入新功能启用前已经持有的股票"
                    : "成交额由价格和数量自动计算，费用按实际金额填写"), 0, 0);

            TableLayoutPanel content = new TableLayoutPanel();
            content.Dock = DockStyle.Fill;
            content.BackColor = AppResources.Background;
            content.ColumnCount = 1;
            content.RowCount = 4;
            content.Padding = AppResources.SPad(22, 16, 22, 6);
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(150F)));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(320F)));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(42F)));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.Controls.Add(content, 0, 1);

            TableLayoutPanel body;
            RoundedPanel stockCard = DialogUi.CreateCard("股票", 150, out body);
            _stockTextBox = CreateTextBox();
            _stockTextBox.CharacterCasing = CharacterCasing.Upper;
            _lookupButton = CreateActionButton("查询");
            _lookupButton.Click += LookupButton_Click;
            DialogUi.AddRow(body, "代码 / 名称", WithTrailingButton(_stockTextBox, _lookupButton), true);

            _identifiedLabel = new Label();
            _identifiedLabel.Dock = DockStyle.Fill;
            _identifiedLabel.TextAlign = ContentAlignment.MiddleLeft;
            _identifiedLabel.ForeColor = AppResources.Muted;
            DialogUi.AddRow(body, "识别结果", _identifiedLabel, true);
            content.Controls.Add(stockCard, 0, 0);

            RoundedPanel tradeCard = DialogUi.CreateCard("成交信息", 320, out body);
            _tradedAt = new DateTimePicker();
            _tradedAt.Format = DateTimePickerFormat.Custom;
            _tradedAt.CustomFormat = "yyyy-MM-dd HH:mm";
            _tradedAt.ShowUpDown = true;
            _tradedAt.Value = DateTime.Now;
            DialogUi.AddRow(body, "成交时间", _tradedAt, true);

            _price = CreateDecimalInput(0.001m, 100000m, 3, 0.01m, 1m);
            _price.ValueChanged += AmountChanged;
            DialogUi.AddRow(body, "成交价格", WithSuffix(_price, "元"), true);

            _quantity = CreateDecimalInput(1m, 100000000m, 0, 100m, 100m);
            if (_kind == TradeKinds.Opening) _quantity.Increment = 1m;
            _quantity.ValueChanged += AmountChanged;
            DialogUi.AddRow(body, "成交数量", WithSuffix(_quantity, "股"), true);

            _fee = CreateDecimalInput(0m, 1000000m, 2, 0.01m, 0m);
            DialogUi.AddRow(body, "总费用", WithSuffix(_fee, "元"), true);

            _targetPercent = CreateDecimalInput(0.01m, 100m, 2, 0.1m, _state.Settings.TradeDefaultTargetPercent);
            _targetPercent.ValueChanged += AmountChanged;
            Control targetEditor = WithSuffix(_targetPercent, "%");
            _targetPriceLabel = new Label();
            _targetPriceLabel.AutoSize = true;
            _targetPriceLabel.TextAlign = ContentAlignment.MiddleLeft;
            _targetPriceLabel.Font = AppResources.Font(9F, FontStyle.Bold);
            _targetPriceLabel.ForeColor = AppResources.Accent;
            _targetPriceLabel.Margin = AppResources.SPad(14, 6, 0, 0);
            ((FlowLayoutPanel)targetEditor).Controls.Add(_targetPriceLabel);
            DialogUi.AddRow(body, "目标涨幅", targetEditor, true);

            if (_kind == TradeKinds.Buy)
            {
                _rebuyTargetCombo = new ComboBox();
                _rebuyTargetCombo.DropDownStyle = ComboBoxStyle.DropDownList;
                _rebuyTargetCombo.Dock = DockStyle.Fill;
                _rebuyTargetCombo.Font = AppResources.Font(9F, FontStyle.Regular);
                DialogUi.AddRow(body, "回补目标", _rebuyTargetCombo, true);
            }

            _amountLabel = new Label();
            _amountLabel.Dock = DockStyle.Fill;
            _amountLabel.TextAlign = ContentAlignment.MiddleRight;
            _amountLabel.Font = AppResources.Font(10F, FontStyle.Bold);
            _amountLabel.ForeColor = AppResources.Text;
            DialogUi.AddRow(body, "成交额", _amountLabel, true);
            content.Controls.Add(tradeCard, 0, 1);

            _statusLabel = new Label();
            _statusLabel.Dock = DockStyle.Fill;
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _statusLabel.ForeColor = AppResources.Muted;
            _statusLabel.Font = AppResources.Font(8.5F, FontStyle.Regular);
            _statusLabel.Text = "输入股票代码或名称后点击“查询”。";
            content.Controls.Add(_statusLabel, 0, 2);

            Button save = DialogUi.CreatePrimaryButton("保存", 88);
            save.Click += SaveButton_Click;
            Button cancel = DialogUi.CreateSecondaryButton("取消", 88);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            root.Controls.Add(DialogUi.CreateFooter(null, save, cancel), 0, 2);

            AcceptButton = save;
            CancelButton = cancel;
            UpdateAmount();
        }

        private string GetTitle()
        {
            if (_existing != null)
            {
                return _kind == TradeKinds.Opening ? "编辑期初持仓" : "编辑买入";
            }
            return _kind == TradeKinds.Opening ? "新增期初持仓" : "新增买入";
        }

        private void LoadExisting()
        {
            if (_existing == null) return;

            ResolvedStock = FindStock(_existing.StockId);
            if (ResolvedStock == null)
            {
                ResolvedStock = new StockConfig();
                ResolvedStock.Id = _existing.StockId;
                ResolvedStock.Code = _existing.Code;
                ResolvedStock.Market = _existing.Market;
                ResolvedStock.Name = _existing.Name;
            }
            _identifiedCode = _existing.Code;
            _identifiedName = _existing.Name;
            _stockTextBox.Text = _existing.Code + " " + _existing.Name;
            _stockTextBox.ReadOnly = true;
            _lookupButton.Enabled = false;
            _identifiedLabel.Text = _existing.Name + " · " + MarketNames.Display(_existing.Market);
            _identifiedLabel.ForeColor = AppResources.Text;
            _tradedAt.Value = _existing.TradedAt;
            _price.Value = Clamp(_existing.Price, _price.Minimum, _price.Maximum);
            _quantity.Value = Clamp(_existing.Quantity, _quantity.Minimum, _quantity.Maximum);
            _fee.Value = Clamp(_existing.Fee, _fee.Minimum, _fee.Maximum);
            _targetPercent.Value = Clamp(
                FindTargetPercent(_existing.BatchId),
                _targetPercent.Minimum,
                _targetPercent.Maximum);
            _statusLabel.Text = "修改已有交易会同步更新对应买入批次的剩余数量。";
            RefreshRebuyTargets();
            UpdateAmount();
        }

        private decimal FindTargetPercent(string batchId)
        {
            if (string.IsNullOrEmpty(batchId)) return _state.Settings.TradeDefaultTargetPercent;
            TradeBatch batch = _ledger.GetBatch(batchId);
            return batch == null
                ? _state.Settings.TradeDefaultTargetPercent
                : batch.TargetPercent;
        }

        private StockConfig FindStock(string stockId)
        {
            for (int i = 0; i < _state.Stocks.Count; i++)
            {
                if (_state.Stocks[i] != null
                    && string.Equals(_state.Stocks[i].Id, stockId, StringComparison.Ordinal))
                {
                    return _state.Stocks[i];
                }
            }
            return null;
        }

        private static Control WithTrailingButton(Control input, Control button)
        {
            Panel row = new Panel();
            row.Dock = DockStyle.Fill;
            row.BackColor = AppResources.Surface;
            input.Dock = DockStyle.Fill;
            button.Dock = DockStyle.Right;
            button.Width = AppResources.S(72);
            button.Margin = Padding.Empty;
            input.Margin = AppResources.SPad(0, 0, 8, 0);
            row.Controls.Add(input);
            row.Controls.Add(button);
            return row;
        }

        private static Control WithSuffix(Control input, string suffix)
        {
            FlowLayoutPanel row = new FlowLayoutPanel();
            row.Dock = DockStyle.Fill;
            row.FlowDirection = FlowDirection.LeftToRight;
            row.WrapContents = false;
            row.BackColor = AppResources.Surface;
            input.Width = AppResources.S(134);
            row.Controls.Add(input);

            Label unit = new Label();
            unit.Text = suffix;
            unit.ForeColor = AppResources.Muted;
            unit.Font = AppResources.Font(9F, FontStyle.Regular);
            unit.AutoSize = true;
            unit.Margin = AppResources.SPad(8, 6, 0, 0);
            row.Controls.Add(unit);
            return row;
        }

        private static TextBox CreateTextBox()
        {
            TextBox textBox = new TextBox();
            textBox.Dock = DockStyle.Fill;
            textBox.Font = AppResources.Font(10F, FontStyle.Regular);
            textBox.BorderStyle = BorderStyle.FixedSingle;
            return textBox;
        }

        private static Button CreateActionButton(string text)
        {
            Button button = new Button();
            button.Text = text;
            button.Dock = DockStyle.Fill;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = AppResources.ButtonBorder;
            button.BackColor = AppResources.FieldBackground;
            button.ForeColor = AppResources.Text;
            button.Font = AppResources.Font(9F, FontStyle.Bold);
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;
            return button;
        }

        private static NumericUpDown CreateDecimalInput(
            decimal minimum,
            decimal maximum,
            int decimalPlaces,
            decimal increment,
            decimal value)
        {
            NumericUpDown input = new NumericUpDown();
            input.Minimum = minimum;
            input.Maximum = maximum;
            input.DecimalPlaces = decimalPlaces;
            input.Increment = increment;
            input.Value = Math.Min(maximum, Math.Max(minimum, value));
            input.Dock = DockStyle.Fill;
            input.Font = AppResources.Font(10F, FontStyle.Regular);
            return input;
        }

        private static decimal Clamp(decimal value, decimal minimum, decimal maximum)
        {
            if (value < minimum) return minimum;
            if (value > maximum) return maximum;
            return value;
        }

        private void AmountChanged(object sender, EventArgs e)
        {
            UpdateAmount();
        }

        private void UpdateAmount()
        {
            if (_amountLabel != null && _price != null && _quantity != null)
            {
                _amountLabel.Text = AppResources.FormatPrice(_price.Value * _quantity.Value);
            }
            UpdateTargetPrice();
        }

        private void UpdateTargetPrice()
        {
            if (_targetPriceLabel == null || _price == null || _targetPercent == null) return;
            decimal targetPrice = _price.Value * (1m + _targetPercent.Value / 100m);
            _targetPriceLabel.Text = "对应目标价 "
                + AppResources.FormatPrice(targetPrice)
                + " 元";
        }

        private async void LookupButton_Click(object sender, EventArgs e)
        {
            string raw = _stockTextBox.Text.Trim();
            if (raw.Length == 0)
            {
                SetStatus("请先输入股票代码或公司名称。", AppResources.Up);
                return;
            }

            SetBusy(true);
            try
            {
                StockConfig probe;
                string error;
                if (MarketDataService.TryNormalizeStock(raw, out probe, out error))
                {
                    await LookupCodeAsync(raw);
                }
                else
                {
                    await SearchByNameAsync(raw);
                }
            }
            catch (Exception ex)
            {
                SetStatus("查询失败：" + ex.Message, AppResources.Up);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async System.Threading.Tasks.Task SearchByNameAsync(string keyword)
        {
            SetStatus("正在按名称搜索 A 股...", AppResources.Muted);
            List<StockCandidate> candidates = await _marketData.SearchAsync(keyword);
            if (candidates.Count == 0)
            {
                SetStatus("没有找到匹配的 A 股，请换关键词或直接输入 6 位代码。", AppResources.Up);
                return;
            }

            StockCandidate chosen = candidates[0];
            if (candidates.Count > 1)
            {
                using (StockPickForm picker = new StockPickForm(candidates, keyword))
                {
                    if (picker.ShowDialog(this) != DialogResult.OK || picker.Selected == null)
                    {
                        SetStatus("已取消选择。", AppResources.Muted);
                        return;
                    }
                    chosen = picker.Selected;
                }
            }

            _stockTextBox.Text = chosen.Code;
            await LookupCodeAsync(chosen.Code);
        }

        private async System.Threading.Tasks.Task LookupCodeAsync(string code)
        {
            SetStatus("正在获取股票行情和名称...", AppResources.Muted);
            Quote quote = await _marketData.LookupAsync(code);
            if (quote == null || !quote.IsValid)
            {
                SetStatus(
                    quote == null || string.IsNullOrEmpty(quote.Error)
                        ? "未查询到行情，请检查代码或网络。"
                        : quote.Error,
                    AppResources.Up);
                return;
            }

            ResolvedStock = FindStockByCode(quote.Code, quote.Market);
            if (ResolvedStock == null)
            {
                ResolvedStock = new StockConfig();
                ResolvedStock.Code = quote.Code;
                ResolvedStock.Market = quote.Market;
                ResolvedStock.Name = quote.Name;
                ResolvedStock.Enabled = true;
                ResolvedStock.UpThreshold = 3.0m;
                ResolvedStock.DownThreshold = 3.0m;
                ResolvedStock.ResetMargin = 0.5m;
            }
            _identifiedCode = quote.Code;
            _identifiedName = quote.Name;
            _stockTextBox.Text = quote.Code;
            _identifiedLabel.Text = quote.Name + " · " + MarketNames.Display(quote.Market);
            _identifiedLabel.ForeColor = AppResources.Text;
            RefreshRebuyTargets();
            SetStatus(
                "已识别，最新价 " + AppResources.FormatPrice(quote.Price) + "。",
                AppResources.Down);
        }

        private StockConfig FindStockByCode(string code, string market)
        {
            for (int i = 0; i < _state.Stocks.Count; i++)
            {
                StockConfig stock = _state.Stocks[i];
                if (stock != null
                    && string.Equals(stock.Code, code, StringComparison.Ordinal)
                    && string.Equals(stock.Market, market, StringComparison.Ordinal))
                {
                    return stock;
                }
            }
            return null;
        }

        private void SetBusy(bool busy)
        {
            _lookupButton.Enabled = !busy && _existing == null;
            _lookupButton.Text = busy ? "查询中" : "查询";
        }

        private void SetStatus(string text, Color color)
        {
            _statusLabel.Text = text;
            _statusLabel.ForeColor = color;
        }

        private void SaveButton_Click(object sender, EventArgs e)
        {
            if (ResolvedStock == null)
            {
                ShowError("请先查询并识别股票。");
                return;
            }
            if (_price.Value <= 0m || _quantity.Value <= 0m)
            {
                ShowError("成交价格和数量必须大于 0。");
                return;
            }
            if (_targetPercent.Value <= 0m)
            {
                ShowError("目标涨幅必须大于 0。");
                return;
            }
            if (_kind == TradeKinds.Buy && Decimal.ToInt32(_quantity.Value) % 100 != 0)
            {
                ShowError("A 股买入数量必须是 100 股的整数倍。");
                return;
            }

            TradeExecution execution = TradeExecution.Buy(
                ResolvedStock.Id,
                ResolvedStock.Code,
                ResolvedStock.Market,
                ResolvedStock.Name,
                _price.Value,
                Decimal.ToInt32(_quantity.Value),
                _fee.Value,
                _tradedAt.Value);
            Execution = execution;
            TargetPercent = _targetPercent.Value;
            RebuyTargetOption option = _rebuyTargetCombo == null
                ? null
                : _rebuyTargetCombo.SelectedItem as RebuyTargetOption;
            RebuyTargetId = option == null || option.Target == null
                ? string.Empty
                : option.Target.Id;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void RefreshRebuyTargets()
        {
            if (_rebuyTargetCombo == null) return;
            string selectedId = _existing == null ? string.Empty : _existing.RebuyTargetId;
            _rebuyTargetCombo.Items.Clear();
            _rebuyTargetCombo.Items.Add(new RebuyTargetOption(null));

            if (ResolvedStock != null)
            {
                List<RebuyTarget> targets = _ledger.GetOpenRebuyTargets();
                for (int i = 0; i < targets.Count; i++)
                {
                    if (string.Equals(
                        targets[i].StockId,
                        ResolvedStock.Id,
                        StringComparison.Ordinal))
                    {
                        _rebuyTargetCombo.Items.Add(new RebuyTargetOption(targets[i]));
                    }
                }
                if (!string.IsNullOrEmpty(selectedId))
                {
                    RebuyTarget current = _ledger.GetRebuyTarget(selectedId);
                    if (current != null && !ContainsTarget(targets, current.Id))
                    {
                        _rebuyTargetCombo.Items.Add(new RebuyTargetOption(current));
                    }
                }
            }

            _rebuyTargetCombo.SelectedIndex = 0;
            if (!string.IsNullOrEmpty(selectedId))
            {
                for (int i = 0; i < _rebuyTargetCombo.Items.Count; i++)
                {
                    RebuyTargetOption option =
                        _rebuyTargetCombo.Items[i] as RebuyTargetOption;
                    if (option != null
                        && option.Target != null
                        && string.Equals(
                            option.Target.Id,
                            selectedId,
                            StringComparison.Ordinal))
                    {
                        _rebuyTargetCombo.SelectedIndex = i;
                        break;
                    }
                }
            }
        }

        private static bool ContainsTarget(List<RebuyTarget> targets, string id)
        {
            for (int i = 0; i < targets.Count; i++)
            {
                if (string.Equals(targets[i].Id, id, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private sealed class RebuyTargetOption
        {
            public RebuyTarget Target { get; private set; }

            public RebuyTargetOption(RebuyTarget target)
            {
                Target = target;
            }

            public override string ToString()
            {
                if (Target == null) return "不关联回补目标";
                return "卖出 " + AppResources.FormatPrice(Target.SellPrice)
                    + " · " + Target.SoldAt.ToString("MM-dd")
                    + " · 待回补 " + Target.RemainingQuantity.ToString()
                    + " 股 · 目标 "
                    + AppResources.FormatPrice(Target.TargetPrice);
            }
        }

        private void ShowError(string message)
        {
            MessageBox.Show(this, message, "输入有误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
