# Project Context: reEngine

- **Role:** Zero-daemon `.decomp` / `.recomp` suite router & SDL3 UI (`v0.7.0` built/verified, `Foundation v0.6.0`, next active target `v0.8.0`, Tier A, `MPL-2.0`).
- **Boundaries:** `Foundation\`, `_DevBible\` & `<WORKSPACE_ROOT>\Research\*` (no `Corpus\` copy) RO; `SharedLibs\reEngine\v<Ver>\`; isolated test runs via `APP_ISOLATED_TEST=1`; zero WinForms/`Foundation.UI` in Release.

## 1. Root Quartet & State
- [README.md](../README.md) | [FEATURES.md](docs/FEATURES.md) | [ROADMAP.md](docs/ROADMAP.md) | [CHANGELOG.md](../CHANGELOG.md) | [active.state](../active.state)

## 2. Manual Shelf (`Dev\docs\`)
- **Charter & Design:** [DESIGN.md](Dev/docs/DESIGN.md)
- [CHARTER.md](Dev/docs/CHARTER.md) | [ARCHITECTURE.md](Dev/docs/ARCHITECTURE.md) | [INTERFACES.md](Dev/docs/INTERFACES.md) | [USER_GUIDE.md](Dev/docs/USER_GUIDE.md) | [OPERATIONS.md](Dev/docs/OPERATIONS.md)

## 3. Governance & Notion
- **Assets & Docs:** `LICENSE` (`MPL-2.0`) | `Dev\assets\reEngine.{svg,png,ico}` | `Dev\docs\{plans,reports}\`
- **Rules & QA:** all active Dev Bible Standards | Dual-Gate review | Unit & Log QA | Docs
- **Public Repo & Discord `/post` Hook:** `isPublicRepo: true` (`StreamItAllGit/reEngine`), `requireHumanReviewBeforePush: false`; every human-approved build/release and `/hotfix` pushes `/post` via `active.state` -> `discordPost` (`DISCORD_WEBHOOK_FOUNDATION`), tagging `@StreamDoesDev`.
- **Notion:** Manual-only sync via "The Me Hub"
