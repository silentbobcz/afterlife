// Checks the built site in site/dist: every relative href and src must lead to a file and, with a fragment, to an
// element with that id; every target in legacy-anchors.json must resolve the same way. Exits with 1 on a broken link,
// so a broken build never replaces the site that is online.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const dist = path.join(here, 'dist');
const LEGACY_HEADINGS = 33; // 22 ## and 11 ### headings of the one-page guide before it was split

const broken = [];
const idCache = new Map();
const idsOf = file => {
  if (!idCache.has(file)) {
    const html = fs.readFileSync(path.join(dist, file), 'utf8');
    idCache.set(file, new Set([...html.matchAll(/\sid="([^"]+)"/g)].map(m => m[1])));
  }
  return idCache.get(file);
};
const decode = s => { try { return decodeURIComponent(s); } catch { return s; } };

/** Checks one link written on page `from` (a file name in dist). */
function check(from, link, what) {
  const github = /^https:\/\/github\.com\/silentbobcz\/afterlife\/blob\/main\/site\/([^#?]+)/.exec(link);
  if (github && fs.existsSync(path.join(dist, decode(github[1])))) broken.push(`${from}: ${what} "${link}" (the site serves ${github[1]} itself)`);
  if (/^([a-z][a-z0-9+.-]*:|\/\/)/i.test(link)) return; // https:, mailto:, data: and the like
  const [target, frag] = link.replace(/&amp;/g, '&').split('#');
  // a link from the root (/style.css, /) is what 404.html needs: it is served at any depth
  const rooted = target.startsWith('/') ? target.slice(1) || 'index.html' : null;
  const file = rooted ? path.posix.normalize(decode(rooted.split('?')[0])) : target === '' ? from : path.posix.normalize(path.posix.join(path.posix.dirname(from), decode(target.split('?')[0])));
  const full = path.join(dist, file);
  if (file.startsWith('..') || !fs.existsSync(full)) { broken.push(`${from}: ${what} "${link}" (no file ${file})`); return; }
  if (fs.statSync(full).isDirectory()) { broken.push(`${from}: ${what} "${link}" (a folder)`); return; }
  if (frag && file.endsWith('.html') && !idsOf(file).has(decode(frag))) broken.push(`${from}: ${what} "${link}" (no id "${decode(frag)}" in ${file})`);
}

const pages = fs.readdirSync(dist).filter(f => f.endsWith('.html'));
let links = 0;
for (const page of pages) {
  const html = fs.readFileSync(path.join(dist, page), 'utf8').replace(/(<script[^>]*>)[\s\S]*?<\/script>/g, '$1</script>'); // a script's src is checked, its code is not
  for (const m of html.matchAll(/\s(href|src)="([^"]*)"/g)) { links++; check(page, m[2], m[1]); }
}

const legacy = JSON.parse(fs.readFileSync(path.join(here, 'legacy-anchors.json'), 'utf8'));
const keys = Object.keys(legacy);
if (keys.length < LEGACY_HEADINGS) broken.push(`legacy-anchors.json: ${keys.length} old anchors, expected ${LEGACY_HEADINGS}`);
for (const k of keys) check('guide.html', legacy[k], `old anchor #${k} ->`);
const contents = fs.existsSync(path.join(dist, 'guide.html')) ? fs.readFileSync(path.join(dist, 'guide.html'), 'utf8') : '';
if (!contents.includes(JSON.stringify(legacy))) broken.push('guide.html: the map of old anchors is missing or differs from legacy-anchors.json');
if (!fs.existsSync(path.join(dist, '404.html'))) broken.push('404.html is missing');
else {
  const missing = fs.readFileSync(path.join(dist, '404.html'), 'utf8');
  if (!missing.includes('name="robots" content="noindex"')) broken.push('404.html is not marked noindex');
  for (const m of missing.matchAll(/\s(?:href|src)="([^"]*)"/g))
    if (!/^([a-z][a-z0-9+.-]*:|\/)/i.test(m[1])) broken.push(`404.html: "${m[1]}" is not root-absolute and breaks at a nested URL`);
}
if (fs.existsSync(path.join(dist, 'guide'))) broken.push('dist/guide exists: /guide and /guide/ would mean two different pages');

for (const b of broken) console.log('BROKEN ' + b);
console.log(`${pages.length} pages, ${links} links, ${keys.length} old anchors: ${broken.length} broken`);
process.exit(broken.length ? 1 : 0);
