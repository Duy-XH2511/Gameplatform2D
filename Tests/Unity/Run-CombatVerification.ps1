param([string]$UnityPath = 'D:\Design_game\6000.3.24f1\Editor\Unity.exe',
    [string]$VerificationMethod = 'CombatIntegrationVerification.Run')
$ErrorActionPreference = 'Stop'
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$stage = Join-Path $repo 'Temp/CombatVerification'
if (!(Test-Path -LiteralPath $UnityPath)) { throw "Unity executable not found: $UnityPath. Supply -UnityPath." }
New-Item -ItemType Directory -Force "$stage/Assets/Editor", "$stage/Assets/Player", "$stage/Assets/Enemy", "$stage/Packages", "$stage/ProjectSettings" | Out-Null
& robocopy "$repo/Assets" "$stage/Assets" /E /NFL /NDL /NJH /NJS /NP /R:1 /W:1
if ($LASTEXITCODE -ge 8) { throw "Could not stage Unity assets ($LASTEXITCODE)." }
Copy-Item -LiteralPath "$PSScriptRoot/CombatIntegrationVerification.cs" -Destination "$stage/Assets/Editor/CombatIntegrationVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/WeaponChestVerification.cs" -Destination "$stage/Assets/Editor/WeaponChestVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/WeaponRollVerification.cs" -Destination "$stage/Assets/Editor/WeaponRollVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/WeaponSkillsVerification.cs" -Destination "$stage/Assets/Editor/WeaponSkillsVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/MeleeWeaponVerification.cs" -Destination "$stage/Assets/Editor/MeleeWeaponVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/GameOverVerification.cs" -Destination "$stage/Assets/Editor/GameOverVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/LevelFlowVerification.cs" -Destination "$stage/Assets/Editor/LevelFlowVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/BossFlowVerification.cs" -Destination "$stage/Assets/Editor/BossFlowVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/BossDamageAreaVerification.cs" -Destination "$stage/Assets/Editor/BossDamageAreaVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/BookPresentationVerification.cs" -Destination "$stage/Assets/Editor/BookPresentationVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/MenuSettingsVerification.cs" -Destination "$stage/Assets/Editor/MenuSettingsVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/PlayerAnimationVerification.cs" -Destination "$stage/Assets/Editor/PlayerAnimationVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/FantasyShieldVerification.cs" -Destination "$stage/Assets/Editor/FantasyShieldVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/CombatBalanceVerification.cs" -Destination "$stage/Assets/Editor/CombatBalanceVerification.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/CombatVerificationDriver.cs" -Destination "$stage/Assets/CombatVerificationDriver.cs" -Force
Copy-Item -LiteralPath "$repo/ProjectSettings/ProjectVersion.txt" -Destination "$stage/ProjectSettings" -Force
Copy-Item -LiteralPath "$repo/ProjectSettings/TagManager.asset" -Destination "$stage/ProjectSettings" -Force
Copy-Item -LiteralPath "$repo/ProjectSettings/Physics2DSettings.asset" -Destination "$stage/ProjectSettings" -Force
Copy-Item -LiteralPath "$repo/ProjectSettings/GraphicsSettings.asset", "$repo/ProjectSettings/QualitySettings.asset" -Destination "$stage/ProjectSettings" -Force
Copy-Item -LiteralPath "$repo/ProjectSettings/EditorBuildSettings.asset" -Destination "$stage/ProjectSettings" -Force
$ugui = (Get-ChildItem -LiteralPath "$repo/Library/PackageCache" -Directory | Where-Object Name -Like 'com.unity.ugui@*' | Select-Object -First 1).FullName.Replace('\', '/')
$dependencies = @{
    'com.unity.ugui'="file:$ugui"
    'com.unity.modules.physics2d'='1.0.0'; 'com.unity.modules.animation'='1.0.0'
    'com.unity.modules.imageconversion'='1.0.0'; 'com.unity.modules.ui'='1.0.0'
    'com.unity.modules.audio'='1.0.0'
    'com.unity.modules.uielements'='1.0.0'; 'com.unity.modules.imgui'='1.0.0'
    'com.unity.modules.tilemap'='1.0.0'
}
# Reuse cached rendering/camera/tile packages to validate the real scene without fetching the project's editor plugins.
function Add-CachedPackage([string]$PackageName) {
    if ($dependencies.ContainsKey($PackageName)) { return }
    if ($PackageName.StartsWith('com.unity.modules.')) { $dependencies[$PackageName] = '1.0.0'; return }
    $cached = Get-ChildItem -LiteralPath "$repo/Library/PackageCache" -Directory | Where-Object Name -Like "$PackageName@*" | Select-Object -First 1
    if (!$cached) { throw "Cached package missing: $PackageName. Open the main project in Unity to resolve packages first." }
    $dependencies[$PackageName] = 'file:' + $cached.FullName.Replace('\', '/')
    $package = Get-Content -LiteralPath (Join-Path $cached.FullName 'package.json') -Raw | ConvertFrom-Json
    if ($package.dependencies) {
        foreach ($dependency in $package.dependencies.PSObject.Properties.Name) { Add-CachedPackage $dependency }
    }
}
$inputPackage = Join-Path $repo 'Packages/com.unity.inputsystem'
if (Test-Path -LiteralPath "$inputPackage/package.json") {
    $dependencies['com.unity.inputsystem'] = 'file:' + $inputPackage.Replace('\', '/')
} else {
    Add-CachedPackage 'com.unity.inputsystem'
}
foreach ($packageName in @('com.unity.render-pipelines.universal', 'com.unity.cinemachine', 'com.unity.2d.tilemap.extras', 'com.unity.2d.aseprite')) { Add-CachedPackage $packageName }
@{ dependencies=$dependencies } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath "$stage/Packages/manifest.json"
$log = Join-Path $repo 'Temp/combat-unity-verification.log'
$result = Join-Path $stage 'combat-verification-results.txt'
$expected = 'PASS: all Unity combat integration checks.'
if ($VerificationMethod -eq 'BossDamageAreaVerification.Run') {
    $result = Join-Path $stage 'damage-area-results.txt'
    $expected = 'PASS: all damage-area editor checks.'
}
Set-Content -LiteralPath $result -Value ''
$args = @('-batchmode', '-nographics', '-projectPath', ('"' + $stage + '"'), '-executeMethod', $VerificationMethod, '-logFile', ('"' + $log + '"'))
$process = Start-Process -FilePath $UnityPath -ArgumentList $args -WindowStyle Hidden -PassThru
# A cold import of the full project can take more than five minutes.
if (!$process.WaitForExit(900000)) {
    $process.Kill()
    throw "Unity verification timed out. See $log"
}
if (Test-Path -LiteralPath $result) {
    $checks = @(Get-Content -LiteralPath $result)
    $checks | Select-Object -Last 14
    Write-Output ("Unity checks passed: " + @($checks | Where-Object { $_ -like 'PASS:*' -and $_ -ne $expected }).Count)
}
if ($process.ExitCode -ne 0) { throw "Unity verification failed ($($process.ExitCode)). See $log" }
if (!(Test-Path -LiteralPath $result)) { throw "Unity produced no verification result. See $log" }
if ((Get-Content -LiteralPath $result | Select-Object -Last 1) -ne $expected) { throw "Unity produced an incomplete verification result. See $log" }
