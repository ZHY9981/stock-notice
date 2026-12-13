# Stock Notice 项目交接文档（给下一个 AI Agent）

最后更新：2026-12-13（Asia/Shanghai）

仓库路径：`D:\codex work\stock-notice`
当前分支：`main`
当前最新提交：`fcde749 docs: 同步已推送状态`
当前工作区：在 `fcde749` 之上累计了 SmartScreen/托盘修复、交易台账、通知记录和
申万一级行业板块等功能，全部尚未提交。

---

## 交接资料

- `HANDOFF.md`：当前状态、架构、风险和启动提示词
- `HANDOFF_PROMPT.txt`：新对话可直接粘贴的短提示词
- `PROJECT_STATUS.md` / `AGENTS.md` / `README.md`：功能、约束和运行说明
- `build/`：本地构建 exe、日志和用户数据，不属于 Git 跟踪内容

---

## 0. 先做什么

1. 读本文件 → `AGENTS.md` → `PROJECT_STATUS.md` → `README.md`。
2. 执行 `git status`、`git log --oneline -8`、`git diff`，确认当前未提交改动。
3. **不要**编辑、重置或删除 `build\data\state.json`、`trades.json`、
   `notifications.json`、`industry-snapshots.json`、报价历史和 `build\logs\`。
4. 构建并跑离线测试：
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
   powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\run-tests.ps1
   ```
   预期：构建成功；**204 项测试全部通过**。
5. 先向用户确认是否提交累积改动，不要擅自 commit/push。

---

## 1. 当前状态（非常重要）

### 1.1 Git

- 已推送的最新提交：`fcde749`（`origin/main` 已同步）。
- 截至 2026-12-13：18 个已跟踪文件修改、38 个未跟踪文件/目录项；以
  `git status --short` 的实时结果为准。
- 未提交改动按产品域分为：
  1. 单实例唤醒、关闭隐藏到托盘、SmartScreen/launch.cmd 和图标。
  2. 2027 交易日历补全与回归测试。
  3. 交易台账：买卖/期初持仓、T+1、费用、目标提醒、回补、筛选和右键操作。
  4. 统一通知记录及通知删除/筛选。
  5. 申万一级 31 行业页、breadth、行业快照、热力和历史日期回看。
  6. 新对话所需的 README、AGENTS、PROJECT_STATUS、HANDOFF 和截图。
- 不要重置历史，不要强推，不要在没有用户明确要求时 commit/push。

### 1.2 启动方式与 SmartScreen

- **已诊断**：`build\StockNotice.exe` 没有 `Zone.Identifier`，Smart App Control
  状态为关闭；拦截来自 SmartScreen 对未签名 exe 的应用信誉检查。
- **桌面快捷方式**：只保留
  `C:\Users\ZHY\OneDrive\Desktop\股票涨跌提醒.lnk`，目标直接为
  `D:\codex work\stock-notice\build\StockNotice.exe`，与“倒计时”的启动方式一致。
- `股票涨跌提醒.lnk.bak` 已按用户要求删除；根目录 `launch.cmd` 仅作手动备用。
- 这不会修改系统 SmartScreen 设置，也不会让 exe 获得签名信誉。直接运行 exe
  第一次可能弹窗，需要选择“更多信息 → 仍要运行”；对外分发仍需受信任的
  CA/OV/EV 证书。

### 1.3 已验证

- `build.ps1` 构建成功（当前 exe 未签名）；最后构建时间
  `2026-12-12 20:27:20`，SHA-256
  `0F5417FD245A48310D39E0CB0158566FAA4F967CF6DCF5EFEA0571BB0CD9901F`。
- `tools\run-tests.ps1`：**204 项全部通过**。
- 交接时 StockNotice 进程未运行；最后运行 PID 为 `51256`。
- 桌面快捷方式目标已核验为直接运行 `build\StockNotice.exe`，桌面仅剩一个快捷方式。
- 当前界面截图：`concepts\main-ui-sidebar-current.png`、
  `main-ui-trade-current.png`、`main-ui-industry-current.png`、
  `main-ui-notifications-current.png`。
- 交互：今日触发时间线点一行会选中并定位股票；「查看全部」进入通知记录。
- 单实例/关闭行为（12-08 实测）：
  - 模拟点 X 后进程仍在，`IsIconic=True`，窗口可见；
  - 再次启动后进程数仍为 1，窗口恢复为非最小化并取得前台焦点。
