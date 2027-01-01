# Checking files before APPLY

**MOD DETAILS** shows the game's executable version and whether there are expansion archives in `archive/pc/ep1`. Their presence says nothing about the account's entitlements. Choosing another profile keeps the same game installation. Open the version picker to compare file IDs, upload dates, support and profiles. Choosing a file affects just the selected profile. Version locks still apply.

**APPLY CHANGES** lists current and planned membership. A held-back file remains outside the planned selection. **Compare files**, when available, leaves APPLY and opens the first affected version picker. **Cancel** leaves pending choices in place. Check conflict winners to see whose actual files will be written.

## What counts as evidence

- The normal online page request reads the [Nexus modFiles fields](https://graphql.nexusmods.com/#query-modFiles) alongside page requirements. The update check uses the existing REST file list. Offline uses local information only. No extra service receives a list of installed mods.
- A confirmed mod ID and file ID identify a download. Neither a shared version label nor a similar name identifies a file. The first line of the author's description must give a clear patch statement. A matching patch gives **Supported**. An explicit exclusive patch or a requirement for a later patch can give **Unsupported**. Other patches, conflicting names and evidence over seven days old give **Unverified**. Support here concerns the game version only. The game has not been run.
- File tags sometimes run in the opposite direction to upload dates. Both tags and both dates appear for conflicting integer tags. Updates follow replacement links when the current file is known. The upload date alone cannot identify a replacement.
- Nexus page requirements cover the page. A failed or old response cannot establish an empty list. A disabled legacy list is ignored. As of 2027-01-01 the public schema supplied a numeric alert and no mapping from each file to a list of required file versions. AFTERLIFE does not turn a page match into a file match.
- A loose `.streamingsector` gets a warning with the target path. Packed sectors and script behavior remain unverified. AFTERLIFE cannot determine the player's position. Review location instructions before removal.

## Optional local file declarations

An author or curator can provide `file-requirements.json` in the library root, alongside `afterlife.db`. Review the source and date first. The following fictional example accepts either file 10 or 11 from mod 200. Additional inner lists are separate requirements.

```json
[
  {
    "for": {"modId": "100", "fileId": "5"},
    "source": "Author's release notes for file 5",
    "checkedAt": "2027-01-01T10:00:00Z",
    "requires": [[{"modId": "200", "fileId": "10"}, {"modId": "200", "fileId": "11"}]],
    "beforeRemoval": "Leave the building and make a separate save."
  }
]
```

All IDs are decimal strings. Omitting `requires` leaves requirements unknown. An empty outer list explicitly declares none for this file. Missing dates, duplicate target IDs, empty groups, unreadable files, links or declarations larger than 1 MiB invalidate the local list. Stale declarations keep their dated removal notes but cannot establish a match. Refresh after changing the file. The checks are advisory and never install or enable a dependency.

## Shared resources

Scan manual mods covers the entire `r6/depot` tree. Loose resources stay independent of adjacent mods. Even an identical manual file blocks adoption. **REPLACE** moves it to the library for safekeeping. Choose the conflict winner, apply, then disable the providers and apply again before restoring the original through **Scan manual mods**. Restoration is an explicit action.
