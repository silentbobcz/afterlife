# Troubleshooting

## After a game update

When the game version or build changes, AFTERLIFE shows a **game updated** banner. Nothing is switched off, but JACK IN asks before a modded launch (**Launch anyway** or **Switch to Mods off**). Many mods, especially RED4ext plugins and CET, need their own update after a game patch:

1. check the core mods table and the authors' pages for versions that support the new build,
2. update them ([Updates](nexus-mods.md#updates)),
3. click **REVIEW** on the banner and apply.

## Restore points

After a successful game session, keep the applied profile selected. Open **LIST & ORDER → RESTORE POINTS**, choose **Save … as working**, name it and use **VERIFY AND SAVE**. This checks even disabled packages. A point records versions, switches, locks, order, file winners, edits, requirement exceptions and the game build. Shared packages count once towards the protected total.

Choose the point and **Check files and preview a new copy**. Review the warnings and differences, name the copy and check it before **APPLY**. The original profiles remain available. **Forget this restore point** releases its protection for future cleanup.

Points refer to packages in this library. Keep an independent backup of the library and your saves. A point cannot recover a lost drive, roll back a game update or restore manual mods.

## Compare profiles

Select the profile to start from. In **LIST & ORDER → COMPARE PROFILES**, pick another profile. Read the differences from left to right, then use **CHOOSE CHANGES**. Pick the mods to bring over and choose order, conflict winners and exceptions separately. **PREVIEW** checks the planned copy. Creating it selects a new profile and leaves the game untouched until **APPLY**.

## Library Doctor

Open **LIST & ORDER → LIBRARY DOCTOR** for a full check. Large libraries can take time. **Stop check** cancels the scan. If files are missing or changed, choose a package and provide its original archive. The full edition can also offer the exact linked Nexus file if available. Free accounts download it on the website. Use the same installer options and variant. A different version cannot substitute for missing files. Run the check again after a repair.

## Crash Hunter

1. Reproduce the problem with the affected profile applied. Back up your saves and test on a copy. Close the game and select **LIST & ORDER → CRASH HUNTER → START TEST**.
2. **APPLY** the separate test profile and launch the game. Try the same steps each round. Close the game and reopen **CRASH HUNTER** to report whether the problem happened. The first round tests core mods and their requirements. Later rounds narrow the group while keeping dependencies together.
3. At the end, or after **Stop and return to my profile**, review the selected profile and **APPLY** it to finish returning. If the original was edited, the saved setup can return as a separate copy.

Manual mods stay in place. A crash with only core mods, inconsistent results or an interaction between mods can leave several suspects. Check the result before removing anything.

## If something goes wrong

- **The game crashes after applying** — try [Crash Hunter](#crash-hunter) or test **Mods off** to check whether the problem persists without managed mods.
- **Script mods stopped working**: **LIST & ORDER → ANALYZE REDSCRIPT ERROR** names the mods behind a failed script compilation and can switch them off ([Script mods did not load](apply-and-play.md#script-mods-did-not-load-redscript-error)).
- **An apply was interrupted** (crash, power cut): start AFTERLIFE; it offers **FINISH** or **RETURN TO PREVIOUS**.
- **Something looks wrong in the list**: **Refresh** (F5).
- **The game itself is damaged**: verify the game files in Steam, GOG Galaxy or Epic, then apply again.
- **Reporting a bug**: [GitHub Issues](https://github.com/silentbobcz/afterlife/issues) with *Copy diagnostics*, the exported list and, if possible, the log from `%LOCALAPPDATA%\AFTERLIFE\logs`. The logs are safe to attach: before a line is written, your Windows user name, the computer name, the folders of the game, the library and your profile, e-mail addresses and the secrets of download links are replaced by marks such as `<user>` and `<game>`.

More in the [FAQ](../FAQ.md).

Next: [Contents](../USER-GUIDE.md)
