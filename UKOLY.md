# AFTERLIFE: what waits for you

Last change: 29 November 2026. When you settle something, write the number of the item (for example "A28 done" or "B12 variant 1") in any session. Written in English from 29 November 2026 (owner's decision), except the columns "Co mám udělat" and "Co mám rozhodnout", which are Czech (owner's decision, 29 November); the backlog `ZASOBNIK.md` outside the repository stays Czech.
Next free numbers: A42 B15 C15 D8 · packages S5 O45 F12

**State (29 November):** the last release is **1.0.0-beta.4** (<https://github.com/silentbobcz/afterlife/releases/tag/v1.0.0-beta.4>). Batches 6, 7 and 8 are merged into the local `main` as **1.0.0-beta.7** (beta.5 and beta.6 were never released): Conflicts grouped by the winning mod, leftover folders, restore by rename, the guide in eight pages with search, a safer library delete and restore, links that wait during a library move. Not pushed and not released: write "vydej" to publish it, or "sestavení" for a test build to try A24 to A41. A test build is unpacked to `D:/_AI/afterlife/sestaveni/AFTERLIFE` (each new one replaces the previous one); your library folder is shown in Settings → 01 Game & library. The Nexus login button stays hidden until the Client ID arrives (D7).

**Queue for the models:** [FRONTA.md](FRONTA.md) (`D:/_AI/afterlife/repo/FRONTA.md`), batch 9: F11, O40, O41, O42, O43, O44 and the final check; the start sentence is at the end of the file ("How to start"). Batch 8 is in [archiv/FRONTA-8-davka.md](archiv/FRONTA-8-davka.md).

## A. Try

| # | What | Where | Co mám udělat | State |
|---|---|---|---|---|
| A24 | Import of a load list with a free account | Test build `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe` → LIST & ORDER → IMPORT ORDER | Jen když máš po ruce účet na Nexusu bez Premium: 1. Načti seznam pořadí, ve kterém chybí mod se souborem z Nexusu. 2. Klikni na „Get from Nexus, page by page“ a na stránce na Mod Manager Download. 3. Po posledním souboru klikni na LOAD THE LIST AGAIN. Napiš, kde se to zaseklo. | ☐ waits for a build |
| A28 | One window with Mod Manager Download (O28) | Test build `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe` and Nexus Mods | 1. Spusť AFTERLIFE normálně a rychle za sebou klikni na Mod Manager Download u tří různých modů: zůstane jedno okno a přijdou tři stažení. 2. Zavři AFTERLIFE, spusť ho pravým tlačítkem přes „Spustit jako správce“ a zopakuj to. Napiš, jestli se otevřelo druhé okno nebo se objevila hláška „AFTERLIFE is already running…“. | ☐ waits for a build |
| A29 | Login through Nexus Mods (OAuth) | When the Client ID arrives (D7): Settings → Nexus Mods → LOG IN WITH NEXUS MODS | 1. Klikni na tlačítko a v prohlížeči AFTERLIFE povol. 2. Záložka prohlížeče napíše, že je AFTERLIFE přihlášený; Nastavení ukáže tvoje jméno a Premium. 3. Stáhni jeden mod a spusť kontrolu aktualizací. 4. Na nexusmods.com (API Access) AFTERLIFE odeber a spusť ho znovu: ukáže „no key“ a chce nové přihlášení. Napiš, kde se to zaseklo. | ☐ waits for D7 |
| A30 | Several files from one Nexus page side by side | Test build `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe` and Nexus Mods | 1. Z <https://www.nexusmods.com/cyberpunk2077/mods/38654?tab=files> stáhni přes Mod Manager Download „Cyberpunk Hair Overhaul“ a potom „Hairstyles“: oba zůstanou v knihovně, druhý pod názvem souboru. 2. Totéž s „Mandy - Main“ a „Mandy - Overhaul“ ze stránky 39571. 3. Klikni na UPDATE u modu s aktualizací: stará verze se nahradí jako dřív. 4. Ze stránky, kde už jednu variantu máš (třeba <https://www.nexusmods.com/cyberpunk2077/mods/39464?tab=files>), stáhni druhou: první musí zůstat. Napiš, jestli se nějaký mod ztratil nebo se okno zeptalo „NEWER VERSION, OR A FILE OF ITS OWN?“ a kde. | ☐ waits for a build |
| A31 | A link clicked during the first-run setup (O29) | Test build `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe`, fresh settings (rename the folder `%APPDATA%\AFTERLIFE` first and rename it back afterwards) | 1. Dokud je otevřený panel SET UP AFTERLIFE, klikni na nexusmods.com u nějakého modu na Mod Manager Download. 2. Vyplň složky a platný klíč k Nexusu a stiskni Start. 3. Po zavření panelu je ve spodním řádku „Downloading …“ a mod přijde do NEW. Totéž s neplatným klíčem (např. „abc“): hláška začne „The Nexus key was not saved: <důvod>.“, pokračuje prosbou o klíč a otevře se Nastavení. Při běžném startu klikni na Mod Manager Download ještě během skenování: po „Ready“ přijde „Downloading …“ a nic ho nepřepíše. | ☐ waits for a build |
| A32 | Taking over a large manual mod is fast (F6) | Test build `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe` → Scan manual mods; Removed list | 1. S knihovnou na stejném disku jako hra převezmi nebo odeber velký ručně instalovaný mod (několik GB): má to trvat zhruba jako jedno přečtení souborů a soubory zmizí ze složky hry. 2. Obnov tu dávku ze seznamu Removed: všechny soubory jsou zpátky (obnova pořád kopíruje, je pomalejší). 3. Máš-li knihovnu na jiném disku: totéž pořád funguje, jen pomalu jako dřív. | ☐ waits for a build |
| A33 | The guide as several pages on the web, the 404 page (O33, S3) | <https://afterlife.silentbob.cz> after the push to `main` | 1. Otevři `/guide.html#updating-afterlife`: má skončit na „Updating AFTERLIFE“ v kapitole Getting started; `/guide` i `/guide.html` ukážou obsah. 2. V aplikaci „Full guide on the web ↗“ otevře obsah; na úvodní stránce „Read the guide“ zůstane na webu. 3. Otevři nesmyslnou adresu (např. `/xyz`): má přijít stránka „Page not found“ s odkazy, ne úvodní stránka. | ☐ waits for the push |
| A35 | Conflicts grouped by the winning mod (O34) | Test build `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe` → a mod that loses files to three mods → MOD DETAILS → Conflicts | 1. Nahoře USE THIS MOD FOR ALL n FILES, pod ním skupiny „‹Mod› wins n files“ (největší první), dole sbalené „This mod wins …“; skupina nad 5 souborů má „show all n“. 2. U jedné skupiny klikni WIN ALL n AGAINST ‹MOD›: její soubory přejdou do „This mod wins“, ostatní skupiny se nezmění. Zopakuj pro další dva mody. 3. APPLY: ve hře jsou soubory tvého modu. Napiš, co vypadá jinak nebo je oříznuté. | ☐ waits for a build |
| A36 | Leftover folders of the library (F7) | Test build `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe` → Settings → 01 Game & library | 1. Se zavřeným AFTERLIFE zkopíruj v knihovně ve složce `packages` jednu složku `pkg-…` a přejmenuj kopii na `pkg-0123456789ab`. 2. Po 10 minutách otevři Nastavení: oranžový rámeček „Leftover folders in the library: 1 folder · …“; DELETE LEFTOVERS… ukáže složku a větu, že se maže natrvalo; Cancel ji nechá. 3. Smaž ji: hláška „Deleted 1 leftover folder…“, rámeček zmizí, všechny mody fungují a APPLY nehlásí chybějící soubory. | ☐ waits for a build |
| A37 | Restore from Removed is fast (F8) | Test build `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe` → Removed list; library on the same disk as the game | 1. Odeber velký ručně instalovaný mod (několik GB) a obnov tu dávku: má to trvat vteřiny a soubory jsou zpět. 2. Odeber jeden soubor, vlož do hry jiný se stejným názvem a obnov: AFTERLIFE ho přeskočí a tvůj soubor nechá; dávka zůstane v seznamu. 3. S knihovnou na jiném disku obnova funguje, jen pomaleji. | ☐ waits for a build |
| A38 | Delete and restore when something is in the way (F9) | Test build `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe` → MODS; Scan manual mods → Removed | 1. Otevři soubor ze složky modu v knihovně (`packages\pkg-…`) v programu, který ho drží, a smaž dva mody naráz včetně toho drženého: hláška „Not deleted (1): … in use by another program“, druhý zmizí; po zavření programu jde smazat. 2. Odeber ruční mod, v `removed\<dávka>\files` smaž jeden soubor a dej Restore: hláška řekne „stored copy is missing or damaged“, dávka zůstane v seznamu. | ☐ waits for a build |
| A39 | Nexus links during MOVE… (F10) | Test build `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe` → Settings → MOVE… | 1. Během kopírování knihovny na jiný disk klikni na Mod Manager Download: stahování začne až po „Library moved to…“. 2. Klikni na odkaz a v otázce MOVE dej Cancel: stahování začne hned. Napiš, jestli se něco stáhlo dřív, než přesun skončil. | ☐ waits for a build |
| A40 | LOAD BEFORE with two mods of the same name (O38) | Test build `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe` → MOD DETAILS → Conflicts | 1. Měj v MODS dva mody stejného jména a třetí, který s nimi sdílí `.archive`. 2. U třetího klikni v Conflicts na LOAD BEFORE u skupiny vítěze. 3. Zkontroluj, že se přesunul těsně před ten z obou, který soubor opravdu vyhrává. | ☐ waits for a build |
| A41 | Search in the guide on the web (O39) | <https://afterlife.silentbob.cz/guide.html> after the push to `main` | 1. Napiš do pole „conflict“ a klikni na „Conflicts and load order“: otevře tu sekci. 2. Zkus totéž v bočním menu kapitoly a na telefonu (pole je nahoře v bloku menu). | ☐ waits for the push |

## C. Decide (one answer is enough)

| # | What | About | Možnosti | State |
|---|---|---|---|---|
| C14 | Translation of the app | A wish from Nexus: Chinese, at least the Settings page. AFTERLIFE has no localization today: every text is in the code and the zip carries English only. | 1 zatím nic, na Nexusu odpovědět, že překlad teď v plánu není (doporučuji: překlad jen Nastavení by vypadal napůl a překlad celé aplikace je velká přestavba stovek textů, které se pak musí udržovat v každém jazyce). 2 zavést překlad celé aplikace: texty do souborů s překlady a přepínač jazyka, překlady by mohla dodávat komunita; samostatná velká dávka, nejdřív plán ke schválení. | ☐ waits |

## D. Deliver

| # | What | Where to get it | State |
|---|---|---|---|
| D7 | Client ID for OAuth from Nexus Mods | The answer of Nexus support to the e-mail of 25 November (thread "Application registration… AFTERLIFE"). Paste the ID into a session working on AFTERLIFE; it goes into `NexusOAuth.cs` and the login button appears for everyone. The return address they should register: `http://127.0.0.1:47213/callback`. | ☐ waits for Nexus |

## Queue for the models

| # | Model | What | State |
|---|---|---|---|
| F11 | sub-Fable | Library delete: crash after the rename, refused delete after the profile entries went | ☐ waits |
| O40 | sub-Opus | Waiting Nexus links start also when a library opens another way | ☐ waits |
| O41 | sub-Opus | Split `MainViewModel.Collections.cs` | ☐ waits |
| O42 | sub-Opus | Guide search on the Pagefind Component UI | ☐ waits |
| O43 | sub-Opus | FOMOD: groups with the same name share one choice | ☐ waits |
| O44 | sub-Opus | Check for a new AFTERLIFE version: switch and CHECK NOW in Settings, mark next to CORE MODS | ☐ waits |
| F-check | sub-Fable | Final check of batch 9 | ☐ waits for the four above |

## Done

Older rows are in [archiv/UKOLY-hotovo.md](archiv/UKOLY-hotovo.md) (Czech).

| When | What |
|---|---|
| 29 Nov | O44 added to batch 9 (owner's order): AFTERLIFE checks GitHub for a newer version, a switch (on in the full edition, off in Offline) and CHECK NOW in Settings, a mark next to CORE MODS. |
| 29 Nov | O43 (the FOMOD report from Nexus) added to batch 9; the translation wish is C14. |
| 29 Nov | C12 and C13 decided as recommended: `main` goes to GitHub only with a release ("vydej"), so the claim marks hold only for sessions on this PC; the leftover-folder hint stays as it is. |
| 29 Nov | Batch 9 built from the backlog: F11, O40, O41, O42. |
| 29 Nov | Batch 8 made and closed (`archiv/FRONTA-8-davka.md`), merged into the local `main` as 1.0.0-beta.7: F9, F10, O37, O38, S4, O39; CI green (559 tests). The final check found that a refused delete stopped the other deletes, that links were lost when a move failed unexpectedly, and junction tests that could pass without a junction; all fixed. Steps in A38–A41. C13 stays open. |
| 29 Nov | Batch 8 built from the backlog: F9, F10, O37, O38, S4, O39; the question about the leftover-folder hint is C13. |
| 29 Nov | Batch 7 made and closed (`archiv/FRONTA-7-davka.md`), merged into the local `main` as 1.0.0-beta.6: O33, O34, F7, F8, O35, O36, S3, CI green. The final check and `/code-review` found a link queue that never drained after a failed first scan and an upper-case plural; CI and the production session found that the Conflicts tab hid files lost to a chosen winner, now fixed (every shared path is listed). Steps in A31, A33, A35, A36, A37. |
| 29 Nov | Batch 7 built from the backlog: O33 (carried over), O34 (B12), F7 (B13), F8, O35, O36, S3. Packages of batch 6 are in `archiv/FRONTA-6-davka.md`. |
| 29 Nov | B12 decided as recommended (variant 1): the Conflicts tab groups the files by the mod that wins them, with one WIN ALL n AGAINST ‹MOD› and one LOAD BEFORE per group. Code in the next batch (backlog). |
| 29 Nov | B14 decided, all as recommended: chapters as in section 3 of the plan, the look as in the preview, on a phone the side menu is a full block above the text, the current chapter shows its `##` and `###` sections. O33 can start. |
| 29 Nov | B13 decided as recommended (variant 1): AFTERLIFE shows leftover folders of the library in Settings with count and size, DELETE LEFTOVERS… asks once with the list and deletes. Code in the next batch (backlog). |
| 29 Nov | Batch 6 made and closed (`archiv/FRONTA-6-davka.md`), merged into the local `main` as 1.0.0-beta.5: S2, O29, O30, F6 in code (CI green), previews O31 and O32 for B12, B13, B14. The final check found no bugs; preview nits fixed. Old archives of batches 2 and 3 removed. |
| 29 Nov | Batch 6 built from the backlog: plural in log messages, links from the first-run setup, two refactors, faster move to Removed, three previews (B12, B13, B14) and the split of the guide (plan in `docs/plans/guide-split.md`). |
| 29 Nov | Decided: `UKOLY.md` and `FRONTA.md` in the repository are written in English; the backlog outside the repository stays Czech. |
| 29 Nov | Batch 5 closed and archived (`archiv/FRONTA-5-davka.md`): O28 is in `main` since beta.2, tried in A28; its leftover (links during the first-run setup) is package O29. |
| 29 Nov | D6 done: the Offline zip 1.0.0-beta.4 is on Nexus Mods. |
| 29 Nov | D1, D4 and D5 closed, the answers will not come: the commenter's screenshots and wishes (D1), the redscript log (D4) and the answer about "30 windows" (D5). The packages they would have refined are finished without them. |