- 行业页实测（2026-12-12）：31 个申万一级行业完整返回，breadth 和成交额由
  31 行业成份股行情计算；快照 `2026-12-11` 已写入
  `build\data\industry-snapshots.json`。
- 个股/指数联网行情（2026-11-13，完整访问权限）：
  - `600519` 1435.26（+1.77%）
  - `000001` 12.07（+2.37%）
  - 上证 3634.35（-0.59%）、深成 10968.79（-2.05%）、创业板 2426.08（-3.32%）
  - 2026-12-08 在默认 DSH 沙箱下 TLS 握手失败（`SEC_E_NO_CREDENTIALS`），
    需要完整访问权限或正常桌面环境才能复测。

### 1.4 近期 UI 改动（已提交，供背景）

- 顶栏内联：监控股票、今日触发、行情时间；右侧新增上证/深成/创业板指数条。
- 窗口宽度小于 1340 逻辑像素时收起「行情时间」，时间移到状态栏。
- 监控表增加固定卡片头和固定列标题，列表在卡片内滚动。
- 今日触发时间线：最近 3 条、点击定位、查看全部、空状态。
- 指数刷新异步，不阻塞股票轮询；指数失败保留上一次有效值。

### 1.5 交易记录功能（2026-12-08，尚未提交）

- 新增“交易记录”页，手工录入买入、卖出和期初持仓；成交额自动计算，费用单独录入。
- 买入形成独立批次；卖出手工选择批次，支持部分卖出、安全修改和删除。
- 利润按 `(卖出价 − 买入价) × 卖出数量` 计算，当前不扣费用。
- 买入按 100 股单位；部分卖出按 100 股单位，零股可一次清仓；买卖均执行 T+1。
- 每个批次独立设置目标涨幅，默认 2%；每交易日首次达到目标立即提醒，之后默认
  每 5 分钟重复一次；同股多个批次合并为一条通知。
- 数据保存到 `build\data\trades.json`，与 `state.json` 分离。
- 交易页、买入窗口、卖出窗口和设置页均已通过隔离预览截图检查。
- 截图归档在 `concepts\main-ui-trade-current.png`、`trade-entry-dialog.png`、
  `trade-sell-dialog.png` 和 `settings-window-current.png`。
- 软件图标已改为深蓝渐变圆角方块、白色上升折线和红色提醒点；`src\app.ico`
  含 7 个尺寸，托盘使用与倒计时相同的自绘 32 像素 HICON。预览在
  `concepts\app-icon-current.png`。
- 托盘通知点击改为先恢复窗口再选择股票；DataGridView 滚动定位增加安全保护，
  修复“没有可供显示的行”的未处理异常，并增加 UI 线程异常日志入口。
- 修复交易提醒重复：`TradeBook.NormalizeForLoad()` 只在读取时解析时间文本，
  保存时不会把旧 `LastReminderAtText` 反向写回内存中的最新提醒时间。
- 卖出记录可启用买入目标：默认按卖出价下跌 3% 计算买回价，每交易日首次和
  后续重复间隔提醒；买入可关联待回补目标并扣减剩余数量。
- 新增统一“通知记录”页，只保存实际发出的股票阈值、卖出目标、买入目标和
  收盘汇总通知，支持按类型、日期、股票筛选。
- 2026-12-10 交易台账重构：页面改为“持仓情况、买入情况、卖出情况”三区布局；
  新增期初、买入、卖出按钮分别位于对应区域左上角，顶部统一操作栏已删除。
  持仓、买入和卖出记录均可右键修改、删除，持仓行额外支持右键卖出。
- 2026-12-12 卖出窗口增加目标价联动：输入“下跌目标”百分比时，右侧实时显示
  `卖出价 ×（1 − 下跌目标% / 100）` 对应的买回价格。
- 2026-12-12 交易台账改为“持仓通栏、买入与卖出左右并列”的布局；买入和卖出
  两侧使用对齐的核心列。期初持仓不再进入买入表，只在持仓区展示，持仓数量改为
  `当前数量 / 初始数量`。
- 2026-12-12 买入/期初录入窗口增加目标价联动：输入“目标涨幅”百分比时，右侧
  实时显示 `成交价格 ×（1 + 目标涨幅% / 100）` 对应的目标价。
