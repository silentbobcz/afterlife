# Privacy

AFTERLIFE runs on your PC. It has **no telemetry, no analytics, no ads, no crash reporter and no self-updater**. The author receives nothing from it.

The optional [runtime log review](docs/diagnostics.md) reads RED4ext and Cyber Engine Tweaks logs locally. Only **Copy summary** copies the preview to the clipboard. It includes counts and may identify mods by public Nexus ID. It omits raw log lines, paths, package names and profile names.

## What goes over the internet

AFTERLIFE connects to Nexus Mods, only for features you use, and to GitHub to see whether a newer AFTERLIFE is out:

| When | Where | What is sent |
|---|---|---|
| You save a Nexus key, at start, and when you use Nexus features | `api.nexusmods.com` (REST v1 and GraphQL v2) | your API key or, after *Log in with Nexus Mods*, the access token of that login (as the request header Nexus requires) and the IDs of the mods, files and collections involved: key check, mod details and requirements, file lists, update checks, collection details. For a mod you added from a file on disk, the MD5 checksum of that archive, to find its page (the file itself is never uploaded) |
| You download a mod or a collection | the download servers Nexus Mods points to | a normal file download |
| Mod details are shown | the picture address Nexus gives for that mod | a normal image download (cached in the library afterwards) |
| At start (at most once a day, while the version check is on) and when you press **CHECK NOW** ([below](#checking-for-a-new-afterlife)) | `api.github.com` | a request for the list of AFTERLIFE releases, with the version of AFTERLIFE in the User-Agent; nothing about you, the game or your mods |
| You use *Log in with Nexus Mods* (only once Nexus Mods registered AFTERLIFE) | `users.nexusmods.com` and your browser | AFTERLIFE's client ID and a one-time PKCE challenge; you approve AFTERLIFE on the website, which sends a one-time code to a listener on your own PC (`127.0.0.1`), and AFTERLIFE swaps it for an access token and a refresh token. The refresh token is sent again only when the access token runs out |

Every request identifies itself as AFTERLIFE with its version, as Nexus Mods asks applications to do. Without a Nexus key and with **Tell me when a new version of AFTERLIFE is out** switched off, AFTERLIFE makes no network requests at all, except opening links in your browser when you click them and asking GitHub when you press **CHECK NOW** yourself.

Update checks for your mods run at start and then once an hour: one request for all mods, then file lists only for mods that changed. Mod details are cached for 7 days.

## Checking for a new AFTERLIFE

**Settings → 03 · Updates → Tell me when a new version of AFTERLIFE is out** is on by default in the full edition and off in AFTERLIFE Offline; the test build never checks. While it is on, AFTERLIFE asks GitHub for the list of its releases (`api.github.com/repos/silentbobcz/afterlife/releases`) at start, at most once in 24 hours, and again whenever you press **CHECK NOW**. What is sent: that request and the version of AFTERLIFE in its User-Agent header. Nothing about you, your game or your mods, no key and no token. GitHub sees your IP address, as with any web request; its [privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement) applies. AFTERLIFE only tells you a new version is out: it never downloads or installs anything. Switched off, no request is made unless you press **CHECK NOW**.

## What stays on your PC

- **Nexus API key or login tokens**: encrypted with Windows DPAPI for your Windows user, in `%APPDATA%\AFTERLIFE`. Only your Windows account can decrypt it. **Remove key** in Settings deletes it. You can also revoke it on nexusmods.com at any time.
- **Settings**: `%APPDATA%\AFTERLIFE`.
- **Library** (mods, profiles, history, downloads, cached pictures): the folder you chose.
- **Logs**: `%LOCALAPPDATA%\AFTERLIFE\logs` (errors always, the activity log only when you switch it on). They hold what AFTERLIFE did: mod and profile names, file paths inside the game, results. Before a line is written, your Windows user name, the computer name, the folders of the game, the library and your user profile, network shares, e-mail addresses and the key and expiry of a download link are replaced by marks such as `<user>` and `<game>`. Never your Nexus key. Logs stay on your PC until you send one yourself.
- **Copy diagnostics** puts a text on your clipboard; nothing is sent. Check it before you paste it anywhere public: it contains folder paths, which may include your Windows user name.

## Links

Clicking links (Nexus pages, GitHub, Sponsors, e-mail) opens them in your browser or mail app. What happens there is covered by those sites' own privacy policies, for example the [Nexus Mods privacy policy](https://help.nexusmods.com/article/19-privacy-policy).

## Removing everything

**Settings → Remove AFTERLIFE from this PC…** deletes the key and the settings, gives `nxm://` links back to the previous app and, if you tick it, deletes the library.

Questions: silentbob@silentbob.cz
