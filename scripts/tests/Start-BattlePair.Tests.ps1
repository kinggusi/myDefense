# Optional -ValidationBuild exercises the real read-only installer preflight.
param([string]$ValidationBuild, [string]$Jar)
$ErrorActionPreference = 'Stop'
$launcher = Join-Path (Split-Path -Parent $PSScriptRoot) 'Start-BattlePair.ps1'
. $launcher
function Assert-Case([bool]$Condition, [string]$Name) {
    if (!$Condition) { throw "Failed: $Name" }
    Write-Output "PASS $Name"
}
function Denies([scriptblock]$Test) {
    try { $null = & $Test; return $false } catch { return $true }
}
function Get-LauncherPlan([hashtable]$Options) {
    # Exercise the script's real parameter binding and defaults without starting any processes.
    . $launcher @Options
    New-BattlePairPlan $Map $Wave $TraceMode $Rejoin $Client15 $WindowProbe $WindowRun $WindowCapture $WindowTiming $OpeningRun
}
$manifest = [pscustomobject]@{contentHash='hash';balanceVersion='version'}
$snapshot = [pscustomobject]@{playerId='dev-host';contentHash='hash';balanceVersion='version';aliens=@(29..34|ForEach-Object { [pscustomobject]@{alienId=$_} })}
Assert-Case (Denies { Assert-BattlePairCatalog $snapshot $manifest host }) 'reject legacy jar with no ownership field'
$snapshot | Add-Member NoteProperty unlockedMythicIds $null
Assert-Case (Denies { Assert-BattlePairCatalog $snapshot $manifest host }) 'reject null ownership'
$snapshot.unlockedMythicIds = @()
Assert-Case (!(Denies { Assert-BattlePairCatalog $snapshot $manifest host })) 'anonymous account may own no Mythics'
$expected = [long[]](29..34)
Assert-Case (Denies { Assert-BattlePairCatalog $snapshot $manifest host $expected }) 'fixture refuses anonymous snapshots'
$snapshot.unlockedMythicIds = @(34..29)
Assert-Case (!(Denies { Assert-BattlePairCatalog $snapshot $manifest host $expected })) 'fixture confirms all six eligible Mythics independent of order'
Assert-Case (Denies { Assert-BattlePairCatalog $snapshot $manifest client $expected }) 'identity mismatch is invalid'
$snapshot.unlockedMythicIds = @(29..33)
Assert-Case (Denies { Assert-BattlePairCatalog $snapshot $manifest host $expected }) 'fixture refuses incomplete ownership'
$snapshot.unlockedMythicIds = @(29,29)
Assert-Case (Denies { Assert-BattlePairCatalog $snapshot $manifest host }) 'duplicate ownership rejected'
$snapshot.unlockedMythicIds = @(29,35)
Assert-Case (Denies { Assert-BattlePairCatalog $snapshot $manifest host }) 'uncatalogued ownership rejected'
$snapshot.unlockedMythicIds = 29
Assert-Case (Denies { Assert-BattlePairCatalog $snapshot $manifest host }) 'scalar ownership rejected'
$snapshot.unlockedMythicIds = @('29')
Assert-Case (Denies { Assert-BattlePairCatalog $snapshot $manifest host }) 'text ownership rejected'
if ($Jar) {
    $specs = @(Get-BattlePairMythicSpecs (Get-Item -LiteralPath $Jar).FullName)
    Assert-Case ($specs.Count -eq 6 -and !($specs | Where-Object { $_.grade -cne 'MYTHIC' })) 'six canonical Mythics from supplied server'
    $sql = @(New-BattlePairMythicSql $specs)
    Assert-Case (@($sql -like 'INSERT INTO alien_specs *').Count -eq 6 -and @($sql -like 'INSERT INTO users *').Count -eq 2 -and
        $sql[-1] -like 'INSERT INTO user_aliens *') 'both account rows follow foreign-key parents'
}
$opening = Get-LauncherPlan @{}
Assert-Case ($opening.Wave -eq 1 -and $opening.Session -cmatch '^P1VAL-NEPTUNE-W001-[0-9a-f]{12}$') 'manual opening wave defaults to W001'
foreach ($target in 1,9,10,79) {
    $manualPlan = Get-LauncherPlan @{Wave=$target}
    Assert-Case ($manualPlan.Wave -eq $target -and $manualPlan.Session.StartsWith(('P1VAL-NEPTUNE-W{0:D3}-' -f $target))) "explicit manual wave $target"
}
foreach ($mode in 'Stream','Memory') {
    $tracePlan = Get-LauncherPlan @{TraceMode=$mode}
    Assert-Case ($tracePlan.Trace -and $tracePlan.Wave -eq 79) "default $mode trace keeps W079"
    Assert-Case (Denies { Get-LauncherPlan @{TraceMode=$mode;Wave=1} }) "explicit W001 rejected for $mode"
}
Assert-Case ((Get-LauncherPlan @{WindowProbe=$true}).Wave -eq 79) 'instrumented windows keep W079'
Assert-Case ((Get-LauncherPlan @{WindowProbe=$true;Wave=1}).Wave -eq 1) 'manual window probe respects explicit W001'
Assert-Case ((Get-LauncherPlan @{WindowProbe=$true;WindowRun=$true;WindowTiming=$true}).Wave -eq 79) 'automatic timing keeps W079'
Assert-Case ((Get-LauncherPlan @{WindowProbe=$true;WindowRun=$true;WindowCapture=$true}).Wave -eq 79) 'automatic capture keeps W079'
Assert-Case (Denies { Get-LauncherPlan @{WindowProbe=$true;WindowRun=$true;Wave=1} }) 'automatic scenario rejects explicit W001'
Assert-Case (Denies { Get-LauncherPlan @{Wave=2} }) 'unknown manual wave rejected at binding'
foreach ($badOption in @(
    @{WindowProbe=$false}, @{Map='EARTH'}, @{Wave=9}, @{Wave=10}, @{Wave=79}, @{OpeningRun='Unknown'},
    @{WindowRun=$true}, @{WindowTiming=$true}, @{WindowCapture=$true},
    @{TraceMode='Stream'}, @{TraceMode='Memory'}, @{Client15=$true}, @{Rejoin=$true}
)) {
    $options = @{WindowProbe=$true;OpeningRun='Normal'}
    foreach ($key in $badOption.Keys) { $options[$key] = $badOption[$key] }
    Assert-Case (Denies { Get-LauncherPlan $options }) "opening run rejects $key=$($options[$key])"
}
$regular = New-BattlePairPlan NEPTUNE 9 Off $false $false
Assert-Case ($ServerReadySeconds -eq 90) 'regular server startup deadline stays at 90 seconds'
foreach ($seconds in 29,301) {
    $denied = $false
    try { $null = & $launcher -CheckOnly -ServerReadySeconds $seconds }
    catch [System.Management.Automation.ParameterBindingException] {
        $denied = $_.Exception.ParameterName -eq 'ServerReadySeconds'
    }
    Assert-Case $denied "bad startup deadline rejected at parameter binding ($seconds)"
}
$second = New-BattlePairPlan NEPTUNE 9 Off $false $false
$trace = New-BattlePairPlan NEPTUNE 79 Memory $true $true
Assert-Case ($regular.Session -cmatch '^P1VAL-NEPTUNE-W009-[0-9a-f]{12}$' -and !$regular.Trace) 'canonical regular session'
Assert-Case ($regular.Session -cne $second.Session) 'fresh room every launch'
Assert-Case (Denies {New-BattlePairPlan MARS 79 Memory $false $false}) 'wrong map for trace'
Assert-Case (Denies {New-BattlePairPlan NEPTUNE 10 Stream $false $false}) 'wrong wave for trace'
Assert-Case (Denies {New-BattlePairPlan NEPTUNE 79 Off $true $false}) 'reconnect reserved for trace'
Assert-Case (Denies {New-BattlePairPlan NEPTUNE 79 Off $false $true}) 'frame limiter reserved for trace'
$testId = [guid]::NewGuid()
$log = Join-Path ([IO.Path]::GetTempPath()) 'battle space/host.log'
$api = 'http://127.0.0.1:18168/api'
$manual = New-BattlePairPlayerArguments $regular host $testId $api 390 844 $log Off $false $false
Assert-Case ($manual -contains '-force-d3d11' -and $manual -notcontains '-batchmode' -and $manual -notcontains '-pressureTrace8') 'regular interactive battle'
Assert-Case ($manual -contains ('"' + $log + '"')) 'log path with spaces'
Assert-Case (!$regular.AutomaticWindow -and !($manual -like '-qaOpeningRun=*')) 'manual sessions never opt into opening automation'
$probeMetadata = 'DevelopmentMythicMutationFixturePanel BattleWindowProbe QaStartupMute W079WindowScenario BattleWindowTiming'
$openingMetadata = "$probeMetadata OpeningWaveScenario"
foreach ($mode in 'Normal','Growth') {
    $pair = Get-LauncherPlan @{WindowProbe=$true;OpeningRun=$mode}
    Assert-Case ($pair.AutomaticWindow -and !$pair.WindowRun -and $pair.OpeningRun -ceq $mode -and
        $pair.Wave -eq 1 -and $pair.Session -cmatch '^P1VAL-NEPTUNE-W001-[0-9a-f]{12}$') "opening $mode defaults to NEPTUNE W001"
    Assert-Case (!(Denies { Assert-BattlePairBuild $pair $openingMetadata })) "opening $mode accepts dedicated build"
    Assert-Case (Denies { Assert-BattlePairBuild $pair $probeMetadata }) "opening $mode rejects regular probe build"
    foreach ($role in 'host','client') {
        $playerArgs = New-BattlePairPlayerArguments $pair $role $testId $api 390 844 $log Off $false $false
        Assert-Case ($playerArgs -ccontains "-qaOpeningRun=$mode" -and $playerArgs -contains '-qaBattleWindowProbe' -and
            $playerArgs -notcontains '-qaWindowRun' -and $playerArgs -notcontains '-batchmode') "opening $mode on $role"
    }
}
Assert-Case ((Get-LauncherPlan @{WindowProbe=$true;OpeningRun='growth';Wave=1}).OpeningRun -ceq 'Growth') 'explicit W001 normalizes Unity option'
$graphical = New-BattlePairPlan NEPTUNE 79 Off $false $false $true
Assert-Case (Denies { Assert-BattlePairBuild $graphical $openingMetadata }) 'manual mode rejects dedicated opening build'
Assert-Case (!(Denies { Assert-BattlePairBuild $graphical $probeMetadata })) 'manual probe keeps its original build'
$visible = New-BattlePairPlayerArguments $graphical client $testId $api 390 844 $log Off $false $false
Assert-Case ($visible -contains '-qaBattleWindowProbe' -and $visible -contains '-force-d3d11' -and
    $visible -notcontains '-batchmode' -and $visible -notcontains '-nographics' -and
    $visible -notcontains '-planetSurvey198' -and $manual -notcontains '-qaBattleWindowProbe') 'graphical observer is separate and opt-in'
