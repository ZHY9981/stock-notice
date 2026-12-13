using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace StockNotice
{
    public class TradeSellForm : Form
    {
        private readonly TradeLedger _ledger;
        private readonly TradeTransaction _existing;
        private readonly string _initialBatchId;
        private readonly decimal _defaultRebuyPercent;
        private ComboBox _batchCombo;
        private Label _batchInfo;
        private DateTimePicker _tradedAt;
        private NumericUpDown _price;
        private NumericUpDown _quantity;
        private NumericUpDown _fee;
        private CheckBox _rebuyEnabled;
        private NumericUpDown _rebuyPercent;
        private Label _rebuyTargetPriceLabel;
        private Label _amountLabel;
        private Label _statusLabel;

        public string BatchId { get; private set; }
        public TradeExecution Execution { get; private set; }
        public bool RebuyEnabled { get; private set; }
        public decimal RebuyTargetPercent { get; private set; }

        public TradeSellForm(
            TradeLedger ledger,
            TradeTransaction existing,
            string initialBatchId,
            decimal defaultRebuyPercent)
        {
            _ledger = ledger;
            _existing = existing;
            _initialBatchId = initialBatchId;
            _defaultRebuyPercent = defaultRebuyPercent;

            Text = existing == null ? "新增卖出" : "编辑卖出";
            Icon = AppResources.CreateAppIcon();
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = AppResources.SS(620, 690);
            BackColor = AppResources.Surface;
            Font = AppResources.Font(9F, FontStyle.Regular);

            BuildInterface();
            LoadBatches();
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
                _existing == null ? "新增卖出" : "编辑卖出",
                "卖出必须关联一个买入批次，利润不扣除费用"), 0, 0);

            TableLayoutPanel content = new TableLayoutPanel();
            content.Dock = DockStyle.Fill;
            content.BackColor = AppResources.Background;
            content.ColumnCount = 1;
            content.RowCount = 4;
            content.Padding = AppResources.SPad(22, 16, 22, 6);
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(160F)));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(310F)));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, AppResources.SF(42F)));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.Controls.Add(content, 0, 1);

            TableLayoutPanel body;
            RoundedPanel batchCard = DialogUi.CreateCard("选择买入批次", 160, out body);
            _batchCombo = new ComboBox();
            _batchCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _batchCombo.Dock = DockStyle.Fill;
            _batchCombo.Font = AppResources.Font(9F, FontStyle.Regular);
            _batchCombo.SelectedIndexChanged += BatchCombo_SelectedIndexChanged;
            DialogUi.AddRow(body, "持仓批次", _batchCombo, true);

            _batchInfo = new Label();
            _batchInfo.Dock = DockStyle.Fill;
            _batchInfo.TextAlign = ContentAlignment.MiddleLeft;
            _batchInfo.ForeColor = AppResources.Muted;
            _batchInfo.Font = AppResources.Font(8.5F, FontStyle.Regular);
            DialogUi.AddRow(body, "批次信息", _batchInfo, true);
            content.Controls.Add(batchCard, 0, 0);

            RoundedPanel tradeCard = DialogUi.CreateCard("卖出信息", 310, out body);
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
            _quantity.ValueChanged += AmountChanged;
            DialogUi.AddRow(body, "卖出数量", WithSuffix(_quantity, "股"), true);

            _fee = CreateDecimalInput(0m, 1000000m, 2, 0.01m, 0m);
            DialogUi.AddRow(body, "总费用", WithSuffix(_fee, "元"), true);

            _amountLabel = new Label();
            _amountLabel.Dock = DockStyle.Fill;
            _amountLabel.TextAlign = ContentAlignment.MiddleRight;
            _amountLabel.Font = AppResources.Font(10F, FontStyle.Bold);
            _amountLabel.ForeColor = AppResources.Text;
            DialogUi.AddRow(body, "成交额", _amountLabel, true);

            _rebuyEnabled = new CheckBox();
            _rebuyEnabled.Text = "启用买入目标（回补提醒）";
            _rebuyEnabled.AutoSize = true;
            _rebuyEnabled.Checked = true;
            _rebuyEnabled.ForeColor = AppResources.Text;
            _rebuyEnabled.BackColor = AppResources.Surface;
            _rebuyEnabled.CheckedChanged += delegate { UpdateRebuyEditors(); };
            DialogUi.AddSpanRow(body, _rebuyEnabled, 34f);

            _rebuyPercent = CreateDecimalInput(
                0.01m,
                99m,
                2,
                0.1m,
                _defaultRebuyPercent);
            _rebuyPercent.ValueChanged += delegate { UpdateRebuyTargetPrice(); };
            Control rebuyEditor = WithSuffix(_rebuyPercent, "%");
            _rebuyTargetPriceLabel = new Label();
            _rebuyTargetPriceLabel.AutoSize = true;
            _rebuyTargetPriceLabel.TextAlign = ContentAlignment.MiddleLeft;
            _rebuyTargetPriceLabel.Font = AppResources.Font(9F, FontStyle.Bold);
            _rebuyTargetPriceLabel.ForeColor = AppResources.Accent;
            _rebuyTargetPriceLabel.Margin = AppResources.SPad(14, 6, 0, 0);
            ((FlowLayoutPanel)rebuyEditor).Controls.Add(_rebuyTargetPriceLabel);
            DialogUi.AddRow(body, "下跌目标", rebuyEditor, true);
            content.Controls.Add(tradeCard, 0, 1);

            _statusLabel = new Label();
            _statusLabel.Dock = DockStyle.Fill;
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _statusLabel.ForeColor = AppResources.Muted;
            _statusLabel.Font = AppResources.Font(8.5F, FontStyle.Regular);
            content.Controls.Add(_statusLabel, 0, 2);

            Button save = DialogUi.CreatePrimaryButton("保存", 88);
            save.Click += SaveButton_Click;
            Button cancel = DialogUi.CreateSecondaryButton("取消", 88);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            root.Controls.Add(DialogUi.CreateFooter(null, save, cancel), 0, 2);

            AcceptButton = save;
            CancelButton = cancel;
            UpdateRebuyEditors();
        }

        private void LoadBatches()
        {
            List<TradeBatch> batches = _ledger.GetOpenBatches();
            if (_existing != null)
            {
                TradeBatch current = _ledger.GetBatch(_existing.BatchId);
                if (current != null && !ContainsBatch(batches, current.Id)) batches.Add(current);
            }

            batches.Sort(delegate(TradeBatch a, TradeBatch b)
            {
                return b.BoughtAt.CompareTo(a.BoughtAt);
            });
            for (int i = 0; i < batches.Count; i++)
            {
                _batchCombo.Items.Add(new BatchOption(batches[i]));
            }

            string targetId = _existing == null ? _initialBatchId : _existing.BatchId;
            if (!string.IsNullOrEmpty(targetId))
            {
                for (int i = 0; i < _batchCombo.Items.Count; i++)
                {
                    BatchOption option = _batchCombo.Items[i] as BatchOption;
                    if (option != null
                        && string.Equals(option.Batch.Id, targetId, StringComparison.Ordinal))
                    {
                        _batchCombo.SelectedIndex = i;
                        break;
                    }
                }
            }
            if (_batchCombo.SelectedIndex < 0 && _batchCombo.Items.Count > 0)
            {
                _batchCombo.SelectedIndex = 0;
            }
        }

        private static bool ContainsBatch(List<TradeBatch> batches, string id)
        {
            for (int i = 0; i < batches.Count; i++)
            {
                if (string.Equals(batches[i].Id, id, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private void LoadExisting()
        {
            if (_existing == null)
            {
                UpdateBatchInfo();
                return;
            }

            _tradedAt.Value = _existing.TradedAt;
            _price.Value = Clamp(_existing.Price, _price.Minimum, _price.Maximum);
            _quantity.Value = Clamp(_existing.Quantity, _quantity.Minimum, _quantity.Maximum);
            _fee.Value = Clamp(_existing.Fee, _fee.Minimum, _fee.Maximum);
            RebuyTarget target = _ledger.GetRebuyTargetForSell(_existing.Id);
            _rebuyEnabled.Checked = target != null && target.Enabled;
            _rebuyPercent.Value = target == null
                ? Clamp(_defaultRebuyPercent, _rebuyPercent.Minimum, _rebuyPercent.Maximum)
                : Clamp(target.TargetPercent, _rebuyPercent.Minimum, _rebuyPercent.Maximum);
            UpdateBatchInfo();
            if (_batchCombo.SelectedItem != null)
            {
                _quantity.Maximum = Math.Max(
                    _quantity.Minimum,
                    SelectedBatch().RemainingQuantity + _existing.Quantity);
            }
            UpdateAmount();
            UpdateRebuyEditors();
        }

        private void BatchCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateBatchInfo();
            if (_existing == null && SelectedBatch() != null)
            {
                _quantity.Value = SelectedBatch().RemainingQuantity;
            }
            UpdateAmount();
        }

        private void UpdateBatchInfo()
        {
            TradeBatch batch = SelectedBatch();
            if (batch == null)
            {
                _batchInfo.Text = "没有可卖出的买入批次。";
                _statusLabel.Text = "请先新增买入或期初持仓。";
                _quantity.Value = _quantity.Minimum;
                _quantity.Maximum = _quantity.Minimum;
                return;
            }

            int availableQuantity = batch.RemainingQuantity;
            if (_existing != null
                && string.Equals(batch.Id, _existing.BatchId, StringComparison.Ordinal))
            {
                availableQuantity += _existing.Quantity;
            }
            decimal maximum = Math.Max(_quantity.Minimum, availableQuantity);
            if (_quantity.Value > maximum) _quantity.Value = maximum;
            _quantity.Maximum = maximum;
            _batchInfo.Text = batch.Name
                + " " + batch.Code
                + " · 买入 " + batch.BoughtAt.ToString("yyyy-MM-dd HH:mm")
                + " · " + AppResources.FormatPrice(batch.BuyPrice)
                + " · 剩余 " + batch.RemainingQuantity.ToString() + " 股"
                + " · 目标 " + batch.TargetPercent.ToString("0.##") + "%"
                + " · 目标价 " + AppResources.FormatPrice(batch.TargetPrice);
            _statusLabel.Text = "买入日："
                + batch.BoughtAt.ToString("yyyy-MM-dd")
                + "，按照 A 股 T+1 只能从下一交易日起卖出。";
        }

        private TradeBatch SelectedBatch()
        {
            BatchOption option = _batchCombo == null ? null : _batchCombo.SelectedItem as BatchOption;
            return option == null ? null : option.Batch;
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
            UpdateRebuyTargetPrice();
        }

        private void UpdateAmount()
        {
            if (_amountLabel == null || _price == null || _quantity == null) return;
            _amountLabel.Text = AppResources.FormatPrice(_price.Value * _quantity.Value);
        }

        private void UpdateRebuyEditors()
        {
            if (_rebuyPercent != null) _rebuyPercent.Enabled = _rebuyEnabled.Checked;
            UpdateRebuyTargetPrice();
        }

        private void UpdateRebuyTargetPrice()
        {
            if (_rebuyTargetPriceLabel == null
                || _price == null
                || _rebuyPercent == null)
            {
                return;
            }
            decimal targetPrice = _price.Value * (1m - _rebuyPercent.Value / 100m);
            _rebuyTargetPriceLabel.Text = "对应买回价 "
                + AppResources.FormatPrice(targetPrice)
                + " 元";
            _rebuyTargetPriceLabel.ForeColor = _rebuyEnabled != null && _rebuyEnabled.Checked
                ? AppResources.Accent
                : AppResources.Muted;
        }

        private void SaveButton_Click(object sender, EventArgs e)
        {
            TradeBatch batch = SelectedBatch();
            if (batch == null)
            {
                ShowError("没有可卖出的买入批次。");
                return;
            }
            if (_price.Value <= 0m || _quantity.Value <= 0m)
            {
                ShowError("成交价格和数量必须大于 0。");
                return;
            }

            BatchId = batch.Id;
            RebuyEnabled = _rebuyEnabled.Checked;
            RebuyTargetPercent = _rebuyPercent.Value;
            Execution = TradeExecution.Buy(
                batch.StockId,
                batch.Code,
                batch.Market,
                batch.Name,
                _price.Value,
                Decimal.ToInt32(_quantity.Value),
                _fee.Value,
                _tradedAt.Value);
            DialogResult = DialogResult.OK;
            Close();
        }

        private void ShowError(string message)
        {
            MessageBox.Show(this, message, "输入有误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private sealed class BatchOption
        {
            public TradeBatch Batch { get; private set; }

            public BatchOption(TradeBatch batch)
            {
                Batch = batch;
            }

            public override string ToString()
            {
                if (Batch == null) return string.Empty;
                return Batch.Name
                    + " " + Batch.Code
                    + " · " + Batch.BoughtAt.ToString("MM-dd")
                    + " · 买入 " + AppResources.FormatPrice(Batch.BuyPrice)
                    + " · 剩余 " + Batch.RemainingQuantity.ToString();
            }
        }
    }
}
