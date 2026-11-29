# AFTERLIFE: what waits for you

Last change: 29 November 2026. When you settle something, write the number of the item (for example "A28 done" or "B12 variant 1") in any session. Written in English from 29 November 2026 (owner's decision), except the columns "Co mám udělat" and "Co mám rozhodnout", which are Czech (owner's decision, 29 November); the backlog `ZASOBNIK.md` outside the repository stays Czech.
Next free numbers: A34 B15 C12 D8 · packages S3 O34 F7

**State (29 November):** the last release is **1.0.0-beta.4** (<https://github.com/silentbobcz/afterlife/releases/tag/v1.0.0-beta.4>). Batch 6 is merged into the local `main` as **1.0.0-beta.5** (faster move to Removed, links from the first-run setup, texts, two refactors), not pushed and not released: write "vydej" to publish it, or "sestavení" for a test build to try A24 to A32. The Nexus login button stays hidden until the Client ID arrives (D7).

**Queue for the models:** [FRONTA.md](FRONTA.md) (`D:/_AI/afterlife/repo/FRONTA.md`): batch 6 is done and archived, only O33 (split of the guide) is left and starts after your answer to B14. The start sentence is at the end of that file.

## A. Try

| # | What | Where | Co mám udělat | State |
|---|---|---|---|---|
| A24 | Import of a load list with a free account | Test build of the full edition → LIST & ORDER → IMPORT ORDER | Jen když máš po ruce účet na Nexusu bez Premium: 1. Načti seznam pořadí, ve kterém chybí mod se souborem z Nexusu. 2. Klikni na „Get from Nexus, page by page“ a na stránce na Mod Manager Download. 3. Po posledním souboru klikni na LOAD THE LIST AGAIN. Napiš, kde se to zaseklo. | ☐ waits for a build |
| A28 | One window with Mod Manager Download (O28) | Test build of the full edition (`AFTERLIFE-full-test`) and Nexus Mods | 1. Spusť AFTERLIFE normálně a rychle za sebou klikni na Mod Manager Download u tří různých modů: zůstane jedno okno a přijdou tři stažení. 2. Zavři AFTERLIFE, spusť ho pravým tlačítkem přes „Spustit jako správce“ a zopakuj to. Napiš, jestli se otevřelo druhé okno nebo se objevila hláška „AFTERLIFE is already running…“. | ☐ waits for a build |
| A29 | Login through Nexus Mods (OAuth) | When the Client ID arrives (D7): Settings → Nexus Mods → LOG IN WITH NEXUS MODS | 1. Klikni na tlačítko a v prohlížeči AFTERLIFE povol. 2. Záložka prohlížeče napíše, že je AFTERLIFE přihlášený; Nastavení ukáže tvoje jméno a Premium. 3. Stáhni jeden mod a spusť kontrolu aktualizací. 4. Na nexusmods.com (API Access) AFTERLIFE odeber a spusť ho znovu: ukáže „no key“ a chce nové přihlášení. Napiš, kde se to zaseklo. | ☐ waits for D7 |
| A30 | Several files from one Nexus page side by side | Test build of the full edition (`AFTERLIFE-full-test`) and Nexus Mods | 1. Z <https://www.nexusmods.com/cyberpunk2077/mods/38654?tab=files> stáhni přes Mod Manager Download „Cyberpunk Hair Overhaul“ a potom „Hairstyles“: oba zůstanou v knihovně, druhý pod názvem souboru. 2. Totéž s „Mandy - Main“ a „Mandy - Overhaul“ ze stránky 39571. 3. Klikni na UPDATE u modu s aktualizací: stará verze se nahradí jako dřív. 4. Ze stránky, kde už jednu variantu máš (třeba <https://www.nexusmods.com/cyberpunk2077/mods/39464?tab=files>), stáhni druhou: první musí zůstat. Napiš, jestli se nějaký mod ztratil nebo se okno zeptalo „NEWER VERSION, OR A FILE OF ITS OWN?“ a kde. | ☐ waits for a build |
| A31 | A link clicked during the first-run setup (O29) | Test build of the full edition, fresh settings (rename the folder `%APPDATA%\AFTERLIFE` first and rename it back afterwards) | 1. Dokud je otevřený panel SET UP AFTERLIFE, klikni na nexusmods.com u nějakého modu na Mod Manager Download. 2. Vyplň složky a platný klíč k Nexusu a stiskni Start. 3. Po zavření panelu je ve spodním řádku „Downloading …“ a mod přijde do NEW. Bez klíče hláška požádá o klíč a otevře se Nastavení (důvod, proč byl zadaný klíč odmítnut, se pak neukáže; známá věc). | ☐ waits for a build |
| A32 | Taking over a large manual mod is fast (F6) | Test build → Scan manual mods; Removed list | 1. S knihovnou na stejném disku jako hra převezmi nebo odeber velký ručně instalovaný mod (několik GB): má to trvat zhruba jako jedno přečtení souborů a soubory zmizí ze složky hry. 2. Obnov tu dávku ze seznamu Removed: všechny soubory jsou zpátky (obnova pořád kopíruje, je pomalejší). 3. Máš-li knihovnu na jiném disku: totéž pořád funguje, jen pomalu jako dřív. | ☐ waits for a build |
| A33 | The guide as several pages on the web (O33) | <https://afterlife.silentbob.cz/guide.html> after the push to `main` | Kroky přijdou s předávkou O33 (nové stránky, staré odkazy z aplikace a z FAQ). | ☐ waits for O33 |

## B. Think over and decide

| # | What | Where | Co mám rozhodnout | State |
|---|---|---|---|---|
| B12 | Conflicts tab: win against one mod for all its files (wish from Nexus) | `D:/_AI/afterlife/repo/docs/previews/conflicts-per-mod.html` (double click; hover buttons for tooltips, all texts in the table at the end) | Kterou variantu: 1 soubory seskupené podle modu, který je teď vyhrává, u každého modu jedno WIN ALL n AGAINST ‹MOD› a jedno LOAD BEFORE (doporučuji: jedno kliknutí na mod; stojí to jednu úroveň navíc v úzkém panelu); 2 dnešní seznam s filtrovacími štítky nahoře (nejmenší změna; dvě kliknutí, LOAD BEFORE dál u každého řádku). Kód přijde v příští dávce. | ☐ waits |
| B13 | Leftover folders in the library (review finding S5) | `D:/_AI/afterlife/repo/docs/previews/library-leftovers.html` (double click); the line sits in Settings › Game & library | Co s nimi AFTERLIFE udělá: 1 ukáže počet a velikost, DELETE LEFTOVERS… se jednou zeptá se seznamem a smaže (doporučuji: nic se nesmaže bez tvého pohledu); 2 jen ukáže, mazání ručně v Průzkumníku (nejméně kódu; snadno se vybere špatná složka); 3 smaže je sám při startu (žádné kliknutí; chyba by mohla smazat skutečný mod). Jméno a příčina v řádcích dialogu budou jen tam, kde je kód dokáže zjistit. | ☐ waits |
| B14 | The guide split into eight web pages | `D:/_AI/afterlife/repo/docs/previews/guide-pages.html` (double click; three screens, CSS list at the end); chapters in section 3 of [docs/plans/guide-split.md](docs/plans/guide-split.md) | 1. Kapitoly: schválit tabulku v oddíle 3 (doporučuji), nebo napiš, co přesunout. 2. Vzhled: schválit (doporučuji), nebo napiš, co změnit. 3. Boční menu na telefonu: celý blok nad textem (doporučuji), nebo jedno tlačítko „Chapters“. 4. Aktuální kapitola v menu ukazuje oddíly `##` i `###` (doporučuji), nebo jen `##`. O33 začne po tvé odpovědi. | ☐ waits |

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
