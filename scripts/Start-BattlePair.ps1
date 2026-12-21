<# Launches a Windows Development Host and Client against a disposable loopback H2 server. #>
[CmdletBinding()]
param(
    [string]$Build,
    [string]$ServerJar,
    [string]$PhotonSettings,
    [ValidateSet('NEPTUNE','URANUS','SATURN','JUPITER','MARS','EARTH','VENUS','MERCURY','SUN')][string]$Map = 'NEPTUNE',
    [ValidateSet(9,10,79)][int]$Wave = 79,
    [ValidateRange(320,1920)][int]$Width = 390,
    [ValidateRange(560,2160)][int]$Height = 844,
    [ValidateSet('Off','Stream','Memory')][string]$TraceMode = 'Off',
    [switch]$Rejoin,
    [switch]$Client15,
    [switch]$CheckOnly,
    [ValidateRange(30,300)][int]$ServerReadySeconds = 90,
    [switch]$WindowProbe,
    [switch]$WindowRun,
    [switch]$WindowCapture,
    [switch]$WindowTiming
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'LocalServer.Runtime.ps1')

function New-BattlePairPlan {
    param($Map, $Wave, $TraceMode, [bool]$Rejoin, [bool]$Client15, [bool]$WindowProbe = $false,
          [bool]$WindowRun = $false, [bool]$WindowCapture = $false, [bool]$WindowTiming = $false)
    if ($WindowTiming -and (!$WindowRun -or $WindowCapture)) {
        throw 'Timing needs an automatic window run without screenshots.'
    }
    if (($WindowCapture -and !$WindowRun) -or ($WindowRun -and (!$WindowProbe -or $Map -ne 'NEPTUNE' -or $Wave -ne 79))) {
        throw 'The automatic window run requires -WindowProbe -WindowRun -Map NEPTUNE -Wave 79.'
    }
    if ($WindowProbe -and $TraceMode -ne 'Off') {
        throw 'The window probe requires a graphical player, without the hit-trace fixture.'
    }
    if ($TraceMode -ne 'Off' -and ($Map -ne 'NEPTUNE' -or $Wave -ne 79)) {
        throw 'The hit-trace fixture requires NEPTUNE W079.'
    }
    if ($TraceMode -eq 'Off' -and ($Rejoin -or $Client15)) {
        throw 'Rejoin and Client15 require a hit-trace fixture build.'
    }
    [pscustomobject]@{
        Session = 'P1VAL-{0}-W{1:D3}-{2}' -f $Map.ToUpperInvariant(), [int]$Wave, [guid]::NewGuid().ToString('N').Substring(0,12)
        Trace = $TraceMode -ne 'Off'
        WindowProbe = $WindowProbe
        WindowRun = $WindowRun
        WindowCapture = $WindowCapture
        WindowTiming = $WindowTiming
        Map = $Map.ToUpperInvariant()
        Wave = $Wave
    }
}

function New-BattlePairPlayerArguments {
    param($Plan, $Role, $ApplicationId, $Api, $Width, $Height, $LogPath, $TraceMode, [bool]$Rejoin, [bool]$Client15)
    $arguments = @("-fusionSession=$($Plan.Session)","-fusionUserId=dev-$Role","-fusionRole=$Role","-battleArtPhotonAppId=$ApplicationId",
        '-env=local',"-apiBaseUrl=$Api",'-screen-fullscreen','0','-screen-width',$Width,'-screen-height',$Height,'-logFile',('"' + $LogPath + '"'))
    if ($Plan.WindowProbe) { $arguments += '-qaBattleWindowProbe' }
    if ($Plan.WindowRun) { $arguments += '-qaWindowRun' }
    if ($Plan.WindowCapture) { $arguments += '-qaWindowCapture' }
    if ($Plan.WindowTiming) { $arguments += '-qaWindowTiming' }
    if (!$Plan.Trace) { return $arguments + '-force-d3d11' }
    $arguments += @('-batchmode','-nographics','-planetPairSurvey','-planetSurvey198','-pressureTrace8')
    if ($TraceMode -eq 'Memory') { $arguments += '-qaPressureTraceMemory' }
    if ($Rejoin) { $arguments += '-qaPressureRejoin' }
    if ($Client15 -and $Role -eq 'client') { $arguments += '-qaPressureClientFps=15' }
    return $arguments
}

