# Maintainer setup on GitHub

After the first push has created `main` and the **Windows build and tests** check has appeared:

1. In **Settings → Branches**, protect `main`. Require a pull request before merging, require the **Windows build and tests** GitHub Actions status check, and block force pushes and deletion. Apply protections to administrators too so day-to-day changes go through PRs.
2. While there is only one maintainer, don't make a second approval mandatory for the maintainer's own pull requests. The maintainer reviews outside contributions before merging. Once there are two active maintainers, require one approval and dismiss stale approvals after a new push.
3. Under **Settings → Actions → General**, require approval for all outside collaborators' workflow runs initially. Review workflow, dependency and build script changes before approving a run. Keep the token read-only and use GitHub-hosted runners with no secrets exposed to fork pull requests. Don't switch this workflow to `pull_request_target`.
4. Prefer squash merging. Add a few **good first issue** labels to small art, docs, or test tasks so new contributors have somewhere to start.

No contributor needs write access to a shared branch to participate. Forks are the playground; `main` should stay playable.
