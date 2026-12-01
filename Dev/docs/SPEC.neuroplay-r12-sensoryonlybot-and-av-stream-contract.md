# Integration Specification Report: `reEngine` `v0.11.0` `HostRuntimeApiServer` (`sensoryOnlyBot` Scope & `NPSB v1` A/V Stream)

- **Report ID / Filename:** `0.6.1.2026-11-21_0518.-.neuroplay-r12-sensoryonlybot-and-av-stream-contract.md`
- **Target Project:** `reEngine` (`D:\Projects\Personal\reEngine\`)
- **Detected in Build Version:** `v0.6.1` (`active.state` `version: "0.6.1"`, `activeMilestone: "0.7.0"`)
- **Created / Detected At (`createdAtUtc`):** `2026-11-21T10:18:00.000Z`
- **Locked / Planned At (`lockedAtUtc`):** `Pending — Unplanned`
- **Implemented / Verified At (`implementedAtUtc`):** `Pending`
- **Author:** `@tessa` (synthesizing `@dean`, `@pland`, & `@inspecter` cross-project audit)
- **Severity:** `P2 Moderate` *(Upstream Feature & Interface Contract for `reEngine v0.11.0`)*
- **Status:** `Open — Handed to @pland`
- **Linked Implementation Plan:** `Pending` *(Feeds `reEngine v0.11.0` `HostRuntimeApiServer`)*

---

## 1. Executive Summary

`reEngine`'s roadmap plans `HostRuntimeApiServer` (`RecompBible R12` / `REC-34`) and `isCleanCaptureModeEnabled` in **`v0.11.0`**, explicitly targeting external AI bots alongside TAS and StreamEngine overlays. Meanwhile, **NeuroPlay (`v0.5.0`)** needs a strictly zero-RAM-read, high-FPS screen+audio attachment to `reEngine`, `reCart`, `reSlate`, and `<Game>Recomp` titles.

Inspecting `reEngine v0.6.1` source code uncovered four critical design gaps in the current `R12` blueprint that should be designed into `reEngine v0.11.0` from day one (while NeuroPlay keeps a Track A OS-window fallback for `reEngine <= v0.10.x`).

---

## 2. Codebase Findings & Required `v0.11.0` Design Guardrails

1. **Strict `sensoryOnlyBot` Scope Isolation (`403` on All Memory Endpoints):**
   - `R12` currently only splits `runtimeApiScope` into `readOnlyTelemetry` (exposes RAM watches/hex) and `fullControl` (allows memory writes).
   - **Requirement:** Register and enforce a 3rd scope **`"sensoryOnlyBot"`** (`runtimeApiScope` in Standard 18 `/define` before coding). Tokens issued under `sensoryOnlyBot` MUST return `403 Forbidden` on every `/memory*`, `/ram*`, `/vram*`, `/watches*`, and profiler endpoint, permitting ONLY sensory A/V streaming (`NPSB v1`), clean-capture flag, input injection, pacing/step, and savestate slot control.
2. **Avoid Synchronous GPU `TryReadSurfaceRect` Stalls (`Gl33Presenter` / `D3d12ReadbackHelper` / `VulkanReadbackHelper`):**
   - Verified in `reEngine.Host`: `D3d12ReadbackHelper.TryReadBackBufferRect` triggers double `WaitForGpuIdle()`, `VulkanReadbackHelper.TryReadSwapchainImageRect` triggers `vk.DeviceWaitIdle` + `vk.WaitForFences`, and `Gl33Presenter.TryReadSurfaceRect` triggers `_gl.Finish()` + `glReadPixels` on the owner thread (plus `Gl33Presenter.cs` Y-flips during swapchain blit).
   - **Requirement:** On software/CPU presenter paths, tap `contentRgba` directly right after `callbacks.OnFrameTickAsync(...)` (automatically clean-capture, pre-`F1`/`F3` overlay, zero GPU stall). On native 3D GPU paths (`OpenGL`/`Vulkan`/`DX12`), gate readback strictly on active `sensoryOnlyBot` subscribers using an async 1-frame double-buffered PBO/staging ring on the owner thread with canonical top-to-bottom RGBA orientation.
3. **Tap PCM Audio Upstream of `Sdl3AudioPump` Focus/Mute/FF Clamp:**
   - Verified in `HostAudioDspPipeline.cs` (`L119-125,244`) and `Sdl3AudioPump.cs` (`L123,212-224`): audio buffers are zeroed when `IsAudioMuted`, `ShouldMuteOnFocusLoss && !IsWindowFocused`, or `FastForwardAudioMode == Muted`, and dropped when the SDL audio queue fills during fast-forward.
   - **Requirement:** Tap raw un-muted, pre-decimation PCM immediately after `callbacks.ReadAudioSamples(...)` into a dedicated `NPSB v1` SPSC telemetry buffer so NeuroPlay's audio detectors never go deaf when backgrounded or fast-forwarding.
4. **Bot Relative Mouse & Unfocused Input Injection (`HostInputMapper` / `HostRelativeMouseController`):**
   - Verified in `HostInputMapper.cs`: `BuildFrame()` accepts `externalButtons` and sticks/triggers but lacks direct `mouseDeltaX` / `mouseDeltaY` + `mouseButtons` injection, and `HostRelativeMouseController.ReleaseOnFocusLoss()` clears capture when unfocused.
   - **Requirement:** Add an `InjectBotFrame(HostInputFrame)` seam inside `PrepareLateLatchInput()` honoring `HostInputFrame` (`leftStickX`, `leftStickY`, `rightStickX`, `rightStickY`, `triggerLeft`, `triggerRight`, `mouseDeltaX`, `mouseDeltaY`, `mouseButtons`, `gamepadButtonsMask`) without requiring host cursor grab.
5. **Security & `BootCrashSentinel` Hygiene:**
   - Bind `127.0.0.1` only, require Bearer token + `Host` (`127.0.0.1`/`localhost`) & `Origin` `403` checks on both HTTP and WebSocket upgrades, keep `--automation-port` strictly Release fail-closed (`ExitCode = 2`), and expose `--strict-sentinel` / non-silent Safe Mode reporting so automated bot loops never silently observe Safe Mode renders.

---

## 3. Shared Wire Reference
Full binary `NPSB v1` WebSocket + HTTP control schemas are documented in `D:\Projects\Personal\R&D\Dev\docs\reports\1.1.0-hf.1.2026-11-21_0519.-.cross-ecosystem-sensory-bridge-v1-wire-contract.md`.
