using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace StockNotice
{
    internal static class Program
    {
        private const int SwRestore = 9;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint attachThread, uint attachTo, bool attach);

        [DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool FlashWindow(IntPtr hWnd, bool invert);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [STAThread]
        private static void Main(string[] args)
        {
            AppLogger.Initialize();
            AppLogger.Info("Application starting. Log: " + AppLogger.LogPath);

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                AppLogger.Error("Unhandled UI exception.", e.Exception);
                MessageBox.Show(
                    "界面操作遇到异常，程序已记录日志并继续运行：\r\n" + e.Exception.Message,
                    "股票涨跌提醒",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(
                object sender,
                UnhandledExceptionEventArgs e)
            {
                Exception exception = e.ExceptionObject as Exception;
                if (exception != null)
                {
                    AppLogger.Error("Unhandled application exception.", exception);
                }
            };

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool demoMode = false;
            bool previewMode = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--demo", StringComparison.OrdinalIgnoreCase))
                {
                    demoMode = true;
                }
                else if (string.Equals(args[i], "--preview", StringComparison.OrdinalIgnoreCase))
                {
                    previewMode = true;
                }
            }

            bool createdNew;
            string mutexName = previewMode
                ? "StockNotice.SingleInstance.Preview." + Guid.NewGuid().ToString("N")
                : "StockNotice.SingleInstance";
            using (Mutex mutex = new Mutex(true, mutexName, out createdNew))
            {
                if (!createdNew)
                {
                    if (!ActivateExistingWindow())
                    {
                        MessageBox.Show(
                            "股票涨跌提醒已经在运行，但未能唤出主窗口。请从任务栏或系统托盘打开。",
                            "股票涨跌提醒",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    }
                    return;
                }

                try
                {
                    Application.Run(CreateMainForm(demoMode, previewMode));
                }
                catch (Exception ex)
                {
                    AppLogger.Error("Application startup failed.", ex);
                    MessageBox.Show(
                        "程序启动失败：" + ex.Message,
                        "股票涨跌提醒",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
        }

        // A second launch is a request to show the existing app, not an error.
        // The window may be hidden or minimized, so retry briefly while the first
        // instance is still creating its form.
        private static bool ActivateExistingWindow()
        {
            IntPtr handle = IntPtr.Zero;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                handle = FindWindow(null, "股票涨跌提醒");
                if (handle != IntPtr.Zero) break;
                Thread.Sleep(100);
            }
            if (handle == IntPtr.Zero) return false;

            uint foregroundProcessId;
            IntPtr foreground = GetForegroundWindow();
            uint foregroundThread = foreground == IntPtr.Zero
                ? 0
                : GetWindowThreadProcessId(foreground, out foregroundProcessId);
            uint currentThread = GetCurrentThreadId();
            bool attached = foregroundThread != 0 && foregroundThread != currentThread
                && AttachThreadInput(currentThread, foregroundThread, true);

            try
            {
                ShowWindow(handle, SwRestore);
                BringWindowToTop(handle);
                SetForegroundWindow(handle);
                FlashWindow(handle, true);
            }
            finally
            {
                if (attached) AttachThreadInput(currentThread, foregroundThread, false);
            }
            return true;
        }

        private static MainForm CreateMainForm(bool demoMode, bool previewMode)
        {
            JsonStateStore store = new JsonStateStore();
            AppState state = store.Load();
            TradeStore tradeStore = new TradeStore(store.StatePath);
            TradeLedger tradeLedger = new TradeLedger(tradeStore.Load());
            NotificationStore notificationStore = new NotificationStore(store.StatePath);
            bool notificationFileExisted = System.IO.File.Exists(notificationStore.FilePath);
            NotificationBook notificationBook = notificationStore.Load();
            if (!notificationFileExisted
                && NotificationBackfill.Import(state, tradeLedger, notificationBook))
            {
                notificationStore.Save(notificationBook);
            }
            bool tradeStockStateChanged;
            bool tradeLinksChanged = ReconcileTradeStocks(state, tradeLedger, out tradeStockStateChanged);
            if (tradeStockStateChanged) store.Save(state);
            if (tradeLinksChanged) tradeStore.Save(tradeLedger.Book);

            MarketDataService marketData = new MarketDataService();
            IndustryDataService industryData = new IndustryDataService();
            IndustrySnapshotStore industryStore = new IndustrySnapshotStore(store.StatePath);
            RuleEngine ruleEngine = new RuleEngine();
            MonitorService monitor = new MonitorService(
                state,
                store,
                marketData,
                ruleEngine,
                tradeLedger,
                tradeStore);
            StartupCheckResult startupCheck = StartupCheck.Run(store);
            AppLogger.Info(startupCheck.Summary);
            for (int i = 0; i < startupCheck.Issues.Count; i++)
            {
                AppLogger.Warn(startupCheck.Issues[i]);
            }

            if (demoMode)
            {
                SeedDemo(
                    state,
                    store,
                    monitor,
                    tradeLedger,
                    tradeStore,
                    notificationStore,
                    notificationBook,
                    previewMode);
            }

            return new MainForm(
                state,
                store,
                marketData,
                monitor,
                tradeLedger,
                tradeStore,
                industryData,
                industryStore,
                notificationStore,
                notificationBook,
                demoMode,
                previewMode,
                startupCheck);
        }

        private static bool ReconcileTradeStocks(
            AppState state,
            TradeLedger ledger,
            out bool stateChanged)
        {
            stateChanged = false;
            bool linksChanged = false;
            for (int i = 0; i < ledger.Book.Batches.Count; i++)
            {
                TradeBatch batch = ledger.Book.Batches[i];
                if (batch == null
                    || batch.RemainingQuantity <= 0
                    || string.IsNullOrEmpty(batch.Code))
                {
                    continue;
                }

                StockConfig stock = FindStock(state, batch.Code, batch.Market);
                if (stock == null)
                {
                    stock = new StockConfig();
                    if (!string.IsNullOrEmpty(batch.StockId)
                        && FindStockById(state, batch.StockId) == null)
                    {
                        stock.Id = batch.StockId;
                    }
                    stock.Code = batch.Code;
                    stock.Market = batch.Market;
                    stock.Name = string.IsNullOrEmpty(batch.Name) ? batch.Code : batch.Name;
                    stock.Enabled = true;
                    stock.UpThreshold = 3.0m;
                    stock.DownThreshold = 3.0m;
                    stock.ResetMargin = 0.5m;
                    state.Stocks.Add(stock);
                    stateChanged = true;
                }

                if (ledger.ReconcileStock(
                    batch.Code,
                    batch.Market,
                    stock.Id,
                    stock.Name))
                {
                    linksChanged = true;
                }
            }
            return linksChanged;
        }

        private static StockConfig FindStock(AppState state, string code, string market)
        {
            for (int i = 0; i < state.Stocks.Count; i++)
            {
                StockConfig stock = state.Stocks[i];
                if (stock != null
                    && string.Equals(stock.Code, code, StringComparison.Ordinal)
                    && string.Equals(stock.Market, market, StringComparison.Ordinal))
                {
                    return stock;
                }
            }
            return null;
        }

        private static StockConfig FindStockById(AppState state, string id)
        {
            for (int i = 0; i < state.Stocks.Count; i++)
            {
                StockConfig stock = state.Stocks[i];
                if (stock != null && string.Equals(stock.Id, id, StringComparison.Ordinal))
                {
                    return stock;
                }
            }
            return null;
        }

        private static void SeedDemo(
            AppState state,
            JsonStateStore store,
            MonitorService monitor,
            TradeLedger tradeLedger,
            TradeStore tradeStore,
            NotificationStore notificationStore,
            NotificationBook notificationBook,
            bool previewMode)
        {
            if (state.Stocks.Count == 0)
            {
                state.Stocks.Add(CreateStock("600519", MarketNames.Shanghai, "贵州茅台", 2.0m, 2.0m, 0.5m));
                state.Stocks.Add(CreateStock("000001", MarketNames.Shenzhen, "平安银行", 1.5m, 1.5m, 0.4m));
                state.Stocks.Add(CreateStock("300750", MarketNames.Shenzhen, "宁德时代", 3.0m, 3.0m, 1.0m));
                store.Save(state);
            }

            Dictionary<string, Quote> quotes = new Dictionary<string, Quote>();
            for (int i = 0; i < state.Stocks.Count; i++)
            {
                StockConfig stock = state.Stocks[i];
                decimal previousClose = 100m + i * 10m;
                decimal price = previousClose * (1m + (i - 1) * 0.017m);

                Quote quote = new Quote();
                quote.Code = stock.Code;
                quote.Market = stock.Market;
                quote.Name = stock.Name;
                quote.Price = decimal.Round(price, 2);
                quote.PreviousClose = previousClose;
                quote.ChangePercent = decimal.Round((quote.Price / previousClose - 1m) * 100m, 2);
                quote.Timestamp = DateTime.Now;
                quote.IsValid = true;
                quotes[stock.Id] = quote;
            }

            monitor.LoadDemoQuotes(quotes, "演示数据（未连接行情源）");

            if (previewMode && tradeLedger.Book.Batches.Count == 0)
            {
                SeedDemoTrades(
                    state,
                    tradeLedger,
                    tradeStore,
                    notificationStore,
                    notificationBook);
            }
        }

        private static void SeedDemoTrades(
            AppState state,
            TradeLedger ledger,
            TradeStore tradeStore,
            NotificationStore notificationStore,
            NotificationBook notificationBook)
        {
            if (state.Stocks.Count == 0) return;
            StockConfig stock = state.Stocks[0];
            TradeOperationResult bought = ledger.AddBuy(
                TradeExecution.Buy(
                    stock.Id,
                    stock.Code,
                    stock.Market,
                    stock.Name,
                    35.250m,
                    200,
                    5.00m,
                    new DateTime(2026, 10, 15, 10, 0, 0)),
                2.0m);
            if (!bought.Success) return;
            ledger.AddSell(
                bought.Batch.Id,
                TradeExecution.Buy(
                    stock.Id,
                    stock.Code,
                    stock.Market,
                    stock.Name,
                    36.400m,
                    100,
                    7.05m,
                    new DateTime(2026, 10, 16, 10, 0, 0)),
                true,
                2.5m);
            ledger.AddOpeningPosition(
                TradeExecution.Buy(
                    stock.Id,
                    stock.Code,
                    stock.Market,
                    stock.Name,
                    31.200m,
                    300,
                    5.00m,
                    new DateTime(2026, 9, 1, 9, 30, 0)),
                2.5m);
            tradeStore.Save(ledger.Book);
            if (notificationBook.Records.Count == 0)
            {
                AddDemoNotification(
                    notificationBook,
                    NotificationTypes.StockThreshold,
                    "贵州茅台 上涨 3.20%",
                    "当前价格 1588.00",
                    "600519",
                    "贵州茅台",
                    1588.00m,
                    0m,
                    0,
                    new DateTime(2026, 12, 9, 9, 35, 0));
                AddDemoNotification(
                    notificationBook,
                    NotificationTypes.SellTarget,
                    "贵州茅台 达到卖出目标",
                    "现价 1588.00 · 建议合计卖出 700 股",
                    "600519",
                    "贵州茅台",
                    1588.00m,
                    1550.00m,
                    700,
                    new DateTime(2026, 12, 9, 10, 5, 0));
                AddDemoNotification(
                    notificationBook,
                    NotificationTypes.BuyTarget,
                    "贵州茅台 达到买入目标",
                    "现价 1500.00 · 建议合计买回 200 股",
                    "600519",
                    "贵州茅台",
                    1500.00m,
                    1516.00m,
                    200,
                    new DateTime(2026, 12, 9, 13, 20, 0));
                AddDemoNotification(
                    notificationBook,
                    NotificationTypes.DailySummary,
                    "收盘汇总 · 12-09",
                    "监控 3 只 · 今日触发 4 次",
                    string.Empty,
                    string.Empty,
                    0m,
                    0m,
                    0,
                    new DateTime(2026, 12, 9, 15, 5, 0));
                notificationStore.Save(notificationBook);
            }
        }

        private static void AddDemoNotification(
            NotificationBook book,
            string type,
            string title,
            string body,
            string code,
            string name,
            decimal price,
            decimal targetPrice,
            int quantity,
            DateTime triggeredAt)
        {
            NotificationRecord record = new NotificationRecord();
            record.Type = type;
            record.Title = title;
            record.Body = body;
            record.Code = code;
            record.Name = name;
            record.Price = price;
            record.TargetPrice = targetPrice;
            record.Quantity = quantity;
            record.TriggeredAt = triggeredAt;
            book.Records.Add(record);
        }

        private static StockConfig CreateStock(
            string code,
            string market,
            string name,
            decimal upThreshold,
            decimal downThreshold,
            decimal resetMargin)
        {
            StockConfig stock = new StockConfig();
            stock.Code = code;
            stock.Market = market;
            stock.Name = name;
            stock.UpThreshold = upThreshold;
            stock.DownThreshold = downThreshold;
            stock.ResetMargin = resetMargin;
            return stock;
        }
    }
}
