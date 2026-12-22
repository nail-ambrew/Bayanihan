# Git and Version Control

- **Git**: `origin` = github.com/nail-ambrew/Bayanihan. Work happens on a feature branch; finished work goes to
  `main` by pull request (merge commit). `visual-overhaul` (December 2026) grew from `account-login-and-figma-ui`.
  Push only when the owner asks.
- **Unity Version Control** (`Capstone/Bayanihan`, workspace in this folder's `.plastic`): **never check in** from here;
  teammates do. `cm status --short` is safe. If the project folder moves, run `cm wk move` to point the workspace at it.
- **Uncommitted work you did not make:** leave it out unless the owner says to include it, and say so. For a shared file, stage only
  your hunks. Everything uncommitted on 23 December 2026 is in the commit *Pre-overhaul snapshot*.
- Large binaries (audio, GLB, textures) go through Git LFS automatically on push.
- Ignored: `Library/`, `Temp/`, `Logs/`, `UserSettings/`, builds (`*.app`), the `…DontShip…` folders, `.plastic/`. Builds go to `../Builds`.
