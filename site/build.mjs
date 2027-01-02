// Builds the guide website into site/dist from the Markdown files of the repository.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { marked } from 'marked';

const here = path.dirname(fileURLToPath(import.meta.url));
const repo = path.resolve(here, '..');
const out = path.join(here, 'dist');
const source = 'https://github.com/silentbobcz/afterlife';
const describe = 'AFTERLIFE is a safe, open-source mod manager for Cyberpunk 2077 on Windows';

// The chapters of the user guide in reading order; docs/USER-GUIDE.md is their contents. A chapter page is a flat
// file in the root: never a folder dist/guide (Cloudflare Pages would then read /guide and /guide/ differently).
const guide = [
  { file: 'docs/guide/getting-started.md', to: 'guide-getting-started.html', title: 'Getting started' },
  { file: 'docs/guide/the-window.md', to: 'guide-the-window.html', title: 'The window' },
  { file: 'docs/guide/adding-mods.md', to: 'guide-adding-mods.html', title: 'Adding mods' },
  { file: 'docs/guide/apply-and-play.md', to: 'guide-apply-and-play.html', title: 'Profiles, apply and play' },
  { file: 'docs/guide/conflicts-and-load-order.md', to: 'guide-conflicts-and-load-order.html', title: 'Requirements, conflicts and load order' },
  { file: 'docs/guide/nexus-mods.md', to: 'guide-nexus-mods.html', title: 'Nexus Mods and collections' },
  { file: 'docs/guide/settings-and-data.md', to: 'guide-settings-and-data.html', title: 'Settings and your data' },
  { file: 'docs/guide/troubleshooting.md', to: 'guide-troubleshooting.html', title: 'Troubleshooting' },
  { file: 'docs/guide/languages.md', to: 'guide-languages.html', title: 'Languages and translation credits' },
].map((g, index) => ({ ...g, group: 'guide', index, key: path.posix.basename(g.file, '.md') }));

const pages = [
  { file: 'site/home.md', to: 'index.html', nav: 'Home', toc: false },
  { file: 'docs/USER-GUIDE.md', to: 'guide.html', nav: 'Guide', toc: false, contents: true },
  { file: 'docs/FAQ.md', to: 'faq.html', nav: 'FAQ', toc: true },
  { file: 'CHANGELOG.md', to: 'changelog.html', nav: 'Changelog', toc: false },
  { file: 'PRIVACY.md', to: 'privacy.html', nav: 'Privacy', toc: false },
  ...guide,
];
const allPage = { to: 'guide-all.html', all: true };
// Cloudflare Pages serves 404.html for any unknown path, at any depth, so everything on it is linked from the root.
const missingPage = { to: '404.html', notFound: true };

// Markdown files that are pages here keep working as links; every other relative link goes to the repository.
const pageOf = new Map(pages.map(p => [path.posix.normalize(p.file), p.to]));
const chapterOf = new Map(guide.map(g => [g.to, g]));
const servedPages = new Set([...pages.map(p => p.to), allPage.to]);

const escapeHtml = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
// Search (Pagefind Component UI, built into dist/pagefind by `npm run build`): a hidden field that shows itself only
// when the index loads, so dist/index.html opened from the disk (file:, where the index cannot load) shows no dead
// field. Results list inline under the field, with the matching sections of each page. The bundle path is found
// from the script's own address, so no <pagefind-config> is needed.
const searchBox = `<div class="search" role="search" hidden>
<pagefind-input placeholder="Search the guide"></pagefind-input>
<pagefind-summary></pagefind-summary>
<pagefind-results max-sub-results="3"></pagefind-results>
</div>`;
const searchScript = `<script type="module" src="pagefind/pagefind-component-ui.js"></script>
<script type="module">
const box = document.querySelector('.search');
const ui = window.PagefindComponents;
if (box && ui && location.protocol !== 'file:') {
  const search = ui.getInstanceManager().getInstance('default');
  // "filters" is sent once the index has loaded; a failed load sends "error" and the field stays hidden
  search.on('filters', () => { box.hidden = false; });
  search.triggerLoad();
}
</script>
`;

const plain = html => html.replace(/<[^>]+>/g, '').replace(/&amp;/g, '&').replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&#39;/g, "'");

/** The anchor GitHub gives a heading, so links written for GitHub work here too. */
function slug(text, used) {
  const base = text.trim().toLowerCase().replace(/[^\p{L}\p{N}\s_-]/gu, '').replace(/\s/g, '-');
  const n = used.get(base) ?? 0;
  used.set(base, n + 1);
  return n === 0 ? base : `${base}-${n}`;
}