- 2026-12-12 交易台账三个新增按钮统一为同一蓝色主按钮样式，`+` 与文字作为
  一个整体居中显示。
- 2026-12-12 买入和卖出区域增加独立股票筛选框；选项来自已有交易记录或持仓，
  默认“全部股票”，筛选后只影响对应区域的记录列表并保持选择。
- 2026-12-12 新增 A 股行业板块页：申万一级 31 行业、行业热力、涨跌幅、
  breadth、上涨/下跌家数、成交额占比和基础信号。申万实时指数 + 嵌入成份股目录
  + 腾讯成份股行情计算；每日快照写入 `industry-snapshots.json`。
- UI 已按方案 A 改为左侧“行情总览、交易台账、行业板块、通知中心”四项导航；三套主题调整为
  冰川蓝白、石墨青绿、深海夜盘。实机预览截图在
  `concepts\main-ui-sidebar-current.png` 和 `main-ui-trade-current.png`。
- `tools\run-tests.ps1` 当前 204 项通过；正式 `build.ps1` 已于 2026-12-12 20:27
  成功，新版本已通过 `launch.cmd` 重新启动（PID 51256），并确认四项导航和
  申万一级行业页正常。

---

## 2. 项目定位与用户

Windows 桌面 A 股涨跌提醒工具：

- 监控自选 A 股，交易时段每 5 秒轮询。
- 涨跌幅越过阈值时弹 Windows 通知；持续涨跌按 1% 档位继续提醒。
- 收盘后 15:05–17:00 推送当日汇总。
- 单 exe、无第三方运行时；数据与日志默认在程序目录，目录不可写时回退到
  `%LocalAppData%\StockNotice\`。
- 当前用户监控 4 只：中国船舶、恒瑞医药、万马股份、紫金矿业。

用户特别在意的体验：

1. 双击桌面快捷方式不要每次被 SmartScreen 拦截。
2. 关闭主窗口后要能在后台看到程序；再次双击快捷方式应唤出已有窗口，
   而不是提示“已经在运行”。

---

## 3. 环境与命令

- Windows 10/11，.NET Framework 4.x；使用系统自带 `csc.exe` 编译。
- 不引入 NuGet、Python、Node.js、SQLite 或其他运行时依赖。
- 根目录命令：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\run-tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\check-marketdata.ps1 600519
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\check-marketdata.ps1 000001
```

- 构建产物：`build\StockNotice.exe`（当前未签名）。
- 演示模式：`run-demo.cmd` 或 `build\StockNotice.exe --demo`。
- 桌面快捷方式：
  `C:\Users\ZHY\OneDrive\Desktop\股票涨跌提醒.lnk`
  当前目标：`D:\codex work\stock-notice\build\StockNotice.exe`，无参数，
  工作目录为 `D:\codex work\stock-notice\build`。
- 运行测试会编译 `tools\RuleEngineTests.cs` + 源码（不包括界面文件），
  产物 `build\RuleEngineTests.exe`，不进 `build.ps1`。
- DSH 环境注意：
  - 默认沙箱令牌无法完成 Schannel TLS，联网检查需完整访问权限。
  - GitHub 默认解析 IP 曾被阻断；如要 push，可能需要
    `git -c http.curloptResolve=github.com:443:140.82.112.3 push origin main`
    （该 IP 是当时的可用值，不保证长期有效）。

---

## 4. 架构与数据流

关键文件：

