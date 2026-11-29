# reEngine — Project Charter

- **Project Code Name:** `reEngine` (`reengine`)
- **Project Lead:** `Stream`
- **Archetype:** `ENGINE` (`Tier1_Infrastructure`, Tier A 4-Folder)
- **License:** Mozilla Public License Version 2.0 (` MPL-2.0`, root `LICENSE`)
- **Last Reviewed:** `2026-11-29`

---

## 1. Identity & Mission
`reEngine` is a zero-daemon static recompilation package router, shared host runtime (`reEngine.Host`), and side-by-side platform engine suite manager. It lets players launch cleanly lifted `.recomp` game packages and manage `.decomp` bring-up recipes across console engines (`reSlate`, `reCart`, `reCart64`, `reBlast16`, `reCube`, and siblings) with consistent controls, device-matching prompts, accessibility scaling, split configuration storage, and zero background daemons.

---

## 2. Explicit Non-Goals & Clean-Room Boundaries
1. **Static Recompilation First:** `reEngine` orchestrates ahead-of-time static recompilation (`AOT-Primary` in local `<dataDir>\cache\`) plus opt-in native JIT bring-up (`--jit-bringup`). Cycle-accurate interpreters remain isolated offline verification/oracle harnesses rather than shipping as silent runtime fallback emulators.
2. **Strict Clean-Room Distribution:** Never bundle or redistribute retail ROMs, disc ISOs, console BIOS/firmware images, pre-lifted retail executables, copyrighted scripts/dialogue transcripts, or proprietary SDK assets. Players always supply their own legally obtained media under `data\rom\` or contained suite directories.
3. **Zero Background Daemons:** Exiting the launcher, manager, or engine session leaves zero resident services, scheduled tasks, or OS auto-start entries (`AllowAutoStart = false`).
4. **No Third-Party Achievement Networks:** Never integrate RetroAchievements (`rcheevos`) or external achievement telemetry; future achievement packs use first-party local `.recomp` achievement manifests (`v2.0.0`).
5. **No Frame-Rollback "Run-Ahead" Loops:** Input responsiveness relies on native static execution and late-latch frame pacing rather than multi-frame speculative save/load rollback.

---

## 3. Architectural Invariants & Heuristics
- **Single-Host Runtime UI:** All player overlay menus (`10-Rail Two-Column Deep Slate Menu`), `F3` HUD telemetry, first-run Glass Media Gate, native file dialogs, audio DSP pipeline, video filters, and controller/keybind layers live once in `reEngine.Host` so child engines look and behave identically.
- **Non-Destructive UX:** Pressing `Esc` never unexpectedly quits an active session; exiting uses explicit `Quit Game`, window close, or `Alt+F4` with bounded `WM_CLOSE` save flushing.
- **Deterministic & Self-Contained Paths:** Root installs anchor `--data-dir`, `--config`, and `--log-dir` cleanly relative to the install root, split settings into atomic `.tmp -> .bak` domain files (`settings.json`, `settings.video.json`, `settings.audio.json`, `settings.controls.json`), and validate archive/path boundaries against traversal or SSRF.
- **Zero-Warning & Test-Isolated Builds:** Every shipped binary compiles cleanly with `/warnaserror` (`0` warnings), strips Release-only test automation hooks (`ExitCode = 2`), and runs isolated unit tests strictly inside `APP_ISOLATED_TEST=1` containment.
