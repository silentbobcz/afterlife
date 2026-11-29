# Plan: split the user guide into several web pages

Written 29 November 2026 for packages O32 (preview) and O33 (the split) of batch 6. `docs/USER-GUIDE.md` is one file
of 50 kB with 22 numbered sections; on the web it is one long page, `guide.html`. The goal is a guide of eight shorter
chapters, each its own page, without breaking a single link that is already out in the world.

## 1. What must keep working

| Link | Who uses it | After the split |
|---|---|---|
| `https://afterlife.silentbob.cz` | footer of the app (**Guide & website ↗**), all released versions | unchanged |
| `https://afterlife.silentbob.cz/guide.html` | **Full guide on the web ↗** in the app (`AppLinks.WebGuide`), beta.1 to beta.4; `README.md` | stays a real page: the contents of the guide |
| `guide.html#<old anchor>` (for example `#updating-afterlife`, `#11-nexus-mods-key-downloads-updates`) | `site/home.md`, FAQ on the web, links people have posted | a small script on `guide.html` sends the browser to the right chapter and anchor |
| `docs/USER-GUIDE.md` on GitHub (also with `#anchor`) | `README.md` (also the copy inside every released zip), `docs/FAQ.md`, old release notes | the file stays, as the contents with links to the chapters; an old `#anchor` lands on the top of that list |
| `faq.html`, `changelog.html`, `privacy.html`, `index.html` | everywhere | unchanged |

No change in `src/` is needed. `AppLinks.cs` keeps both addresses.

Cloudflare Pages serves `guide.html` also as `/guide` and redirects one to the other. **Never create a folder
`guide/` in `site/dist`**: `/guide` and `/guide/` would then mean two different things. That is why the chapter pages
are flat files in the root of the site. A fragment (`#…`) is never sent to the server, so `_redirects` cannot help
with old anchors; the script in section 5 does that in the browser.

## 2. Source files: several files in `docs/guide/` (recommended)

Recommended: one Markdown file per chapter in `docs/guide/`, and `docs/USER-GUIDE.md` shrinks to the contents.

- Every file is under the 30 kB limit of the repository (the largest chapter is about 10 kB), so a session that
  changes one topic reads one small file instead of 50 kB.
- A reader on GitHub gets the same chapters as a reader of the website, with working links between them
  (`conflicts-and-load-order.md#load-order`); GitHub draws its own outline for each file.
- The build stays simple: one Markdown file is one page, as today. No splitting rules to keep in sync with headings.

The other way (keep one file and cut it by headings while building) keeps the old GitHub anchors alive, but the
50 kB file stays, a reader on GitHub still scrolls one long document, and the cutting rules become a second thing to
maintain. Not recommended.

## 3. Chapters

Sections move whole; no text is rewritten except the three things in section 4. Sizes are today's.

| # | Chapter title | Source file | Web page | Today's sections | Size |
|---|---|---|---|---|---|
| 1 | Getting started | `docs/guide/getting-started.md` | `guide-getting-started.html` | 1 Before you start (with Two editions), 2 First run (with Updating AFTERLIFE) | 5.9 kB |
| 2 | The window | `docs/guide/the-window.md` | `guide-the-window.html` | 3 The window (with The mod list), 8 Mod details, 22 Keyboard and mouse | 7.6 kB |
| 3 | Adding mods | `docs/guide/adding-mods.md` | `guide-adding-mods.html` | 4 Adding mods, 13 FOMOD installers and REDmods, 14 Scan manual mods | 6.1 kB |
| 4 | Profiles, apply and play | `docs/guide/apply-and-play.md` | `guide-apply-and-play.html` | 5 Profiles, 6 Apply changes, 7 Jack in (with the redscript error), 15 Files changed outside AFTERLIFE | 5.7 kB |
| 5 | Requirements, conflicts and load order | `docs/guide/conflicts-and-load-order.md` | `guide-conflicts-and-load-order.html` | 9 Requirements and core mods, 10 Conflicts and load order (with Load order, Save and load the order) | 9.7 kB |
| 6 | Nexus Mods and collections | `docs/guide/nexus-mods.md` | `guide-nexus-mods.html` | 11 Nexus Mods (five subsections), 12 Collections | 6.5 kB |
| 7 | Settings and your data | `docs/guide/settings-and-data.md` | `guide-settings-and-data.html` | 17 Settings, 16 Export the mod list, 20 Where AFTERLIFE keeps its data, 21 Removing AFTERLIFE | 4.5 kB |
| 8 | Troubleshooting | `docs/guide/troubleshooting.md` | `guide-troubleshooting.html` | 18 After a game update, 19 If something goes wrong | 1.6 kB |
| | Contents | `docs/USER-GUIDE.md` | `guide.html` | the intro paragraph and the list of chapters with their sections | about 2 kB |
| | Everything on one page | (made by the build) | `guide-all.html` | all eight chapters in a row, for Ctrl+F and printing | |