function Get-BattleFusionHashes([string]$Managed) {
    $hashes = [ordered]@{}
    foreach ($part in 'Runtime','Realtime','Log','Common','Sockets') {
        $dll = "Fusion.$part.dll"
        $hashes[$dll] = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $Managed $dll) -ErrorAction Stop).Hash
    }
    return $hashes
}

function Start-ValidationBattlePair {
    $plan = New-BattlePairPlan $Map $Wave $TraceMode $Rejoin $Client15 $WindowProbe $WindowRun $WindowCapture $WindowTiming
    $root = Split-Path -Parent $PSScriptRoot
    $commonGitDir = git -C $root rev-parse --path-format=absolute --git-common-dir
    if ($LASTEXITCODE -ne 0) { throw 'This launcher must run from a project Git checkout.' }
    $common = (Get-Item -Force -LiteralPath $commonGitDir).Parent.FullName
    $qa = Join-Path $common '_localbuild/P2Validation'
    $receipt = Join-Path $qa 'BattlePairRuntime/installed.json'
    if (!$Build) {
        if (!(Test-Path -LiteralPath $receipt -PathType Leaf)) { throw 'Supply -Build for the first validation package.' }
        $Build = (Get-Content -Raw -LiteralPath $receipt | ConvertFrom-Json).source
    }
    $installer = Join-Path $PSScriptRoot 'Install-BattlePairBuild.ps1'
    $preview = & $installer -Build $Build -CheckOnly
    $managed = Join-Path $preview.Source 'Client_Data/Managed/Assembly-CSharp.dll'
    $metadata = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($managed))
    if (!$metadata.Contains('DevelopmentMythicMutationFixturePanel')) { throw 'Select a Development Battle build.' }
    $observer = $metadata.Contains('PlanetPairObserver')
    $recorder = $metadata.Contains('BufferedPressureTrace')
    if ($plan.WindowProbe -ne $metadata.Contains('BattleWindowProbe') -or
        ($plan.WindowRun -and !$metadata.Contains('W079WindowScenario')) -or
        ($plan.WindowTiming -and !$metadata.Contains('BattleWindowTiming')) -or
        ($plan.WindowProbe -and !$metadata.Contains('QaStartupMute'))) {
        throw 'Select the matching window probe build and -WindowProbe option.'
    }
    if ($plan.Trace -ne $observer -or $plan.Trace -ne $recorder) { throw 'Select the matching regular or hit-trace Development build.' }

    if (!$ServerJar) {
        $jar = Get-ChildItem -LiteralPath (Join-Path $root 'server/build/libs') -Filter '*.jar' |
            Where-Object Name -NotLike '*-plain.jar' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if (!$jar) { throw 'Run bootJar in server or supply -ServerJar.' }
        $ServerJar = $jar.FullName
    }
    $jarPath = (Get-Item -LiteralPath $ServerJar).FullName
    if (!$PhotonSettings) { $PhotonSettings = Join-Path $common 'Client/Assets/Photon/Fusion/Resources/PhotonAppSettings.asset' }
    $settings = @(Select-String -LiteralPath $PhotonSettings -Pattern '^\s*AppIdFusion:\s*([0-9a-fA-F-]{36})\s*$')
    $applicationId = [guid]::Empty
    if ($settings.Count -ne 1 -or ![guid]::TryParse($settings[0].Matches[0].Groups[1].Value, [ref]$applicationId) -or $applicationId -eq [guid]::Empty) {
        throw 'Supply a local Photon development settings file with a configured Fusion application.'
    }
    $port = if ($plan.Trace) { 18168 } else { 18163 }
    $api = "http://127.0.0.1:$port/api"
    $folder = Join-Path $qa ('BattlePairRuns/' + $plan.Session)
    if ($CheckOnly) {
        return [pscustomobject]@{Session=$plan.Session; Player=$preview.Player; Build=$preview.Source; Server=$jarPath; Api=$api; Trace=$TraceMode; LogDirectory=$folder}
    }
    if (Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue) {
        throw "Test port $port is occupied. Close the previous test or use its existing two windows."
    }
    # Keep external Spring/VM options from replacing the isolated datasource or importing an account configuration.
    foreach ($entry in Get-ChildItem Env:) {
        if ($entry.Value -and ($entry.Name -match '^spring([._]|$)' -or $entry.Name -in 'JAVA_TOOL_OPTIONS','JDK_JAVA_OPTIONS','_JAVA_OPTIONS')) {
            throw "Clear inherited configuration variable $($entry.Name) before running the disposable server."
        }
    }
    $player = & $installer -Build $Build
    $java = (Get-Command java -ErrorAction Stop).Source
    if (Test-Path -LiteralPath $folder) { throw 'Expected a new validation room folder.' }
    [void][IO.Directory]::CreateDirectory($folder)
    $snapshot = New-LocalServerRuntimeSnapshot $jarPath (Join-Path $folder 'server')
    $marker = [guid]::NewGuid().ToString()
    $outLog = Join-Path $folder 'server.log'
    $errLog = Join-Path $folder 'server-error.log'
    $serverArgs = @('-Xms128m','-Xmx480m','-jar',('"' + $snapshot.Path + '"'),'--spring.profiles.active=local',
        '--server.address=127.0.0.1',"--server.port=$port","--mydefense.local-launcher.ready-marker=$marker",
        ('"--spring.datasource.url=jdbc:h2:mem:BattlePair' + $marker.Replace('-','') + ';MODE=MySQL;DB_CLOSE_DELAY=-1"'),
        '--spring.jpa.hibernate.ddl-auto=create-drop','--spring.sql.init.mode=never',
        '--mydefense.auth.local-accounts.enabled=false','--mydefense.auth.local-accounts.bootstrap-enabled=false',
        '--mydefense.battle.allow-anonymous-entry-snapshots=true')
    $server = Start-Process -FilePath $java -WorkingDirectory $folder -ArgumentList $serverArgs -WindowStyle Hidden -PassThru -RedirectStandardOutput $outLog -RedirectStandardError $errLog
    $started = $server.StartTime
    $peers = @()
    $previousMute = [Environment]::GetEnvironmentVariable('MYDEFENSE_QA_MUTE','Process')
    try {
        Wait-LocalServerReady $server $started $snapshot.Path $port $outLog $errLog $marker $ServerReadySeconds
        $manifest = Get-Content -Raw -LiteralPath (Join-Path $preview.Source 'Client_Data/StreamingAssets/Balance/generated/balance-manifest.json') | ConvertFrom-Json
        foreach ($role in 'host','client') {
            $catalog = Invoke-RestMethod -Uri "$api/battle/entry/attack-snapshots?playerId=dev-$role" -Method Get -TimeoutSec 10 -MaximumRedirection 0
            if ($catalog.playerId -cne "dev-$role" -or !$manifest.contentHash -or $catalog.contentHash -ine $manifest.contentHash -or
                $catalog.balanceVersion -cne $manifest.balanceVersion -or !@($catalog.aliens).Count) { throw "Incompatible $role attack snapshot." }
        }
        $sessionInfo = [ordered]@{session=$plan.Session; map=$plan.Map; wave=$plan.Wave; trace=$TraceMode}
        if ($plan.WindowProbe) {
            $sessionInfo['windowProbe'] = $true
            $sessionInfo['windowRun'] = $plan.WindowRun
            $sessionInfo['windowCapture'] = $plan.WindowCapture
            $sessionInfo['windowTiming'] = $plan.WindowTiming
        }
        if ($plan.Trace -or $plan.WindowProbe) {
            $installed = Join-Path (Split-Path -Parent $player) 'Client_Data/Managed'
            $sessionInfo['fusionSha256'] = Get-BattleFusionHashes $installed
        }
        $sessionInfo | ConvertTo-Json | Set-Content -Encoding UTF8 -LiteralPath (Join-Path $folder 'session.json')
        if ($plan.Trace -or $plan.WindowProbe) { [Environment]::SetEnvironmentVariable('MYDEFENSE_QA_MUTE','1','Process') }
        foreach ($role in 'host','client') {
            $log = Join-Path $folder "$role.log"
            $gameArgs = New-BattlePairPlayerArguments $plan $role $applicationId $api $Width $Height $log $TraceMode $Rejoin $Client15
            $style = if ($plan.Trace) { 'Hidden' } else { 'Normal' }
            $peer = Start-Process -FilePath $player -WorkingDirectory (Split-Path $player) -ArgumentList $gameArgs -WindowStyle $style -PassThru
            $peers += $peer
            if ($role -eq 'host') {
                $deadline = [DateTime]::UtcNow.AddSeconds(90)
                do {
                    if ($peer.HasExited) { throw 'Battle host exited before joining the room.' }
                    if ((Test-Path -LiteralPath $log) -and (Select-String -Quiet -SimpleMatch 'adding player [Player:1]' -LiteralPath $log)) { break }
                    if ([DateTime]::UtcNow -ge $deadline) { throw "Battle host readiness timed out. Inspect $log" }
                    Start-Sleep -Milliseconds 300
                } while ($true)
            }
        }
        Write-Output ("Session {0} | logs {1}" -f $plan.Session, $folder)
        if (!$plan.Trace -and !$plan.WindowRun) { Write-Output 'Use Start P1 Wave in the Host window. Close both windows to stop the local server.' }
        $deadline = [DateTime]::UtcNow.AddMinutes(10)
        while (@($peers | Where-Object { !$_.HasExited }).Count) {
            if ($plan.WindowRun -and ([DateTime]::UtcNow -ge $deadline -or
                @($peers | Where-Object { $_.HasExited -and $_.ExitCode -ne 0 }).Count)) {
                throw "Graphical scenario failed or timed out. Inspect $folder"
            }
            if ($server.HasExited) { throw 'The validation server exited during the run.' }
            if ($plan.Trace -and ([DateTime]::UtcNow -ge $deadline -or (Get-ChildItem -LiteralPath $folder -Filter '*-failure.txt'))) { throw "QA run failed or timed out. Inspect $folder" }
            Start-Sleep -Milliseconds 500
        }
        if ($plan.WindowProbe) {
            if (@($peers | Where-Object ExitCode -NE 0).Count) { throw "Graphical player failed. Inspect $folder" }
            foreach ($role in 'host','client') {
                if ($plan.WindowTiming -and !(Test-Path -LiteralPath (Join-Path $folder "$role-window-timing.csv"))) {
                    throw "Missing $role window timings. Inspect $folder"
                }
                if ($plan.WindowRun -and !(Test-Path -LiteralPath (Join-Path $folder "$role-window-cleared.txt"))) {
                    throw "Missing $role wave completion. Inspect $folder"
                }
                if (!(Test-Path -LiteralPath (Join-Path $folder "$role-window-done.txt"))) {
                    throw "Missing $role window receipt. Inspect $folder"
                }
            }
            Write-Output "Check the graphical session with AnalyzeWindows.py: $folder"
        }
        if ($plan.Trace) {
            if (@($peers | Where-Object ExitCode -NE 0).Count -or (Get-ChildItem -LiteralPath $folder -Filter '*-failure.txt')) { throw "Failed QA run: $folder" }
            foreach ($role in 'host','client') {
                if (!(Test-Path -LiteralPath (Join-Path $folder "$role-done.txt")) -or
                    ($Rejoin -and !(Test-Path -LiteralPath (Join-Path $folder "$role-rejoin-done.txt")))) { throw "Incomplete $role QA run: $folder" }
            }
            if ($TraceMode -eq 'Memory') { Write-Output "Check the two trace receipts with ValidateResult.py --pair (see scripts/qa/battle-hit-trace/README.md): $folder" }
        }
    } finally {
        [Environment]::SetEnvironmentVariable('MYDEFENSE_QA_MUTE',$previousMute,'Process')
        foreach ($peer in $peers) {
            if (!$peer.HasExited) { $peer.Kill(); [void]$peer.WaitForExit(5000) }
            $peer.Dispose()
        }
        try { Stop-LocalServerOwnChild $server $started $snapshot.Path } finally { $server.Dispose() }
    }
}

if ($MyInvocation.InvocationName -ne '.') { Start-ValidationBattlePair }
