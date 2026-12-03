# Contributing

This project uses [GitHub flow](https://docs.github.com/en/get-started/using-github/github-flow): `main` is always releasable, and every change reaches it through a pull request.

## Steps

1. **Branch from an up-to-date `main`.** Name it `<type>/<short-description>`, with type `feature`, `fix`, `docs` or `chore` (for example `fix/dec-beta-driver`). Do not commit to `main` directly.
2. **Commit in small, complete steps.** The subject says what changed; add a body when the reason is not obvious.
3. **Add a `CHANGELOG.md` entry** for every user-visible change.
4. **Test.** Run what your change touches (commands in [docs/building.md](docs/building.md)). CI runs everything that needs no GPU, SteamVR or Frame.
5. **Open a pull request into `main`** and fill in the template, including the release notes below. Keep one topic per pull request where practical.
6. **Merge when the checks are green**, then delete the branch. A merge to `main` publishes a release automatically.

## Release notes

Each pull request has a `## Release notes` section. The release page is built from these sections, so write them for **someone who uses the app**, not someone reading the code. A title or a list of commit subjects is not enough.

Cover, in plain language:

- **What changed** in behaviour: what the user will see or can now do.
- **Why**, or which problem it fixes (name the SteamVR / Frame version when it matters).
- **What the user has to do**, if anything (reinstall the driver or a patch, close SteamVR, reconnect). Say "Nothing to do" if so.
- **Limits**: anything untested or not covered, when there is something.

Too thin:

> - Fix bitrate patch

Good:

> - **The bitrate limit patch works with the December SteamVR beta again.** That update showed "Driver not recognised". Close SteamVR and install the patch again from the tray menu. Not yet tried in a headset.

For a change users cannot notice (CI, tests, refactoring, docs), write `None:` followed by the reason, for example `None: test-only change.` It is left off the release page.

The **PR notes** check fails when the section is missing, empty, still the template text, or shorter than 120 characters (a `None:` line is exempt from the length rule). It cannot judge quality; the reviewer does that.

Check a description before opening the pull request:

```powershell
.\Tools\ReleaseNotes.ps1 -Check -BodyFile body.md
```
