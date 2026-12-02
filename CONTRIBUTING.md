# Contributing to Wolfenstein 3D C# Migration

## Workflow Rules (Mandatory)

1. **Dedicated branch per task.** Every feature/migration task must be developed on its own branch named `feat/W3D-XXX-short-slug` (e.g. `feat/W3D-005-carmack-decompression`). Never commit directly to `main`.
2. **Pull Request required.** Open a PR against `main`. Direct pushes to `main` are blocked by branch protection.
3. **CI must pass.** The `build-and-test` status check (GitHub Actions) must be green before merge. Branches must be up to date with `main`.
4. **Update the tracker.** Each PR must update its corresponding row in [`MIGRATION_TRACKER.md`](MIGRATION_TRACKER.md) (status + PR number) and the Phase Progress Summary table.
5. **Link the issue.** Reference the corresponding GitHub issue in the PR body with `Closes #<issue_number>` so it closes automatically on merge.

## Branch Naming

| Type | Pattern | Example |
|---|---|---|
| Migration/feature task | `feat/W3D-XXX-slug` | `feat/W3D-008-map-parser` |
| Bug fix | `fix/W3D-XXX-slug` | `fix/W3D-025-wall-scaler-off-by-one` |
| Docs/tracker only | `docs/slug` | `docs/update-tracker` |

## Commit Style

- Imperative mood, concise subject: `W3D-005: implement Carmack decompression`
- Reference the task ID in every commit subject.

## Local Verification Before PR

```bash
dotnet build Wolf3D.sln --configuration Release
dotnet test Wolf3D.sln --configuration Release --no-build
```

Both must pass locally before pushing.

## Project Layout

See [`wolfenstein_3d_to_c_net_migration_plan.md`](wolfenstein_3d_to_c_net_migration_plan.md) §2 for the target solution layout (`src/Wolf3D.Core`, `src/Wolf3D.Assets`, `src/Wolf3D.Platform`, `src/Wolf3D.Renderer`, `src/Wolf3D.Simulation`, `src/Wolf3D.App`, `tests/`).

## Game Data

Never commit original `.WL6`/`.WL1` game files — they are copyrighted and gitignored under `assets/`. Asset parser tests that need real data should be skipped when the files are absent (CI has no game data).
