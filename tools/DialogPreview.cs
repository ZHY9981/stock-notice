using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using StockNotice;

// Renders the settings and stock dialogs and saves a screenshot of each.
// Build with the same sources as the app, /main:DialogPreview.
internal static class DialogPreview
{
    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    [STAThread]
    private static void Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        AppLogger.Initialize();

        string outputDirectory = args.Length > 0 ? args[0] : ".";
        JsonStateStore store = new JsonStateStore();

        AppState state = new AppState();
        StockConfig first = new StockConfig();
        first.Code = "600150";
        first.Market = MarketNames.Shanghai;
        first.Name = "中国船舶";
        first.UpThreshold = 3.0m;
        first.DownThreshold = 2.0m;
        first.ResetMargin = 1.0m;
        state.Stocks.Add(first);

        using (SettingsForm settings = new SettingsForm(state, store, null))
        {
            Capture(settings, System.IO.Path.Combine(outputDirectory, "settings-window.png"));
        }

        TradeLedger sellLedger = CreateSellPreviewLedger();
        using (TradeSellForm sell = new TradeSellForm(
            sellLedger,
            sellLedger.Book.Transactions[0],
            sellLedger.Book.Batches[0].Id,
            4.0m))
        {
            Capture(sell, System.IO.Path.Combine(outputDirectory, "trade-sell-dialog.png"));
        }

        TradeLedger entryLedger = CreateOpeningPreviewLedger();
        using (MarketDataService marketData = new MarketDataService())
        {
            using (TradeEntryForm entry = new TradeEntryForm(
                marketData,
                state,
                entryLedger,
                TradeKinds.Opening,
                entryLedger.Book.Transactions[0]))
            {
                Capture(entry, System.IO.Path.Combine(outputDirectory, "trade-entry-dialog.png"));
            }

            using (StockEditForm editor = new StockEditForm(marketData, null))
            {
                Capture(editor, System.IO.Path.Combine(outputDirectory, "stock-edit-window.png"));
            }
        }

        System.Collections.Generic.List<StockCandidate> candidates =
            new System.Collections.Generic.List<StockCandidate>();
        candidates.Add(Candidate("600519", "贵州茅台", MarketNames.Shanghai));
        candidates.Add(Candidate("600809", "山西汾酒", MarketNames.Shanghai));
        candidates.Add(Candidate("000858", "五粮液", MarketNames.Shenzhen));
        using (StockPickForm picker = new StockPickForm(candidates, "酒"))
        {
            Capture(picker, System.IO.Path.Combine(outputDirectory, "stock-pick-window.png"));
        }
    }

    private static TradeLedger CreateOpeningPreviewLedger()
    {
        TradeBatch batch = new TradeBatch();
        batch.StockId = "SZ002276";
        batch.Code = "002276";
        batch.Market = MarketNames.Shenzhen;
        batch.Name = "万马股份";
        batch.BuyPrice = 8.77m;
        batch.BuyQuantity = 300;
        batch.RemainingQuantity = 300;
        batch.TargetPercent = 3.0m;
        batch.BoughtAt = new DateTime(2026, 12, 9, 21, 56, 0);

        TradeTransaction opening = new TradeTransaction();
        opening.Kind = TradeKinds.Opening;
        opening.BatchId = batch.Id;
        opening.StockId = batch.StockId;
        opening.Code = batch.Code;
        opening.Market = batch.Market;
        opening.Name = batch.Name;
        opening.Price = batch.BuyPrice;
        opening.Quantity = batch.BuyQuantity;
        opening.Amount = opening.Price * opening.Quantity;
        opening.Fee = 0m;
        opening.TradedAt = batch.BoughtAt;

        TradeBook book = new TradeBook();
        book.Batches.Add(batch);
        book.Transactions.Add(opening);
        return new TradeLedger(book);
    }

    private static TradeLedger CreateSellPreviewLedger()
    {
        DateTime tradedAt = new DateTime(2026, 12, 9, 21, 52, 0);
        TradeBatch batch = new TradeBatch();
        batch.StockId = "SH600150";
        batch.Code = "600150";
        batch.Market = MarketNames.Shanghai;
        batch.Name = "中国船舶";
        batch.BuyPrice = 35.95m;
        batch.BuyQuantity = 700;
        batch.RemainingQuantity = 500;
        batch.TargetPercent = 3.0m;
        batch.BoughtAt = new DateTime(2026, 12, 3, 9, 24, 0);

        TradeTransaction sell = new TradeTransaction();
        sell.Kind = TradeKinds.Sell;
        sell.BatchId = batch.Id;
        sell.StockId = batch.StockId;
        sell.Code = batch.Code;
        sell.Market = batch.Market;
        sell.Name = batch.Name;
        sell.Price = 36.73m;
        sell.Quantity = 200;
        sell.Amount = sell.Price * sell.Quantity;
        sell.Fee = 8.67m;
        sell.TradedAt = tradedAt;

        RebuyTarget target = new RebuyTarget();
        target.SellTransactionId = sell.Id;
        target.StockId = batch.StockId;
        target.Code = batch.Code;
        target.Market = batch.Market;
        target.Name = batch.Name;
        target.SellPrice = sell.Price;
        target.SoldQuantity = sell.Quantity;
        target.RemainingQuantity = sell.Quantity;
        target.TargetPercent = 4.0m;
        target.TargetPrice = sell.Price * (1m - target.TargetPercent / 100m);
        target.SoldAt = tradedAt;

        TradeBook book = new TradeBook();
        book.Batches.Add(batch);
        book.Transactions.Add(sell);
        book.RebuyTargets.Add(target);
        return new TradeLedger(book);
    }

    private static StockCandidate Candidate(string code, string name, string market)
    {
        StockCandidate candidate = new StockCandidate();
        candidate.Code = code;
        candidate.Name = name;
        candidate.Market = market;
        return candidate;
    }

    private static void Capture(Form form, string path)
    {
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(40, 40);
        form.TopMost = true;
        form.Show();
        form.Activate();
        form.BringToFront();
        for (int i = 0; i < 15; i++)
        {
            Application.DoEvents();
            Thread.Sleep(60);
        }

        Rectangle bounds = form.Bounds;
        using (Bitmap bitmap = new Bitmap(bounds.Width, bounds.Height))
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, form.Size);
            bitmap.Save(path, ImageFormat.Png);
        }

        form.TopMost = false;
        form.Hide();
    }
}
