# AFTERLIFE: what waits for you

Last change: 2 January 2027. When you settle something, write the number of the item (for example "A28 done" or "B12 variant 1") in any session. Written in English from 29 November 2026 (owner's decision), except the columns "Co mám udělat" and "Co mám rozhodnout", which are Czech (owner's decision, 29 November); the backlog `ZASOBNIK.md` outside the repository stays Czech.
Next free numbers: A53 B17 C16 D8 · packages S7 O52 F20

**[AFTERLIFE 1.4.0](https://github.com/silentbobcz/afterlife/releases/tag/v1.4.0)** adds Czech, restarts by itself after a language change and brings English back with RESET TO ENGLISH. All 17 translations keep the AI TRANSLATE mark until a person reviews them. Both editions use the existing library and settings.

**Nexus Mods** Upload only `AFTERLIFE-Offline-1.4.0-win-x64.zip` from the 1.4.0 release. The login button stays hidden until the Client ID arrives (D7).

**Queue** No active batch. The backlog stays outside the repository.

## A. Try

Only what normal use would not show and a model cannot check itself. Everything else is tried by using the program; write when something is wrong.

| # | What | Where | Co mám udělat | State |
|---|---|---|---|---|
| A52 | Interrupted website update and a locked second profile | 1.0.2 full edition → MOD DETAILS → LOCK VERSION, then UPDATE ALL on a free Nexus account | 1. V kopii profilu zamkni mod, v původním spusť aktualizaci více modů přes web. 2. První stránku přeskoč a její stažení dokonči opožděně. 3. Zkontroluj, že další stránka dál čeká, kopie má starou verzi a hra se bez APPLY nezměnila. | ☐ waits for a free account |
| A50 | Old versions stay in the library after an update; DELETE OLD VERSIONS in Settings | 1.0.2 full edition → MODS, MOD DETAILS, Settings → 03 Updates; „Ask which profiles get the new version“ (dřív „Change it only in the selected profile“) off | 1. Dej u nějakého modu UPDATE: hláška končí „the old version stays in the library“, řádek dostane značku 2 VERSIONS a v MOD DETAILS jde vybrat stará verze (APPLY ji vrátí do hry). 2. Settings → 03 Updates → OLD VERSIONS IN THE LIBRARY ukazuje počet a velikost starých verzí; DELETE OLD VERSIONS… vypíše seznam a po potvrzení je smaže, značka 2 VERSIONS zmizí. 3. Po startu se už sám neptá na OLD VERSIONS IN THE LIBRARY. Napiš, co je oříznuté nebo se chová jinak. | ☐ waits for you |
| A49 | A version for each profile, REMOVE FROM THIS PROFILE (O51, the case of RyzhikID) | 1.0.2 full edition → MODS and MOD DETAILS; two profiles with the same mod and its translation, Settings → 03 Updates → „Ask which profiles get the new version“ (dřív „Change it only in the selected profile“) on | 1. V profilu 1 dej u modu UPDATE: je to jeden řádek se značkou 2 VERSIONS a profil 2 má dál starou verzi. V profilu 2 klikni na 2 VERSIONS, vyber novou, APPLY; pak zpátky starou, APPLY. 2. V profilu 1 označ překlad → REMOVE FROM THIS PROFILE → APPLY: ze hry zmizí, v profilu 2 zůstane. Dole v NOT IN THIS PROFILE ho ADD vrátí vypnutý. 3. DELETE EVERYWHERE jen otevři: vypíše obě verze a jejich profily; dej Cancel. Napiš, co je oříznuté nebo se chová jinak. | ☐ waits for you |
| A37 | Removing and restoring manual mods never loses a file (with A32) | 1.0.2 full edition → TOOLS → SCAN MANUAL MODS → Removed list; library on the same disk as the game | 1. Odeber velký ručně instalovaný mod (několik GB) a obnov ho: všechny soubory jsou zpátky a trvá to vteřiny. 2. Odeber jeden soubor, vlož do hry jiný se stejným názvem a obnov: AFTERLIFE ho přeskočí, tvůj soubor nechá a dávka zůstane v seznamu. | ☐ waits for you |
| A31 | A link clicked during the first-run setup (O29) | 1.0.2 full edition, fresh settings (rename the folder `%APPDATA%\AFTERLIFE` first and rename it back afterwards) | 1. Dokud je otevřený panel SET UP AFTERLIFE, klikni na nexusmods.com u nějakého modu na Mod Manager Download. 2. Vyplň složky a platný klíč k Nexusu a stiskni Start. 3. Po zavření panelu je ve spodním řádku „Downloading …“ a mod přijde do NEW. Totéž s neplatným klíčem (např. „abc“): hláška začne „The Nexus key was not saved: <důvod>.“, pokračuje prosbou o klíč a otevře se Nastavení. Při běžném startu klikni na Mod Manager Download ještě během skenování: po „Ready“ přijde „Downloading …“ a nic ho nepřepíše. | ☐ waits for you |
| A24 | Import of a load list with a free account | 1.0.2 full edition → LIST & ORDER → IMPORT ORDER | Jen když máš po ruce účet na Nexusu bez Premium: 1. Načti seznam pořadí, ve kterém chybí mod se souborem z Nexusu. 2. Klikni na „Get from Nexus, page by page“ a na stránce na Mod Manager Download. 3. Po posledním souboru klikni na LOAD THE LIST AGAIN. Napiš, kde se to zaseklo. | ☐ waits for you |
| A29 | Login through Nexus Mods (OAuth) | When the Client ID arrives (D7): Settings → Nexus Mods → LOG IN WITH NEXUS MODS | 1. Klikni na tlačítko a v prohlížeči AFTERLIFE povol. 2. Záložka prohlížeče napíše, že je AFTERLIFE přihlášený; Nastavení ukáže tvoje jméno a Premium. 3. Stáhni jeden mod a spusť kontrolu aktualizací. 4. Na nexusmods.com (API Access) AFTERLIFE odeber a spusť ho znovu: ukáže „no key“ a chce nové přihlášení. Napiš, kde se to zaseklo. | ☐ waits for D7 |

## D. Deliver

| # | What | Where to get it | State |
|---|---|---|---|
| D7 | Client ID for OAuth from Nexus Mods | The answer of Nexus support to the e-mail of 25 November (thread "Application registration… AFTERLIFE"). Paste the ID into a session working on AFTERLIFE; it goes into `NexusOAuth.cs` and the login button appears for everyone. The return address they should register: `http://127.0.0.1:47213/callback`. | ☐ waits for Nexus |

## Queue for the models

No batch is running.

## Done

Older rows are in [archiv/UKOLY-hotovo.md](archiv/UKOLY-hotovo.md) (Czech).

| When | What |
|---|---|
| 19 Dec | Version 1.0.1 keeps a locked package across off/on and restart, and retains restored order in a new copy. |
| 19 Dec | Stable 1.0.0. Sidebar TOOLS, COMPARE beside PROFILES and immediate UNLOCK. Review fixes cover locked dependencies, preserved exceptions and archive order. 756 tests passed. |
| 19 Dec | Batch 14 closed locally as 1.0.0 for testing. F16–F19 added five tools and fixed deployment, library, collection, FIXER and update issues. 750 tests passed. No public release. |
| 17 Dec | A51 done (tried by the owner): an update asks which profiles get the new version. Released as 1.0.0-beta.13; the review fixed three findings, one small one is in the backlog. |
| 16 Dec | Section A sorted on the owner's request (only what normal use does not show): closed without a separate try A28, A30, A33, A35, A36, A38, A39, A41–A48; A32 merged into A37. They stay unverified by hand; the texts are in git. |
| 16 Dec | Batch 13 made and closed (`archiv/FRONTA-13-davka.md`), merged into the local `main` as 1.0.0-beta.12: O51; CI green (692 tests). The final check found no way to delete a version in use; ten smaller findings fixed. Steps in A49. |
| 16 Dec | B16 decided as recommended (1a 2a 3a 4a): a version drop-down under the mod name, removed mods in a folded section at the end of the list, unused old versions are offered for deletion and "Keep them" is remembered, DELETE EVERYWHERE deletes all versions. |
