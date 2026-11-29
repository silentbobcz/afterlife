# AFTERLIFE: what waits for you

Last change: 29 November 2026. When you settle something, write the number of the item (for example "A28 done" or "B12 variant 1") in any session. Written in English from 29 November 2026 (owner's decision); the backlog `ZASOBNIK.md` outside the repository stays Czech.
Next free numbers: A34 B15 C12 D8 · packages S3 O34 F7

**State (29 November):** the last release is **1.0.0-beta.4** (<https://github.com/silentbobcz/afterlife/releases/tag/v1.0.0-beta.4>). Batch 6 is merged into the local `main` as **1.0.0-beta.5** (faster move to Removed, links from the first-run setup, texts, two refactors), not pushed and not released: write "vydej" to publish it, or "sestavení" for a test build to try A24 to A32. The Nexus login button stays hidden until the Client ID arrives (D7).

**Queue for the models:** [FRONTA.md](FRONTA.md) (`D:/_AI/afterlife/repo/FRONTA.md`): batch 6 is done and archived, only O33 (split of the guide) is left and starts after your answer to B14. The start sentence is at the end of that file.

## A. Try

| # | What | Where | What to do | State |
|---|---|---|---|---|
| A24 | Import of a load list with a free account | Test build of the full edition → LIST & ORDER → IMPORT ORDER | Only if you have a Nexus account without Premium at hand: 1. Load a load list that misses a mod with a file from Nexus. 2. Click "Get from Nexus, page by page" and Mod Manager Download on the page. 3. After the last file LOAD THE LIST AGAIN. Write where it got stuck. | ☐ waits for a build |
| A28 | One window with Mod Manager Download (O28) | Test build of the full edition (`AFTERLIFE-full-test`) and Nexus Mods | 1. Start AFTERLIFE normally and click Mod Manager Download on three different mods quickly: one window stays and three downloads arrive. 2. Close AFTERLIFE, start it with the right button "Run as administrator" and repeat. Write whether a second window opened or the message "AFTERLIFE is already running…" appeared. | ☐ waits for a build |
| A29 | Login through Nexus Mods (OAuth) | When the Client ID arrives (D7): Settings → Nexus Mods → LOG IN WITH NEXUS MODS | 1. Click the button and approve AFTERLIFE in the browser. 2. The browser tab says AFTERLIFE is logged in; Settings show your name and Premium. 3. Download one mod and run the update check. 4. On nexusmods.com (API Access) revoke AFTERLIFE and start it again: it shows "no key" and asks for a new login. Write where it got stuck. | ☐ waits for D7 |
| A30 | Several files from one Nexus page side by side | Test build of the full edition (`AFTERLIFE-full-test`) and Nexus Mods | 1. From <https://www.nexusmods.com/cyberpunk2077/mods/38654?tab=files> download "Cyberpunk Hair Overhaul" and then "Hairstyles" with Mod Manager Download: both stay in the library, the second under the file name. 2. The same with "Mandy - Main" and "Mandy - Overhaul" from page 39571. 3. Click UPDATE on a mod with an update: the old version is replaced as before. 4. From a page where you already have one variant (for example <https://www.nexusmods.com/cyberpunk2077/mods/39464?tab=files>) download a second one: the first must stay. Write whether a mod got lost or the window asked "NEWER VERSION, OR A FILE OF ITS OWN?" and where. | ☐ waits for a build |
| A31 | A link clicked during the first-run setup (O29) | Test build of the full edition, fresh settings (rename the folder `%APPDATA%\AFTERLIFE` first and rename it back afterwards) | 1. While the panel SET UP AFTERLIFE is open, click Mod Manager Download on a mod page on nexusmods.com. 2. Fill in the folders and a valid Nexus key and press Start. 3. After the panel closes the bottom line says "Downloading …" and the mod arrives in NEW. Without a key the message asks for the key and Settings opens (the reason a typed key was refused is then not shown; known). | ☐ waits for a build |
| A32 | Taking over a large manual mod is fast (F6) | Test build → Scan manual mods; Removed list | 1. With the library on the same disk as the game, take over or remove a large manual mod (several GB): it should finish in about the time one read of the files takes, and the files are gone from the game folder. 2. Restore that batch from the Removed list: all files are back (restore still copies, slower). 3. If you have the library on another disk: the same still works, slowly as before. | ☐ waits for a build |
| A33 | The guide as several pages on the web (O33) | <https://afterlife.silentbob.cz/guide.html> after the push to `main` | Steps come with the handover of O33 (new pages, old links from the app and from the FAQ). | ☐ waits for O33 |

## B. Think over and decide

| # | What | Where | What to decide | State |
|---|---|---|---|---|
| B12 | Conflicts tab: win against one mod for all its files (wish from Nexus) | `D:/_AI/afterlife/repo/docs/previews/conflicts-per-mod.html` (double click; hover buttons for tooltips, all texts in the table at the end) | Which variant: 1 files grouped by the mod that wins them, one WIN ALL n AGAINST ‹MOD› and one LOAD BEFORE per mod (recommended: one click per mod; costs one more level in the narrow panel); 2 today's list with filter chips (smallest change; two clicks, LOAD BEFORE still on every row). Code follows in the next batch. | ☐ waits |
| B13 | Leftover folders in the library (review finding S5) | `D:/_AI/afterlife/repo/docs/previews/library-leftovers.html` (double click); the line sits in Settings › Game & library | What AFTERLIFE does with them: 1 shows count and size, DELETE LEFTOVERS… asks once with the list (recommended: nothing deleted unseen); 2 only shows, deleting by hand in Explorer (least code; easy to pick a wrong folder); 3 deletes them itself at start (zero clicks; a bug could delete a real mod). Name and cause in the dialog rows are shown only where the code can find them. | ☐ waits |
| B14 | The guide split into eight web pages | `D:/_AI/afterlife/repo/docs/previews/guide-pages.html` (double click; three screens, CSS list at the end); chapters in section 3 of [docs/plans/guide-split.md](docs/plans/guide-split.md) | 1. Chapters: approve the table in section 3 (recommended) or write what to move. 2. Look: approve (recommended) or write what to change. 3. Side menu on a phone: full block above the text (recommended) or one "Chapters" button. 4. Current chapter in the menu shows its `##` and `###` sections (recommended) or only `##`. O33 starts after your answer. | ☐ waits |

## D. Deliver

| # | What | Where to get it | State |
|---|---|---|---|
| D7 | Client ID for OAuth from Nexus Mods | The answer of Nexus support to the e-mail of 25 November (thread "Application registration… AFTERLIFE"). Paste the ID into a session working on AFTERLIFE; it goes into `NexusOAuth.cs` and the login button appears for everyone. The return address they should register: `http://127.0.0.1:47213/callback`. | ☐ waits for Nexus |

## Queue for the models

| # | Model | What | State |
|---|---|---|---|
| S2 | sub-Sonnet | Five log messages with "(s)" | ✅ done |
| O29 | sub-Opus | Links from the first-run setup | ✅ done |
| O30 | sub-Opus | Split two long methods (refactor) | ✅ done |
| F6 | sub-Fable | Move to Removed by rename on the same disk | ✅ done |
| O31 | sub-Opus | Previews for B12 and B13 | ✅ done |
| O32 | sub-Opus | Preview for B14 | ✅ done |
| O33 | sub-Opus | Split the user guide into eight web pages | ☐ waits for B14 |

## Done

Older rows are in [archiv/UKOLY-hotovo.md](archiv/UKOLY-hotovo.md) (Czech).

| When | What |
|---|---|
| 29 Nov | Batch 6 made and closed (`archiv/FRONTA-6-davka.md`), merged into the local `main` as 1.0.0-beta.5: S2, O29, O30, F6 in code (CI green), previews O31 and O32 for B12, B13, B14. The final check found no bugs; preview nits fixed. Old archives of batches 2 and 3 removed. |
| 29 Nov | Batch 6 built from the backlog: plural in log messages, links from the first-run setup, two refactors, faster move to Removed, three previews (B12, B13, B14) and the split of the guide (plan in `docs/plans/guide-split.md`). |
| 29 Nov | Decided: `UKOLY.md` and `FRONTA.md` in the repository are written in English; the backlog outside the repository stays Czech. |
| 29 Nov | Batch 5 closed and archived (`archiv/FRONTA-5-davka.md`): O28 is in `main` since beta.2, tried in A28; its leftover (links during the first-run setup) is package O29. |
| 29 Nov | D6 done: the Offline zip 1.0.0-beta.4 is on Nexus Mods. |
| 29 Nov | D1, D4 and D5 closed, the answers will not come: the commenter's screenshots and wishes (D1), the redscript log (D4) and the answer about "30 windows" (D5). The packages they would have refined are finished without them. |
| 24 Nov | **1.0.0-beta.2 released**: tag `v1.0.0-beta.2`. Against beta.1: the NEW block, the redscript error window, moving the library, one window with Mod Manager Download (O28, not tried on Windows, A28) and a fix of the update check at start. |
| 23 Nov | A23 closed without a trial (owner's decision): moving the library (MOVE… in Settings) stays in the app, covered by tests, not verified in the window or on a real library. |
| 23 Nov | Tried on test build `380579e`: A22 (RedFileSystem no longer reports a missing RedData), A25 (new labels and messages), A26 (redscript error window) and A27 (NEW block) are fine. |
| 23 Nov | Batch 4 closed, all in `main`: the redscript error window (O24) and the NEW block (O27). |
| 23 Nov | B10 decided: the NEW block is on top by default, can be moved among the blocks, and a mod in it loads where NEW stands; no switch in Settings (MOVE ALL TO MODS for those who do not want it). |
| 23 Nov | B11 approved as recommended: ANALYZE REDSCRIPT ERROR is the first row of the LIST & ORDER menu; the log is read by itself after the return from the game and at start, only when it is newer than the last one handled. |