/** On guide-all.html a link to a chapter points inside the page: #<chapter> or #<chapter>-<anchor>. */
function inAll(page, hash) {
  const g = chapterOf.get(page);
  return g ? '#' + g.key + (hash ? '-' + hash : '') : null;
}

function rewriteLink(href, fromFile, all) {
  if (/^(https?:|mailto:)/.test(href)) return href;
  if (href.startsWith('#')) return all ? `#${all}-${href.slice(1)}` : href;
  const [target, hash = ''] = href.split('#');
  const resolved = path.posix.normalize(path.posix.join(path.posix.dirname(fromFile), target));
  const page = pageOf.get(resolved);
  if (page) return (all && inAll(page, hash)) || page + (hash ? '#' + hash : '');
  const served = servedPath(resolved);
  if (served) return (all && inAll(served, hash)) || served + (hash ? '#' + hash : '');
  return `${source}/blob/main/${resolved}${hash ? '#' + hash : ''}`;
}

/** A path into site/ that the site serves itself (a page, screenshots/, assets/) is a link inside the site. */
function servedPath(resolved) {
  if (!resolved.startsWith('site/')) return null;
  const rest = resolved.slice('site/'.length);
  return servedPages.has(rest) || /^(screenshots|assets)\//.test(rest) ? rest : null;
}

/** Images: a path into site/ (in a chapter written for GitHub, ../../site/screenshots/x.png) is served from the root. */
function rewriteSrc(src, fromFile) {
  if (/^(https?:|data:)/.test(src)) return src;
  const resolved = path.posix.normalize(path.posix.join(path.posix.dirname(fromFile), src));
  return servedPath(resolved) ?? `https://raw.githubusercontent.com/silentbobcz/afterlife/main/${resolved}`;
}

/** Keep the offline guide and the website in sync with the same credits the app displays. */
function languageCredits(md) {
  const file = path.join(repo, 'src/Afterlife.Core/Localization/languages.json');
  const languages = JSON.parse(fs.readFileSync(file, 'utf8'));
  const name = text => '<bdi>' + escapeHtml(text) + '</bdi>';
  const rows = languages.map(({ Code, Name, Reviewed, Credits }) => {
    const status = Code === 'en' ? 'Original' : Reviewed ? 'Human reviewed' : 'AI TRANSLATE';
    const people = Credits.map(name).join(', ') || '—';
    return '<tr><td>' + name(Name) + '</td><td>' + status + '</td><td>' + people + '</td></tr>';
  });
  const table = ['<!--credits-->', '<table>', '<thead><tr><th>Language</th><th>Status</th><th>Thanks to</th></tr></thead>',
    '<tbody>', ...rows, '</tbody>', '</table>', '<!--/credits-->'].join('\n');
  const block = /<!--credits-->[\s\S]*?<!--\/credits-->/;
  if (!block.test(md)) throw new Error('Missing language credits block');
  return md.replace(block, () => table);
}

if (process.argv.includes('--sync-credits')) {
  const chapter = path.join(repo, 'docs/guide/languages.md');
  fs.writeFileSync(chapter, languageCredits(fs.readFileSync(chapter, 'utf8')));
}

