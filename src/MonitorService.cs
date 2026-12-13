using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace StockNotice
{
    public class TriggerEventArgs : EventArgs
    {
        public TriggerRecord Record { get; private set; }

        public TriggerEventArgs(TriggerRecord record)
        {
            Record = record;
        }
    }

    public class MonitorSnapshotEventArgs : EventArgs
    {
        public string StatusMessage { get; private set; }
        public string ProviderName { get; private set; }
        public DateTime LastFetchAt { get; private set; }
        public bool IsFetching { get; private set; }
        public int ConsecutiveFailures { get; private set; }
        public int DataAgeSeconds { get; private set; }
        public bool IsDataStale { get; private set; }

        public MonitorSnapshotEventArgs(
            string statusMessage,
            string providerName,
            DateTime lastFetchAt,
            bool isFetching,
            int consecutiveFailures,
            int dataAgeSeconds,
            bool isDataStale)
        {
            StatusMessage = statusMessage;
            ProviderName = providerName;
            LastFetchAt = lastFetchAt;
            IsFetching = isFetching;
            ConsecutiveFailures = consecutiveFailures;
            DataAgeSeconds = dataAgeSeconds;
            IsDataStale = isDataStale;
        }
    }

    public class TradeReminderEventArgs : EventArgs
    {
        public TradeReminderGroup Group { get; private set; }
        public TradeAlertRecord Record { get; private set; }

        public TradeReminderEventArgs(TradeReminderGroup group, TradeAlertRecord record)
        {
            Group = group;
            Record = record;
        }
    }

    public class BuyTargetReminderEventArgs : EventArgs
    {
        public BuyTargetReminderGroup Group { get; private set; }
        public TradeAlertRecord Record { get; private set; }

        public BuyTargetReminderEventArgs(
            BuyTargetReminderGroup group,
            TradeAlertRecord record)
        {
            Group = group;
            Record = record;
        }
    }

    public class MonitorService
    {
        private readonly AppState _state;
        private readonly JsonStateStore _store;
        private readonly MarketDataService _marketData;
        private readonly RuleEngine _ruleEngine;
        private readonly TradeLedger _tradeLedger;
        private readonly TradeStore _tradeStore;
        private readonly object _sync = new object();
        private readonly Dictionary<string, Quote> _quotes;
        private readonly Dictionary<string, Quote> _indexQuotes;
        private readonly Dictionary<string, List<Quote>> _quoteHistory;
        private readonly Dictionary<string, StockConfig> _stocksById;
        private readonly QuoteHistoryStore _historyStore;

        private Timer _timer;
        private int _busy;
        private int _indexBusy;
        private bool _initialDisplayDone;
        private bool _firstEvaluationForSession;
        private string _statusMessage;
        private string _providerName;
        private DateTime _lastFetchAt;
        private DateTime _lastAttemptAt;
        private DateTime _lastTransportResetAt;
        private int _consecutiveFailures;
        private string _closeCapturedDate;
        private string _lastSummaryDate;
        private DateTime _lastStaleLogAt;
        private int _lastStaleCount;
        private DateTime _lastHistorySaveAt;

        public event EventHandler<TriggerEventArgs> TriggerRaised;
        public event EventHandler<MonitorSnapshotEventArgs> SnapshotUpdated;
        public event EventHandler<DailySummaryEventArgs> DailySummaryRaised;
        public event EventHandler IndexQuotesUpdated;
        public event EventHandler<TradeReminderEventArgs> TradeReminderRaised;
        public event EventHandler<BuyTargetReminderEventArgs> BuyTargetReminderRaised;

        public MonitorService(
            AppState state,
            JsonStateStore store,
            MarketDataService marketData,
            RuleEngine ruleEngine,
            TradeLedger tradeLedger,
            TradeStore tradeStore)
        {
            _state = state;
            _store = store;
            _marketData = marketData;
            _ruleEngine = ruleEngine;
            _tradeLedger = tradeLedger;
            _tradeStore = tradeStore;
            _quotes = new Dictionary<string, Quote>();
            _indexQuotes = new Dictionary<string, Quote>();
            _quoteHistory = new Dictionary<string, List<Quote>>();
            _stocksById = new Dictionary<string, StockConfig>();
            _statusMessage = "等待首次检查";
            _providerName = "免费公开行情源";
            _lastFetchAt = DateTime.MinValue;
            _closeCapturedDate = string.Empty;
            _lastSummaryDate = _state.Settings == null ? string.Empty : _state.Settings.LastSummaryDate;
            _lastStaleLogAt = DateTime.MinValue;
            _lastStaleCount = 0;
            _lastHistorySaveAt = DateTime.MinValue;

            string dataDirectory = store == null || string.IsNullOrEmpty(store.StatePath)
                ? null
                : System.IO.Path.GetDirectoryName(store.StatePath);
            _historyStore = new QuoteHistoryStore(dataDirectory);
            LoadQuoteHistory();
        }

        public string StatusMessage
        {
            get { lock (_sync) return _statusMessage; }
        }

        public string ProviderName
        {
            get { lock (_sync) return _providerName; }
        }

        public DateTime LastFetchAt
        {
            get { lock (_sync) return _lastFetchAt; }
        }

        public DateTime LastAttemptAt
        {
            get { lock (_sync) return _lastAttemptAt; }
        }

        public int ConsecutiveFailures
        {
            get { lock (_sync) return _consecutiveFailures; }
        }

        public int DataAgeSeconds
        {
            get { return CalculateDataAgeSeconds(); }
        }

        public bool IsDataStale
        {
            get
            {
                lock (_sync)
                {
                    if (_lastFetchAt == DateTime.MinValue) return false;
                    double age = (MarketClock.Now() - _lastFetchAt).TotalSeconds;
                    return age > _state.Settings.StaleQuoteSeconds;
                }
            }
        }

        public void Start()
        {
            if (_timer != null) return;
            RebuildStockIndex();
            _firstEvaluationForSession = true;
            _timer = new Timer(OnTimer, null, 100, _state.Settings.PollIntervalSeconds * 1000);
        }

        public void Stop()
        {
            Timer timer = _timer;
            _timer = null;
            if (timer != null) timer.Dispose();
            SaveQuoteHistory();
        }

        private void LoadQuoteHistory()
        {
            Dictionary<string, List<Quote>> stored;
            if (!_historyStore.TryLoad(MarketClock.TodayKey(), out stored)) return;

            foreach (KeyValuePair<string, List<Quote>> pair in stored)
            {
                _quoteHistory[pair.Key] = pair.Value;
            }
        }

        private void SaveQuoteHistory()
        {
            // Demo samples must never overwrite the real intraday chart.
            if (string.Equals(_providerName, "演示数据", StringComparison.Ordinal)) return;

            try
            {
                lock (_sync)
                {
                    _historyStore.Save(MarketClock.TodayKey(), _quoteHistory);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("Quote history save failed: " + ex.Message);
            }
        }

        public void RebuildStockIndex()
        {
            lock (_sync)
            {
                _stocksById.Clear();
                for (int i = 0; i < _state.Stocks.Count; i++)
                {
                    StockConfig stock = _state.Stocks[i];
                    if (stock != null && !string.IsNullOrEmpty(stock.Id))
                    {
                        _stocksById[stock.Id] = stock;
                    }
                }
            }
        }

        public Quote GetQuote(string stockId)
        {
            lock (_sync)
            {
                Quote quote;
                if (_quotes.TryGetValue(stockId, out quote)) return quote;
                return null;
            }
        }

        // Returns one slot per catalog index (null when that benchmark has not
        // been fetched yet) so the header can keep a stable 上证/深成/创业板 order.
        public List<Quote> GetIndexQuotes()
        {
            lock (_sync)
            {
                List<Quote> result = new List<Quote>();
                IList<IndexDefinition> definitions = IndexCatalog.All;
                for (int i = 0; i < definitions.Count; i++)
                {
                    Quote quote;
                    if (_indexQuotes.TryGetValue(definitions[i].Symbol, out quote) && quote != null)
                    {
                        result.Add(quote);
                    }
                    else
                    {
                        result.Add(null);
                    }
                }
                return result;
            }
        }

        private void ApplyIndexQuotes(List<Quote> quotes)
        {
            if (quotes == null) return;

            for (int i = 0; i < quotes.Count; i++)
            {
                Quote quote = quotes[i];
                if (quote == null || !quote.IsValid) continue;

                IndexDefinition definition = IndexCatalog.Find(quote.Market, quote.Code);
                if (definition == null) definition = IndexCatalog.FindByCode(quote.Code);
                if (definition == null) continue;

                _indexQuotes[definition.Symbol] = quote;
            }
        }

        private async Task<List<Quote>> SafeGetIndexQuotesAsync()
        {
            try
            {
                return await _marketData.GetIndexQuotesAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("Index quote fetch failed: " + ex.Message);
                return new List<Quote>();
            }
        }

        // Indexes are supplementary: refresh them beside the stock poll so a
        // slow benchmark endpoint can never delay alert evaluation.
        private void QueueIndexRefresh()
        {
            if (Interlocked.CompareExchange(ref _indexBusy, 1, 0) != 0) return;
            // Fire-and-forget by design: RefreshIndexQuotesAsync catches its own
            // exceptions and resets _indexBusy in a finally block.
#pragma warning disable 4014
            RefreshIndexQuotesAsync();
#pragma warning restore 4014
        }

        private async Task RefreshIndexQuotesAsync()
        {
            try
            {
                List<Quote> quotes = await SafeGetIndexQuotesAsync();
                if (quotes == null || quotes.Count == 0) return;

                lock (_sync)
                {
                    ApplyIndexQuotes(quotes);
                }
                EventHandler handler = IndexQuotesUpdated;
                if (handler != null) handler(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("Index quote refresh failed: " + ex.Message);
            }
            finally
            {
                Interlocked.Exchange(ref _indexBusy, 0);
            }
        }

        public List<Quote> GetQuoteHistory(string stockId)
        {
            lock (_sync)
            {
                List<Quote> history;
                if (!_quoteHistory.TryGetValue(stockId, out history) || history == null)
                {
                    return new List<Quote>();
                }
                return new List<Quote>(history);
            }
        }

        public void ClearQuoteHistory(string stockId)
        {
            lock (_sync)
            {
                _quoteHistory.Remove(stockId);
                _quotes.Remove(stockId);
            }
        }

        public void LoadDemoQuotes(Dictionary<string, Quote> quotes, string status)
        {
            lock (_sync)
            {
                _quotes.Clear();
                if (quotes != null)
                {
                    foreach (KeyValuePair<string, Quote> pair in quotes)
                    {
                        _quotes[pair.Key] = pair.Value;
                    AddQuoteHistory(pair.Key, pair.Value);
                    }
                }
                _providerName = "演示数据";
                _statusMessage = status;
                _lastFetchAt = MarketClock.Now();
                _lastAttemptAt = _lastFetchAt;
                _consecutiveFailures = 0;
                ApplyIndexQuotes(IndexCatalog.CreateDemoQuotes(_lastFetchAt));
            }
        }

        public void ResetRuntimeForStock(string stockId)
        {
            string today = MarketClock.TodayKey();
            StockRuntimeState runtime = _state.GetRuntime(stockId, today);
            runtime.Up.ResetCycle();
            runtime.Down.ResetCycle();
            runtime.Up.StartupNotifiedThisRun = false;
            runtime.Down.StartupNotifiedThisRun = false;
        }

        public Task RefreshNowAsync()
        {
            DateTime now = MarketClock.Now();
            bool evaluate = MarketClock.IsTradingSession(now) && _state.Settings.MonitoringEnabled;
            return PollCoreAsync(evaluate, now, true);
        }

        private async void OnTimer(object ignored)
        {
            if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0) return;

            try
            {
                DateTime now = MarketClock.Now();
                bool session = MarketClock.IsTradingSession(now);
                bool evaluate = session && _state.Settings.MonitoringEnabled;
                bool captureClose = ShouldCaptureClose(now);

                if (!session && !captureClose)
                {
                    MaybeRaiseDailySummary(now);

                    lock (_sync)
                    {
                        if (_initialDisplayDone)
                        {
                            _statusMessage = MarketClock.GetSessionText(now);
                            return;
                        }
                    }
                }

                await PollCoreAsync(evaluate, now, false);
                _initialDisplayDone = true;

                if (!session)
                {
                    MaybeRaiseDailySummary(now);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("Monitor timer failed.", ex);
                lock (_sync)
                {
                    _statusMessage = "检查失败：" + ex.Message;
                }
                RaiseSnapshot(false);
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        }

        private async Task PollCoreAsync(bool evaluateTriggers, DateTime chinaNow, bool manual)
        {
            List<StockConfig> snapshotStocks;
            lock (_sync)
            {
                snapshotStocks = _state.Stocks == null
                    ? new List<StockConfig>()
                    : new List<StockConfig>(_state.Stocks);
                _statusMessage = "正在获取行情";
                _lastAttemptAt = chinaNow;
            }
            RaiseSnapshot(true);

            QueueIndexRefresh();

            if (snapshotStocks.Count == 0)
            {
                lock (_sync)
                {
                    _statusMessage = "暂无监控股票";
                    _lastFetchAt = chinaNow;
                    _consecutiveFailures = 0;
                }
                RaiseSnapshot(false);
                return;
            }

            ProviderResult result = await _marketData.GetQuotesAsync(snapshotStocks);
            Dictionary<string, Quote> received = new Dictionary<string, Quote>();
            for (int i = 0; i < result.Quotes.Count; i++)
            {
                Quote quote = result.Quotes[i];
                if (quote == null || !quote.IsValid) continue;
                StockConfig stock = FindStock(snapshotStocks, quote.Code, quote.Market);
                if (stock != null) received[stock.Id] = quote;
            }

            bool stateChanged = false;
            int failuresBefore = 0;
            List<TriggerRecord> newTriggers = new List<TriggerRecord>();
            List<TriggerRecord> deliveredTriggers = new List<TriggerRecord>();

            lock (_sync)
            {
                foreach (KeyValuePair<string, Quote> pair in received)
                {
                    _quotes[pair.Key] = pair.Value;
                    AddQuoteHistory(pair.Key, pair.Value);
                    StockConfig stock = _stocksById.ContainsKey(pair.Key) ? _stocksById[pair.Key] : null;
                    if (stock != null && !string.IsNullOrEmpty(pair.Value.Name))
                    {
                        stock.Name = pair.Value.Name;
                        stateChanged = true;
                    }
                }

                failuresBefore = _consecutiveFailures;
                if (received.Count > 0)
                {
                    _consecutiveFailures = 0;
                    _providerName = result.ProviderName;
                    _lastFetchAt = chinaNow;
                    _statusMessage = string.IsNullOrEmpty(result.Error)
                        ? result.ProviderName + " 更新成功"
                        : result.ProviderName + " 部分更新：" + result.Error;
                }
                else
                {
                    _consecutiveFailures++;
                    string error = string.IsNullOrEmpty(result.Error) ? "未获取到行情" : result.Error;
                    if (_lastFetchAt == DateTime.MinValue)
                    {
                        _statusMessage = "行情获取失败（连续 "
                            + _consecutiveFailures.ToString() + " 次）· 暂无可用缓存：" + error;
                    }
                    else
                    {
                        int ageSeconds = Math.Max(0, (int)(chinaNow - _lastFetchAt).TotalSeconds);
                        _statusMessage = "行情获取失败（连续 "
                            + _consecutiveFailures.ToString() + " 次）· 显示 "
                            + _lastFetchAt.ToString("HH:mm:ss") + " 缓存价格，已 "
                            + ageSeconds.ToString() + " 秒：" + error;
                    }
                }
            }

            if (received.Count > 0 && failuresBefore > 0)
            {
                AppLogger.Info("Market data recovered after "
                    + failuresBefore.ToString() + " failure(s).");
            }
            else if (received.Count == 0)
            {
                AppLogger.Warn("Market data unavailable. Consecutive failures: "
                    + ConsecutiveFailures.ToString() + ". " + result.Error);
            }

            if (received.Count == 0)
            {
                bool recoverTransport = false;
                lock (_sync)
                {
                    if (_consecutiveFailures >= 3
                        && (_lastTransportResetAt == DateTime.MinValue
                            || chinaNow - _lastTransportResetAt >= TimeSpan.FromMinutes(1)))
                    {
                        _lastTransportResetAt = chinaNow;
                        recoverTransport = true;
                    }
                }

                if (recoverTransport)
                {
                    try
                    {
                        _marketData.RecoverTransport();
                        lock (_sync)
                        {
                            _statusMessage += "；已重置行情连接";
                        }
                        AppLogger.Warn("Market data transport reset after repeated failures.");
                    }
                    catch (Exception ex)
                    {
                        AppLogger.Error("Market data transport reset failed.", ex);
                    }
                }
            }

            int staleQuotes = 0;
            if (evaluateTriggers && received.Count > 0)
            {
                if (_firstEvaluationForSession)
                {
                    ResetStartupFlags(snapshotStocks, chinaNow);
                }

                for (int i = 0; i < snapshotStocks.Count; i++)
                {
                    StockConfig stock = snapshotStocks[i];
                    Quote quote;
                    if (!stock.Enabled || !received.TryGetValue(stock.Id, out quote)) continue;
                    if (!quote.IsValid) continue;
                    if (!MarketClock.IsFreshTradingDate(quote, chinaNow)) continue;
                    if (!MarketClock.IsQuoteFresh(
                        quote,
                        chinaNow,
                        TimeSpan.FromSeconds(_state.Settings.StaleQuoteSeconds)))
                    {
                        staleQuotes++;
                        continue;
                    }

                    StockRuntimeState runtime = _state.GetRuntime(stock.Id, chinaNow.ToString("yyyy-MM-dd"));
                    DateTime previousUpNotifiedAt = runtime.Up.LastNotifiedAt;
                    DateTime previousDownNotifiedAt = runtime.Down.LastNotifiedAt;
                    RuleEvaluation evaluation = _ruleEngine.Evaluate(
                        stock,
                        quote,
                        runtime,
                        chinaNow,
                        _firstEvaluationForSession);

                    if (evaluation.UpTrigger != null && evaluation.UpTrigger.ShouldNotify)
                    {
                        AddTriggerRecord(
                            stock,
                            quote,
                            evaluation.UpTrigger,
                            previousUpNotifiedAt,
                            chinaNow,
                            newTriggers,
                            deliveredTriggers);
                        stateChanged = true;
                    }

                    if (evaluation.DownTrigger != null && evaluation.DownTrigger.ShouldNotify)
                    {
                        AddTriggerRecord(
                            stock,
                            quote,
                            evaluation.DownTrigger,
                            previousDownNotifiedAt,
                            chinaNow,
                            newTriggers,
                            deliveredTriggers);
                        stateChanged = true;
                    }
                }

                _firstEvaluationForSession = false;

                EvaluateTradeReminders(chinaNow);
                EvaluateBuyTargetReminders(chinaNow);
            }

            if (staleQuotes > 0)
            {
                lock (_sync)
                {
                    _statusMessage += "；" + staleQuotes.ToString() + " 只股票行情未更新";
                }

                bool writeLog = staleQuotes != _lastStaleCount
                    || _lastStaleLogAt == DateTime.MinValue
                    || chinaNow - _lastStaleLogAt >= TimeSpan.FromMinutes(1);
                if (writeLog)
                {
                    _lastStaleLogAt = chinaNow;
                    AppLogger.Warn(staleQuotes.ToString()
                        + " quote(s) were stale and skipped for alert evaluation.");
                }
                _lastStaleCount = staleQuotes;
            }
            else
            {
                _lastStaleCount = 0;
            }

            if (chinaNow - _lastHistorySaveAt >= TimeSpan.FromMinutes(5))
            {
                _lastHistorySaveAt = chinaNow;
                SaveQuoteHistory();
            }

            if (newTriggers.Count > 0)
            {
                for (int i = 0; i < newTriggers.Count; i++)
                {
                    _state.History.Insert(0, newTriggers[i]);
                }
                while (_state.History.Count > 1000)
                {
                    _state.History.RemoveAt(_state.History.Count - 1);
                }
            }

            if (stateChanged || newTriggers.Count > 0 || manual)
            {
                try
                {
                    _store.Save(_state);
                }
                catch
                {
                    // The UI remains usable if a transient disk write fails.
                }
            }

            RaiseSnapshot(false);
            for (int i = 0; i < deliveredTriggers.Count; i++)
            {
                EventHandler<TriggerEventArgs> handler = TriggerRaised;
                if (handler != null) handler(this, new TriggerEventArgs(deliveredTriggers[i]));
            }
        }

        private void AddTriggerRecord(
            StockConfig stock,
            Quote quote,
            RuleTrigger trigger,
            DateTime previousNotifiedAt,
            DateTime chinaNow,
            List<TriggerRecord> allTriggers,
            List<TriggerRecord> deliveredTriggers)
        {
            TriggerRecord record = BuildTrigger(stock, quote, trigger, chinaNow);
            AlertDeliveryDecision decision = AlertPolicy.Evaluate(
                record,
                _state.Settings,
                previousNotifiedAt,
                chinaNow);

            if (!decision.ShouldNotify)
            {
                record.SuppressedReason = decision.SuppressionReason;
                AppLogger.Info("Alert delivery suppressed for "
                    + record.StockCode + " " + record.Direction
                    + ": " + decision.SuppressionReason);
            }
            else
            {
                deliveredTriggers.Add(record);
            }

            allTriggers.Add(record);
        }

        private void EvaluateTradeReminders(DateTime chinaNow)
        {
            if (_tradeLedger == null || _tradeStore == null) return;

            Dictionary<string, Quote> quotes = new Dictionary<string, Quote>();
            lock (_sync)
            {
                foreach (KeyValuePair<string, Quote> pair in _quotes)
                {
                    quotes[pair.Key] = pair.Value;
                }
            }

            List<TradeReminderEventArgs> delivered = new List<TradeReminderEventArgs>();
            lock (_tradeLedger.SyncRoot)
            {
                List<TradeBatch> batches = _tradeLedger.GetOpenBatches();
                if (batches.Count == 0) return;

                int interval = _state.Settings.TradeReminderIntervalMinutes;
                List<TradeReminderGroup> groups = TradeReminderPolicy.EvaluateAll(
                    batches,
                    quotes,
                    chinaNow,
                    _state.Settings.StaleQuoteSeconds,
                    interval);
                if (groups.Count == 0) return;

                bool quiet = AlertPolicy.IsQuietTime(_state.Settings, chinaNow);
                for (int i = 0; i < groups.Count; i++)
                {
                    TradeReminderGroup group = groups[i];
                    TradeAlertRecord record = new TradeAlertRecord();
                    record.Type = NotificationTypes.SellTarget;
                    record.StockId = group.StockId;
                    record.Code = group.Code;
                    record.Name = group.Name;
                    record.Price = group.Price;
                    record.SuggestedQuantity = group.TotalQuantity;
                    record.TriggeredAt = chinaNow;
                    record.Reason = "interval";
                    for (int j = 0; j < group.Decisions.Count; j++)
                    {
                        TradeReminderDecision decision = group.Decisions[j];
                        if (decision.IsFirstOfDay) record.Reason = "first";
                        TradeReminderPolicy.MarkReminded(decision.Batch, chinaNow);
                    }
                    if (quiet)
                    {
                        record.SuppressedReason = AlertPolicy.QuietHoursReason;
                        AppLogger.Info(
                            "Trade target reminder suppressed for "
                            + record.Code
                            + ": "
                            + AlertPolicy.QuietHoursReason);
                    }
                    else
                    {
                        delivered.Add(new TradeReminderEventArgs(group, record));
                    }

                    _tradeLedger.Book.Alerts.Insert(0, record);
                    while (_tradeLedger.Book.Alerts.Count > 1000)
                    {
                        _tradeLedger.Book.Alerts.RemoveAt(_tradeLedger.Book.Alerts.Count - 1);
                    }
                }

                try
                {
                    _tradeStore.Save(_tradeLedger.Book);
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("Trade reminder state save failed: " + ex.Message);
                }
            }

            for (int i = 0; i < delivered.Count; i++)
            {
                EventHandler<TradeReminderEventArgs> handler = TradeReminderRaised;
                if (handler != null) handler(this, delivered[i]);
            }
        }

        private void EvaluateBuyTargetReminders(DateTime chinaNow)
        {
            if (_tradeLedger == null || _tradeStore == null) return;

            Dictionary<string, Quote> quotes = new Dictionary<string, Quote>();
            lock (_sync)
            {
                foreach (KeyValuePair<string, Quote> pair in _quotes)
                {
                    quotes[pair.Key] = pair.Value;
                }
            }

            List<BuyTargetReminderEventArgs> delivered =
                new List<BuyTargetReminderEventArgs>();
            lock (_tradeLedger.SyncRoot)
            {
                List<RebuyTarget> targets = _tradeLedger.GetOpenRebuyTargets();
                if (targets.Count == 0) return;

                List<BuyTargetReminderGroup> groups = BuyTargetReminderPolicy.EvaluateAll(
                    targets,
                    quotes,
                    chinaNow,
                    _state.Settings.StaleQuoteSeconds,
                    _state.Settings.TradeReminderIntervalMinutes);
                if (groups.Count == 0) return;

                bool quiet = AlertPolicy.IsQuietTime(_state.Settings, chinaNow);
                for (int i = 0; i < groups.Count; i++)
                {
                    BuyTargetReminderGroup group = groups[i];
                    TradeAlertRecord record = new TradeAlertRecord();
                    record.Type = NotificationTypes.BuyTarget;
                    record.StockId = group.StockId;
                    record.Code = group.Code;
                    record.Name = group.Name;
                    record.Price = group.Price;
                    record.SuggestedQuantity = group.TotalQuantity;
                    record.TriggeredAt = chinaNow;
                    record.Reason = "interval";
                    for (int j = 0; j < group.Decisions.Count; j++)
                    {
                        BuyTargetReminderDecision decision = group.Decisions[j];
                        if (decision.IsFirstOfDay) record.Reason = "first";
                        BuyTargetReminderPolicy.MarkReminded(decision.Target, chinaNow);
                    }
                    if (quiet)
                    {
                        record.SuppressedReason = AlertPolicy.QuietHoursReason;
                    }
                    else
                    {
                        delivered.Add(new BuyTargetReminderEventArgs(group, record));
                    }
                    _tradeLedger.Book.Alerts.Insert(0, record);
                    while (_tradeLedger.Book.Alerts.Count > 1000)
                    {
                        _tradeLedger.Book.Alerts.RemoveAt(_tradeLedger.Book.Alerts.Count - 1);
                    }
                }

                try
                {
                    _tradeStore.Save(_tradeLedger.Book);
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("Buy target reminder state save failed: " + ex.Message);
                }
            }

            for (int i = 0; i < delivered.Count; i++)
            {
                EventHandler<BuyTargetReminderEventArgs> handler = BuyTargetReminderRaised;
                if (handler != null) handler(this, delivered[i]);
            }
        }

        private void ResetStartupFlags(List<StockConfig> stocks, DateTime chinaNow)
        {
            string today = chinaNow.ToString("yyyy-MM-dd");
            for (int i = 0; i < stocks.Count; i++)
            {
                StockRuntimeState runtime = _state.GetRuntime(stocks[i].Id, today);
                runtime.Up.StartupNotifiedThisRun = false;
                runtime.Down.StartupNotifiedThisRun = false;
            }
        }

        private static TriggerRecord BuildTrigger(StockConfig stock, Quote quote, RuleTrigger trigger, DateTime chinaNow)
        {
            TriggerRecord record = new TriggerRecord();
            record.StockId = stock.Id;
            record.StockCode = stock.Code;
            record.StockName = stock.Name;
            record.Direction = trigger.Direction;
            record.ChangePercent = trigger.ChangePercent;
            record.Price = quote.Price;
            record.BasePrice = trigger.BasePrice;
            record.LevelIndex = trigger.LevelIndex;
            record.NotificationNumber = trigger.NotificationNumber;
            record.Reason = trigger.Reason;
            record.TriggeredAt = chinaNow;
            return record;
        }

        private static StockConfig FindStock(List<StockConfig> stocks, string code, string market)
        {
            for (int i = 0; i < stocks.Count; i++)
            {
                if (string.Equals(stocks[i].Code, code, StringComparison.Ordinal)
                    && (string.IsNullOrEmpty(market) || string.Equals(stocks[i].Market, market, StringComparison.Ordinal)))
                {
                    return stocks[i];
                }
            }

            for (int i = 0; i < stocks.Count; i++)
            {
                if (string.Equals(stocks[i].Code, code, StringComparison.Ordinal)) return stocks[i];
            }
            return null;
        }

        private void AddQuoteHistory(string stockId, Quote quote)
        {
            if (string.IsNullOrEmpty(stockId) || quote == null || !quote.IsValid) return;

            List<Quote> history;
            if (!_quoteHistory.TryGetValue(stockId, out history) || history == null)
            {
                history = new List<Quote>();
                _quoteHistory[stockId] = history;
            }

            history.Add(quote);
            while (history.Count > 40)
            {
                history.RemoveAt(0);
            }
        }

        private bool ShouldCaptureClose(DateTime chinaNow)
        {
            if (!MarketClock.IsCloseCaptureWindow(chinaNow)) return false;

            string today = chinaNow.ToString("yyyy-MM-dd");
            if (string.Equals(_closeCapturedDate, today, StringComparison.Ordinal)) return false;

            _closeCapturedDate = today;
            return true;
        }

        private void MaybeRaiseDailySummary(DateTime chinaNow)
        {
            if (!DailySummary.IsSummaryWindow(chinaNow)) return;
            if (_state.Settings == null || !_state.Settings.MonitoringEnabled) return;

            string today = chinaNow.ToString("yyyy-MM-dd");
            if (string.Equals(_lastSummaryDate, today, StringComparison.Ordinal)) return;

            List<StockConfig> stocks;
            List<TriggerRecord> history;
            Dictionary<string, Quote> quotes = new Dictionary<string, Quote>();
            lock (_sync)
            {
                stocks = _state.Stocks == null
                    ? new List<StockConfig>()
                    : new List<StockConfig>(_state.Stocks);
                history = _state.History == null
                    ? new List<TriggerRecord>()
                    : new List<TriggerRecord>(_state.History);
                foreach (KeyValuePair<string, Quote> pair in _quotes)
                {
                    quotes[pair.Key] = pair.Value;
                }
            }

            DailySummaryReport report = DailySummary.Build(chinaNow, stocks, quotes, history);
            if (report == null) return;

            _lastSummaryDate = today;
            _state.Settings.LastSummaryDate = today;
            try
            {
                _store.Save(_state);
            }
            catch
            {
                // A failed save must not block the summary itself.
            }

            AppLogger.Info("Daily summary: " + report.FullText.Replace("\r\n", " | "));
            EventHandler<DailySummaryEventArgs> handler = DailySummaryRaised;
            if (handler != null) handler(this, new DailySummaryEventArgs(report));
        }

        private int CalculateDataAgeSeconds()
        {
            lock (_sync)
            {
                if (_lastFetchAt == DateTime.MinValue) return -1;
                double age = (MarketClock.Now() - _lastFetchAt).TotalSeconds;
                if (age < 0d) return 0;
                if (age > int.MaxValue) return int.MaxValue;
                return (int)age;
            }
        }

        private void RaiseSnapshot(bool fetching)
        {
            string status;
            string provider;
            DateTime lastFetch;
            int consecutiveFailures;
            bool stale;
            lock (_sync)
            {
                status = _statusMessage;
                provider = _providerName;
                lastFetch = _lastFetchAt;
                consecutiveFailures = _consecutiveFailures;
                if (lastFetch == DateTime.MinValue)
                {
                    stale = false;
                }
                else
                {
                    double age = (MarketClock.Now() - lastFetch).TotalSeconds;
                    stale = age > _state.Settings.StaleQuoteSeconds;
                }
            }

            int dataAgeSeconds = CalculateDataAgeSeconds();
            EventHandler<MonitorSnapshotEventArgs> handler = SnapshotUpdated;
            if (handler != null)
            {
                handler(this, new MonitorSnapshotEventArgs(
                    status,
                    provider,
                    lastFetch,
                    fetching,
                    consecutiveFailures,
                    dataAgeSeconds,
                    stale));
            }
        }
    }
}
