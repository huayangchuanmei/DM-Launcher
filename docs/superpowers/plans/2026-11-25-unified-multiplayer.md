# Unified multiplayer implementation plan

Goal is one creation entry and one numeric joining entry.
Architecture reuses existing launch, LAN publication, peer networking and automatic environment preparation.
Stack is WPF and .NET 9.

- [ ] Replace split creation entry with a single host workflow.
- [ ] Launch selected instance, wait for local world announcement and publish once.
- [ ] Preserve cancellation, repeated clicks, multiple world selection and game exit handling.
- [ ] Keep automatic guest preparation and launch.
- [ ] Verify directory deployment and effective password enforcement before claiming cross-network completion.
- [ ] Build, run LAN and peer checks, package the result.

The user confirmed the interaction in the chat on 2026-11-25.
Public directory deployment has no supplied server credentials or domain.
Ordinary integrated servers expose wildcard listening ports, so protected publication currently requires loopback binding.