| 文件 | 作用 |
| --- | --- |
| `src/Program.cs` | 入口、单实例、演示数据、第二次启动激活已有窗口 |
| `src/MainForm.cs` | 主窗口、顶栏、监控表、时间线、详情、托盘、通知、关闭行为 |
| `src/MonitorService.cs` | 5 秒轮询、行情缓存、规则评估、状态保存、指数异步刷新 |
| `src/MarketDataProvider.cs` | AKShare → 东方财富 → 腾讯 降级链、指数拉取 |
| `src/IndexCatalog.cs` | 上证/深成/创业板目录、代码映射、演示指数 |
| `src/RuleEngine.cs` | 阈值/1% 档位/重置状态机 |
| `src/AlertPolicy.cs` | 冷却、免打扰投递决策 |
| `src/DailySummary.cs` | 收盘汇总文本（纯逻辑） |
| `src/MarketClock.cs` | 交易时段、收盘补取窗口、时间格式 |
| `src/TradingCalendar.cs` | 嵌入交易日历 |
| `src/QuoteHistoryStore.cs` | 当天价格样本落盘 |
| `src/JsonStateStore.cs` | `state.json` 读写/备份/损坏回退 |
| `src/UiControls.cs` | 圆角面板、状态胶囊、图标、指数条、触发时间线、折线 |
| `src/AppResources.cs` | 三个主题的全部颜色和高 DPI 尺寸 |
| `src/SettingsForm.cs` / `StockEditForm.cs` / `StockPickForm.cs` | 设置/编辑/多结果选择对话框 |
| `src/StartupCheck.cs` / `AppLogger.cs` | 启动自检/日志 |
| `src/TradeModels.cs` / `TradeLedger.cs` | 买入批次、卖出匹配、数量校验和利润 |
| `src/TradeReminderPolicy.cs` / `TradeStore.cs` | 卖出目标提醒与 trades.json 持久化 |
| `src/TradeEntryForm.cs` / `TradeSellForm.cs` | 交易录入和卖出批次选择窗口 |
| `src/IndustryModels.cs` / `IndustryCatalog.cs` | 申万行业模型、规则和嵌入目录 |
| `src/IndustryDataService.cs` / `IndustrySnapshotStore.cs` | 行业行情计算和每日快照 |
| `src/IndustryPage.cs` | 行业热力与涨跌明细页面 |
| `tools/RuleEngineTests.cs` | 204 项离线测试 |
| `tools/MarketDataLiveCheck.cs` | 联网检查个股 + 三只指数 |
| `tools/make-signing-cert.ps1` / `sign-exe.ps1` | 本地自签名实验，不参与正常构建 |

主数据流：

```text
Timer(5s)
  -> MonitorService.PollCoreAsync
     -> MarketDataService.GetQuotesAsync(stocks)   // AKShare/EastMoney/Tencent
     -> RuleEngine.Evaluate(stock, quote, runtime)
     -> AlertPolicy.Evaluate(record, settings, ...)
     -> state.History / Notification / UI snapshot
     -> QuoteHistoryStore.Save (每 5 分钟/退出)
     -> 异步 QueueIndexRefresh (不阻塞股票轮询)
```

指数链路：

```text
MainForm.RefreshStats()
  -> MonitorService.GetIndexQuotes() // 3 slots, 缺失为 null
  -> HeaderIndexStrip.SetQuotes()
MonitorService.RefreshIndexQuotesAsync()
  -> MarketDataService.GetIndexQuotesAsync()
  -> ApplyIndexQuotes() + IndexQuotesUpdated 事件
```

规则/提醒要点：

- 首次越过上涨/下跌阈值通知一次。
- 之后每进入新的 1% 档位通知一次并刷新额度；同档位最多 3 次。
- 回落到「阈值 − 重置幅度」以下重新计数。
- 冷却/免打扰只抑制通知投递，仍写入触发记录。
- 超过 `StaleQuoteSeconds` 的行情不参与提醒，但可显示为陈旧数据。
- 交易时段 9:30–11:30、13:00–15:00；15:00 整不算交易中；
  15:00–15:02 补取一次收盘价；15:05–17:00 汇总只发一次。
- 指数只展示，不参与提醒。

状态持久化：

- `build\data\state.json`：`Settings`、`Stocks`、`Runtime`、`History`（最多 1000 条）、
  `UpdatedAt`；写入时保留 `.bak`。
- 数据目录不可写时回退到 `%LocalAppData%\StockNotice\data\state.json`。
- `build\data\quote-history.json`：当天价格样本，图表用；跨天失效。
- 日志：`build\logs\stock-notice-YYYYMMDD.log`。

---

## 5. 界面结构（当前）

- 顶栏（`MainForm.BuildHeader`）：
  - 品牌区、3 个内联指标（监控股票 / 今日触发 / 行情时间）、指数条、
    弹性空白、状态胶囊（健康、交易时段）、暂停/设置按钮。
  - 宽度 `< 1340` 逻辑像素时隐藏「行情时间」，状态栏显示更新时间。
  - 指数条 `HeaderIndexStrip`：上证/深成/创业板，缺失显示 `--`，
    深色顶栏专用红/绿颜色（`AppResources.HeaderUp/HeaderDown`）。