## 4. The three text changes

1. **Headings lose their numbers.** Each chapter file starts with `# <Chapter title>`; a former section keeps its
   level (`## Before you start`, `### Two editions`). The order inside a chapter is the order in the table above.
2. **"Section N" references become named links.** There are 21 of them on 20 lines (search for `sections? \d`). `see [section 11](#11-…)` becomes
   `see [Nexus Mods: key, downloads, updates](nexus-mods.md#nexus-mods-key-downloads-updates)`; inside the same chapter
   only `#anchor`. A bare "see section 10" gets a link too.
3. **`docs/USER-GUIDE.md` becomes the contents:** the title, today's intro paragraph, then a list of the eight
   chapters as a numbered list; each item is the linked chapter title in bold, a hard line break (a `\` at the end
   of the line, which renders as `<br>`: the card CSS hides it and expects it), a one-line summary, and its `##`
   sections as a nested list of links (`guide/getting-started.md#first-run`). Each
   chapter file ends with a line `Next: [<title>](<file>)` so GitHub readers can walk through; the website draws its
   own previous and next links and the build removes that line (it starts with `Next: [`).

## 5. Build (`site/build.mjs`, `site/style.css`, new `site/check-links.mjs`, new `site/legacy-anchors.json`)

`build.mjs` is 110 lines today; keep it under about 250 or move the guide part into `site/guide.mjs`.

1. **Chapter list in one place:** an array `guide` in `build.mjs` (file, page, title) in reading order. `pages` gets
   the eight chapters as entries with `group: 'guide'`; `pageOf` then maps `docs/guide/x.md` to `guide-x.html`, so
   links between Markdown files work on the web without further rules. The top bar still shows one entry **Guide**
   (`guide.html`), marked as current on `guide.html`, every `guide-*.html` and `guide-all.html`.
2. **Side menu on guide pages:** title `// GUIDE`, the eight chapters; the current chapter is marked and shows its
   `##` and, one step further in, its `###` sections under it (links to `#anchor`; B14); at the bottom a link *Everything on one page*. The FAQ keeps
   today's side menu. Below 860 px the menu becomes a block above the text as today, but chapters stay in one column.
3. **Previous and next** at the end of every chapter: two links with the chapter titles; the first chapter has
   *Contents* as previous, the last has none as next.
4. **`guide.html`** is rendered from `docs/USER-GUIDE.md` (the list is kept, not stripped: for this page
   `toc` is off). Before `</body>` the build inlines the map from `legacy-anchors.json` and this logic: if
   `location.hash` is a key of the map, `location.replace(map[hash])`. Without JavaScript the page is still the
   contents, so nobody is stranded.
5. **`legacy-anchors.json`:** made once, **before** the split, from today's `docs/USER-GUIDE.md` with the `slug`
   function of `build.mjs` (33 headings: 22 `##` and 11 `###`), each old id mapped to `page#new-id`, for example
   `"2-first-run": "guide-getting-started.html#first-run"`,
   `"updating-afterlife": "guide-getting-started.html#updating-afterlife"`,
   `"load-order": "guide-conflicts-and-load-order.html#load-order"`. The file is committed and never regenerated;
   when a heading is renamed later, its old id is added to the map by hand.
6. **`guide-all.html`:** the rendered chapters in a row under one `h1`, each chapter title as `h2` and its
   headings one level down; ids prefixed with the chapter name so they stay unique; links between chapters point
   inside the page. `<meta name="robots" content="noindex">` and `<link rel="canonical" href="guide.html">`.
7. **Images:** the guide has none today. So that a chapter can show one later, rewrite `src` the way `href` is
   rewritten: a path that resolves to `site/screenshots/<file>` becomes `screenshots/<file>`. In a chapter the path is
   written for GitHub (`../../site/screenshots/<file>`).
8. **Titles:** `<title>` of a chapter is `<Chapter title> · AFTERLIFE guide`; the description meta tag of a guide
   page starts with the chapter title.
9. **`check-links.mjs`** (plain Node, no new package): reads every `.html` in `site/dist`; for every relative
   `href` and `src` the file must exist and, when there is a fragment, an element with that `id` must exist in the
   target; every value of `legacy-anchors.json` must resolve the same way; all 33 keys must be present; no folder
   `dist/guide` may exist. It prints each broken link with its page and exits with 1. `package.json`:
   `"build": "node build.mjs && node check-links.mjs"`, so a broken link stops the Cloudflare build and the old site
   stays online.

Search: none in this step. The contents page lists every section, and `guide-all.html` gives Ctrl+F over the whole
guide. A search box (for example Pagefind) is a line for the backlog if the owner asks for it.

## 6. Links to update in the repository

| File | Change |
|---|---|
| `docs/FAQ.md` lines 40, 48, 52 | `USER-GUIDE.md#updating-afterlife` → `guide/getting-started.md#updating-afterlife`; `#load-order` and `#save-and-load-the-order-export-order-import-order` → `guide/conflicts-and-load-order.md#…`; line 90 (plain `USER-GUIDE.md`) stays |
| `README.md` line 61 | `docs/USER-GUIDE.md#updating-afterlife` → `docs/guide/getting-started.md#updating-afterlife`; lines 8 and 68 stay |
| `site/home.md` line 80 | `guide.html#updating-afterlife` → `guide-getting-started.html#updating-afterlife`; lines 19 and 86 stay |
| `site/README.md`, `docs/HOW-IT-WORKS.md` line 132 | say that the guide is `docs/USER-GUIDE.md` (contents) and `docs/guide/*.md` (chapters) |
| `CLAUDE.md`, section File size limits | add: a guide chapter stays under 12 kB |
| `CHANGELOG.md` | one line under the topmost heading |

`docs/previews/*` and `archiv/*` mention the guide only as a file name; leave them.

## 7. Order of work

1. Generate `site/legacy-anchors.json` from the untouched `docs/USER-GUIDE.md` (commit 1, nothing else changes).
2. Move the sections into `docs/guide/*.md` and shrink `docs/USER-GUIDE.md` (commit 2). Check that nothing was lost:
   every line of the old file that is not a heading, a contents line or a line with a "section N" reference must
   appear unchanged in exactly one chapter (a ten-line script comparing sets of lines is enough; report its result).
3. Text changes of section 4 and the links of section 6 (commit 3).
4. Build, side menu, previous and next, `guide.html` script, `guide-all.html`, styles as approved in B14 (commit 4).
5. `check-links.mjs` and the `build` script (commit 5).

## 8. Acceptance checklist (all can be verified on any PC with Node)

- [ ] `cd site && npm ci && npm run build` ends with exit code 0 and prints 0 broken links.
- [ ] `site/dist` holds `guide.html`, eight `guide-*.html` chapters, `guide-all.html`, and no folder `guide`.
- [ ] Every one of the 33 old anchors is a key in `legacy-anchors.json` and its target exists (the checker says so).
- [ ] Opening `site/dist/guide.html#updating-afterlife` in a browser lands on *Updating AFTERLIFE* in
      `guide-getting-started.html`; `guide.html#11-nexus-mods-key-downloads-updates` lands in `guide-nexus-mods.html`;
      `guide.html` without a fragment shows the contents.
- [ ] `grep -rn "section [0-9]" docs/guide docs/USER-GUIDE.md` finds nothing; no heading starts with a number.
- [ ] The lost-text check of step 2 reports nothing missing and nothing doubled.
- [ ] Every chapter file is under 12 kB; `docs/USER-GUIDE.md` is under 3 kB.
- [ ] `faq.html`, `changelog.html`, `privacy.html` and `index.html` differ from the build before the change only in
      the rewritten guide links (compare with a `dist` built from `main`).
- [ ] At 375 px width no page scrolls sideways (check in a browser with the pane narrowed, or say "not verified").
- [ ] `git status` shows no change under `src/` or `tests/`.

Cannot be verified before publishing: the behaviour of Cloudflare Pages itself (`/guide` and `/guide.html`), and the
old address `afterlife-13h.pages.dev`. That is item A33 for the owner after the push to `main`.