Assert-Case (Denies {New-BattlePairPlan NEPTUNE 79 Memory $false $false $true}) 'graphical observer cannot run headless'
Assert-Case (Denies {New-BattlePairPlan NEPTUNE 79 Off $false $true $true}) 'graphical observer never forces 15 fps'
$scenario = New-BattlePairPlan NEPTUNE 79 Off $false $false $true $true $true
Assert-Case ($scenario.AutomaticWindow -and (Denies { Assert-BattlePairBuild $scenario $openingMetadata })) 'W079 automation rejects opening build'
$receipts = Join-Path ([IO.Path]::GetTempPath()) ('battle-pair-test-' + [guid]::NewGuid().ToString('N'))
$hostClear = Join-Path $receipts 'host-window-cleared.txt'
$clientClear = Join-Path $receipts 'client-window-cleared.txt'
[void][IO.Directory]::CreateDirectory($receipts)
try {
    Assert-Case (!(Denies { Assert-BattlePairWindowClear $graphical $receipts })) 'manual probe does not require clear markers'
    [IO.File]::WriteAllText($hostClear, $pair.Session)
    Assert-Case (Denies { Assert-BattlePairWindowClear $pair $receipts }) 'opening run needs both clear markers'
    [IO.File]::WriteAllText($clientClear, $scenario.Session)
    Assert-Case (Denies { Assert-BattlePairWindowClear $pair $receipts }) 'opening run rejects another client session'
    Assert-Case (Denies { Assert-BattlePairWindowClear $scenario $receipts }) 'W079 rejects another host session'
    [IO.File]::WriteAllText($clientClear, $pair.Session)
    Assert-Case (!(Denies { Assert-BattlePairWindowClear $pair $receipts })) 'matching pair confirms completion'
} finally {
    [IO.File]::Delete($hostClear)
    [IO.File]::Delete($clientClear)
    [IO.Directory]::Delete($receipts)
}
$scenarioArgs = New-BattlePairPlayerArguments $scenario host $testId $api 390 844 $log Off $false $false
Assert-Case ($scenarioArgs -contains '-qaWindowRun' -and $scenarioArgs -contains '-qaWindowCapture' -and
    $visible -notcontains '-qaWindowRun' -and $visible -notcontains '-qaWindowCapture') 'W079 control and screenshot are explicit'
