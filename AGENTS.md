# Stock Notice 维护说明

## 项目定位

这是一个 Windows A 股涨跌提醒工具，使用 C#、WinForms 和 .NET Framework
构建。程序需要保持单文件部署，不引入 Python、Node.js、NuGet 或其他运行时依赖。

## 标准命令

在仓库根目录执行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\run-tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\check-marketdata.ps1 600519
```

- `build.ps1` 构建 `build\StockNotice.exe`，会关闭正在运行的 StockNotice。
- `run-tests.ps1` 编译并运行规则状态机、行情字段解析和交易账本测试。
- `check-marketdata.ps1` 需要联网，不属于离线测试。
- 只修改文档时不必构建；修改代码后必须构建并运行完整离线测试。
- `build.ps1` 不再用本地自签名证书签名：自签名无法建立 SmartScreen 信誉，
  反而可能让文件和已签名程序一样被评估。需要分发时，用受信任的 CA/EV
  代码签名证书手动签名（`tools\sign-exe.ps1` 仅保留作本地实验，不参与构建）。
- 桌面只保留一个 `股票涨跌提醒.lnk`，直接启动 `build\StockNotice.exe`，
  与“倒计时”的启动方式一致。`launch.cmd` 仅作为手动备用，不创建额外快捷方式。

## 核心模块

- `Program.cs`：入口、单实例和演示数据。
- `MainForm.cs`：主窗口、托盘、通知和用户交互。
- `MonitorService.cs`：轮询调度、状态保存和通知触发。
- `RuleEngine.cs`：涨跌阈值状态机，是核心业务逻辑。
- `AlertPolicy.cs`：冷却时间和免打扰时段的投递决策。
- `DailySummary.cs`：收盘汇总文本构建（纯逻辑，可离线测试）。
- `QuoteHistoryStore.cs`：当天行情样本落盘，供详情折线在重启后恢复。
- `TradingCalendar.cs`：嵌入式 A 股交易日历。
- `MarketDataProvider.cs`：行情源选择和降级。
- `IMarketQuoteProvider.cs`：可替换行情源接口。
- `AkShareQuoteParser.cs`：AKShare 个股报价协议解析。
- `IndustryDataService.cs`：申万一级实时指数、腾讯成份股行情、breadth 和快照组装。
- `IndustrySnapshotStore.cs`：`industry-snapshots.json` 的每日快照持久化。
- `IndustryPage.cs`：行业热力、明细表和日期回看页面。
- `AppLogger.cs`：运行日志和日志目录回退。
- `StartupCheck.cs`：启动自检。
- `UiControls.cs`：通用视觉控件、本地图标绘制，以及对话框共用的 `DialogUi`。
- `JsonStateStore.cs`：`state.json` 持久化和容错。
- `AppResources.cs`：颜色、主题和高 DPI 尺寸。
- `tools\make-icon.ps1`：生成多尺寸 `src\app.ico`；修改图标时必须同步
  `AppResources.CreateIconBitmap` 的几何和配色。
- `TradeModels.cs`：交易批次、买卖成交和卖出提醒记录。
- `TradeLedger.cs`：买入、期初持仓、卖出匹配、数量、修改删除和利润规则。
- `TradeReminderPolicy.cs`：T+1、目标价、每日首次和重复提醒决策。
- `BuyTargetReminderPolicy.cs`：卖出后回补目标、每日首次和重复提醒决策。
- `TradeStore.cs`：独立保存 `trades.json`，不改变 `state.json` 字段含义。
- `NotificationStore.cs` / `NotificationBackfill.cs`：保存实际发出的通知并迁移历史。
- `TradeEntryForm.cs` / `TradeSellForm.cs`：交易录入和批次匹配界面。

## 行情约束

- 行情源顺序固定为 AKShare、东方财富批量接口、腾讯行情。
- AKShare 通过原生 HTTP 协议接入，不安装或调用 Python 版 AKShare。
- 某个行情源失败或没有有效价格时，必须继续尝试后续来源。
- 所有来源失败时保留最后一次有效行情，不能清空用户看到的价格。
- 所有行情请求必须设置明确超时，不能无限等待；调整轮询间隔时同步检查超时设置。
- 超过 `StaleQuoteSeconds` 的行情不得参与提醒，但可以继续显示为陈旧数据。
- 交易时段以下午 15:00 为界（15:00:00 本身不算交易中）；收盘后 2 分钟内补取
  一次收盘价，之后停止轮询。
- 行情陈旧只影响提醒判断；stale 日志每分钟最多写一条，避免收盘后刷屏。
- 收盘汇总在交易日 15:05–17:00 之间只发一次，日期写入 `Settings.LastSummaryDate`。
- 连续行情失败时必须继续重试，并在达到阈值后重建 HTTP 连接。
- 修改行情代码后，至少联网检查一只沪市股票和一只深市股票。
- 交易日历使用 `src/trading-calendar.json`：优先同步 AKShare 官方日历；AKShare
  尚未覆盖未来年份时，只能依据国务院或交易所正式休市通知补全，不得推算。

## 兼容约束

- 使用 Windows 自带 `csc.exe` 可编译的 C# 5 语法。
- 不使用字符串插值、表达式成员、记录类型、`nameof` 或其他新语法。
- 不修改 `state.json` 字段名和含义；必须变更时提供向后兼容的归一化逻辑。
- 不直接编辑或重置 `build\data\state.json` 中的用户配置和历史记录。
- 保留单实例、系统托盘、关闭后后台监控和开机启动行为；点击主窗口关闭按钮
  隐藏到系统托盘且不占任务栏，再次启动应唤出已有窗口，而不是提示“已经在运行”。
- 不删除现有主题，不把界面颜色分散到各个窗口。
- 操作按钮使用蓝色 `Accent`；红色和绿色仅用于上涨、下跌和对应风险状态。
- 主窗口保持“顶部行情状态、左侧功能导航、主内容工作区”的终端布局；
  行情页内部保持“左侧监控表、右侧详情”的高密度结构。
- 左侧保留“行情总览、交易台账、行业板块、通知中心”四个页面；原始触发历史仅作为内部
  审计数据保留，不再单独提供界面入口。
- 冷却和免打扰只能抑制通知投递，不能丢失触发记录。
- 提醒额度：首次越过阈值通知一次；之后每进入新的 1% 档位通知一次并刷新额度，
  同一档位内最多 3 次；回落到阈值减重置幅度以下重新计数。
- 日志写入失败不能让监控线程退出。

- 交易时间使用显式本地时间字符串保存，不能依赖 `JavaScriptSerializer`
  默认的 `DateTime` 往返格式，否则会出现 UTC/本地时间偏移。
- 交易数据读取必须使用 `TradeBook.NormalizeForLoad()` 解析时间字符串；保存时
  只能写回时间字符串，不能再次从旧文本覆盖内存中的最新提醒时间。
- 每笔买入形成独立批次；卖出必须关联一个买入批次，剩余数量不能为负。
- 买入数量使用 100 股整数单位；部分卖出使用 100 股整数单位，零股只能一次清仓。
- 买入当天遵循 T+1，不得卖出或发送卖出目标提醒。
- 卖出目标默认 2%，每个批次可覆盖；默认重复间隔 5 分钟，可在设置中修改。
- 同一股票多个买入批次同时达到目标时必须合并为一条通知。
- 卖出记录可启用买入目标；默认下跌 3%，按卖出价计算目标买回价。
- 卖出窗口的“下跌目标”输入旁必须同步显示对应买回价，计算口径保持
  `卖出价 × (1 - 下跌目标% / 100)`，并随卖出价和百分比实时刷新。
- 买入和期初持仓窗口的“目标涨幅”输入旁必须同步显示对应目标价，计算口径保持
  `成交价格 × (1 + 目标涨幅% / 100)`，并随成交价格和百分比实时刷新。
- 买入可关联一个待回补卖出目标；部分买回扣减剩余数量，超过部分形成普通买入批次。
- 统一通知记录只保存实际发出的通知，不保存免打扰、冷却或陈旧行情抑制项。
- 通知记录类型包含股票阈值、卖出目标、买入目标和收盘汇总。
- 费用按每笔交易手工录入，当前利润计算不扣除费用。
- 交易数据写入 `trades.json`，不得删除或重置用户已有的交易记录。
- 交易台账保持“持仓情况通栏、买入情况与卖出情况左右并列”的布局；新增按钮位于
  对应区域左上角，任意记录必须可通过右键修改和删除，持仓行额外提供右键卖出。
- 交易台账三个新增按钮必须使用同一种主按钮颜色，`+` 和按钮文字作为整体居中，
  不得使用会造成图标与文字分离错位的布局。
- 买入和卖出区域各保留一个独立股票筛选框；默认值为“全部股票”，选项至少覆盖
  交易账本中已有买卖记录或持仓的股票，刷新数据时必须保持当前选择。
- 期初持仓只出现在持仓情况中，不进入买入记录；持仓数量显示为
  `当前剩余数量 / 初始数量`。
- 行业板块框架固定使用申万口径：一级 31 定风格、二级 134 定结构、概念板块只做
  题材归因且不参与行业排名。首版先实现申万一级，不得把东财混合层级直接当排名表。
- 行业数值由代码计算并落盘，AI 或界面层不得自行产生或推算数字。缺失字段写
  “数据不可用”，禁止填 0。
- breadth 必须由板块内上涨家数/有效成份股总数计算；涨跌幅与 breadth 背离时
  必须保留“假涨/真涨”等规则标签。
- 行业快照写入 `industry-snapshots.json`，按交易日去重，不得删除既有历史快照。

## 开发方式

- 优先在稳定的公开接缝测试：`RuleEngine.Evaluate`、
  `AkShareQuoteParser.Parse`、`TradeLedger` 和 `TradeReminderPolicy`。
- 修复复杂问题时先建立可重复的失败检查，再做最小修复。
- 新行为先补行为测试，避免测试私有实现细节。
- 网络接口测试与离线测试分开，CI 只运行稳定的离线测试。
- 对话框布局改动后用 `tools\DialogPreview.cs` 单独渲染截图验收：
  `csc /main:DialogPreview ... src\*.cs tools\DialogPreview.cs`，产物不进 `build.ps1`。
- 避免为当前不需要的扩展提前增加抽象。
- 未经用户明确要求，不提交 Git commit，不执行推送或重写历史。

## 完成标准

代码修改完成前至少确认：

1. 构建成功。
2. 离线测试全部通过。
3. `git diff --check` 没有空白错误。
4. 行情相关修改通过真实沪市、深市抽查。
5. README 和界面说明与行为保持一致。
