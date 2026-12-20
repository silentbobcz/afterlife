# AFTERLIFE: notes for AI coding sessions

Mod manager for Cyberpunk 2077. C# .NET 10, WPF + CommunityToolkit.Mvvm, SQLite, xUnit. The map of the code is
`docs/HOW-IT-WORKS.md`. Start with the relevant section, then find the symbol. For privacy, use `PRIVACY.md`.

## Where things are

- `FRONTA.md` (English): the current batch of work packages. Between batches the file does not exist; the newest state
  is `main`. A session started with "read FRONTA.md and do package O4" does exactly that package: read the header and
  the package, work without asking, write the handover under the package and set its status.
- `UKOLY.md` (English, but the columns "Co mám udělat" and "Co mám rozhodnout" in Czech: the owner reads them): what waits for the owner (try, decide, deliver) and the next free numbers. Update it at the end
  of a session that added or settled something there.
- The owner's backlog for the next batch is `ZASOBNIK.md` in the folder above the local clone, outside this public
  repository; it stays Czech. Plans too long for a package live in `docs/plans/`.
- `CHANGELOG.md` holds the recent versions, `CHANGELOG-archiv.md` the older ones. Old batches are in `archiv/`; they
  are a fallback, not a source: do not read them in normal work.

## Working with the owner (digest of the owner's skills)

- The owner does not program. Notes and ideas they write along the way are **not** orders: do not act on them, add a
  line to `ZASOBNIK.md` and say so in one sentence. Act at once only on an explicit order ("udělej", "oprav teď",
  "hned", a queue start sentence) or on feedback to something you have just shown them.
- Read with purpose; keep the thread short. After a milestone (merged batch, release) propose a new session.
- Record unverified behavior and the relevant evidence in the handover. Use the owner’s task criteria
  (`ukoly-a-fronty/references/polozky.md`, Co patří do A) for a rare high-impact case only the owner can
  test, an essential setup step or a check blocking further work. Give concrete click paths for that case.
  Keep the result in the relevant guide or map before archiving the queue.
- If the owner's skills are loaded: before writing or reviewing code read `kohn/references/kod.md`; before the first
  command on the owner's PC `kohn/references/pocitac.md`; before touching any key or token
  `kohn/references/tajemstvi.md`. Secrets live in 1Password, never in the repository.

## Branch, builds, releases

- The newest state is on the branch named at the top of `FRONTA.md` (normally `main`). Start your work branch from
  it, commit and push there. Pushing a work branch does not trigger GitHub Actions;
  a push to `main` does.
- Before committing a batch, run `/code-review` on the changes and fix the findings in the same pass; note in the
  commit message what it found. Do not use `/ship`.
- When tests and `/code-review` pass, merge the batch into `main` and bump the version in `Directory.Build.props` and
  `CHANGELOG.md` yourself. Push `main` and create the tag `v<version>` only after the owner says "vydej".
- Commit only your own files (`git add <file>`, not `-A`); another session may work in the same folder.

## Several sessions at once

- Never switch the branch of the shared clone and never leave it off `main`. Work in a folder of your own:
  `git worktree add <folder> -b <branch> origin/main`, and remove the worktree when the branch is merged.
- A branch lives hours, not days: finish, check, merge, delete it on GitHub and locally. Before merging, bring `main`
  into the branch; `main` moves many times a day.
- Reserve numbers for `UKOLY.md` items and `FRONTA.md` packages right away: take them from the "next free" line in
  `main`, commit that line alone to `main`, then write the content (at merge time at the latest). Re-read both files
  right before you write to them; another session may have closed the batch meanwhile.
- A package marked `▶ running: <who>, <when>` in `FRONTA.md` is done by nobody else. Before you start one, re-read
  `FRONTA.md` in `main`, set the mark and commit that file alone to `main`; a branch or worktree named after the
  package (`b7-o34`) also means it is taken. Never remove someone else's mark; ask the owner.
- Helpers on packages each get a working copy, do not commit and do not write to `FRONTA.md` or `UKOLY.md`. The
  session that started them reads the real diff, runs the checks, writes the handovers and merges. When the batch is
  closed, remove only clean worktrees owned by that batch. Keep any with unverified changes.
- Do not let an editor reformat the tables of `UKOLY.md` or `FRONTA.md`; a reformatted file blocks every merge.

## Checks (work in a Linux cloud session too)

```
apt-get install -y dotnet-sdk-10.0          # once per cloud session, if dotnet is missing
dotnet test tests/Afterlife.Tests
dotnet build src/Afterlife.App -p:EnableWindowsTargeting=true
```

The WPF window cannot run on Linux. On the owner's PC there is no .NET 10 SDK: push the work branch and run
`gh workflow run build.yml --ref <branch>`. A run started by hand also makes `AFTERLIFE-full-test` (full edition zip
and installer). Artifacts are kept 7 days. Releases on GitHub carry the full edition (installer and zip) and the
AFTERLIFE Offline zip; Nexus Mods gets only the Offline zip.

## Rules

- The repository is public: code, comments, commits and UI text in English; nothing private, no patch numbers,
  no model names.
- Do not touch the journaled deployment (`Deployment.cs`, `Deploy.cs`) or crash recovery without a reason in the package.
- Colours and fonts only from the tokens in `App.xaml`.
- Logs must stay free of personal details: write through `ActivityLog` or the window's error log (both filter with
  `LogPrivacy.Scrub`), never straight to a file.
- Every code package: one line in `CHANGELOG.md` under the topmost version heading; 1–3 lines in
  `docs/HOW-IT-WORKS.md` when the structure changes.
- Files over ~600 lines (C#) or ~800 (XAML) take no new code: add a file next to them.

## File size limits

`CLAUDE.md` 8 kB (an index, no batch history), `UKOLY.md` 15 kB (Done keeps one week, older rows go to
`archiv/UKOLY-hotovo.md`), `FRONTA.md` 20 kB, `docs/HOW-IT-WORKS.md` and `CHANGELOG.md` 30 kB (split the map into
`docs/mapa/<area>.md`, move old versions to `CHANGELOG-archiv.md`), a guide chapter in `docs/guide/` 12 kB (a new
topic gets its own chapter, listed in `docs/USER-GUIDE.md` and in `guide` of `site/build.mjs`), `archiv/` three batches. Over a limit: say so and
add a line to `ZASOBNIK.md`; the session that closes a batch cleans up.
