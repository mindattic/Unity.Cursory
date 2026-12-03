# MindAttic project agent entrypoint

Read the shared protocol at ..\mindattic-agent-standard\AGENTS.md and this project's own
documentation. Common prompt commands are implemented by the shared runner; do not add a second
copy under a provider-specific command folder.

## Deploy

- The Windows client: the root `run.ps1` (the shared run menu; `/release` runs `run.ps1 -Redeploy`), deploying one
  flat Release player to `<Release folder>\Unity.Cursory\`. Run Debug opens the project in the Unity Editor.
- The dedicated server: `tools\host.ps1` (Unity.Multiplayer's `mp-host game`; see docs/hosting.md). When the server
  deploy is asked for ("deploy the server", or any `-Profile`/mp-host option), run
  `powershell -NoProfile -ExecutionPolicy Bypass -File tools\host.ps1` with those options instead of `run.ps1`.
