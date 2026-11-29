# Troubleshooting

## After a game update

When the game version or build changes, AFTERLIFE shows a **game updated** banner. Nothing is switched off, but JACK IN asks before a modded launch (**Launch anyway** or **Switch to Mods off**). Many mods, especially RED4ext plugins and CET, need their own update after a game patch:

1. check the core mods table and the authors' pages for versions that support the new build,
2. update them ([Updates](nexus-mods.md#updates)),
3. click **REVIEW** on the banner and apply.

## If something goes wrong

- **The game crashes after applying**: apply **Mods off** and test. If the game runs, switch half of your mods on, apply, test, and repeat. *Export list* helps you keep track.
- **Script mods stopped working**: **LIST & ORDER → ANALYZE REDSCRIPT ERROR** names the mods behind a failed script compilation and can switch them off ([Script mods did not load](apply-and-play.md#script-mods-did-not-load-redscript-error)).
- **An apply was interrupted** (crash, power cut): start AFTERLIFE; it offers **FINISH** or **RETURN TO PREVIOUS**.
- **Something looks wrong in the list**: **Refresh** (F5).
- **The game itself is damaged**: verify the game files in Steam, GOG Galaxy or Epic, then apply again.
- **Reporting a bug**: [GitHub Issues](https://github.com/silentbobcz/afterlife/issues) with *Copy diagnostics*, the exported list and, if possible, the log from `%LOCALAPPDATA%\AFTERLIFE\logs`. The logs are safe to attach: before a line is written, your Windows user name, the computer name, the folders of the game, the library and your profile, e-mail addresses and the secrets of download links are replaced by marks such as `<user>` and `<game>`.

More in the [FAQ](../FAQ.md).

Next: [Contents](../USER-GUIDE.md)
