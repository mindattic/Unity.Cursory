# MindAttic project agent entrypoint

Read the shared protocol at ..\mindattic-agent-standard\AGENTS.md and this project's own
documentation. Common prompt commands are implemented by the shared runner; do not add a second
copy under a provider-specific command folder.

## Deploy

- The Windows client: the root `run.ps1` (the shared run menu; `/deploy` runs `run.ps1 -Redeploy`), deploying to
  `R:\MindAttic\Apps\Unity.Cursory\{Debug,Release}`.
- The dedicated server: `tools\host.ps1` (Unity.Multiplayer's `mp-host game`; see docs/hosting.md). When `/deploy` is
  asked for the server (`/deploy server`, or any `-Profile`/mp-host option), run
  `powershell -NoProfile -ExecutionPolicy Bypass -File tools\host.ps1` with those options instead of `run.ps1`.
