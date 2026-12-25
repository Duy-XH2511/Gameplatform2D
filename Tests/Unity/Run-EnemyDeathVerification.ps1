param([string]$UnityPath = 'D:\Design_game\6000.3.24f1\Editor\Unity.exe')
$ErrorActionPreference = 'Stop'
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$stage = Join-Path $repo 'Temp/EnemyDeathVerification'
New-Item -ItemType Directory -Force "$stage/Assets/Editor", "$stage/Assets/Enemy", "$stage/Packages", "$stage/ProjectSettings" | Out-Null
Copy-Item -LiteralPath "$repo/Assets/Enemy/Scripts" -Destination "$stage/Assets/Enemy" -Recurse -Force
Copy-Item -LiteralPath "$repo/Assets/Combat/Health.cs", "$repo/Assets/Combat/HealthPool.cs", "$repo/Assets/Combat/ProjectileTravel.cs", "$PSScriptRoot/CombatVerificationDriver.cs" -Destination "$stage/Assets" -Force
Copy-Item -LiteralPath "$PSScriptRoot/EnemyDeathVerification.cs" -Destination "$stage/Assets/Editor" -Force
Copy-Item -LiteralPath "$repo/ProjectSettings/ProjectVersion.txt" -Destination "$stage/ProjectSettings" -Force
@{ dependencies = @{ 'com.unity.modules.physics2d' = '1.0.0'; 'com.unity.modules.animation' = '1.0.0' } } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath "$stage/Packages/manifest.json"
$log = Join-Path $repo 'Temp/enemy-death-verification.log'
$result = Join-Path $stage 'enemy-death-results.txt'
Set-Content -LiteralPath $result -Value ''
$unityArgs = @('-batchmode', '-nographics', '-projectPath', ('"' + $stage + '"'), '-executeMethod', 'EnemyDeathVerification.Run', '-logFile', ('"' + $log + '"'))
$process = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -WindowStyle Hidden -PassThru
if (!$process.WaitForExit(180000)) { $process.Kill(); throw "Enemy death verification timed out. See $log" }
Get-Content -LiteralPath $result
if ($process.ExitCode -ne 0) { throw "Enemy death verification failed. See $log" }
if ((Get-Content -LiteralPath $result | Select-Object -Last 1) -ne 'PASS: all Unity combat integration checks.') { throw "Incomplete verification. See $log" }
