# Bundled installer source

Upstream: https://github.com/CmlLib/CmlLib.Core.Installer.Forge
Commit: 1a3954a11c2215ba0d08c96d3f7aa43d13835f06 (NuGet 2.0.0 repository commit).
License: MIT; original notice in LICENSE.

DM changes: target .NET 9 and reference CmlLib.Core 4.1.0; disable automatic advertisement navigation; run installation processors without console windows, preserve redirected output and terminate the processor tree on cancellation. Use this same installer engine for Forge and NeoForge.

The VanillaClientPrepared option allows the caller to defer assets/runtime installation until the final stage after verifying the vanilla client and supplying a Java path. Default callers retain upstream behavior.
