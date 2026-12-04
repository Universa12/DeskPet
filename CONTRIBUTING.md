# Contributing to DeskPet

DeskPet is a small project for fun and practice. First pull requests, pixel art, bug fixes, and experiments with AI-assisted development are welcome. You don't need write access to get started.

## Make a small change

1. Fork the repository and create a branch in your fork, for example `feat/sleepy-tail`.
2. Make one change you can explain. A typo, clearer instructions, a test, or a new animation is enough. For a larger idea, open an issue or a draft pull request first.
3. Open a pull request into `main`. Tell us what changed, why, and how you checked it. For an animation or UI change, a screenshot or short GIF helps; avoid showing anything private on your desktop.

Using AI is welcome, but you're responsible for what you submit. Review the diff, be ready to explain it, and verify claims locally. If AI materially shaped the change, a short note about what you used it for is enough. Don't paste private logs, credentials, or someone else's code or art without permission. Cite sources and include the license or attribution for any third-party material.

## What gets checked before merging

- **Code:** the Windows build and tests must pass. Add a test if you're fixing a behavior that could break again.
- **Art or UI:** check what it looks like in the app. For an animation, show that it starts, finishes, and returns to a normal pose.
- **Changes to input hooks, saves, startup, dependencies, or CI:** a maintainer checks these more closely. Green tests alone aren't enough.
- **Docs:** check links and commands. No new test is expected for a wording change.

Maintainers review and merge pull requests. Don't push directly to `main`; use your fork for anything you want to try freely. We use feedback on the change, not on who or what produced it.

## Local checks and developer tools

On Windows with the .NET 10 SDK:

```powershell
dotnet test DeskPet.slnx -c Release
dotnet run -c Release --project src/DeskPet.App -- --smoke-test
```

For manual animation preview, run `dotnet run -c Debug --project src/DeskPet.App` and open **Test animations** in the tray. Debug uses the normal save, so don't try risky changes with a save you care about.

See [Architecture](docs/ARCHITECTURE.md) for code, [Animations](docs/ANIMATIONS.md) for sprites, and [the backlog](docs/BACKLOG.md) for ideas. Those three guides are in Russian.
