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
$graphical = New-BattlePairPlan NEPTUNE 79 Off $false $false $true
$visible = New-BattlePairPlayerArguments $graphical client $testId $api 390 844 $log Off $false $false
Assert-Case ($visible -contains '-qaBattleWindowProbe' -and $visible -contains '-force-d3d11' -and
    $visible -notcontains '-batchmode' -and $visible -notcontains '-nographics' -and
    $visible -notcontains '-planetSurvey198' -and $manual -notcontains '-qaBattleWindowProbe') 'graphical observer is separate and opt-in'
Assert-Case (Denies {New-BattlePairPlan NEPTUNE 79 Memory $false $false $true}) 'graphical observer cannot run headless'
Assert-Case (Denies {New-BattlePairPlan NEPTUNE 79 Off $false $true $true}) 'graphical observer never forces 15 fps'
$scenario = New-BattlePairPlan NEPTUNE 79 Off $false $false $true $true $true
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
        Assert-Case (!(($plan | ConvertTo-Json).Contains($testId.ToString()))) 'preflight does not print application settings'
        Add-Content -LiteralPath $file.FullName -Value ("  AppIdFusion: " + $testId)
        Assert-Case (Denies { & $launcher -Build $ValidationBuild -ServerJar $Jar -PhotonSettings $file.FullName -CheckOnly }) 'ambiguous local settings rejected'
    } finally { Remove-Item -LiteralPath $file.FullName }
}
