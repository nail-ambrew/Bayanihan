# Rules audit, 23 December 2026

Every rule that existed before today, all written before Claude Opus 5.6, and what happened to it. Checked against Anthropic's
pages *Prompting Claude Opus 5.6* (platform.claude.com) and *Memory*, *Best practices* and *Subagents* (code.claude.com).

**What those pages changed here.** Keep each CLAUDE.md under 200 lines and only what the code can't tell you. Write rules that
can be checked. Agents load CLAUDE.md on their own, and use the session's model when they name none. Contradictions make the model
pick one at random. Claude Code already sets effort, progress updates and similar, so nothing was copied from the API advice.

**Old model names:** none were found, in rules, code or configuration. The model is now named once, in `CLAUDE.md`.

## `Game/CLAUDE.md`

| Rule | Mark | Why |
|---|---|---|
| Aims: real place, bayanihan, phone first, accessible, ISO 25010 | MERGE | Kept, shorter, in *The game* |
| "24 s flood intro" | REWRITE | It is a 55 s story film; `Cinematics.md` already said so |
| Scene flow, maps, code folders | MERGE | One flow line and one folder table |
| Two version controls, never check in | KEEP | |
| Work on `account-login-and-figma-ui` | REWRITE | The branch belongs in the Git note; it changes |
| Commit only when asked | REWRITE | Adds "or when the task says to commit as it goes" |
| Teammates' uncommitted work (UI, audio, TMP) | REWRITE | Those files are now committed; the general rule stays |
| Scenes are built, not edited | KEEP | |
| Add, don't break | MERGE | Now in *Done means checked* |
| List every placeholder; docs follow code; comment style; no sign-in | KEEP | |
| Flood and ground levels, scale, layers, mission streets, colliders, cameras, `CutsceneHold`, menu scene | KEEP | Still true, checked against the code |
| "About 6,600 houses, they share one material" | DELETE | 5,984 now, and the street models have their own. Numbers moved to the art bible |
| How to drive the Editor (8 bullets) | MERGE | Already in `Running Tests.md` |
| (none) Which agent owns what, protected areas, licences, what needs the owner | NEW | Were only in agent files, or nowhere |

## `Bayanihan/CLAUDE.md` and `README.md` (outside git)

| Rule | Mark | Why |
|---|---|---|
| Folder description and import | REWRITE | Points to the one ruling and no longer repeats it |
| README folder table | REWRITE | Adds the agents, the asset output and the reference folders |

## `.claude/agents` (outside git)

| Rule | Mark | Why |
|---|---|---|
| "Shared team rules", in all 9 | DELETE | Nine drifting copies of `CLAUDE.md`, which agents read anyway |
| Each agent's area and facts | KEEP | |
| `ui-frontend`, `audio`, `backend-data`, `vfx-environment`: "holds a teammate's uncommitted edits" | DELETE | Committed now |
| `vfx-environment`: render settings only when asked | REWRITE | Contradicted its own job; now "only the fields your task needs" |
| `map-level-builder`: houses share one material; line numbers in `InfillBuilder.cs` | REWRITE | Out of date |
| `audio`: credit sounds in the README | REWRITE | Credits have one log now |
| `qa-tester`: test counts | REWRITE | 336 EditMode and 246 PlayMode tests |
| WalterMart, Macaria, mission streets | KEEP | Also raised to `CLAUDE.md` |
| (none) `art-reviewer` | NEW | Read-only; judges work it did not make |

`.claude/settings.json` (Bayanihan HQ's hooks) and its permissions were not changed.

## `Docs/`

| Document | Mark | Why |
|---|---|---|
| `Overview.md` | REWRITE | Intro length; "Android support is not installed" was false (an APK exists); old sizes removed |
| `Git and Version Control.md`, `Running Tests.md`, `Home.md`, `Game/README.md` | REWRITE | Branch, counts, new notes, intro length |
| `Map and Props.md`, `Rebuilding Mabuhay.md`, `Cinematics.md`, `UI and Settings.md`, `Audio.md`, `Flood Debris.md`, `Swim and Boat Cameras.md`, `Maps/README.md`, cutscene and Figma READMEs | KEEP | Match the code; updated again only where the overhaul changes something |
| `Plans/improvement-plan.md`, `Assets/Cutscenes/REPORT.md`, `Evaluation/`, `Capstone/` | KEEP | Dated records and manuscripts |
| `HQ/` | KEEP | A separate tool |
