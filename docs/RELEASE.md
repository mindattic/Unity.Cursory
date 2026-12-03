---
layer: release
status: living
---
# Unity.Cursory — Release charter

> The one finish line this repo is working toward. Every open ticket in this repo sits under one of the epics
> below, and every epic is part of the milestone. Work that does not fit is out of scope until this milestone is
> reached (owner, 2026-11-27, MAT-T319).

## 1. What this is
Cursory's wordless co-op physics puzzle rebuilt in Unity 6 on Unity.Multiplayer: every player is a cursor on a
rope, heavy blocks move only when several players pull together, and a game is hosted from a player's PC or a
headless Linux server. It is the maintained Cursory; the Blazor [Cursory](https://github.com/mindattic/Cursory)
repo is an archive candidate.

## 2. The milestone: Unity.Cursory 1.0 {#milestone}
- **Milestone:** MS-34, "Unity.Cursory 1.0: the faithful port, playable online with friends"
- **Published means:** an internal Windows Release player at `<Release folder>\Unity.Cursory\`, started
  from `run.bat`; the dedicated server through Unity.Multiplayer's `mp-host game`.
- **The natural stopping point:** the 14-level port plays end to end with two or more players, and a home host's
  friends can join by code from another network without port forwarding. The game is then complete as a port: the
  BIBLE promises "a port, not a redesign", so new mechanics would be a different game.

## 3. Done when (acceptance checks)
1. build — `run.ps1 -Redeploy` builds the Windows Release player.
2. exists — `<Release folder>\Unity.Cursory\Unity.Cursory.exe`.
3. signoff — the owner hosts at home, a friend joins by code from another network, and they finish a two-player
   level.

## 4. Epics, in priority order
| Priority | Epic (ticket) | What it delivers | Features |
|---|---|---|---|
| 900 | UC-T70 Playable online | Friends join from anywhere; players deployed on R: | UC-T72 Join by code over Relay (990): UC-T39 · UC-T73 Deploy on R: (980): UC-T68, then UC-T69 |
| 800 | UC-T71 Stable 1.0 | Bug-hunted and documented as the maintained Cursory | UC-T74 Bug hunt (890): UC-T64 · UC-T75 Successor docs (880): UC-T76 |

UC-T39 needs the owner first: a Unity Cloud project with Relay on, and its project and organization ids.
UC-T68 and UC-T69 also belong to MindAttic.Agency's R: deploy rollout (MAT-T291, MAT-T261).

## 5. Out of scope (not before this milestone)
MS-34 is the finished product: nothing is deferred to a later milestone. Everything this port will never do
(new mechanics, new puzzles, a level editor, the Unity.Rea rename, Cursory's dead types, clients other than Windows)
is listed once, with its reason, in [SPEC.md §2.2](SPEC.md#22-never-in-the-product).

## 6. Current verified state
See `docs/BIBLE.md` §6. In short: all 14 levels ported with their Masses, server physics on Physics2D, networked
cursors and body sync, goals, circuit and win detection, votes and whistles, the physical rope tether (UC-T33),
tether camera (UC-T34), menus, lobby, reconnect, headless bots that solve level 2, and the shared run menu
(f3b29b7, MAT-T315). The Release-folder deploy has not run yet (no `<Release folder>\Unity.Cursory` today; the old
`C:\Apps\Unity.Cursory` player is still there, to be removed by UC-T69).

## 7. Decision record
- 2026-11-27 — charter drafted from README/BIBLE/docs/tickets (CUR-T36). Legion vote: **Approve**, plurality
  quorum, 9 of 9; no dissent.
- Triage: 15 open → done 0, duplicate 0, wont-do 11 (UC-T37, UC-T38 + T57–T59, UC-T47 + T60–T62), kept 4
  (UC-T39, UC-T64, UC-T68, UC-T69); new tasks 1 (UC-T76).
- 2026-11-30 — MAT-T360 consolidation (MAT-T395): 5 open tasks → done 0, superseded 0, wont-do 0, kept 5 (UC-T76
  reworded: the README is a generated wiki pointer, so the successor note goes in `docs/overview.md` and the
  BIBLE); spec: built 18, active 5, next milestones 0 stories. MS-34 is the finished product; the 100 ideas in
  `docs/design/puzzles.md` are recorded as never in the product (a faithful port keeps Cursory's 14 levels).
