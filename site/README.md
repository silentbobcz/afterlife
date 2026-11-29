# The AFTERLIFE guide website

A small static site made from the Markdown files of this repository, so the guide on the web is always the guide in the
repository: the guide (`docs/USER-GUIDE.md` is its contents, `docs/guide/*.md` its chapters), `docs/FAQ.md`, `PRIVACY.md`
and `CHANGELOG.md`. The start page is `home.md` in this folder.

```
cd site
npm ci
npm run build
```

The result is `site/dist` (not committed). Open `dist/index.html` in a browser to look at it.

## Search

The guide chapters and the FAQ can be searched from a field at the top of the guide's side menu and on the contents
page. `npm run build` runs [Pagefind](https://pagefind.app) on `dist` after `build.mjs`: it indexes only the main text
marked `data-pagefind-body` (the chapters and `faq.html`; the start page, changelog, privacy page and `guide-all.html`
stay out) and writes the index and Pagefind's own search UI to `dist/pagefind`, before `check-links.mjs` checks the
links. Search needs the site served over HTTP (Cloudflare Pages, or locally `npx pagefind --site dist --serve`); a page
opened from the disk (`file:`) cannot load the index, so the field stays hidden there. The look of the field comes from
the tokens in `style.css`.

## Third-party software

The site is built with [marked](https://github.com/markedjs/marked) (MIT) and searched with
[Pagefind](https://github.com/Pagefind/pagefind) (MIT). The fonts Chakra Petch and JetBrains Mono are under the SIL Open
Font License (`OFL-*.txt` next to them in `dist/assets`).

## Cloudflare Pages

Connect the repository and set:

| Setting | Value |
|---|---|
| Production branch | `main` |
| Root directory | `site` |
| Build command | `npm ci && npm run build` |
| Build output directory | `dist` |

Every push to `main` then publishes the site again. To change a text, edit the Markdown file; to change the look, edit
`style.css` (colours and fonts are the tokens of the app in `src/Afterlife.App/App.xaml`). Screenshots of the app live in
`screenshots/` (name with the size, `library-1664x1070.png`) and are copied to `dist` as they are.
