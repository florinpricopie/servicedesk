import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { dirname, join, normalize } from 'node:path/posix';
import Slugger from 'github-slugger';
import MarkdownIt from 'markdown-it';

const files = execFileSync('git', ['ls-files', '-z', '--cached', '--others', '--exclude-standard'], { encoding: 'utf8' }).split('\0').filter(Boolean);
const targets = new Set(files);
const anchors = new Map();
const links = [];
const parser = new MarkdownIt();
for (const file of files) {
  for (let dir = dirname(file); dir !== '.'; dir = dirname(dir)) targets.add(dir);
  if (!file.endsWith('.md')) continue;
  const source = readFileSync(file, 'utf8');
  if (/\/(Users|home)\/[^/\s]+\/|\/private\/tmp\//.test(source) ||
      (process.env.PUBLIC_REPOSITORY === 'true' && /servicedesk-(dev|internal)\b/i.test(source))) {
    throw new Error('Private reference in ' + file);
  }
  const slugger = new Slugger();
  const ids = new Set();
  anchors.set(file, ids);
  const tokens = parser.parse(source, {});
  for (const [i, token] of tokens.entries()) {
    if (token.type === 'fence' && token.info.trim() === 'json') JSON.parse(token.content);
    if (token.type !== 'inline') continue;
    if (tokens[i - 1]?.type === 'heading_open') ids.add(slugger.slug(token.children.map(t => t.content).join('')));
    for (const child of token.children) {
      const url = child.attrGet('href') ?? child.attrGet('src');
      if (!url || /^(?:[a-z]+:|\/\/)/i.test(url)) continue;
      const [path, fragment] = decodeURIComponent(url).split('#');
      const target = path ? normalize(join(dirname(file), path.split('?')[0])).replace(/\/$/, '') : file;
      links.push({ file, target, fragment, url });
    }
  }
}
for (const { file, target, fragment, url } of links) {
  if (!targets.has(target) || (fragment && !anchors.get(target)?.has(fragment))) {
    console.error(file + ' has a missing target ' + url);
    process.exitCode = 1;
  }
}
console.log('Checked %d documents and %d local links.', anchors.size, links.length);
