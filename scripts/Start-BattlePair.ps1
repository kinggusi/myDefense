<# Launches a Windows Development Host and Client against a disposable loopback H2 server. #>
[CmdletBinding()]
param(
    [string]$Build,
    [string]$ServerJar,
    [string]$PhotonSettings,
    [ValidateSet('NEPTUNE','URANUS','SATURN','JUPITER','MARS','EARTH','VENUS','MERCURY','SUN')][string]$Map = 'NEPTUNE',
    [ValidateSet(1,9,10,79)][int]$Wave = 1,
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
    [switch]$WindowTiming,
    [ValidateSet('Normal','Growth')][string]$OpeningRun,
    [switch]$MythicFixture
)

$ErrorActionPreference = 'Stop'
# Plain manual sessions start on the opening wave. Keep the historical W079
# benchmark for instrumented builds without overriding an explicit choice.
if (!$PSBoundParameters.ContainsKey('Wave') -and !$OpeningRun -and ($TraceMode -ne 'Off' -or $WindowProbe)) {
    $Wave = 79
}
. (Join-Path $PSScriptRoot 'LocalServer.Runtime.ps1')

function New-BattlePairPlan {
    param($Map, $Wave, $TraceMode, [bool]$Rejoin, [bool]$Client15, [bool]$WindowProbe = $false,
          [bool]$WindowRun = $false, [bool]$WindowCapture = $false, [bool]$WindowTiming = $false,
          [string]$OpeningRun = '')
    if ($OpeningRun) {
        if ($OpeningRun -notin 'Normal','Growth' -or !$WindowProbe -or $Map -ne 'NEPTUNE' -or $Wave -ne 1 -or
            $WindowRun -or $WindowTiming -or $WindowCapture -or $TraceMode -ne 'Off' -or $Client15 -or $Rejoin) {
            throw 'OpeningRun needs the dedicated NEPTUNE W001 window probe without other scenarios or tracing.'
        }
        # PowerShell accepts case-insensitive arguments. The Unity fixture expects exact tokens.
        $OpeningRun = if ($OpeningRun -eq 'Normal') { 'Normal' } else { 'Growth' }
    }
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
        OpeningRun = $OpeningRun
        AutomaticWindow = $WindowRun -or [bool]$OpeningRun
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
    if ($Plan.OpeningRun) { $arguments += "-qaOpeningRun=$($Plan.OpeningRun)" }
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

function Assert-BattlePairBuild {
    param($Plan, [string]$Metadata)
    if (!$Metadata.Contains('DevelopmentMythicMutationFixturePanel')) { throw 'Select a Development Battle build.' }
    if ([bool]$Plan.OpeningRun -ne $Metadata.Contains('OpeningWaveScenario')) {
        throw 'OpeningWaveScenario builds require an explicit -OpeningRun Normal or Growth. Other builds cannot run it.'
    }
    if ($Plan.WindowProbe -ne $Metadata.Contains('BattleWindowProbe') -or
        ($Plan.WindowRun -and !$Metadata.Contains('W079WindowScenario')) -or
        ($Plan.WindowTiming -and !$Metadata.Contains('BattleWindowTiming')) -or
        ($Plan.WindowProbe -and !$Metadata.Contains('QaStartupMute'))) {
        throw 'Select the matching window probe build and -WindowProbe option.'
    }
    if ($Plan.Trace -ne $Metadata.Contains('PlanetPairObserver') -or $Plan.Trace -ne $Metadata.Contains('BufferedPressureTrace')) {
        throw 'Select the matching regular or hit-trace Development build.'
    }
}

function Assert-BattlePairWindowClear {
    param($Plan, $Folder)
    if (!$Plan.AutomaticWindow) { return }
    foreach ($role in 'host','client') {
        $path = Join-Path $Folder "$role-window-cleared.txt"
        if (!(Test-Path -LiteralPath $path -PathType Leaf) -or [IO.File]::ReadAllText($path) -cne $Plan.Session) {
            throw "Missing or mismatched $role wave completion. Inspect $Folder"
        }
    }
}

function Get-BattlePairMythicSpecs {
    param([string]$Jar)
    # Read from the exact server snapshot being started, never a client-provided list.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($Jar)
    try {
        $data = @{}
        foreach ($name in 'alien-spec','mythic-choice-balance') {
            $entry = $zip.GetEntry("BOOT-INF/classes/balance/generated/$name.json")
            if (!$entry) { throw "Missing $name.json in the validation server." }
            $reader = [IO.StreamReader]::new($entry.Open(), [Text.Encoding]::UTF8)
            try { $data[$name] = $reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Dispose() }
        }
    } finally { $zip.Dispose() }
    $rules = $data['mythic-choice-balance']
    if ($null -eq $rules.excludedAlienIds -or !$rules.mythicChoices[0].enabled) {
        throw 'Missing or disabled Mythic choice rules.'
    }
    $specs = @($data['alien-spec'] | Where-Object {
        $_.grade -ceq 'MYTHIC' -and $_.alienId -gt 0 -and $_.alienId -notin $rules.excludedAlienIds
    } | Sort-Object alienId -Unique | Select-Object -First 6)
    if ($specs.Count -ne 6) { throw 'The Mythic fixture needs six eligible species for choice and reroll.' }
    return $specs
}

function New-BattlePairMythicSql {
    param([object[]]$Specs)
    # Deferred SQL runs after Hibernate DDL but before AlienSpecJsonSeedRunner.
    # Seed just these six canonical rows first so all ownership FKs stay valid.
    foreach ($spec in $Specs) {
        $name = ([string]$spec.name).Replace("'", "''")
        $description = ([string]$spec.description).Replace("'", "''")
        $target = if ($null -eq $spec.evolutionTargetId) { 'NULL' } else { [long]$spec.evolutionTargetId }
        $locked = if ($spec.isLocked) { 'TRUE' } else { 'FALSE' }
        $values = "$([long]$spec.alienId),'$name','$description','MYTHIC',$([int]$spec.baseAttack),$([int]$spec.baseMp),$([double]$spec.attackSpeed),$([double]$spec.attackRange),$target,$locked"
        "INSERT INTO alien_specs (id,name,description,grade,base_atk,base_mp,atk_speed,attack_range,evolution_target_id,is_locked) VALUES ($values);"
    }
    foreach ($username in 'dev-host','dev-client') {
        "INSERT INTO users (username,account_level,gold,diamond,heart,universal_piece,growth_cell,mutation_catalyst) VALUES ('$username',1,0,0,0,0,0,0);"
    }
    "INSERT INTO user_aliens (user_id,alien_id,level,pieces) SELECT u.id,a.id,1,0 FROM users u CROSS JOIN alien_specs a WHERE u.username IN ('dev-host','dev-client') AND a.grade='MYTHIC';"
}

function Assert-BattlePairCatalog {
    param($Catalog, $Manifest, [string]$Role, [long[]]$Expected = @())
    if ($Catalog.playerId -cne "dev-$Role" -or !$Manifest.contentHash -or $Catalog.contentHash -ine $Manifest.contentHash -or
        $Catalog.balanceVersion -cne $Manifest.balanceVersion -or !@($Catalog.aliens).Count) { throw "Incompatible $Role attack snapshot." }
    if ($Catalog.PSObject.Properties.Name -cnotcontains 'unlockedMythicIds' -or $Catalog.unlockedMythicIds -isnot [array]) {
        throw "Incompatible $Role snapshot. Expected unlockedMythicIds array. Rebuild the validation server with bootJar."
    }
    $seen = [Collections.Generic.HashSet[long]]::new()
    foreach ($id in $Catalog.unlockedMythicIds) {
        if (($id -isnot [int] -and $id -isnot [long]) -or $id -le 0 -or $id -notin $Catalog.aliens.alienId -or !$seen.Add($id)) {
            throw "Invalid or duplicate $Role unlockedMythicIds entry."
        }
    }
    if ($Expected.Count -gt 0 -and !$seen.SetEquals($Expected)) { throw "Unexpected Mythic fixture ownership for $Role." }
}

function Start-ValidationBattlePair {
    $plan = New-BattlePairPlan $Map $Wave $TraceMode $Rejoin $Client15 $WindowProbe $WindowRun $WindowCapture $WindowTiming $OpeningRun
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
    Assert-BattlePairBuild $plan $metadata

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
        return [pscustomobject]@{Session=$plan.Session; Wave=$plan.Wave; OpeningRun=$plan.OpeningRun; Player=$preview.Player; Build=$preview.Source; Server=$jarPath; Api=$api; Trace=$TraceMode; LogDirectory=$folder; MythicFixture=$MythicFixture.IsPresent}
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
    if ($plan.OpeningRun) {
        Write-Output ("Starting NEPTUNE W001-W010 | opening scenario {0}" -f $plan.OpeningRun)
    } else {
        Write-Output ('Starting {0} W{1:D3} | single-wave validation' -f $plan.Map, $plan.Wave)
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
        '--spring.jpa.hibernate.ddl-auto=create-drop',
        '--mydefense.auth.local-accounts.enabled=false','--mydefense.auth.local-accounts.bootstrap-enabled=false',
        '--mydefense.battle.allow-anonymous-entry-snapshots=true')
    [long[]]$expectedMythics = @()
    if ($MythicFixture) {
        $specs = @(Get-BattlePairMythicSpecs $snapshot.Path)
        $expectedMythics = $specs.alienId
        $sql = New-BattlePairMythicSql $specs
        [IO.File]::WriteAllLines((Join-Path $folder 'mythic-fixture.sql'), [string[]]$sql, [Text.UTF8Encoding]::new($false))
        $serverArgs += @('--spring.jpa.defer-datasource-initialization=true','--spring.sql.init.mode=always',
            '--spring.sql.init.encoding=UTF-8','--spring.sql.init.data-locations=file:./mythic-fixture.sql')
    } else {
        $serverArgs += '--spring.sql.init.mode=never'
    }
    $server = Start-Process -FilePath $java -WorkingDirectory $folder -ArgumentList $serverArgs -WindowStyle Hidden -PassThru -RedirectStandardOutput $outLog -RedirectStandardError $errLog
    $started = $server.StartTime
    $peers = @()
    $previousMute = [Environment]::GetEnvironmentVariable('MYDEFENSE_QA_MUTE','Process')
    try {
        Wait-LocalServerReady $server $started $snapshot.Path $port $outLog $errLog $marker $ServerReadySeconds
        $manifest = Get-Content -Raw -LiteralPath (Join-Path $preview.Source 'Client_Data/StreamingAssets/Balance/generated/balance-manifest.json') | ConvertFrom-Json
        foreach ($role in 'host','client') {
            $catalog = Invoke-RestMethod -Uri "$api/battle/entry/attack-snapshots?playerId=dev-$role" -Method Get -TimeoutSec 10 -MaximumRedirection 0
            Assert-BattlePairCatalog $catalog $manifest $role $expectedMythics
        }
        $sessionInfo = [ordered]@{session=$plan.Session; map=$plan.Map; wave=$plan.Wave; trace=$TraceMode}
        if ($MythicFixture) { $sessionInfo['mythicFixtureIds'] = $expectedMythics }
        if ($plan.OpeningRun) { $sessionInfo['openingRun'] = $plan.OpeningRun }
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
        if (!$plan.Trace -and !$plan.AutomaticWindow) {
            Write-Output ('Use Start P1 Wave {0:D3} in the Host window. Close both windows to stop the local server.' -f $plan.Wave)
        }
        $deadline = [DateTime]::UtcNow.AddMinutes(10)
        while (@($peers | Where-Object { !$_.HasExited }).Count) {
            if ($plan.AutomaticWindow -and ([DateTime]::UtcNow -ge $deadline -or
                @($peers | Where-Object { $_.HasExited -and $_.ExitCode -ne 0 }).Count)) {
                throw "Graphical scenario failed or timed out. Inspect $folder"
            }
            if ($server.HasExited) { throw 'The validation server exited during the run.' }
            if ($plan.Trace -and ([DateTime]::UtcNow -ge $deadline -or (Get-ChildItem -LiteralPath $folder -Filter '*-failure.txt'))) { throw "QA run failed or timed out. Inspect $folder" }
            Start-Sleep -Milliseconds 500
        }
        if ($plan.WindowProbe) {
            if (@($peers | Where-Object ExitCode -NE 0).Count) { throw "Graphical player failed. Inspect $folder" }
            Assert-BattlePairWindowClear $plan $folder
            foreach ($role in 'host','client') {
                if ($plan.WindowTiming -and !(Test-Path -LiteralPath (Join-Path $folder "$role-window-timing.csv"))) {
                    throw "Missing $role window timings. Inspect $folder"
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
