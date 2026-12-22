# Decisions

Choices made without stopping to ask, newest last. Each says what, why, and how to undo it.

## 23 December 2026: visual overhaul

| # | Decision | Why |
|---|---|---|
| 1 | The rules live in `Game/CLAUDE.md`; the outer `Bayanihan/CLAUDE.md` only imports it. | Only `Game/` is in git, so this is the copy teammates get and the only one that can be committed and reverted. |
| 2 | New documents are in the existing `Docs/`, not a second `docs/`. | macOS treats them as the same folder; Git and Linux do not. |
| 3 | The snapshot commit leaves out the two `…DontShip…` folders, `.plastic/` and `.DS_Store`; they are ignored, still on disk. | 900 MB of generated build output and per-machine data. |
| 4 | The snapshot commit includes teammates' uncommitted work (voices, fonts, TextMesh Pro, settings). | The brief said to commit all uncommitted work first. The staged part is also kept as a patch in the 3D Asset Creator's `backups/Before visual overhaul 2026-12-23`. |
| 5 | The 155 street models stay in the game although they were modelled from Google Street View screenshots. | The owner had them made and imported before the rule against it. Taking them out would undo approved work and empty the streets. No new work uses those screenshots. **The owner should decide:** see the final report. |
| 6 | `HQ/` documents were not touched. | It is a separate tool with its own repo. |
| 7 | The nine agents' copies of the team rules were removed; they read this repo's `CLAUDE.md` instead. | Agents load it by default (Claude Code docs, *Subagents*), and nine copies had drifted. |
