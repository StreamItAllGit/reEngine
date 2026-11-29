# Stage 2 E2E Coverage Ledger (`reEngine`)

- **App Version:** `0.7.0` (`dev-bin` Phase 1, `-SkipInstallerSandbox`)
- **Last Run (UTC):** `2026-11-29T17:45:00Z` (`seed = 20261129`)
- **Totals:** `9` Inventoried | `9` `VERIFIED` | `0` `UNTESTED` | `0` `STALE_DIFF` | `0` `FAILED` | `0` Overdue Perf Checks

## Surface Inventory

| Surface ID | Kind | Selector / Entrypoint | Status | Last Verified | Notes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `app.sdl3_manager.library_and_drawer` | `screen` | `Pill_Library`, `Btn_ToggleDrawer`, `Drawer_Panel`, `Btn_Close` | `VERIFIED` | `0.7.0` | `Audio Driver: auto`, drawer & `Btn_Close` clean exit `0` |
| `app.sdl3_manager.bringup_decomp` | `screen` | `decomp --module`, `Btn_VerifyDecomp`, `Btn_Close` | `VERIFIED` | `0.7.0` | Load + Verify + PNG + `Btn_Close` clean exit `0` |
| `app.sdl3_manager.v060_split_settings` | `mode` | `Chk_PreloadMediaToRam`, `Chk_AudioMuted` | `VERIFIED` | `0.7.0` | Split JSON (`settings*.json`) verified |
| `host.session.opengl_and_f3_hud` | `mode` | `--host-demo --backend opengl --preload-media` | `VERIFIED` | `0.7.0` | `19.5 FPS` (`51.28 ms`) w/ F1 Keybinds drawer |
| `host.v060_backends_audio_safemode` | `mode` | `Stage2V060Probes` B/C/D | `VERIFIED` | `0.7.0` | `51.0 FPS` (`19.61 ms`) Safe Mode; WAV PCM non-zero |
| `host.v061_r08_parity` | `mode` | `Stage2V061ParityProbes` | `VERIFIED` | `0.7.0` | `14.2 FPS` (`70.22 ms`) Vulkan HUD; `settings.controls.json` saved |
| `host.v070_10rail_overlay_and_prompts` | `screen` | `Stage2V070Probes` Probe 1 (`Tab_QuickActions`, `Tab_Accessibility`, `Drawer_QuitGame`) | `VERIFIED` | `0.7.0` | 10 rails + Xbox footer glyphs + `Drawer_QuitGame` + `settings*.json` persisted |
| `host.v070_colorblind_and_flash_reduction` | `mode` | `Stage2V070Probes` Probe 2 (`--colorblind-mode deuteranopia --flash-reduction`) | `VERIFIED` | `0.7.0` | Non-blank `parallelCpu` frame captured |
| `release.dual_binary_automation_gate` | `entrypoint` | `reEngine.exe` + `reEngine.Installer.exe` `--automation-port 5199` | `VERIFIED` | `0.7.0` | Both Release binaries fail closed with `ExitCode = 2` |

## Performance Comparison vs. Base (`0.7.0 -> 0.7.0`, `CLEAN` Host)

- **Full Dev-Bin Suite (`[2/7]`–`[8/8]`):** `37,987.9 ms` (`37.99s`), `CPU 16% -> 23%`, `RAM 32.6% -> 32.8%`, `GPU 12%`, `Free VRAM 6912 MB`.
- **OpenGL 2x F3 FPS w/ F1 Keybinds:** `16.2 -> 19.5 FPS` (`+20.4%`, `GAIN`); **Vulkan 2x F3 HUD FPS:** `13.5 -> 14.2 FPS` (`+5.2%`, `GAIN`); **Safe Mode FPS:** `49.2 -> 51.0 FPS` (`+3.7%`, `NEUTRAL`).
