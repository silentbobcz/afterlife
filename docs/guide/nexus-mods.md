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

A mod with a newer version shows **UPDATE vX** in the list and an UPDATE line in its details.

- **Premium accounts**: **UPDATE** downloads the new file directly. **UPDATE ALL (n)** does it for every mod with an update, after one question.
- **Free accounts**: Nexus allows downloads only through the website. **UPDATE** opens the mod-manager download page of the new file; click *Slow download* there and the file comes straight into AFTERLIFE (needs *Mod Manager Download* links on, see above; without them the files page opens and you can drop the downloaded file into the window). **UPDATE ALL (n)** opens these pages one after another: the next one opens when the previous file has arrived. The button then shows **UPDATES · n LEFT**; click it to skip one or stop.

### With Nexus Mods Premium

AFTERLIFE works with a free Nexus Mods account, and it is at its best with **Premium**, because Nexus allows direct downloads through its API only for Premium members:

| | Premium | Free account |
|---|---|---|
| **UPDATE** | downloads the new file directly | opens the download page; one click on *Slow download* |
| **UPDATE ALL** | one question, then every update downloads and installs by itself | opens the pages one after another; one click for each mod |
| **Collections** | the whole collection downloads by itself | one click on *Mod Manager Download* for each mod |
| **Download speed** | uncapped | capped by Nexus |

With a few hundred mods the difference is one click instead of a few hundred. Premium also supports the mod authors and the site that hosts their work. You can get it on [nexusmods.com](https://www.nexusmods.com/); AFTERLIFE itself stays free either way and locks nothing behind it.

### What an update does

An update replaces the old version completely: the new one takes its place in every profile (same position, on or off as before), in its collections and category and as the winner of its file conflicts. When the profile is the one in the game, AFTERLIFE applies right away. UPDATE ALL and REPLACE ALL apply once at the end. The old version stays in the library, so a profile can go back to it: an update keeps the last 3 versions before the newest one and deletes only what is further back and what nothing uses.

With *Ask which profiles get the new version* in **Settings → Updates** an update changes only the selected profile. When other profiles use the old version too, AFTERLIFE asks first: **WHICH PROFILES GET THE UPDATE?** lists them with the version each has, only the selected one is ticked, and the profiles you leave unticked keep the old version. UPDATE ALL and REPLACE ALL ask once for all their mods. An update then deletes no old version at all, and you can [choose the version for each profile](the-window.md#versions-and-profiles) later.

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

Mods you add later stay outside the collection; the collection always matches the curator's version on Nexus.

**Manage collection**:

- **Load order** is set by the collection and locked. **Unlock** lets you drag; **Reset to collection order** goes back.
- **Check for new revision** compares with the latest revision and shows what was added, removed and updated before you update.
- **Remove** takes the collection out. Mods that another collection, another mod or your own profile still needs are kept; the window lists what goes and what stays and why.

Core mods are never changed by a collection: if the collection lists a core mod you already have, your version is used.

Next: [Settings and your data](settings-and-data.md)
