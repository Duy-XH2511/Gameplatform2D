param(
    [string]$UnityPath = 'D:\Design_game\6000.3.24f1\Editor\Unity.exe',
    [switch]$BuildAssets
)
$ErrorActionPreference = 'Stop'
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$stage = Join-Path $repo 'Temp/FantasyMonsterVerification'
New-Item -ItemType Directory -Force "$stage/Assets/Editor", "$stage/Assets/Enemy", "$stage/Assets/Combat", "$stage/Packages", "$stage/ProjectSettings" | Out-Null
Copy-Item -LiteralPath "$repo/Assets/Enemy/Scripts" -Destination "$stage/Assets/Enemy" -Recurse -Force
Copy-Item -LiteralPath "$repo/Assets/Enemy/Monsters_Creatures_Fantasy" -Destination "$stage/Assets/Enemy" -Recurse -Force
foreach ($folder in @('Fantasy', 'Editor')) {
    if (Test-Path -LiteralPath "$repo/Assets/Enemy/$folder") {
        Copy-Item -LiteralPath "$repo/Assets/Enemy/$folder" -Destination "$stage/Assets/Enemy" -Recurse -Force
    }
}
Copy-Item -LiteralPath "$repo/Assets/Combat/Health.cs", "$repo/Assets/Combat/HealthPool.cs", "$repo/Assets/Combat/EnemyHealthBar.cs", "$repo/Assets/Combat/ProjectileTravel.cs" -Destination "$stage/Assets/Combat" -Force
foreach ($script in @('Health', 'HealthPool', 'EnemyHealthBar', 'ProjectileTravel')) {
    Copy-Item -LiteralPath "$repo/Assets/Combat/$script.cs.meta" -Destination "$stage/Assets/Combat" -Force
}
Copy-Item -LiteralPath "$PSScriptRoot/CombatVerificationDriver.cs" -Destination "$stage/Assets" -Force
Copy-Item -LiteralPath "$PSScriptRoot/FantasyMonsterVerification.cs" -Destination "$stage/Assets/Editor" -Force
Copy-Item -LiteralPath "$repo/ProjectSettings/ProjectVersion.txt", "$repo/ProjectSettings/TagManager.asset" -Destination "$stage/ProjectSettings" -Force
$ugui = (Get-ChildItem -LiteralPath "$repo/Library/PackageCache" -Directory | Where-Object Name -Like 'com.unity.ugui@*' | Select-Object -First 1).FullName.Replace('\', '/')
$dependencies = @{
    'com.unity.ugui' = "file:$ugui"
    'com.unity.modules.physics2d' = '1.0.0'
    'com.unity.modules.animation' = '1.0.0'
    'com.unity.modules.ui' = '1.0.0'
    'com.unity.modules.imgui' = '1.0.0'
    'com.unity.modules.uielements' = '1.0.0'
    'com.unity.modules.imageconversion' = '1.0.0'
}
function Add-CachedPackage([string]$PackageName) {
    if ($dependencies.ContainsKey($PackageName)) { return }
    if ($PackageName.StartsWith('com.unity.modules.')) { $dependencies[$PackageName] = '1.0.0'; return }
    $cached = Get-ChildItem -LiteralPath "$repo/Library/PackageCache" -Directory | Where-Object Name -Like "$PackageName@*" | Select-Object -First 1
    if (!$cached) { throw "Cached package missing: $PackageName" }
    $dependencies[$PackageName] = 'file:' + $cached.FullName.Replace('\', '/')
    $package = Get-Content -LiteralPath (Join-Path $cached.FullName 'package.json') -Raw | ConvertFrom-Json
    if ($package.dependencies) {
        foreach ($dependency in $package.dependencies.PSObject.Properties.Name) { Add-CachedPackage $dependency }
    }
}
Add-CachedPackage 'com.unity.render-pipelines.universal'
@{ dependencies = $dependencies } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath "$stage/Packages/manifest.json"
$log = Join-Path $repo 'Temp/fantasy-monster-verification.log'
$result = Join-Path $stage 'fantasy-monster-results.txt'
Set-Content -LiteralPath $result -Value ''
$method = if ($BuildAssets) { 'FantasyMonsterVerification.BuildAndRun' } else { 'FantasyMonsterVerification.Run' }
$unityArgs = @('-batchmode', '-nographics', '-projectPath', ('"' + $stage + '"'), '-executeMethod', $method, '-logFile', ('"' + $log + '"'))
$process = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -WindowStyle Hidden -PassThru
if (!$process.WaitForExit(300000)) { $process.Kill(); throw "Monster verification timed out. See $log" }
Get-Content -LiteralPath $result
if ($process.ExitCode -ne 0) { throw "Monster verification failed ($($process.ExitCode)). See $log" }
if ((Get-Content -LiteralPath $result | Select-Object -Last 1) -ne 'PASS: all Unity combat integration checks.') { throw "Incomplete monster verification. See $log" }
