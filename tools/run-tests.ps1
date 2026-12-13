# Compiles and runs the rule-engine checks with the C# compiler in Windows.

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$srcDir = Join-Path $root 'src'
$toolsDir = Join-Path $root 'tools'
$outDir = Join-Path $root 'build'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $csc)) {
    throw 'C# compiler (csc.exe) was not found in the .NET Framework directory.'
}

$frameworkDir = Split-Path -Parent $csc
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$references = @('System.dll', 'System.Core.dll', 'System.Net.Http.dll', 'System.Web.Extensions.dll') | ForEach-Object {
    '/reference:{0}' -f (Join-Path $frameworkDir $_)
}

$sources = @(
    (Join-Path $srcDir 'Models.cs'),
    (Join-Path $srcDir 'Models.StockCandidate.cs'),
    (Join-Path $srcDir 'IndustryModels.cs'),
    (Join-Path $srcDir 'TradeModels.cs'),
    (Join-Path $srcDir 'TradeLedger.cs'),
    (Join-Path $srcDir 'TradeStore.cs'),
    (Join-Path $srcDir 'NotificationModels.cs'),
    (Join-Path $srcDir 'NotificationStore.cs'),
    (Join-Path $srcDir 'TradeReminderPolicy.cs'),
    (Join-Path $srcDir 'BuyTargetReminderPolicy.cs'),
    (Join-Path $srcDir 'TradingCalendar.cs'),
    (Join-Path $srcDir 'MarketClock.cs'),
    (Join-Path $srcDir 'AlertPolicy.cs'),
    (Join-Path $srcDir 'IMarketQuoteProvider.cs'),
    (Join-Path $srcDir 'MarketDataProvider.cs'),
    (Join-Path $srcDir 'IndexCatalog.cs'),
    (Join-Path $srcDir 'AkShareQuoteParser.cs'),
    (Join-Path $srcDir 'DailySummary.cs'),
    (Join-Path $srcDir 'QuoteHistoryStore.cs'),
    (Join-Path $srcDir 'RuleEngine.cs'),
    (Join-Path $toolsDir 'RuleEngineTests.cs')
)

$output = Join-Path $outDir 'RuleEngineTests.exe'

$arguments = @(
    '/nologo',
    '/target:exe',
    '/platform:anycpu',
    '/codepage:65001',
    ('/resource:{0},StockNotice.trading-calendar.json' -f (Join-Path $srcDir 'trading-calendar.json')),
    '/main:StockNotice.Tests.RuleEngineTests',
    ('/out:{0}' -f $output)
) + $references + $sources

& $csc @arguments
if ($LASTEXITCODE -ne 0) {
    throw "Test compilation failed with exit code $LASTEXITCODE"
}

$runOutput = Join-Path (
    [System.IO.Path]::GetTempPath()
) ('StockNotice-RuleEngineTests-' + [Guid]::NewGuid().ToString('N') + '.exe')

$testExitCode = 1
try {
    Copy-Item -LiteralPath $output -Destination $runOutput -Force
    & $runOutput
    $testExitCode = $LASTEXITCODE
}
finally {
    try {
        if (Test-Path -LiteralPath $runOutput) {
            Remove-Item -LiteralPath $runOutput -Force -ErrorAction Stop
        }
    }
    catch {
        # Antivirus or the CLR can briefly hold the just-exited test binary.
        Write-Warning ('Temporary test executable could not be removed: ' + $runOutput)
    }
}

exit $testExitCode
