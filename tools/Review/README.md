# Maintaining translations

Use the [.NET 10 SDK](../../docs/BUILDING.md) at the repository root. Ask reviewers to send the [JSON worksheet](../../docs/guide/languages.md#review-a-translation). Treat it as untrusted data. Review only the JSON file. Never run a returned HTML file or a script.

## Adding interface text

Keep one record per exact English source in `src/Afterlife.Core/Localization/catalog.json`. Use a stable, unique ID, the English `Source` and a short `Context` naming the window or feature. Include the same ID in each language file. In XAML use `{loc:Tr id}` with the app localization namespace. In C# use `I18n.Text("…")` or `I18n.Format($"…{name}…")`. Store the composite template with numbered fields such as `{0}` for the latter. Keep punctuation and spaces that separate adjacent pieces. Prefer whole sentences, especially for warnings.

Keep paths, command parameters, IDs, filter patterns, API fields, third-party notices and content supplied by users or services out of translation lookups. Labels must never select an operation or identify a stored record. Run the catalog tests and inspect first launch, settings, the footer and affected dialogs, including a long translation and right-to-left text.

Counts go through `Plural.Of` or `Plural.Word`. Czech needs one form for 2 to 4 and another from 5 up, so `counted.json` holds both for every counted word. Add an entry there when a new counted word appears in the code. The review worksheet does not include this file.

## Check and apply

Start with a clean checkout. For a French worksheet run:

```sh
dotnet run --project tools/Review -- check fr path/to/AFTERLIFE-fr-review.json
dotnet run --project tools/Review -- apply fr path/to/AFTERLIFE-fr-review.json
git diff -- src/Afterlife.Core/Localization/fr.json
dotnet test tests/Afterlife.Tests
```

**check** verifies the language you selected, the schema, all IDs, the English text, contexts and current translations. Every change must preserve the format tokens, line breaks, tabs and boundary whitespace. If the language changed since export, request a fresh worksheet or reconcile suggestions by ID with the current wording. English suggestions are check-only. Edit the English sources and update the catalog for those.

**apply** repeats the checks and replaces the selected translation file only after the whole worksheet passes. It applies every changed proposal. The **Checked** boxes help volunteers track progress. They confer no approval. Inspect the changes in context, especially destructive actions and warnings. Review the diff before committing, and discard any unwanted edits. A new build is required to see changes in the app.

## Give credit and confirm a human review

Edit [languages.json](../../src/Afterlife.Core/Localization/languages.json) by hand. Add each consenting contributor’s chosen public name as a separate string in the language’s `Credits` array. Keep previous credits. Never copy email addresses or add names without permission.

Leave `Reviewed` false for every translation until the maintainer explicitly confirms that a person has reviewed the entire language. Only then change it to true to remove **AI TRANSLATE**. Restore false if unreviewed AI text is added later. English is the original. The worksheet cannot modify these fields.

## Add a language

1. Under `src/Afterlife.Core/Localization`, add a unique BCP 47 code, native name, `"Reviewed": false` and `"Credits": []` in `languages.json`. Use a language code such as `nl` and the corresponding filename `nl.json`.
2. Fill the new JSON object with every ID from `catalog.json`, mapping each to translated text. Keep every placeholder and formatting marker. The build embeds all JSON files automatically.
3. Check how the panel presents the new language, including the flag, font coverage and writing direction. Test both editions and the entire export, edit and import cycle.

After changing language metadata run these commands to refresh the guide in the repository and verify the site. Each normal website build also reads the current metadata. No deployment is involved.

```sh
cd site
npm ci
node build.mjs --sync-credits
npm run build
```
