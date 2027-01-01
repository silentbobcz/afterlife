# Nexus Mods and collections

## Nexus Mods: key, downloads, updates

### Your key

AFTERLIFE uses your personal Nexus Mods API key. Get it on [nexusmods.com → Site preferences → API Keys](https://www.nexusmods.com/settings/api-keys) (*Personal API Key*), paste it in **Settings → Nexus Mods** and **SAVE KEY**. AFTERLIFE checks it and shows your account type. The key is stored encrypted for your Windows user; **Remove key** deletes it.

**LOG IN WITH NEXUS MODS** will replace the copy-paste once Nexus Mods has registered AFTERLIFE as an application: your browser opens, you approve AFTERLIFE on nexusmods.com, and the login comes back by itself. You can revoke it on nexusmods.com at any time.

### Mod Manager Download

Turn on *Open Mod Manager Download links in AFTERLIFE* in Settings. AFTERLIFE registers itself for `nxm://` links for your Windows user (the previous handler, for example Vortex, is remembered and given back when you turn it off). Then **Mod Manager Download** on any Cyberpunk 2077 mod page downloads the file straight into the library.

**GET NEW MODS** opens the Cyberpunk 2077 section on Nexus Mods. **Download history** lists everything downloaded through AFTERLIFE, with search; your full history is on the Nexus website.

### Updates

With a key, AFTERLIFE looks for newer versions when it starts and then every hour. It asks Nexus which mods changed and reads only those, core mods and the mods of the selected profile first. As a safety net every mod is also read in full once in a while (every 7 days by default), the mods taking turns so about the same number is read each day. **CHECK UPDATES** asks right away.

**Settings → Updates** has the switches: the check at start and the check every hour (separately; core mods are always checked), *check only the mods switched on in the selected profile*, the number of days between full reads (0 = never) and **Check every mod now…**.

**The request limit of Nexus Mods.** Nexus allows every key 20,000 requests a day and 500 an hour, for all programs that use the key together. AFTERLIFE knows the limit, stops a check a little before it so downloads still work, rests until the quota is back and then goes on by itself. Settings show what your choice of days costs for your library and warn when it is too often.

A candidate shows **UPDATE vX** in the list. In **MOD DETAILS**, compare the file IDs even when the version labels match. An author’s statement in the description can confirm support for your installed game. A name alone is a hint. **Unverified** also covers old or incomplete data. Changing profiles leaves the game version alone.

**CHECK UPDATE FILES** skips unsupported candidates. In a mixed batch, tick **Include unverified** to request those too. When every candidate is unverified, review the list and choose whether to continue. File requirements and game support are independent.

- **Premium accounts**: **UPDATE** downloads the new file directly. **UPDATE ALL (n)** shows which profiles will change before downloading eligible updates.
- **Free accounts**: Nexus allows downloads only through the website. **UPDATE** opens the mod-manager download page of the new file; click *Slow download* there and the file comes straight into AFTERLIFE (needs *Mod Manager Download* links on, see above; without them the files page opens and you can drop the downloaded file into the window). **UPDATE ALL (n)** opens these pages one after another: the next one opens when the previous file has arrived. The button then shows **UPDATES · n LEFT**; click it to skip one or stop.

### With Nexus Mods Premium

AFTERLIFE works with a free Nexus Mods account, and it is at its best with **Premium**, because Nexus allows direct downloads through its API only for Premium members:

| | Premium | Free account |
|---|---|---|
| **UPDATE** | downloads the new file directly | opens the download page; one click on *Slow download* |
| **UPDATE ALL** | review the profiles and download eligible updates | one page per file, then review and apply |
| **Collections** | the whole collection downloads by itself | one click on *Mod Manager Download* for each mod |
| **Download speed** | uncapped | capped by Nexus |

With a few hundred mods, direct downloads save a visit to the website for each file. Premium also supports the mod authors and the site that hosts their work. You can get it on [nexusmods.com](https://www.nexusmods.com/); AFTERLIFE itself stays free either way and locks nothing behind it.

### What an update does

An update keeps the mod’s position, on/off state and conflict choices in the profiles that receive it. Each profile keeps the versions you locked in it. If no profile changes, the new file can still be in the library. Recent versions stay available. Automatic cleanup only considers unused versions more than three releases behind the newest and skips protected packages.

After a direct update changes the selected, deployed profile, review the confirmation before writing to the game. Cancelling leaves the profile changes pending. After website downloads, check the results and use **APPLY** yourself. A page is counted only for the requested mod and file. **SKIP** moves to the next page and **STOP** ends the queue.

Turn on *Ask which profiles get the new version* in **Settings → Updates** to choose the profiles for a batch. Unticked profiles keep their versions and automatic cleanup is disabled. You can [change versions later](the-window.md#versions-and-profiles).

To skip a mod in this profile, use **LOCK VERSION** next to its version in **MOD DETAILS**. Check **TOOLS → VERSION LOCKS** before **UPDATE ALL**. A collection revision that would replace a locked version asks you to resolve the lock first. See [Version locks](the-window.md#version-locks) for how to unlock a mod or undo an unlock.

## Collections

**+ ADD COLLECTION** accepts a collection link (`https://next.nexusmods.com/…/collections/…` or `nxm://…/collections/…`). The preview shows:

- the curator, revision and size,
- every mod: **in library**, **other version in library**, **missing**, **outside Nexus (add by hand)**,
- optional mods you can tick,
- where to put it: a **new profile** (recommended) or the current profile.

**ADD COLLECTION** then downloads what is missing:

- **Premium**: one after another, directly.
- **Free**: AFTERLIFE opens the page of the next mod; click *Mod Manager Download* and it opens the following one by itself.

The collection window stays open while it downloads: one progress bar for the whole collection, the mod in progress, the state of every mod, **PAUSE** (stops after the current file) and **RESUME** (continues and retries failed ones). Closing the window does not stop the download.

In the library a collection is its own cyan block, with **Manage ›**, a count of mods on and a switch for the whole collection:

- **switching it on** offers to also switch on mods outside the collection that its mods need,
- **switching it off** offers to also switch off mods outside the collection (never core mods) that nothing else switched on needs any more.

Mods you add later stay outside the collection. Updating a collection can change which mods belong to it.

**Manage collection**:

- **Load order** is set by the collection and locked. **Unlock** lets you drag; **Reset to collection order** goes back.
- **Check for new revision** compares with the latest revision and shows what was added, removed and updated before you update. The current revision stays active until its replacements are ready and verified. If an import fails or you cancel the choice of files, use **RESUME** to retry. Check the profile before applying.
- **Remove** takes the collection out. Review what will go and what will stay. AFTERLIFE keeps versions still needed by another profile, another collection or a dependent mod.

Core mods are never changed by a collection: if the collection lists a core mod you already have, your version is used.

Next: [Settings and your data](settings-and-data.md)
