# Uses a real reviewed player stub and game assembly in a temporary mock repository.
# No player, network listener, firewall configuration, or installed QA runtime is used.
param([Parameter(Mandatory)][string]$BattleBuild, [string]$ScratchParent = [IO.Path]::GetTempPath())
$ErrorActionPreference = 'Stop'
$installer = (Get-Item -LiteralPath (Join-Path $PSScriptRoot '../Install-BattlePairBuild.ps1')).FullName
$tokens = $null
$errors = $null
$null = [Management.Automation.Language.Parser]::ParseFile($installer, [ref]$tokens, [ref]$errors)
if ($errors.Count) { throw ($errors | Out-String) }
$scratchName = 'BattlePairInstallTest-' + [guid]::NewGuid().ToString('N')
$scratch = (New-Item -ItemType Directory -Path (Join-Path $ScratchParent $scratchName)).FullName
$common = Join-Path $scratch 'main/.git'
$source = Join-Path $scratch 'main/_localbuild/P2Validation/today/build'
$dest = Join-Path $scratch 'main/_localbuild/P2Validation/BattlePairRuntime'
$current = Join-Path $dest 'Client_Data'
foreach ($dir in $common, "$scratch/main/Client/ProjectSettings", "$source/Client_Data/Managed", "$source/MonoBleedingEdge", "$dest/MonoBleedingEdge", $current) {
    $null = [IO.Directory]::CreateDirectory($dir)
}
Set-Content -LiteralPath "$scratch/main/Client/ProjectSettings/ProjectVersion.txt" -Value 'fixture'
foreach ($name in 'Client.exe','Client_Data/Managed/Assembly-CSharp.dll','Client_Data/globalgamemanagers') {
    Copy-Item -LiteralPath (Join-Path $BattleBuild $name) -Destination (Join-Path $source $name)
}
Copy-Item -LiteralPath "$source/Client.exe" -Destination "$dest/Client.exe"
foreach ($base in $source,$dest) { Set-Content -LiteralPath "$base/UnityPlayer.dll" -Value 'mock-engine' }
Set-Content -LiteralPath "$current/previous-content" -Value 'preserve'
Set-Content -LiteralPath "$source/Client_Data/version" -Value 'one'
$playerWrite = [IO.File]::GetLastWriteTimeUtc("$dest/Client.exe")
$players = @()
function git { $global:LASTEXITCODE = 0; return $common }
function Get-CimInstance { param($ClassName,$Filter) return $players }
function Expect-Rejection([string]$Name, [scriptblock]$Action) {
    try { $null = & $Action } catch { Write-Output "PASS $Name"; return }
    throw "Unexpected acceptance: $Name"
}
function Require([bool]$Condition, [string]$Name) {
    if (!$Condition) { throw "Failed: $Name" }
    Write-Output "PASS $Name"
}

$check = & $installer -Build $source -CheckOnly
Require (!$check.DataMatches -and !$check.RecoveryPending -and $check.Files -gt 0 -and
    !(Test-Path "$dest/.battlepair-install.lock") -and !(Test-Path "$dest/installed.json") -and (Test-Path "$current/previous-content")) 'read-only validation leaves runtime untouched'
