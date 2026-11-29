# AFTERLIFE: queue for the models (batch 6, remainder)

Batch 6 was made and closed on 29 November 2026 (`archiv/FRONTA-6-davka.md`); only O33 is left; B14 was answered on 29 November with all recommended options (chapters as in section 3 of the plan, the look as in the preview, side menu as a full block above the text on a phone, `##` and `###` sections of the current chapter in the menu). What waits for the owner is in [UKOLY.md](UKOLY.md).
Next free numbers: the counter is in the header of `UKOLY.md` (the one in `main` counts).

Clone: `D:/_AI/afterlife/repo`, stays on `main`. Work in your own worktree started from the local `main` (`git worktree add <folder> -b <branch> main`).
Checks: the website `cd site && npm ci && npm run build` (Node is installed); O33 changes nothing under `src/` or `tests/`.
Skills: alt, kohn, afterlife, ukoly-a-fronty, grafika-cyberpunk (sources in `D:/_AI/_skills/<skill>/SKILL.md`).

## Rules

- `CLAUDE.md` holds the standing rules. They are not repeated here.
- Take over what the owner wrote in B14, and the decisions shown in `docs/previews/guide-pages.html` (`###` sections in the side menu, numbers 01–08 as decoration, "CHAPTER N OF 8" kicker, a hard line break between chapter title and summary in the contents) unless B14 changes them.

| Package | Runs as | What | Status |
|---|---|---|---|
| O33 | sub-Opus | Split the user guide into eight web pages | ☐ ready (B14 answered) |

## O33. Split the user guide into eight web pages (`docs/USER-GUIDE.md`, `docs/guide/`, `site/`)

B14 answered (all recommended, see the header). The whole plan, with the table of chapters, the build changes, the links to update and the acceptance checklist, is [docs/plans/guide-split.md](docs/plans/guide-split.md); it is part of this package. Take over whatever the owner changed in B14 (list of chapters, look) before starting.

1. `site/legacy-anchors.json` from the untouched guide (plan 5.5, 7.1).
2. Move the sections into `docs/guide/*.md`, shrink `docs/USER-GUIDE.md` to the contents, run the lost-text check (plan 3, 7.2).
3. Headings without numbers, "section N" references as named links, links in `docs/FAQ.md`, `README.md`, `site/home.md` and the other files of plan 6.
4. `site/build.mjs` and `site/style.css`: chapter pages, side menu, previous and next, the redirect script on `guide.html`, `guide-all.html`, image paths (plan 5.1–5.8), with the CSS approved in B14.
5. `site/check-links.mjs` and the `build` script in `site/package.json` (plan 5.9).
6. Go through the acceptance checklist (plan 8) and return it filled in, line by line.

Done when: every line of the checklist is ticked or marked "not verified" with a reason, and nothing changed under `src/` or `tests/`. Do not push `main` as part of this package: the push publishes the website; the owner gets A33 (look at the published pages and old links) right after it.

## How to start

A new session with Claude Opus, medium reasoning:

```
/alt:alt /kohn:kohn /afterlife:afterlife /ukoly-a-fronty:ukoly-a-fronty /grafika-cyberpunk:grafika-cyberpunk
Přečti D:/_AI/afterlife/repo/CLAUDE.md a D:/_AI/afterlife/repo/FRONTA.md a udělej balík O33 (rozdělení návodu na osm stránek podle docs/plans/guide-split.md a odpovědi na B14); hotovo, když je kontrolní seznam z plánu vyplněný řádek po řádku. main nepushuj, push zveřejní web.
```