Assert-Case (Denies {New-BattlePairPlan NEPTUNE 79 Off $false $false $false $true}) 'window run cannot control a regular build'
Assert-Case (Denies {New-BattlePairPlan NEPTUNE 79 Off $false $false $true $false $true}) 'no screenshot in a manual run'
Assert-Case (Denies {New-BattlePairPlan EARTH 79 Off $false $false $true $true}) 'window run map locked'
Assert-Case (Denies {New-BattlePairPlan NEPTUNE 9 Off $false $false $true $true}) 'window run wave locked'
$timed = New-BattlePairPlan NEPTUNE 79 Off $false $false $true $true $false $true
$timedArgs = New-BattlePairPlayerArguments $timed client $testId $api 390 844 $log Off $false $false
Assert-Case ($timedArgs -contains '-qaWindowTiming' -and $timedArgs -contains '-qaWindowRun' -and
    $timedArgs -notcontains '-qaWindowCapture' -and $scenarioArgs -notcontains '-qaWindowTiming' -and
    $visible -notcontains '-qaWindowTiming' -and $manual -notcontains '-qaWindowTiming') 'opt-in graphical timing'
Assert-Case (Denies {New-BattlePairPlan NEPTUNE 79 Off $false $false $true $false $false $true}) 'no timing without automatic scenario'
Assert-Case (Denies {New-BattlePairPlan NEPTUNE 79 Off $false $false $true $true $true $true}) 'screenshots contaminate timing'
$client = New-BattlePairPlayerArguments $trace client $testId $api 390 844 $log Memory $true $true
$hostArgs = New-BattlePairPlayerArguments $trace host $testId $api 390 844 $log Memory $true $true
Assert-Case ($client -contains '-nographics' -and $client -contains '-qaPressureTraceMemory' -and $hostArgs -contains '-qaPressureTraceMemory') 'same headless memory mode on both peers'
Assert-Case ($client -contains '-qaPressureClientFps=15' -and $hostArgs -notcontains '-qaPressureClientFps=15') 'low FPS on client only'
Assert-Case ($client -contains '-qaPressureRejoin' -and $hostArgs -contains '-qaPressureRejoin') 'rejoin requested on both peers'
$stream = New-BattlePairPlayerArguments $trace client $testId $api 390 844 $log Stream $false $false
Assert-Case ($stream -contains '-pressureTrace8' -and $stream -notcontains '-qaPressureTraceMemory' -and $stream -notcontains '-qaPressureRejoin') 'stream control uses the same fixture'
$assemblies = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'Client/Assets/Photon/Fusion/Assemblies'
$hashes = Get-BattleFusionHashes $assemblies
Assert-Case ($hashes.Count -eq 5 -and $hashes['Fusion.Runtime.dll'] -ceq (Get-FileHash -LiteralPath (Join-Path $assemblies 'Fusion.Runtime.dll')).Hash) 'Fusion runtime and four companion hashes'
Assert-Case (Denies {Get-BattleFusionHashes $PSScriptRoot}) 'missing assemblies cannot produce a trace receipt'
if ($ValidationBuild) {
    $file = New-TemporaryFile
    try {
        Set-Content -LiteralPath $file.FullName -Value ("  AppIdFusion: " + $testId)
        $plan = & $launcher -Build $ValidationBuild -ServerJar $Jar -PhotonSettings $file.FullName -CheckOnly -ServerReadySeconds 240
        Assert-Case ($plan.Player -like '*BattlePairRuntime\Client.exe' -and $plan.Api -eq 'http://127.0.0.1:18163/api') 'actual fixed Player preflight'
        Assert-Case (!(Test-Path -LiteralPath $plan.LogDirectory)) 'preflight does not create a run folder'
        Assert-Case (!$plan.MythicFixture) 'default preflight leaves ownership unchanged'
        $seeded = & $launcher -Build $ValidationBuild -ServerJar $Jar -PhotonSettings $file.FullName -CheckOnly -MythicFixture
        Assert-Case ($seeded.MythicFixture -and !(Test-Path -LiteralPath $seeded.LogDirectory)) 'opt-in fixture preflight does not create a database'
        Assert-Case (!(($plan | ConvertTo-Json).Contains($testId.ToString()))) 'preflight does not print application settings'
        Add-Content -LiteralPath $file.FullName -Value ("  AppIdFusion: " + $testId)
        Assert-Case (Denies { & $launcher -Build $ValidationBuild -ServerJar $Jar -PhotonSettings $file.FullName -CheckOnly }) 'ambiguous local settings rejected'
    } finally { Remove-Item -LiteralPath $file.FullName }
}