$player = & $installer -Build $source
Require ($player -eq (Get-Item "$dest/Client.exe").FullName -and (Get-Content "$current/version") -eq 'one') 'staged game data'
Require (@(Get-ChildItem $dest -Filter 'previous-*' -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'Client_Data/previous-content') }).Count -eq 1) 'previous data retained'
$firstReceipt = Get-Content "$dest/installed.json" -Raw | ConvertFrom-Json
Require ($firstReceipt.assemblySha256 -eq (Get-FileHash "$current/Managed/Assembly-CSharp.dll").Hash) 'managed hash receipt'
$receiptBefore = [IO.File]::ReadAllText("$dest/installed.json")
$installedCheck = & $installer -Build $source -CheckOnly
Require ($installedCheck.DataMatches -and $installedCheck.AssemblySha256 -eq $firstReceipt.assemblySha256) 'read-only verification matches installed package'
$players = @([pscustomobject]@{ExecutablePath=$null}, [pscustomobject]@{ExecutablePath="$scratch/other/Client.exe"})
$null = & $installer -Build $source
Require ([IO.File]::ReadAllText("$dest/installed.json") -ceq $receiptBefore -and @(Get-ChildItem $dest -Directory -Filter 'previous-*').Count -eq 1) 'identical package and unrelated clients'
$players = @([pscustomobject]@{ExecutablePath=$player})
Expect-Rejection 'live target player' { & $installer -Build $source }
$players = @()
$held = [IO.File]::Open("$dest/.battlepair-install.lock", 'Open', 'ReadWrite', 'None')
try { Expect-Rejection 'concurrent install' { & $installer -Build $source } } finally { $held.Dispose() }
Expect-Rejection 'source outside validation' { & $installer -Build $scratch }
Expect-Rejection 'installed runtime as source' { & $installer -Build $dest }
Set-Content "$source/UnityPlayer.dll" 'unexpected engine'
Expect-Rejection 'engine mismatch' { & $installer -Build $source }
Set-Content "$source/UnityPlayer.dll" 'mock-engine'
Set-Content "$source/Client_Data/globalgamemanagers" 'Assets/Scenes/Other.unity'
Expect-Rejection 'foreign scene package' { & $installer -Build $source }
Copy-Item -LiteralPath "$BattleBuild/Client_Data/globalgamemanagers" -Destination "$source/Client_Data/globalgamemanagers" -Force
Set-Content "$source/Client_Data/Managed/Assembly-CSharp.dll" 'foreign DLL'
Expect-Rejection 'invalid game assembly' { & $installer -Build $source }
Copy-Item -LiteralPath "$BattleBuild/Client_Data/Managed/Assembly-CSharp.dll" -Destination "$source/Client_Data/Managed/Assembly-CSharp.dll" -Force
# Model a junction returned by the filesystem provider without creating an OS link.
$linkedPath = [IO.Path]::GetFullPath("$source/Client_Data/Managed/Assembly-CSharp.dll")
function Get-Item {
    param([string]$LiteralPath, [switch]$Force)
    $item = Microsoft.PowerShell.Management\Get-Item @PSBoundParameters
    if ($item.FullName -eq $linkedPath) {
        return [pscustomobject]@{ FullName=$item.FullName; Attributes=($item.Attributes -bor [IO.FileAttributes]::ReparsePoint) }
    }
    return $item
}
Expect-Rejection 'linked package content' { & $installer -Build $source }
$linkedPath = $null
foreach ($phase in 'before-data-activation','before-receipt','after-receipt') {
    $journal = [IO.Directory]::CreateDirectory("$dest/.battlepair-update").FullName
    [IO.File]::Copy("$dest/installed.json", "$journal/installed.json")
    [IO.Directory]::Move($current, "$journal/Client_Data")
    if ($phase -ne 'before-data-activation') {
        $null = [IO.Directory]::CreateDirectory($current)
        Set-Content "$current/version" 'incomplete-new-data'
    }
    if ($phase -eq 'after-receipt') {
        $newReceipt = Get-Content "$dest/installed.json" -Raw | ConvertFrom-Json
        $newReceipt.source = 'interrupted-new-source'
        $newReceipt | ConvertTo-Json | Set-Content "$dest/installed.json" -Encoding UTF8
    }
    $null = & $installer -Build $source
    Require ((Get-Content "$current/version") -eq 'one' -and [IO.File]::ReadAllText("$dest/installed.json") -ceq $receiptBefore -and
        @(Get-ChildItem $dest -Directory -Filter 'previous-*').Count -eq 1 -and !(Test-Path $journal)) "restore paired data and receipt: $phase"
}
Set-Content "$source/Client_Data/version" 'two'
$null = & $installer -Build $source
$pair = @(Get-ChildItem $dest -Directory -Filter 'previous-*' | Where-Object { Test-Path (Join-Path $_.FullName 'Client_Data/version') })
Require ((Get-Content "$current/version") -eq 'two' -and $pair.Count -eq 1 -and
    [IO.File]::ReadAllText((Join-Path $pair[0].FullName 'installed.json')) -ceq $receiptBefore) 'asset-only update retains old data and receipt together'
Set-Content -LiteralPath "$source/Client.exe" -Value 'other player'
Expect-Rejection 'unreviewed executable' { & $installer -Build $source }
Require ([IO.File]::GetLastWriteTimeUtc("$dest/Client.exe") -eq $playerWrite -and (Get-Content "$current/version") -eq 'two') 'fixed player and active data preserved'
Write-Output "Mock evidence: $scratch"
