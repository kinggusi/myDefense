<#
.SYNOPSIS
Installs validated Battle game data into the existing, approved Windows Battle pair player.
.EXAMPLE
.\scripts\Install-BattlePairBuild.ps1 -Build C:\myDefense\_localbuild\P2Validation\BattleFollowup_20261208\regression\dev-final
.PARAMETER CheckOnly
Read and compare the package without acquiring locks, starting processes or changing files.
.OUTPUTS
Installation returns the unchanged Player executable path. CheckOnly returns the validation summary.
#>
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Build, [switch]$CheckOnly)

$ErrorActionPreference = 'Stop'
$reviewedPlayer = 'E3615DDFFAD813E2F638766EA79545239BF5CAF4C6AEC954787406DE2BF6146F'

function Get-PlainItem([string]$Path, [string]$Root) {
    $item = Get-Item -LiteralPath $Path -Force
    if ($item.FullName -ne $Root -and
        !$item.FullName.StartsWith($Root + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw "Outside the project validation directory: $Path"
    }
    $entry = $item
    while ($true) {
        if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked path: $($entry.FullName)" }
        if ($entry.FullName -eq $Root) { break }
        $entry = if ($entry -is [IO.DirectoryInfo]) { $entry.Parent } else { $entry.Directory }
    }
    return $item
}

function Get-TreeHashes([IO.DirectoryInfo]$Directory) {
    $files = @{}
    $pending = [Collections.Generic.Stack[IO.DirectoryInfo]]::new()
    $pending.Push($Directory)
    while ($pending.Count) {
        foreach ($item in $pending.Pop().EnumerateFileSystemInfos()) {
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked entry: $($item.FullName)" }
            if ($item -is [IO.DirectoryInfo]) { $pending.Push($item); continue }
            $name = $item.FullName.Substring($Directory.FullName.Length + 1)
            $files[$name] = (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash
        }
    }
    return $files
}

function Test-SameFiles($Expected, $Actual) {
    if ($Expected.Count -ne $Actual.Count) { return $false }
    foreach ($name in $Expected.Keys) {
        if ($Actual[$name] -ne $Expected[$name]) { return $false }
    }
    return $true
}

function Restore-InterruptedInstall([string]$Pending, [string]$Runtime) {
    if (!(Test-Path -LiteralPath $Pending)) { return }
    $null = Get-PlainItem $Pending $Runtime
    $oldData = Join-Path $Pending 'Client_Data'
    $oldReceipt = Join-Path $Pending 'installed.json'
    $currentData = Join-Path $Runtime 'Client_Data'
    $currentReceipt = Join-Path $Runtime 'installed.json'
    $id = [guid]::NewGuid().ToString('N')
    if (Test-Path -LiteralPath $oldData) {
        $null = Get-PlainItem $oldData $Runtime
        if (Test-Path -LiteralPath $oldReceipt) { $null = Get-PlainItem $oldReceipt $Runtime }
        if (Test-Path -LiteralPath $currentData) { [IO.Directory]::Move($currentData, (Join-Path $Pending "unfinished-data-$id")) }
        if (Test-Path -LiteralPath $currentReceipt) { [IO.File]::Move($currentReceipt, (Join-Path $Pending "unfinished-receipt-$id.json")) }
        if (Test-Path -LiteralPath $oldReceipt) { [IO.File]::Copy($oldReceipt, $currentReceipt) }
        # Restore data last so a second interruption will repeat receipt restoration safely.
        [IO.Directory]::Move($oldData, $currentData)
    }
    [IO.Directory]::Move($Pending, (Join-Path $Runtime "interrupted-$id"))
}

$gitDir = & git -C $PSScriptRoot rev-parse --path-format=absolute --git-common-dir
if ($LASTEXITCODE -ne 0) { throw 'Open this script from a project Git checkout.' }
$repo = (Get-Item -LiteralPath $gitDir -Force).Parent.FullName
if (!(Test-Path -LiteralPath (Join-Path $repo 'Client/ProjectSettings/ProjectVersion.txt'))) { throw 'Missing Unity project.' }
$qa = (Get-PlainItem (Join-Path $repo '_localbuild/P2Validation') $repo).FullName
$source = (Get-PlainItem $Build $qa).FullName
$install = (Get-PlainItem (Join-Path $qa 'BattlePairRuntime') $qa).FullName
if ($source -eq $qa -or $source -eq $install -or $source.StartsWith($install + '\', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Select a built Battle package outside the installed runtime.'
}
$exe = (Get-PlainItem (Join-Path $install 'Client.exe') $qa).FullName
$packageExe = (Get-PlainItem (Join-Path $source 'Client.exe') $qa).FullName
foreach ($file in $exe, $packageExe) {
    if ((Get-FileHash -LiteralPath $file).Hash -ne $reviewedPlayer) { throw "Unreviewed Unity Player: $file" }
}
$data = Get-PlainItem (Join-Path $source 'Client_Data') $qa
$managed = (Get-PlainItem (Join-Path $data.FullName 'Managed/Assembly-CSharp.dll') $qa).FullName
$scenes = (Get-PlainItem (Join-Path $data.FullName 'globalgamemanagers') $qa).FullName
if ([Reflection.AssemblyName]::GetAssemblyName($managed).Name -cne 'Assembly-CSharp' -or
    ![Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($scenes)).Contains('Assets/Scenes/Battle.unity')) {
    throw 'Expected the compiled Battle scene and game assembly.'
}
$metadata = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($managed))
foreach ($name in 'BattleWaveStateAuthority','BattleMonsterPresentationCoordinator') {
    if (!$metadata.Contains($name)) { throw "Missing project Battle runtime type name: $name" }
}
# All native launch files stay in place. A package using another engine requires its own reviewed installation.
foreach ($name in 'UnityPlayer.dll','UnityCrashHandler64.exe','WinPixEventRuntime.dll','D3D12','MonoBleedingEdge') {
    if ($name -in 'UnityCrashHandler64.exe','WinPixEventRuntime.dll','D3D12' -and
        !(Test-Path -LiteralPath (Join-Path $source $name)) -and !(Test-Path -LiteralPath (Join-Path $install $name))) { continue }
    $a = Get-PlainItem (Join-Path $source $name) $qa
    $b = Get-PlainItem (Join-Path $install $name) $qa
    if ($a.PSIsContainer -ne $b.PSIsContainer) { throw "Engine layout mismatch: $name" }
    if ($a.PSIsContainer) {
        if (!(Test-SameFiles (Get-TreeHashes $a) (Get-TreeHashes $b))) { throw "Engine directory changed: $name" }
    } elseif ((Get-FileHash -LiteralPath $a.FullName).Hash -ne (Get-FileHash -LiteralPath $b.FullName).Hash) {
        throw "Engine binary changed: $name"
    }
}

$current = Join-Path $install 'Client_Data'
$pending = Join-Path $install '.battlepair-update'
$receipt = Join-Path $install 'installed.json'
$lock = Join-Path $install '.battlepair-install.lock'
foreach ($path in $current, $pending, $receipt, $lock) {
    if (Test-Path -LiteralPath $path) { $null = Get-PlainItem $path $qa }
}
if ($CheckOnly) {
    $candidate = Get-TreeHashes $data
    $matches = (Test-Path -LiteralPath $current -PathType Container) -and
        (Test-SameFiles $candidate (Get-TreeHashes (Get-PlainItem $current $qa)))
    [pscustomobject]@{
        Source = $source; Player = $exe; AssemblySha256 = $candidate['Managed\Assembly-CSharp.dll']
        Files = $candidate.Count; DataMatches = $matches; RecoveryPending = (Test-Path -LiteralPath $pending)
    }
    return
}
$id = [guid]::NewGuid().ToString('N')
$stage = Join-Path $install ("stage-" + $id)
$prior = Join-Path $install ("previous-" + $id)
$installerLock = [IO.File]::Open($lock, 'OpenOrCreate', 'ReadWrite', 'None')
$playerLock = $null
try {
    # Also prevent a Player from starting between the process check and the two directory renames.
    $playerLock = [IO.File]::Open($exe, 'Open', 'Read', 'None')
    $live = Get-CimInstance Win32_Process -Filter "Name='Client.exe'" |
        Where-Object { $_.ExecutablePath -eq $exe }
    if ($live) { throw 'Wait for the existing Battle pair to finish.' }
    Restore-InterruptedInstall $pending $install
    if (!(Test-Path -LiteralPath $current -PathType Container)) { throw 'The installed Battle game data is missing.' }
    $hashes = Get-TreeHashes $data
    $activeFiles = Get-TreeHashes (Get-PlainItem $current $qa)
    $sameData = Test-SameFiles $hashes $activeFiles
    $assemblyHash = $hashes['Managed\Assembly-CSharp.dll']
    if ($sameData -and (Test-Path -LiteralPath $receipt)) {
        $activeReceipt = Get-Content -Raw -Encoding UTF8 -LiteralPath $receipt | ConvertFrom-Json
        if ($activeReceipt.assemblySha256 -eq $assemblyHash -and $activeReceipt.exeSha256 -eq $reviewedPlayer -and $activeReceipt.player -eq $exe) {
            Write-Output $exe
            return
        }
    }
    $newReceipt = Join-Path $install ("receipt-" + $id + '.json')
    [ordered]@{source=$source;player=$exe;exeSha256=$reviewedPlayer;assemblySha256=$assemblyHash;installed=[DateTimeOffset]::Now.ToString('o')} |
        ConvertTo-Json | Set-Content -LiteralPath $newReceipt -Encoding UTF8
    if ($sameData) {
        if (Test-Path -LiteralPath $receipt) { [IO.File]::Replace($newReceipt, $receipt, ($prior + '.json')) }
        else { [IO.File]::Move($newReceipt, $receipt) }
        Write-Output $exe
        return
    }
    if (Test-Path -LiteralPath $stage) { throw 'The staging path already exists.' }
    Copy-Item -LiteralPath $data.FullName -Destination $stage -Recurse -Force
    if (!(Test-SameFiles $hashes (Get-TreeHashes (Get-PlainItem $stage $qa)))) { throw 'Staged Battle data mismatch.' }
    $null = [IO.Directory]::CreateDirectory($pending)
    if (Test-Path -LiteralPath $receipt) { [IO.File]::Copy($receipt, (Join-Path $pending 'installed.json')) }
    [IO.Directory]::Move($current, (Join-Path $pending 'Client_Data'))
    try {
        [IO.Directory]::Move($stage, $current)
        if (Test-Path -LiteralPath $receipt) {
            [IO.File]::Replace($newReceipt, $receipt, (Join-Path $pending 'replaced-receipt.json'))
        } else {
            [IO.File]::Move($newReceipt, $receipt)
        }
        [IO.Directory]::Move($pending, $prior)
    } catch {
        Restore-InterruptedInstall $pending $install
        throw
    }
    Write-Output $exe
} finally {
    if ($playerLock) { $playerLock.Dispose() }
    $installerLock.Dispose()
}
