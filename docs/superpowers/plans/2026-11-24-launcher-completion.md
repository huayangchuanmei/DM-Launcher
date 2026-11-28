# Launcher completion implementation plan

Goal: Finish the locally deliverable launcher workflows, verify them, publish one consolidated Windows build and shut down after saving the handoff.
Architecture: Reuse the current WPF application, verified content caches, CmlLib engine and Modrinth API. Keep games, resource installation, world backups and settings in focused services. Preserve existing user files; never report external services as available without configuration.
Tech stack: C# / .NET 9 / WPF / Modrinth / existing CmlLib fork.

User direction: Work autonomously without repeated clarification; save delivery notes and shut down when finished. Existing requests define the scope of resource categories and installation flows. Routine design decisions are delegated to the implementer.

- [x] Community downloads: Modrinth browse/search, target defaults, one-click download/install, recursive required dependencies, conflict validation, shader ZIPs, per-world datapacks.
- [x] Modpacks: validate MRPACK manifest, hashed parallel downloads, safe overrides, install game/loader in a new independent instance; enable downloaded and local pack entry points.
- [x] Local resource management: resolved per-version game directory, import and enable/disable mods, import resources/shaders/datapacks; backup world before changes; support world archive import/backup/restore with original retained.
- [x] Main flows audit: real launch buttons, installed instance recognition, persistent launch preferences, task progress and failures, graceful cancellation. Remove misleading preview-only wording from functional flows.
- [x] External prerequisites: verify that CurseForge, Microsoft authentication, relay hosting and update service clearly indicate missing configuration; do not fabricate credentials or claim public deployment.
- [x] Verification: meaningful filesystem fixtures, path/ZIP traversal rejection, dependency graph and rollback cases, live Modrinth search/download, existing game preparation/launch regression and WPF layout checks.
- [x] Delivery: publish consolidated self-contained executable folder, save report with exact paths, test evidence and limitations, then issue Windows shutdown.

Validation ledger will be updated as each deliverable passes. No deployment to third-party services is assumed by this local completion task.


Validation ledger: ResourceChecks, live Modrinth five categories and Iris dependency install, live OptiFine game window and minimal MRPACK reuse, LanChecks, nine directory/catalog suites, CompletionUiChecks 68 real-page layouts and final published EXE smoke passed. External capabilities remain explicitly incomplete as documented in artifacts/交付说明-2026-11-24.md; this is a local integration build, not final public multiplayer acceptance. Delivery files saved; shutdown is the final handoff action.