/** Renders one Markdown file. On guide-all.html (all = chapter key) ids get the chapter as prefix and headings go one level down. */
function render(page, all = '') {
  let md = fs.readFileSync(path.join(repo, page.file), 'utf8').replace(/\r\n/g, '\n');
  if (page.key === 'languages') md = languageCredits(md);
  let title = 'AFTERLIFE';
  md = md.replace(/^# (.+)\n/, (_, t) => { title = t.trim(); return ''; });
  // the list of sections at the top of a document is replaced by the side menu
  if (page.toc) md = md.replace(/^(?:- \[[^\n]+\n)+\n(?:---\n)?/m, '');
  // "Next: [chapter](file)" is for readers on GitHub; the website draws its own previous and next
  if (page.group === 'guide') md = md.replace(/^Next: \[.*$/m, '');

  let html = marked.parse(md, { gfm: true });
  // links first, so the anchors of the headings below are not rewritten again
  html = html.replace(/href="([^"]+)"/g, (_, href) => `href="${escapeHtml(rewriteLink(href.replace(/&amp;/g, '&'), page.file, all))}"`);
  html = html.replace(/src="([^"]+)"/g, (_, src) => `src="${escapeHtml(rewriteSrc(src.replace(/&amp;/g, '&'), page.file))}"`);
  const used = new Map();
  const sections = [];
  html = html.replace(/<h([23])>([\s\S]*?)<\/h\1>/g, (_, level, inner) => {
    const text = plain(inner);
    const id = slug(text, used);
    sections.push({ id, text, level: +level });
    const full = all ? `${all}-${id}` : id;
    const h = all ? +level + 1 : level;
    return `<h${h} id="${full}"><a class="anchor" href="#${full}">${inner}</a></h${h}>`;
  });
  html = html.replace(/<table>/g, '<div class="table"><table>').replace(/<\/table>/g, '</table></div>');
  return { title, html, sections };
}

/** Side menu of the guide: the chapters, the current one open with its ## and ### sections. */
function guideSide(page, rendered) {
  const items = guide.map(g => {
    if (page.all) return `<li><a href="#${g.key}">${escapeHtml(g.title)}</a></li>`;
    if (g !== page) return `<li><a href="${g.to}">${escapeHtml(g.title)}</a></li>`;
    const sub = rendered.get(g).sections.map(s => `<a${s.level === 3 ? ' class="l3"' : ''} href="#${s.id}">${escapeHtml(s.text)}</a>`).join('');
    return `<li class="on"><a href="${g.to}" aria-current="page">${escapeHtml(g.title)}</a>\n<div class="sub">${sub}</div></li>`;
  }).join('\n');
  const foot = page.all ? '<a class="side-all" href="guide.html">Contents</a>' : '<a class="side-all" href="guide-all.html">Everything on one page</a>';
  return `<nav class="side guide" aria-label="Guide"><div class="side-title">// GUIDE</div>\n${searchBox}\n<ol class="chapters">\n${items}\n</ol>\n${foot}\n</nav>`;
}

function pager(page) {
  const prev = page.index === 0 ? { to: 'guide.html', title: 'Contents' } : guide[page.index - 1];
  const next = guide[page.index + 1];
  const link = (cls, label, p) => `<a class="${cls}" href="${p.to}"><span>${label}</span>${escapeHtml(p.title)}</a>`;
  return `<nav class="pager" aria-label="Chapters" data-pagefind-ignore>${link('prev', '‹ Previous', prev)}${next ? link('next', 'Next ›', next) : ''}</nav>`;
}

/** guide.html keeps the old one-page anchors alive: #updating-afterlife goes to the chapter that holds it now. */
function legacyScript() {
  const map = JSON.parse(fs.readFileSync(path.join(here, 'legacy-anchors.json'), 'utf8'));
  return `<script>
(function () {
  var map = ${JSON.stringify(map)};
  function go() {
    var h = location.hash.slice(1);
    try { h = decodeURIComponent(h); } catch (e) {}
    if (Object.prototype.hasOwnProperty.call(map, h)) location.replace(map[h]);
  }
  go();
  window.addEventListener('hashchange', go);
})();
</script>
`;
}

function shell(page, { title, html, sections }, rendered) {
  const base = page.notFound ? '/' : '';
  const isGuide = page.group === 'guide' || page.all || page.contents;
  const nav = pages.filter(p => p.nav).map(p => `<a href="${base}${p.to}"${p === page || (isGuide && p.contents) ? ' class="on"' : ''}>${p.nav}</a>`).join('');
  let side = '';
  if (page.group === 'guide' || page.all) side = guideSide(page, rendered);
  else if (page.toc && sections.length) side = `<nav class="side" aria-label="Sections"><div class="side-title">// ${escapeHtml(page.nav.toUpperCase())}</div>${sections.filter(s => s.level === 2).map(s => `<a href="#${s.id}">${escapeHtml(s.text)}</a>`).join('')}</nav>`;
  const home = page.to === 'index.html';
  const kicker = page.notFound ? '404' : page.group === 'guide' ? `GUIDE · CHAPTER ${page.index + 1} OF ${guide.length}` : page.all ? 'GUIDE · EVERYTHING ON ONE PAGE' : page.nav.toUpperCase();
  const heading = home
    ? `<header class="hero"><img class="hero-logo" src="assets/logo.png" alt="" width="112" height="112"><div><div class="wordmark" data-text="AFTERLIFE">AFTERLIFE</div><div class="kicker">MOD MANAGER FOR CYBERPUNK 2077 <span class="cursor"></span></div><h1>${escapeHtml(title)}</h1></div></header>`
    : `<div class="kicker page-kicker" data-pagefind-ignore>// AFTERLIFE · ${escapeHtml(kicker)}</div><h1>${escapeHtml(title)}</h1>`;
  const pageTitle = page.notFound ? 'Page not found · AFTERLIFE' : home ? 'AFTERLIFE · mod manager for Cyberpunk 2077'
    : page.group === 'guide' ? `${title} · AFTERLIFE guide`
    : page.all ? 'Everything on one page · AFTERLIFE guide' : `${title} · AFTERLIFE`;
  const description = page.notFound ? `This page does not exist. ${describe}.` : page.group === 'guide' ? `${title}: a chapter of the AFTERLIFE user guide. ${describe}.`
    : page.all ? `The whole AFTERLIFE user guide on one page. ${describe}.`
    : `${describe}: user guide, FAQ, changelog and privacy.`;
  const extraHead = page.all ? '<meta name="robots" content="noindex">\n<link rel="canonical" href="guide.html">\n'
    : page.notFound ? '<meta name="robots" content="noindex">\n' : '';
  const search = page.group === 'guide' || page.all || page.contents;
  // only the guide chapters and the FAQ are indexed (guide-all.html repeats the chapters, the rest is not the guide)
  const indexed = page.group === 'guide' || page.to === 'faq.html';
  const wrap = side ? ' with-side' : page.contents ? ' guide-contents' : '';
  const after = page.group === 'guide' ? '\n' + pager(page)
    : page.contents ? '\n<p class="cta"><a class="btn" href="guide-all.html">Everything on one page</a></p>' : '';
  return `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${escapeHtml(pageTitle)}</title>
<meta name="description" content="${escapeHtml(description)}">
${extraHead}<link rel="icon" href="${base}assets/logo.png">
${search ? '<link rel="stylesheet" href="pagefind/pagefind-component-ui.css">\n' : ''}<link rel="stylesheet" href="${base}style.css">
</head>
<body>
<div class="top"><a class="brand" href="${base}index.html"><img src="${base}assets/logo.png" alt="" width="28" height="28">AFTERLIFE</a><nav class="main">${nav}<a href="${source}">GitHub</a></nav></div>
<div class="wrap${wrap}${home ? ' home' : ''}">
${side}
<main${indexed ? ' data-pagefind-body' : ''}>
${heading}
${page.contents ? searchBox + '\n' : ''}${html}${after}
</main>
</div>
<footer><div class="foot-brand">AFTERLIFE <span>// free &amp; open source</span></div>© 2026 Silentbobcz · MIT License · AFTERLIFE is an unofficial fan work and is not approved or endorsed by CD PROJEKT RED. Cyberpunk 2077 is a trademark of CD PROJEKT S.A. Nexus Mods is a trademark of Black Tree Gaming Ltd.</footer>
${page.contents ? legacyScript() : ''}${search ? searchScript : ''}</body>
</html>
`;
}

/** 404.html: the short text and the way back; its links start at the root because it is served at any depth. */
function renderMissing() {
  const links = [['index.html', 'Home'], ['guide.html', 'Guide contents'], ['faq.html', 'FAQ']].map(([to, text]) => `<a class="btn" href="/${to}">${text}</a>`).join(' ');
  return { title: 'Page not found', html: `<p>This page does not exist.</p>\n<p class="cta">${links}</p>`, sections: [] };
}

/** guide-all.html: every chapter under one h1, the chapter title as h2, links between chapters inside the page. */
function renderAll(rendered) {
  const html = guide.map(g => {
    const { html } = render(g, g.key);
    return `<h2 id="${g.key}"><a class="anchor" href="#${g.key}">${escapeHtml(g.title)}</a></h2>\n${html}`;
  }).join('\n');
  return { title: rendered.get(pages.find(p => p.contents)).title, html, sections: [] };
}

fs.rmSync(out, { recursive: true, force: true });
fs.mkdirSync(path.join(out, 'assets'), { recursive: true });
const rendered = new Map(pages.map(p => [p, render(p)]));
for (const g of guide)
  if (rendered.get(g).title !== g.title) throw new Error(`${g.file}: title "${rendered.get(g).title}" is not "${g.title}" in build.mjs`);
for (const page of pages) fs.writeFileSync(path.join(out, page.to), shell(page, rendered.get(page), rendered));
fs.writeFileSync(path.join(out, allPage.to), shell(allPage, renderAll(rendered), rendered));
fs.writeFileSync(path.join(out, missingPage.to), shell(missingPage, renderMissing(), rendered));
fs.copyFileSync(path.join(here, 'style.css'), path.join(out, 'style.css'));
fs.cpSync(path.join(here, 'screenshots'), path.join(out, 'screenshots'), { recursive: true });
fs.copyFileSync(path.join(repo, 'branding/out/afterlife-logo-transparent-512.png'), path.join(out, 'assets/logo.png'));
const fonts = path.join(repo, 'src/Afterlife.App/Assets/Fonts');
for (const f of ['ChakraPetch-Regular.ttf', 'ChakraPetch-SemiBold.ttf', 'ChakraPetch-Bold.ttf', 'JetBrainsMono.ttf', 'OFL-ChakraPetch.txt', 'OFL-JetBrainsMono.txt'])
  fs.copyFileSync(path.join(fonts, f), path.join(out, 'assets', f));
console.log(`${pages.length + 2} pages in ${path.relative(repo, out)}`);
