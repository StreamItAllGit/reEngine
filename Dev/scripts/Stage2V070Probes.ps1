#Requires -Version 5.1
Set-StrictMode -Version Latest

function Invoke-Stage2V070Probes {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$DebugExe,
        [Parameter(Mandatory)][string]$SandboxRoot,
        [Parameter(Mandatory)][string]$EnginesDir,
        [string]$ArtifactDir = ""
    )

    Write-Host "[7.7/8] Executing v0.7.0 E2E Probes (10-Rail Two-Column Overlay, Dynamic Xbox Prompts, Accessibility Tab, Colorblind + Flash Reduction)..."
    $pRoot = Join-Path $SandboxRoot "probe-v070"
    $pData = Join-Path $pRoot "data"
    $pLogs = Join-Path $pRoot "logs"
    $pEngines = Join-Path $pRoot "engines"
    $pCfg = Join-Path $pData "config\settings.json"
    New-Item -ItemType Directory -Path (Join-Path $pData "config"), $pLogs, $pEngines -Force | Out-Null

    # Probe 1: v0.7.0 10-Rail Two-Column Overlay Menu + Dynamic Prompts + Accessibility Tab
    $p1 = Get-FreeLoopbackPort; $t1 = [Guid]::NewGuid().ToString("N"); $s1 = $null
    $proc = Start-Process -FilePath $DebugExe -WindowStyle Normal -PassThru -ArgumentList @(
        "--host-demo", "--backend", "opengl", "--require-backend", "--window",
        "--prompt-glyphs", "xbox", "--pause-on-focus-loss", "--bg-controller-input",
        "--data-dir", $pData, "--config", $pCfg, "--log-dir", $pLogs, "--engines-dir", $pEngines,
        "--automation-port", "$p1", "--automation-token", $t1
    )
    try {
        $null = Wait-AutomationHealth -Port $p1 -Token $t1
        Show-WindowOnTop -Proc $proc
        $s1 = Start-ExeboxStreamForPort -Port $p1 -Token $t1 -SandboxDir $SandboxRoot -TargetPid $proc.Id
        $null = Wait-TreeControl -Port $p1 -Token $t1 -ControlId "HostViewport"

        # Capture pre-overlay frame for anti-stale delta verification
        $shotPre = Join-Path $pLogs "sdl_v070_pre_overlay.png"
        $null = Invoke-LoopbackJson -Port $p1 -Token $t1 -Method "POST" -Route "/v1/snapshot" -Body @{ filePath = $shotPre }
        Assert-NonBlankPng -Path $shotPre
        $preHash = (Get-FileHash -LiteralPath $shotPre -Algorithm SHA256).Hash

        # Open F1 overlay and verify all 10 Tab_* rails + Drawer_QuitGame appear in /v1/tree
        $null = Invoke-LoopbackJson -Port $p1 -Token $t1 -Method "POST" -Route "/v1/keyboard" -Body @{ action = "press"; key = "F1" }
        $tree1 = Wait-TreeControl -Port $p1 -Token $t1 -ControlId "Tab_QuickActions"
        $expectedRails = @(
            "Tab_QuickActions", "Tab_Video", "Tab_Audio", "Tab_Controls", "Tab_Keybinds",
            "Tab_Accessibility", "Tab_PacksMods", "Tab_ManualNotebook", "Tab_System", "Tab_DiscMedia",
            "Drawer_QuitGame"
        )
        foreach ($cid in $expectedRails) {
            $node = Find-TreeNode -Node $tree1.data -ControlId $cid
            if ($null -eq $node -or -not $node.isVisible) {
                throw "v0.7.0 10-rail overlay missing or invisible control '$cid'"
            }
        }

        # Click Tab_QuickActions and verify its controls
        $null = Invoke-LoopbackJson -Port $p1 -Token $t1 -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = "Tab_QuickActions" }
        $treeQa = Wait-TreeControl -Port $p1 -Token $t1 -ControlId "QuickActions_Resume"
        foreach ($qaId in @("QuickActions_QuickSave", "QuickActions_QuickLoad", "QuickActions_Screenshot", "QuickActions_ToggleFastForward", "QuickActions_SkipCutscene", "QuickActions_QuitGame")) {
            $qaNode = Find-TreeNode -Node $treeQa.data -ControlId $qaId
            if ($null -eq $qaNode -or -not $qaNode.isVisible) {
                throw "Quick Actions rail missing control '$qaId'"
            }
        }

        # Click Tab_Accessibility, toggle Access_FastText and cycle Access_ColorblindMode, wait 300ms, capture screenshot
        $null = Invoke-LoopbackJson -Port $p1 -Token $t1 -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = "Tab_Accessibility" }
        $null = Wait-TreeControl -Port $p1 -Token $t1 -ControlId "Access_FastText"
        $null = Invoke-LoopbackJson -Port $p1 -Token $t1 -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = "Access_FastText" }
        Start-Sleep -Milliseconds 120
        $null = Invoke-LoopbackJson -Port $p1 -Token $t1 -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = "Access_ColorblindMode" }
        Start-Sleep -Milliseconds 300

        $shotOverlay = Join-Path $pLogs "sdl_v070_overlay_10rail.png"
        $null = Invoke-LoopbackJson -Port $p1 -Token $t1 -Method "POST" -Route "/v1/snapshot" -Body @{ filePath = $shotOverlay }
        Assert-NonBlankPng -Path $shotOverlay -ArtifactDir $ArtifactDir
        $postHash = (Get-FileHash -LiteralPath $shotOverlay -Algorithm SHA256).Hash
        if ($postHash -eq $preHash) { throw "Anti-stale delta failed: overlay screenshot hash identical to pre-overlay frame!" }

        # Click Drawer_QuitGame and verify exit code 0
        $null = Invoke-LoopbackJson -Port $p1 -Token $t1 -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = "Drawer_QuitGame" }
        if (-not $proc.WaitForExit(10000) -or $proc.ExitCode -ne 0) {
            throw "v0.7.0 Probe 1 Drawer_QuitGame exited abnormally ($($proc.ExitCode))"
        }
    } finally { Stop-ExeboxStream $s1; if (-not $proc.HasExited) { $proc.Kill() } }

    $coreJson = Get-Content -LiteralPath $pCfg -Raw | ConvertFrom-Json
    $videoJson = Get-Content -LiteralPath (Join-Path $pData "config\settings.video.json") -Raw | ConvertFrom-Json
    if (-not $coreJson.isFastTextEnabled) { throw "Probe 1 expected isFastTextEnabled=true persisted in settings.json" }
    if ($videoJson.colorblindMode -eq "none") { throw "Probe 1 expected non-none colorblindMode persisted in settings.video.json" }

    # Probe 2: v0.7.0 Colorblind + Flash Reduction + Clean-Capture
    $cbPng = Join-Path $pLogs "sdl_v070_colorblind.png"
    $cbRes = Invoke-CliBounded -ExePath $DebugExe -WorkDir $pRoot -CliArgs @(
        "--host-demo", "--backend", "parallelCpu", "--require-backend", "--frames", "3",
        "--colorblind-mode", "deuteranopia", "--flash-reduction",
        "--dump-screenshot", $cbPng,
        "--data-dir", $pData, "--config", $pCfg, "--log-dir", $pLogs, "--engines-dir", $pEngines
    )
    if ($cbRes.ExitCode -ne 0) { throw "v0.7.0 Probe 2 failed ($($cbRes.ExitCode)): $($cbRes.StdErr) $($cbRes.StdOut)" }
    Assert-NonBlankPng -Path $cbPng -ArtifactDir $ArtifactDir

    Write-Host "PASS: v0.7.0 Probes (10-Rail Two-Column Overlay + QuickActions + Accessibility + Drawer_QuitGame + Deuteranopia/FlashReduction) passed."
}
