# 股票涨跌提醒（Stock Notice）

[![build](https://github.com/ZHY9981/stock-notice/actions/workflows/build.yml/badge.svg)](https://github.com/ZHY9981/stock-notice/actions/workflows/build.yml)

Windows 桌面 A 股涨跌提醒程序。监控指定股票的涨跌幅，达到设定阈值后通过
Windows 系统通知提醒，点击通知可回到主窗口并定位到对应股票。

## 当前功能

- 自选股票管理：添加、编辑、删除、启用/暂停。添加时**代码和公司名称都可以**：
  输入 `600519`、`SH600519`、`600519.SH` 直接查代码，输入「贵州茅台」「茅台」
  甚至拼音 `gzmt` 则按名称搜索。名称命中多只时弹出选择框，只保留沪A / 深A /
  京A，基金、指数、港股、新三板会被过滤掉。
- 股票名称由行情源自动识别，显示在只读的「识别结果」里（名称 · 市场），不需要
  也不允许手填 —— 手动改的名字会在下一次行情刷新时被行情源覆盖，所以界面上
  不再提供第二个名称输入框。若保存时代码尚未查询过，名称先回落为代码，首次
  取到行情后会自动补全。
- 高 DPI 清晰显示：程序声明了系统 DPI 感知，并按当前缩放比例等比缩放所有尺寸，
  所以在 125% / 150% / 200% 缩放下文字是原生绘制的，不会被 Windows 拉伸变模糊。
- 软件图标：深蓝渐变圆角方块、白色上升折线和红色提醒点，包含
  `16/24/32/48/64/128/256` 多尺寸 ICO，并同时用于 exe、窗口、快捷方式和托盘。
- 专业行情终端布局：深色状态顶栏、左侧功能导航、高密度监控表、今日触发时间线、
  右侧股票详情和本地行情折线；红色和绿色只表示涨跌。
- 顶栏行情条：监控数量、今日触发次数、行情时间内联显示，旁边是上证指数、
  深证成指、创业板指的实时点位和涨跌幅。指数只为看盘参考，不参与阈值提醒。
- 监控表卡片头固定、列表在卡片内滚动，列标题始终可见；窄窗口下会收起
  「行情时间」指标，更新时间移到窗口底部状态栏，避免顶栏拥挤。
- 今日触发时间线：表格下方显示当天最近 3 条触发（时间、股票、方向与涨跌幅、
  价格、第几次），点一行定位到该股票，「查看全部」进入通知记录。
- 交易台账：持仓情况保持通栏在上，买入情况和卖出情况左右并列，便于逐列比较。
  期初持仓只显示在持仓区，持仓数量按“当前数量 / 初始数量”展示，不再混入买入
  记录。新增期初、新增买入和新增卖出按钮分别位于对应区域左上角。所有行支持
  右键修改和删除，持仓行额外支持右键卖出。成交额由价格 × 数量自动计算，费用
  按实际金额保存；当前利润不扣除费用。买入和卖出区域各有一个股票筛选框，
  默认显示全部股票，可单独切换到某只有交易记录的股票。
- 卖出目标提醒：每个买入批次可单独设置目标涨幅，默认 2%；每个交易日首次
  达到目标立即提醒，之后仍高于目标时按设置的分钟数重复提醒。同一股票多个
  批次同时达到目标时合并为一条通知。新增或编辑买入、期初持仓时，目标涨幅
  右侧会实时显示对应目标价。
- 买入目标提醒：卖出记录可启用回补目标，默认从卖出价下跌 3% 时提醒买回；
  每笔卖出可单独修改目标跌幅。达到目标后每个交易日首次立即提醒，之后按设置
  分钟数重复提醒，多个回补目标同时达到时合并通知。卖出窗口输入下跌目标时，
  右侧会实时显示对应的买回价格。
- 回补关联：新增买入时可选择一个待回补卖出目标；部分买回会减少待回补数量，
  超过目标数量的部分形成普通买入批次。
- 通知记录：统一页面只记录实际发出的通知，可按类型、日期和股票筛选。类型
  包含股票阈值、卖出目标、买入目标和收盘汇总。
- A 股行业板块：首版按申万一级 31 个行业展示涨跌幅、上涨家数占比、上涨/下跌
  家数、成交额、成交额占比和基础信号。申万官方提供行业指数，东财字段不可用时
  明确显示“数据不可用”；成份股行情用于计算 breadth，并按交易日保存快照。
- 交易规则：买入按 100 股整数单位校验；部分卖出按 100 股单位，零股可一次
  清仓；执行 A 股 T+1，买入当天不提醒也不能卖出。期初持仓用于录入功能启用前
  已经持有的批次。
- 折线会显示当天已经采集到的价格，收市或重启后仍能回看；跨天自动清空重来。
- 逐只配置阈值：上涨阈值、下跌阈值、重新触发所需的重置幅度都按百分比单独设置。
- 自定义基准：默认用昨日收盘价，可临时指定某天的自定义基准价，仅当天生效，次日自动回到昨日收盘价。
- 交易日历：以 AKShare 官方 A 股日历为基础，并用国务院正式节假日安排补全
  2027 年，自动排除周末和法定休市。
- 定时检查：交易时段内默认每 5 秒检查一次（9:30–11:30、13:00–15:00）。
- 行情新鲜度：超过设置时间的行情不会参与提醒，界面显示数据年龄和来源健康状态。
- 自动恢复：行情连续失败时继续降级数据源，并定期重建 HTTP 连接。
- 通知规则：
  - 首次达到阈值时通知一次；
  - 之后每再上涨/下跌 1% 再通知一次；进入新档位会刷新额度，所以持续上涨或下跌
    会持续提醒，不会在 3 次后彻底静音；
  - 同一档位内最多 3 次；价格回落到明显低于阈值的水平（低于“阈值 − 重置幅度”）
    后允许重新触发，次数重新计。
- 支持同股提醒间隔和免打扰时段；被抑制的提醒仍写入内部触发历史，但不会进入
  统一通知记录。
- 收盘汇总：交易日下午 15:05 推送一条汇总通知，说明当日触发次数和每只股票的
  收盘涨跌幅；点通知直接打开「通知记录」。15:00 收盘后会补取一次收盘价再停止
  轮询，不会在收盘后继续刷「行情陈旧」。
- 通知内容包含股票名称、涨/跌方向、当前涨跌幅、当前价格，并可播放提示音。
- 通知触发时同步更新托盘状态和窗口提示，作为系统通知被专注助手拦截时的兜底。
- 命中阈值会写入内部触发历史，主界面显示监控数量、当日触发次数、更新时间、行情来源。
- 启动自检：检查交易日历、数据目录和日志目录，问题会写入状态栏和日志。
- 异常日志：运行错误、行情失败、恢复和通知投递决定都会记录到日志文件。
- 常驻系统托盘：关闭主窗口会隐藏到系统托盘并继续后台监控，不占任务栏；
  双击托盘图标或再次双击桌面快捷方式会唤出已运行的窗口，不会再弹「已经在运行」。
  点击窗口最小化按钮仍按 Windows 常规方式最小化到任务栏。
- 支持开机自启动（设置窗口内开关）。

## 目录结构

```
stock-notice/
  src/                 程序源码（C#，WinForms）
    Program.cs         入口，单实例、演示数据注入
    MainForm.cs        主窗口、托盘、通知
    SettingsForm.cs    设置窗口
    StockEditForm.cs   股票编辑窗口
    MonitorService.cs  轮询与调度
    RuleEngine.cs      涨跌阈值状态机
    AlertPolicy.cs     冷却、免打扰和投递决策
    TradingCalendar.cs A 股交易日历
    MarketDataProvider.cs  行情来源（AKShare / 东方财富 / 腾讯）
    IMarketQuoteProvider.cs 行情源接口
    AkShareQuoteParser.cs  AKShare 个股行情字段解析
    IndexCatalog.cs    顶栏上证/深成/创业板指数目录与演示数据
    DailySummary.cs    收盘汇总文本构建
    TradeModels.cs     交易批次、成交和提醒记录模型
    TradeLedger.cs     买卖匹配、剩余数量、修改删除和利润规则
    TradeReminderPolicy.cs 卖出目标和重复提醒规则
    BuyTargetReminderPolicy.cs 买入目标和重复提醒规则
    TradeStore.cs      trades.json 持久化
    NotificationModels.cs 已发送通知记录模型
    NotificationStore.cs  notifications.json 持久化
    TradeEntryForm.cs  买入和期初持仓录入窗口
    TradeSellForm.cs   卖出和买入批次匹配窗口
    IndustryModels.cs  申万行业、快照和 breadth/信号计算
    IndustryCatalog.cs 嵌入的申万一级行业与成份股目录
    IndustryDataService.cs 申万实时指数 + 腾讯成份股行业行情
    IndustrySnapshotStore.cs industry-snapshots.json 历史快照
    IndustryPage.cs    A 股行业板块页面
    UiControls.cs      圆角面板、状态标签、图标、指数条、触发时间线和行情折线控件
    AppLogger.cs       滚动异常日志
    StartupCheck.cs    启动自检
    trading-calendar.json  A 股交易日数据（嵌入程序）
    sw-industry-l1.json 申万一级 31 行业和成份股目录（嵌入程序）
    AppResources.cs    全部界面颜色与主题（改样式只动这里）
    Models.cs, JsonStateStore.cs, MarketClock.cs, RegistryHelper.cs
    app.ico            程序图标，由 tools/make-icon.ps1 生成
  tools/
    RuleEngineTests.cs 规则状态机测试
    run-tests.ps1      编译并运行测试
    check-marketdata.ps1  联网检查行情源
    make-icon.ps1      生成多尺寸 app.ico
  build.ps1            用 Windows 自带 C# 编译器构建
  launch.cmd           手动备用启动器，桌面快捷方式不调用
  run.cmd              构建并启动
  run-demo.cmd         用演示数据启动（不联网）
  concepts/            界面设计稿与当前界面截图
```

图标已经嵌进 `StockNotice.exe`，所以桌面快捷方式、任务栏和窗口标题栏显示的是
同一个图标。改了图标设计之后重新生成即可：

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\make-icon.ps1
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

## 界面样式（主题）

所有颜色集中在 `src/AppResources.cs`，主题通过启动参数选择，无需改代码：

```bat
run.cmd                                   :: default 浅色
run.cmd --theme=ink                       :: 深色，夜间看盘
run.cmd --theme=graphite                  :: 高对比浅色，边框和文字更利落
run-demo.cmd --theme=ink                  :: 配合演示数据预览
```

也可以设置环境变量 `STOCKNOTICE_THEME` 达到同样效果。三个内置主题分别是：

| 主题 | 说明 |
| --- | --- |
| `default` | 深色顶栏 + 浅灰底 + 白卡片，红涨绿跌 |
| `ink` | 整体深色，适合晚上看盘 |
| `graphite` | 高对比浅色，接近纯黑文字、更清晰的表格线 |

要微调某个主题，只改 `AppResources.cs` 里对应调色板中的颜色值即可，全部界面
（主窗口、设置、编辑对话框、托盘图标）会一起变化。

## 界面预览

以下截图来自 `run-demo.cmd` 的演示数据，不是真实持仓或实时行情。

**宽屏完整布局（1360×840）**

![宽屏完整布局](concepts/main-ui-current-wide.png)

**最小窗口（1180×760），顶栏自动收起行情时间**

![最小窗口](concepts/main-ui-current-compact.png)

**监控表滚动后，卡片头与列标题保持固定**

![滚动后表头固定](concepts/main-ui-current-scrolled.png)

**交易台账页：持仓通栏、买入与卖出并列比较**

![交易台账页](concepts/main-ui-trade-current.png)

**方案 A 左侧导航界面**

![左侧导航界面](concepts/main-ui-sidebar-current.png)

对话框预览：[新增买入](concepts/trade-entry-dialog.png)、
[新增卖出](concepts/trade-sell-dialog.png)、
[运行设置](concepts/settings-window-current.png)。

**通知记录页：四类通知和筛选条件**

![通知记录页](concepts/main-ui-notifications-current.png)

**A 股行业板块页：申万一级、行业热力和 breadth**

![行业板块页](concepts/main-ui-industry-current.png)

软件图标：[256 像素预览](concepts/app-icon-current.png)、
[32 像素预览](concepts/app-icon-32.png)。

更多状态：[ink 深色主题](concepts/main-ui-current-ink.png)、
[今日无触发空状态](concepts/main-ui-current-empty.png)。

## 构建与运行

程序使用 Windows 自带的 .NET Framework C# 编译器，无需安装 .NET SDK 或任何
第三方依赖。

```bat
run.cmd           :: 构建并正常启动
run-demo.cmd      :: 用演示数据启动，便于界面预览
```

也可以单独构建：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
.\build\StockNotice.exe
```

关于 SmartScreen：本地自签名证书不会获得 SmartScreen 信誉，即使加入
`Root` / `TrustedPublisher` 也可能继续被拦截。当前机器没有文件的
`Zone.Identifier`，Smart App Control 也处于关闭状态；提示来自 SmartScreen
对未签名 exe 的应用信誉检查。

当前桌面只保留一个 `股票涨跌提醒.lnk`，它与“倒计时”一样直接启动
`build\StockNotice.exe`，不经过 `cmd.exe` 或 `launch.cmd`。
新版未签名 exe 第一次直接启动时，SmartScreen 可能要求点击“更多信息 →
仍要运行”；确认一次后即可正常使用。如果不希望出现该提示，仍需要受信任的
CA/OV/EV 代码签名证书。根目录 `launch.cmd` 仅保留为手动备用启动方式。

“倒计时”和 StockNotice 实际都未签名，也都没有 `Zone.Identifier`。区别在于
`CountdownApp.exe` 长时间保持同一个 SHA-256，已经形成稳定的 SmartScreen 文件
信誉；StockNotice 每次重新构建都会改变文件哈希，SmartScreen 会把新文件视为
新的未识别程序。因此只要继续频繁重编译且不签名，就可能再次出现提示。

如果更新后桌面快捷方式仍指向旧的 exe，请删除旧快捷方式并重新运行构建说明中的
快捷方式创建步骤，或确认其目标为
`D:\codex work\stock-notice\build\StockNotice.exe`。

运行规则测试：

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\run-tests.ps1
```

联网检查行情源：

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\check-marketdata.ps1 600519
```

## 数据位置

配置与触发记录保存在 `build\data\state.json`。若该目录不可写，会自动回退到
`%LocalAppData%\StockNotice\data\state.json`。

交易批次与买卖明细保存在同目录的 `trades.json`，备份为 `trades.json.bak`。
该文件与 `state.json` 分开保存，不改变原有监控配置和触发记录字段。

实际发出的通知保存在同目录的 `notifications.json`，备份为
`notifications.json.bak`；被免打扰、冷却或陈旧行情抑制的通知不会写入该文件。

行业板块的每日快照保存在同目录的 `industry-snapshots.json`，按交易日去重并保留
最近 250 个交易日。

运行日志保存在 `build\logs\`。若程序目录不可写，会自动回退到
`%LocalAppData%\StockNotice\logs\`。

## 行情来源

行情按 AKShare 的 `stock_bid_ask_em` 个股报价协议实现，依次尝试
AKShare（东方财富个股接口）、东方财富批量接口、腾讯行情，并自动切换。该实现
直接使用 AKShare 所封装的数据协议，不需要安装 Python 或 AKShare 运行时。
接口可能有数秒延迟或短时不可用，此时保留最后一次有效价格。程序只在交易时段
发起检查。

行业板块使用申万宏源官方一级行业实时指数，读取嵌入的 31 行业成份股目录，再从
腾讯分批获取成份股涨跌幅和成交额，计算 breadth 与成交额占比。东财行业接口成功
时才能补充主力净流入；当前接口不可用时显示“数据不可用”，不会用 0 或估算值代替。

交易日历前段来自 AKShare 官方 `akshare/data/calendar.json`。AKShare 当前数据
仍止于 `2026-12-31`，2027 年部分依据国务院办公厅
[2027 年部分节假日安排](https://www.gov.cn/zhengce/content/202611/content_7085101.htm)
补全，当前覆盖到 `2027-12-31`。调休上班的周末仍按 A 股休市处理。

后续年份必须先取得国务院或交易所的正式休市通知再补全，不得按周末规则推算。
更新 `src/trading-calendar.json` 后必须重新构建并运行离线测试。启动自检会在
日历临近过期时提示。

## 后续计划

1. 收盘后汇总当日涨跌、触发次数与收盘涨跌幅，统一推送到手机。
2. 扩展价格突破、成交量和组合条件提醒。
3. 使用 SQLite 保存历史行情，并增加简单回测。
4. 指数条改为可配置，支持显示/隐藏或替换成自己的参考指数。
