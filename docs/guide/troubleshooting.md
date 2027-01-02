# Troubleshooting

## After a game update

When the game version or build changes, AFTERLIFE shows a **game updated** banner. Nothing is switched off, but JACK IN asks before a modded launch (**Launch anyway** or **Switch to Mods off**). Many mods, especially RED4ext plugins and CET, need their own update after a game patch:

1. check the core mods table and the authors' pages for versions that support the new build,
2. update them ([Updates](nexus-mods.md#updates)),
3. click **REVIEW** on the banner and apply.

## Restore points

After a successful session, close the game and select the profile you played with. Finish any pending changes and resolve held-back mods first. Open **TOOLS → RESTORE POINTS**, choose **Save … as working**, name it and use **VERIFY AND SAVE**. This checks even disabled packages. A point records versions, switches, locks, order, file winners, edits, requirement exceptions and the game build. Shared packages count once towards the protected total.

[![Restore Points with Before update selected and 2.4 GB protected across two points](../../site/screenshots/restore-points-1224x688.png)](../../site/screenshots/restore-points-1224x688.png)

To go back, open **TOOLS → RESTORE POINTS**, pick the named point and choose **Check files and preview a new copy**. If files are missing or damaged, run [Library Doctor](#library-doctor) first. Check the game build, warnings and differences. **NAME COPY** lets you create a new profile with the saved setup. Review it before **APPLY CHANGES**. Your original profiles stay available. If you use **NEW PROFILE** to copy this restored setup, the copy keeps the saved archive order even if shared categories have changed.

**Forget this restore point** removes its protection. Files that nothing else needs may become eligible for cleanup. Forgetting the point does not delete any mod files.

Points refer to packages in this library. Keep an independent backup of the library and your saves. A point cannot recover a lost drive, roll back a game update or restore manual mods.

## Compare profiles

Select one of your profiles, click **COMPARE** beside **PROFILES** on the left, then pick a second profile. The comparison reads from the first profile to the second. For example, select your main playthrough first and your test profile second to see what the test changed. **Close** leaves both profiles untouched.

[![Main and Photo Mode differ in the version and lock for Haze, two other mods and the load order](../../site/screenshots/compare-profiles-1224x482.png)](../../site/screenshots/compare-profiles-1224x482.png)

To try some of the differences, use **CHOOSE CHANGES**. Each numbered mod brings its versions, on/off state, edits and lock. You can also select load order, conflict winners and requirement exceptions separately. Include the versions those choices rely on. Use **PREVIEW** to check the proposed changes, then **NAME COPY**. AFTERLIFE creates and selects a copy of the first profile. Review it before **APPLY CHANGES**.

## Library Doctor

If a mod is missing files or a restore point fails verification, open **TOOLS → LIBRARY DOCTOR**. The scan reads the files in every package. **HIDE** leaves it running. **Stop check** cancels the scan.

[![Library Doctor reports one missing archive and one changed file in Night Shift 3.5](../../site/screenshots/library-doctor-1224x522.png)](../../site/screenshots/library-doctor-1224x522.png)

1. Review the list of affected files. Click **CHOOSE REPAIR**, then select the damaged mod version.
2. Choose the original archive on your computer or use the copy in the library downloads if offered. The full edition can also offer the exact linked Nexus file. Premium downloads it directly. With a free account, use **Manual Download** on Nexus and **CHOOSE FILE** in AFTERLIFE.
3. If prompted, choose the original variant. Only matching contents can repair that package. Run the check again after a repair and review your profile before applying it.

Library Doctor checks the library. Use [Scan manual mods](adding-mods.md#scan-manual-mods) for files installed directly in the game.

## Crash Hunter

1. Back up your saves and reproduce the problem on a copy with the affected profile applied. Avoid overwriting your main save while mods are missing. Close the game and select **TOOLS → CRASH HUNTER → START TEST**.
2. **APPLY** the separate test profile and launch the game. Try the same steps each round. Close the game and reopen **CRASH HUNTER** to report whether the problem happened. The first round tests core mods and their requirements. Later rounds try recent changes first and narrow down the group while keeping dependencies together.
3. At the end use **SELECT PROFILE**, or use **Stop and return to my profile** during a test. Review the selected profile and **APPLY CHANGES** if prompted to finish returning. If the original was edited, the saved setup can return as a separate copy.

[![Crash Hunter round one with ten mods enabled and The issue did not happen selected](../../site/screenshots/crash-hunter-1224x612.png)](../../site/screenshots/crash-hunter-1224x612.png)

Manual mods stay in place. A crash with only core mods, inconsistent results or an interaction between mods can leave several suspects. Check the result before removing anything.

## If something goes wrong

- **The game crashes after applying** — try [Crash Hunter](#crash-hunter) or test **Mods off** to check whether the problem persists without managed mods.
- **Script mods stopped working**: **TOOLS → ANALYZE REDSCRIPT ERROR** names the mods behind a failed script compilation and can switch them off ([Script mods did not load](apply-and-play.md#script-mods-did-not-load-redscript-error)).
- **An apply was interrupted** (crash, power cut): start AFTERLIFE; it offers **FINISH** or **RETURN TO PREVIOUS**.
- **Something looks wrong in the list**: **Refresh** (F5).
- **The game itself is damaged**: verify the game files in Steam, GOG Galaxy or Epic, then apply again.
- **Reporting a bug**: [GitHub Issues](https://github.com/silentbobcz/afterlife/issues) with *Copy diagnostics*, the exported list and, if possible, the log from `%LOCALAPPDATA%\AFTERLIFE\logs`. Review logs before sharing them. Before a line is written, your Windows user name, the computer name, the folders of the game, the library and your profile, e-mail addresses and the secrets of download links are replaced by marks such as `<user>` and `<game>`.

More in the [FAQ](../FAQ.md).

Next: [Languages and translation credits](languages.md)
