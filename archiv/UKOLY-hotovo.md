# AFTERLIFE: vyřízené úkoly (archiv)

Starší řádky z oddílu Hotovo v `UKOLY.md`. Jen archiv; co platí dál, je v `CLAUDE.md` a `docs/HOW-IT-WORKS.md`.

| Kdy | Co |
|---|---|
| 23. 11. | Čtvrtá dávka vyrobena a sloučena do `main`: návrh kategorie NEW (B10), přesun knihovny (A23), rozbor chyby redscriptu bez okna a náhled okna (B11), fronta stránek pro účty zdarma u IMPORT ORDER (A24), počítadlo „pracuji“ a sdílený klient HTTP, texty (A25). Zbývá O24 po B11. |
| 23. 11. | A21 schváleno: úvodní stránka webu se dvěma edicemi a oddíl Updating AFTERLIFE v návodu. D3 hotovo: Offline zip 1.0.0-beta.1 a nový popis jsou na Nexus Mods. |
| 23. 11. | Opraveno v `main` (`2317e5b`): volitelný požadavek z Nexusu se pozná podle slova „optional“ kdekoli v poznámce, RedFileSystem už nehlásí „missing: RedData“. Ve hře neověřeno, přijde s dalším sestavením. |
| 23. 11. | **1.0.0-beta.1 vydána** (C8, C11): sloučeno vše včetně lišty se zaškrtnutými mody a nabídky LIST & ORDER, tag `v1.0.0-beta.1`, vydání má instalátor a zip plné edice a Offline zip. Třetí dávka fronty je uzavřená a v archivu. |
| 23. 11. | A18 (lišta APPLY při zaškrtnutých modech), A19 (nabídka LIST & ORDER) a A20 (instalátor) zkontrolovány a schváleny. Instalátor ani odinstalátor nemažou knihovnu ani nastavení; ověřeno i zkušební instalací a odinstalací. |
| 23. 11. | A15 (dialog při vypnutí modu), A16 (export a import load listu) a A17 (odkaz na web v patičce, doplněný rychlý návod) schváleny. A15 a A16 jsou v `main`, A17 ve větvi vydání. |
| 23. 11. | O20, O18 a O19 hotové ve větvi `beta1-release`: workflow vyrábí instalátor a zip plné edice a Offline zip; README, návod, FAQ a web říkají, co se kde stahuje; nový oddíl Updating AFTERLIFE. Nainstalovaná kopie nenabízí knihovnu ve vlastní složce. Zkouší se v A20 a A21. |
| 23. 11. | D2: doména afterlife.silentbob.cz je připojená a web na ní odpovídá (u některých poskytovatelů se adresa ještě šíří). |
| 23. 11. | B9 schváleno: pod seznamem zůstává REFRESH, CHECK UPDATES a UPDATE ALL, čtyři občasná tlačítka jsou v nabídce LIST & ORDER (náhled `docs/previews/tools-menu.html`). V kódu, zkouší se v A19. |
| 22. 11. | B7: vybrána varianta B (fialová) a dlouhý popisek; O16 je v kódu a zkontrolované, zkouší se v A14. O14 a O16 sloučeny do `main`. |
| 22. 11. | O14: návrh formátu load listu hotový (`docs/previews/load-list-format.md`), čeká na B6. |
| 22. 11. | Dva nové nápady zapsané do fronty: export a import load listu (O14 návrh formátu, O15 kód) a jiná barva a popisek tlačítek FILTERS a SORT (O16). |
| 22. 11. | Výroba jedním vláknem: O10 (náhled), O11 (volné pořadí v kódu), O12 (klávesy, LOAD BEFORE) a návrh textů O13 hotové a zkontrolované; sestavení a 335 testů sloučeno do `main`. Kontrola opravila tři věci (text v náhledu, kolizi názvu testů, nepřeložitelnou vsuvku). |
| 22. 11. | C9: nové mody při volném pořadí padají na konec MODS (bez kategorie). Aktualizace drží místo staré verze. |
| 22. 11. | Vyzkoušeno na sestavení `34f6b02`: A4, A5, A6, A9, A10 a A11 v pořádku. A3 v pořádku, ale logika dialogu při vypnutí modu není srozumitelná: texty se přepíšou (balík O13). A2: historie stahování v pořádku, Scan manual mods je krátké (zůstává otevřené). A7: čekal jsi ruční pořadí uvnitř MODS a kategorií; to je O10 až O12. |
| 22. 11. | B3 schváleno, O8 hotové a zkontrolované (bez nálezu): nastavení se záložkami vlevo je v kódu, zkouší se v A10. Instalátor (O9) je zrušený a jeho zkušební výroba vrácená. |
| 22. 11. | Balení: zůstává složka v zipu, k jednomu samorozbalovacímu exe se nevracíme. Samostatný instalátor se dělat nebude (zrušeno 22. 11.). |
| 22. 11. | C3 a C7: vše sloučeno do `main`, verze 1.0.0-beta.1. První dávka fronty je uzavřená a v archivu. Vydání čeká na tvůj tag (C8). |
| 22. 11. | Kontrola náhledu nastavení (O7): odpovídá aplikaci, všechny volby mají místo, texty sedí s tím, co je v kódu. Rozhodnutí je dál tvoje (B3). |
| 22. 11. | Logy: uživatelské jméno, název počítače, složky a tajné části odkazů se před zápisem nahrazují značkami. |
| 21. 11. | O7: náhled nastavení se záložkami vlevo je hotový, posuzuješ ho v B3. |
| 21. 11. | Pojistka limitu Nexusu hotová: aplikace zná limit, zastaví se před ním, počká a pokračuje sama; nastavení varuje před příliš častou plnou kontrolou. 313 testů. |
| 21. 11. | F3 hotové: kontrola aktualizací bez stropu 60, plné čtení každého modu jednou za N dní, volby v nastavení. 309 testů, překlad obou edic. |
| 21. 11. | C6: nastavení se přestaví celé, se záložkami vlevo. Nejdřív náhled (O7, B3), pak kód (O8). Volby z F3 jsou do té doby v prostém oddílu UPDATES. |
| 21. 11. | C4: kontrola aktualizací bude bez stropu 60, zapnuté a core mody první, tlačítko přes rozdíly, přepínač kontroly při startu a plné přečtení každého modu jednou za N dní (N v nastavení). Zadání je v balíku F3. |
| 21. 11. | A1: v maximalizovaném okně alpha.9 hlavní seznam vyplní šířku i výšku, chyba v něm není. Pisatelovo „nezvětší se“ nejspíš míří na překryvná okna (opravuje O1); potvrdí to jeho snímek (D1). |
| 21. 11. | Fronta a úkoly jsou v repozitáři (`FRONTA.md`, `UKOLY.md`), aby je našla všechna vlákna i počítač doma. Dokumenty v Claude Docs už se nevedou. |
| 21. 11. | F2 hotové: řazení jen pro zobrazení a přepínač virtualizace. Kontrola O1, O2, O4 a O6 bez nálezu. 303 testů, překlad obou edic. |
| 21. 11. | F1 a O6 hotové: propojení modů ze ZIPů s Nexusem, z detailu modu i z nastavení. |
| 21. 11. | B1 a B2: zůstává dnešní vzhled s panelem filtrů (O4). Přestavba celého okna (W1, W2, W3) a styl MUTED jsou odložené jako alternativy. |
| 21. 11. | C2: nic se nesestavuje, dokud neřekneš; testy si vlákna pouštějí sama. |
| 21. 11. | C1 a C5: do pracovních větví na GitHubu se zapisuje průběžně. |
| 21. 11. | Rozbor komentáře z Nexus Mods proti kódu a anglické otázky pro pisatele. |
| 23. 11. | B8 schváleno: při zaškrtnutí modů se vymění jen řada malých tlačítek, stavový řádek a APPLY zůstávají (náhled `docs/previews/bulk-bar.html`). V kódu (O21), zkouší se v A18. |
| 23. 11. | Web má adresu afterlife.silentbob.cz: aplikace (patička, About, rychlý návod), README, návod a changelog odkazují jen na ni. |
| 23. 11. | Rozhodnuto: na GitHubu se vydává plná edice (instalátor a zip) a vedle ní Offline zip, který jde na Nexus Mods; na Nexusu zůstává jen Offline. Instalátor jen pro plnou edici. |
| 23. 11. | C10: web s návodem běží na Cloudflare Pages a obnovuje se po každé změně v `main`. |
| 23. 11. | O15 (export a import load listu) a O17 (nový dialog při vypnutí modu) hotové a zkontrolované; druhá dávka fronty je uzavřená a v archivu. |
| 23. 11. | Vyzkoušeno na pracovní verzi `1c1256e`: A2, A7, A8, A13 (volné pořadí modů) a A14 (fialová tlačítka) v pořádku. A12 (web a dokumentace): bez výhrad. |
| 23. 11. | Schváleno: B4 (náhled volného pořadí), B5 (texty dialogu při vypnutí modu) a B6 (formát load listu). |
| 24 Nov | **1.0.0-beta.2 released**: tag `v1.0.0-beta.2`. Against beta.1: the NEW block, the redscript error window, moving the library, one window with Mod Manager Download (O28, not tried on Windows, A28) and a fix of the update check at start. |
| 23 Nov | A23 closed without a trial (owner's decision): moving the library (MOVE… in Settings) stays in the app, covered by tests, not verified in the window or on a real library. |
| 23 Nov | Tried on test build `380579e`: A22 (RedFileSystem no longer reports a missing RedData), A25 (new labels and messages), A26 (redscript error window) and A27 (NEW block) are fine. |
| 23 Nov | Batch 4 closed, all in `main`: the redscript error window (O24) and the NEW block (O27). |
| 23 Nov | B10 decided: the NEW block is on top by default, can be moved among the blocks, and a mod in it loads where NEW stands; no switch in Settings (MOVE ALL TO MODS for those who do not want it). |
| 23 Nov | B11 approved as recommended: ANALYZE REDSCRIPT ERROR is the first row of the LIST & ORDER menu; the log is read by itself after the return from the game and at start, only when it is newer than the last one handled. |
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
| 29 Nov | 1.0.0-beta.9 released on GitHub (owner's "vydej"). Offline zip, Nexus texts and the forum reply in `D:/_AI/afterlife/AFTERLIFE-1.0.0-beta.9-Nexus`. |
| 29 Nov | Batch 10 made and closed (`archiv/FRONTA-10-davka.md`), merged into the local `main` as 1.0.0-beta.9: F12, O45, S5; CI green (623 tests). The final check found three texts that still said the load order decides conflicts; fixed. Steps in A45; A40 cancelled (LOAD BEFORE left the Conflicts tab). |
| 29 Nov | C14 decided: no translation for now; the reply on Nexus says it is not planned. C15 decided as recommended: a mod grabbed during DELETE EVERYWHERE comes back to the profiles as it was. |
| 29 Nov | 1.0.0-beta.8 released on GitHub (owner's "vydej"); the release notes also carry beta.5–7. Offline zip and Nexus texts in `D:/_AI/afterlife/AFTERLIFE-1.0.0-beta.8-Nexus`; a test build of the same commit is in `D:/_AI/afterlife/sestaveni/AFTERLIFE`. A24–A44 can be tried; A33 and A41 are on the web now. |
| 29 Nov | Batch 9 made and closed (`archiv/FRONTA-9-davka.md`), merged into the local `main` as 1.0.0-beta.8: F11, O40, O41, O42, O43, O44; CI green (617 tests). The final check found a FOMOD regression for collection choices and a misplaced PRIVACY paragraph; both fixed. Steps in A38, A41–A44; the open question is C15. |
| 29 Nov | O44 added to batch 9 (owner's order): AFTERLIFE checks GitHub for a newer version, a switch (on in the full edition, off in Offline) and CHECK NOW in Settings, a mark next to CORE MODS. |
| 29 Nov | O43 (the FOMOD report from Nexus) added to batch 9; the translation wish is C14. |
| 29 Nov | C12 and C13 decided as recommended: `main` goes to GitHub only with a release ("vydej"), so the claim marks hold only for sessions on this PC; the leftover-folder hint stays as it is. |
| 29 Nov | Batch 9 built from the backlog: F11, O40, O41, O42. |
| 29 Nov | Batch 8 made and closed (`archiv/FRONTA-8-davka.md`), merged into the local `main` as 1.0.0-beta.7: F9, F10, O37, O38, S4, O39; CI green (559 tests). The final check found that a refused delete stopped the other deletes, that links were lost when a move failed unexpectedly, and junction tests that could pass without a junction; all fixed. Steps in A38–A41. C13 stays open. |
| 29 Nov | Batch 8 built from the backlog: F9, F10, O37, O38, S4, O39; the question about the leftover-folder hint is C13. |
| 13 Dec | 1.0.0-beta.10 released on GitHub (owner's "vydej"). Offline zip, Nexus texts and the forum reply in `D:/_AI/afterlife/AFTERLIFE-1.0.0-beta.10-Nexus`; the full edition is unpacked over the test build `D:/_AI/afterlife/sestaveni/AFTERLIFE`. A46, A47 and A44 can be tried. |
| 13 Dec | Batch 11 made and closed (`archiv/FRONTA-11-davka.md`), merged into the local `main` as 1.0.0-beta.10: F13, O46, S6, O47, F14; CI green (649 tests). The final check found no blocking bug and fixed one (UPDATE ALL listed another profile's old version as not updated); five smaller findings went to the backlog. Steps in A46, A47 and A44 (step 4). |
| 13 Dec | Batch 11 built from the backlog: F13, O46, S6, O47, F14 and F-check. B15 decided: for now only a setting (an update changes every profile, default, or only the active one) = F14; choosing an older version per mod and "Remove from this profile" go to the backlog for Wednesday 16 Dec. |
| 16 Dec | Batch 12 made and closed (`archiv/FRONTA-12-davka.md`), merged into the local `main` as 1.0.0-beta.11: O48, F15, O49, O50; CI green (673 tests). The final check found no way to delete a version in use and fixed two bugs. O51 went to batch 13. |
| 16 Dec | Batch 12 built from the backlog: O48, F15, O49, O50, O51 and F-check. The backlog is empty. |
