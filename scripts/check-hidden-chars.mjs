#!/usr/bin/env node
// Fails if a source file contains invisible or direction-changing Unicode characters.
// They can hide code from reviewers ("Trojan Source", CVE-2021-42574) or confuse tooling.
//
//   node scripts/check-hidden-chars.mjs            check the repository
//   node scripts/check-hidden-chars.mjs --fix-bom  also strip a leading byte-order mark
//                                                  (dotnet tooling sometimes adds one)
import { readdirSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { extname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(fileURLToPath(new URL('..', import.meta.url)));
const fixBom = process.argv.includes('--fix-bom');

const skipDirs = new Set(['node_modules', 'bin', 'obj', 'dist', 'coverage', '.git', '.vs', 'TestResults']);
const extensions = new Set([
  '.cs', '.csproj', '.props', '.sln', '.json', '.ts', '.tsx', '.js', '.mjs', '.cjs',
  '.css', '.html', '.svg', '.md', '.yml', '.yaml', '.xml', '.http', '.editorconfig', '.gitignore',
]);

// Ranges are given as numbers so this file never contains the characters it looks for.
const categories = [
  ['byte-order mark', [[0xfeff]]],
  ['zero-width character', [[0x200b, 0x200c], [0x2060], [0x180e]]],
  ['bidirectional control', [[0x200e, 0x200f], [0x202a, 0x202e], [0x2066, 0x2069], [0x061c]]],
  ['soft hyphen', [[0x00ad]]],
  ['invisible operator', [[0x2061, 0x2064]]],
  ['Unicode tag character', [[0xe0000, 0xe007f]]],
  ['unusual space', [[0x00a0], [0x2000, 0x200a], [0x202f], [0x205f], [0x3000]]],
];

const lookup = new Map();
for (const [name, ranges] of categories) {
  for (const [from, to = from] of ranges) {
    for (let code = from; code <= to; code++) lookup.set(code, name);
  }
}

function* walk(dir) {
  for (const entry of readdirSync(dir)) {
    if (skipDirs.has(entry)) continue;
    const path = join(dir, entry);
    const stats = statSync(path);
    if (stats.isDirectory()) yield* walk(path);
    else if ((extensions.has(extname(entry)) || extensions.has(entry)) && stats.size < 2_000_000) yield path;
  }
}

const problems = [];
for (const file of walk(root)) {
  let text = readFileSync(file, 'utf8');
  if (fixBom && text.codePointAt(0) === 0xfeff) {
    text = text.slice(1);
    writeFileSync(file, text, 'utf8');
    console.log(`Removed byte-order mark: ${relative(root, file)}`);
  }

  text.split('\n').forEach((line, index) => {
    let column = 0;
    for (const char of line) {
      column++;
      const code = char.codePointAt(0);
      const name = lookup.get(code);
      if (name) {
        const hex = code.toString(16).toUpperCase().padStart(4, '0');
        problems.push(`${relative(root, file)}:${index + 1}:${column}  U+${hex} ${name}`);
      }
    }
  });
}

if (problems.length > 0) {
  console.error(`Found ${problems.length} hidden or invisible character(s):\n\n${problems.join('\n')}`);
  console.error('\nUse an escape sequence (for example "\\u200B") where such a character is intended.');
  process.exit(1);
}
console.log('No hidden characters found.');