- 工具栏：添加、立即刷新、编辑、删除、右侧提示。
- 监控表：
  - 卡片头「自选 N 只 · 表头固定 · 列表内滚动」；
  - DataGridView 列标题固定，行滚动；`ScrollBars.Vertical`。
- 时间线（`TriggerTimeline`）：
  - 当天最近 3 条，时间/股票/方向+涨跌幅/价格/第 N 次；
  - 行点击定位股票，查看全部进入通知记录，空状态提示。
- 详情面板：名称/代码/状态、价格/涨跌、折线、基准/阈值/重置/提醒间隔、
  新鲜度、免打扰、今日汇总、编辑按钮。
- 底部状态栏：下一时段、状态消息、行情来源。
- 主题：`default`、`ink`、`graphite`；颜色只在 `AppResources.cs`。
- 关闭行为：X → 隐藏到系统托盘（`e.Cancel=true` + `BeginInvoke(Hide)`），
  不占任务栏，托盘图标保留；真正退出用托盘「退出」。窗口最小化按钮仍最小化到任务栏。
- 单实例：`Mutex("StockNotice.SingleInstance")`；第二次启动
  `FindWindow("股票涨跌提醒")` + `ShowWindow(SW_RESTORE)` + `SetForegroundWindow`
  + `AttachThreadInput` 强制前台，然后退出第二进程。

截图：

- `concepts/main-ui-current-wide.png`
- `concepts/main-ui-current-scrolled.png`
- `concepts/main-ui-current-compact.png`
- `concepts/main-ui-current-empty.png`
- `concepts/main-ui-current-ink.png`

---

## 6. 行情来源与约束

- 顺序固定：AKShare（东方财富个股接口）→ 东方财富批量 → 腾讯行情。
- AKShare 是原生 HTTP 协议，不调用 Python。
- 单源失败/无有效价必须继续下一个源；全部失败保留最后一次有效行情。
- 所有请求有超时（HttpClient 10 秒）；连续失败 3 次后重建 HTTP 连接。
- 指数请求与股票请求共用 provider 链，但**不写** `LastProviderName/LastError`，
  防止指数失败污染股票健康状态。
- 联网检查脚本使用 `MarketDataLiveCheck`，会验证个股 + 3 只指数；
  需要网络/TLS，不属于离线测试。

---

## 7. 用户数据（不要动）

