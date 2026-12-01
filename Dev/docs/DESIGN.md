# Platform & SDK Design Document: reEngine

- **Design Profile:** `PLATFORM_SDK_ENGINE` (`ENGINE`)
- **Current Shipped Baseline:** `v0.7.0` (`Implemented`)
- **Active Target Horizon:** `v0.8.0` (`Locked for v0.8.0`)
- **Charter & Roadmap Anchors:** [CHARTER.md](CHARTER.md) · [ROADMAP.md](../../ROADMAP.md) · [ARCHITECTURE.md](ARCHITECTURE.md)

---

## 1. Product Vision & Core Capabilities

[![CI](https://github.com/StreamItAllGit/reEngine/actions/workflows/ci.yml/badge.svg)](https://github.com/StreamItAllGit/reEngine/actions/workflows/ci.yml)

### Shipped & Scoped Capability Pillars
- **Windows 10 / 11 (`win-x64`)**
- **.NET 8.0 SDK / Desktop Runtime** *(the single-file Setup EXE bundles runtime dependencies; portable ZIP and source builds require the .NET 8.0 Desktop Runtime or SDK)*
- **`reEngine-Setup-v0.7.0-win-x64.exe`** — Signed Win32 Setup Wizard & silent CLI installer (detects existing installs and preserves split domain settings automatically on upgrade).
- **`reEngine-v0.7.0-win-x64-Portable.zip`** — Standalone portable bundle containing `reEngine.exe`, `app\`, scripts, and sanitized release documentation.
- `Dev/` — C# source code (`reEngine.Core`, `reEngine.Host`, `reEngine.App`, `reEngine.Launcher`, `reEngine.Installer`), `32` xUnit test suites (`163` tests), build/E2E scripts, and technical manuals
- `Builds/` — Local compiled portable staging builds

---

## 2. Consumer Mental Model, Public Seams & Compatibility

- **Thin Host + Composable Contracts:** Exposes cohesive, strongly typed interfaces and shared runtime primitives so downstream applications avoid duplicating logging, persistence, UI shell, or installer plumbing.
- **Backward-Compatible Evolution:** Additive non-breaking minor/patch releases publish immutable versioned drops under `_SharedLibs/` while keeping consumer tests deterministic.
- **Containment by Construction:** Enforces explicit `--data-dir`, `--config`, `--log-dir`, and sandbox environment overrides across every consumer boundary.

---

## 3. Data, Configuration & Failure-Mode Contracts

- **Configuration Precedence:** Explicit CLI flags (`--data-dir`, `--config`, `--log-dir`, `--port`) override environment variables, which override local workspace defaults—ensuring automated tests never touch live production state.
- **Graceful Degradation:** Missing optional inputs, offline endpoints, or corrupted local cache files surface clear recovery guidance rather than silent data loss or unhandled crashes.

---

## 4. Design Change Log

- **`2026-11-30` (`v0.7.0` -> `v0.8.0`):** Synthesized baseline living design specification from shipped architecture, feature registry, and roadmap horizons.