- `build\data\state.json`（+ `.bak`）：用户配置、监控股票、触发历史。
- `build\data\quote-history.json`：当天折线样本。
- `build\data\trades.json`（+ `.bak`）：交易台账、提醒和回补目标。
- `build\data\notifications.json`（+ `.bak`）：实际发出的通知记录。
- `build\data\industry-snapshots.json`（+ `.bak`）：申万一级行业每日快照。
- `build\logs\`：运行日志。
- 当前用户数据（截至交接）：
  - 监控 4 只：中国船舶、恒瑞医药、万马股份、紫金矿业。
  - 历史记录有 11 月及以前的触发；不要清空。
  - 行业快照当前保留 `2026-12-11` 的 31 个一级行业。
- 开发/截图请使用隔离副本（如 `build\ui-preview*\`），不要拿真实 `state.json`
  做演示或测试。

---

## 8. 构建/测试/验收标准

修改代码后必须：

1. `build.ps1` 成功。
2. `run-tests.ps1` **204 项全通过**。
3. `git diff --check` 无空白错误。
4. 改行情代码：联网检查沪市、深市各一只（有网络时）。
5. 改界面：截图验收（宽屏 + 最小窗口 + 相关状态）。
6. README / AGENTS / PROJECT_STATUS 与行为一致。

不要使用字符串插值、表达式成员、`nameof`、记录类型等 C# 6+ 语法；
目标编译器是 .NET Framework 的 `csc.exe`（C# 5）。

---

## 9. 未完成 / 风险（按优先级）

1. **SmartScreen**：桌面快捷方式直接运行 exe，与倒计时一致。新版未签名 exe
   第一次启动可能要求人工确认；对外分发必须使用受信任证书。
2. **交易日历覆盖到 2027-12-31**：AKShare 当前仍止于 2026-12-31；2027 年
   已按国务院正式通知补全。2027 年底前需继续依据正式通知补全，不得推算。
3. **18 个修改文件 + 38 个未跟踪项**：先 review `git diff` 和 `git status`，
   跑构建/测试，经用户同意后再提交/推送。
4. **指数条**：固定三只、不可配置、无行情年龄/陈旧标识；指数失败静默保留旧值。
5. **时间线**：没有标记被冷却/免打扰抑制的记录（数据里有 `SuppressedReason`）。
6. **通知上限**：同档位 3 次固定，未做成可配置。
7. **关闭行为**：当前按用户要求隐藏到系统托盘；若以后希望关闭时进入任务栏，
   应做成可配置，而不是直接回退。
8. **行业主力净流入**：东财行业接口当前持续断连，快照中该字段为空；不得填 0，
   也不得把腾讯派生值标为东财原值。
9. **行业层级**：首版仅申万一级；二级 134 和概念题材栏目尚未实现。
10. **DSH 沙箱**：默认低完整性/无 TLS 凭证，联网检查需完整访问；GitHub push
   可能需要替换解析 IP（见第 3 节）。
11. **签名脚本**：`make-signing-cert.ps1` / `sign-exe.ps1` 仅本地实验，
   不要重新接回 `build.ps1`，除非换成受信任证书。

---

## 10. 下一步建议

1. 先让用户确认是否提交这批累计改动。建议按域拆分：
   `fix: 托盘与单实例`、`feat: 交易台账与通知`、
   `feat: 申万一级行业板块`、`docs: 更新交接与截图`。
2. 若继续行业模块：优先解决东财行业接口不可用时的主力净流入来源；不要把缺失值
   填 0，也不要把腾讯/申万派生值伪装成东财原值。
3. 行业后续按用户确认的口径扩展：二级 134 独立成结构表，概念板块独立成题材
   归因栏，三张表不混排。
4. 2027 年底前，依据国务院/交易所正式通知补全 2028 年交易日历。
5. 保留现有用户数据；任何清理、迁移或提交前必须单独获得用户明确授权。

---

## 11. 关键文件（用 `rg` 按方法名定位）

- `src/Program.cs`：单实例、主窗口构造和行业服务初始化
- `src/MainForm.cs`：四项导航、交易台账、通知记录、托盘和事件分发
- `src/IndustryPage.cs`：行业热力、明细表和历史日期切换
- `src/IndustryDataService.cs`：申万实时指数、腾讯成份股行情和 breadth 计算
- `src/IndustryModels.cs` / `IndustryCatalog.cs` / `IndustrySnapshotStore.cs`
- `src/MonitorService.cs`：个股轮询、指数刷新和提醒触发
- `src/UiControls.cs`：指数条、触发时间线、行情折线和通用对话框控件
- `build.ps1`：构建，末尾不再签名
- `launch.cmd`：手动备用启动器，桌面快捷方式不再调用
- `tools/run-tests.ps1`：204 项离线测试
- `PROJECT_STATUS.md`：项目状态与下一步
- `AGENTS.md`：维护约束/命令

---

## 12. 给下一个 Agent 的启动提示词（可直接复制）

```text
你接手 D:\codex work\stock-notice 的 Stock Notice 项目。请先读 HANDOFF.md、
AGENTS.md、PROJECT_STATUS.md 和 README.md，再执行 git status、git log --oneline -8。

当前 main HEAD 为 fcde749，origin/main 已同步；工作区累计了 SmartScreen/托盘修复、
交易台账、统一通知记录和申万一级 31 行业板块，全部未提交（以 git status 为准）。
不要重置历史，不要直接改 state.json、trades.json、notifications.json、
industry-snapshots.json、报价历史或 build\logs。
先跑 tools\run-tests.ps1（预期 204 项通过），需要重建时再跑 build.ps1。
先向用户确认是否提交，以及下一步是继续行业模块还是处理其他功能。

当前桌面只保留一个 `股票涨跌提醒.lnk`，直接启动 `build\StockNotice.exe`，
与倒计时相同；`launch.cmd` 仅为手动备用。新版未签名 exe 第一次启动可能要求
人工确认，分发版本需要受信任的 CA/OV/EV 代码签名证书。
交易日历已覆盖到 2027-12-31；2027 年底前需依据正式通知补全下一年度。
行业首版只展示申万一级；二级和概念板块必须保持独立，不得混入一级排名。
东财主力净流入当前接口不可用时显示“数据不可用”，不得填 0 或估算。
```
