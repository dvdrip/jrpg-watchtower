// Adds a licenses folder to each release package. Usage: node scripts/licenses.mjs <out folder>
// Stops if a package has a license nobody has checked yet.
import { createHash } from 'node:crypto';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const out = process.argv[2];
const nuget = process.env.NUGET_PACKAGES ?? path.join(os.homedir(), '.nuget/packages');

// Packages with their own license file, read and fine to pass on. The hash is of that file, so new terms stop the build.
const hangfire = { license: 'LGPL-3.0-or-later', file: 'LICENSE.md', hash: '7bb748e12403ad82' };
const checked = {
  'Hangfire.AspNetCore': hangfire,
  'Hangfire.Core': hangfire,
  'Hangfire.NetCore': hangfire,
  'Hangfire.SqlServer': hangfire,
  'Microsoft.Data.SqlClient.SNI.runtime': { license: 'Microsoft Software License Terms', file: 'LICENSE.txt', hash: '1ad808a1391ce605' },
};

// Years don't count, so a new copyright year isn't a change.
function hashLicense(file) {
  const text = fs.readFileSync(file, 'utf8').replace(/\b(19|20)\d\d\b|\s/g, '');
  return createHash('sha256').update(text).digest('hex').slice(0, 16);
}

const mit = `Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
`;

// migrate.exe is a single file with its deps.json inside.
function depsFromExe(file) {
  const text = fs.readFileSync(file).toString('utf8');
  const start = text.lastIndexOf('{', text.indexOf('"runtimeTarget"'));
  let depth = 0;
  for (let end = start; start >= 0 && end < text.length; end++) {
    if (text[end] === '{') depth++;
    if (text[end] === '}' && --depth === 0) return JSON.parse(text.slice(start, end + 1));
  }
  throw new Error(`No package list in ${file}`);
}

function shippedPackages(deps) {
  return Object.entries(deps.targets[deps.runtimeTarget.name])
    .filter(([id, files]) => deps.libraries[id].type === 'package'
      && (files.runtime || files.native || files.runtimeTargets || files.resources))
    .map(([id]) => id.split('/'))
    .sort(([a], [b]) => a.localeCompare(b));
}

const problems = [];
for (const part of fs.readdirSync(out)) {
  const folder = path.join(out, part);
  const files = fs.readdirSync(folder);
  const depsFile = files.find(file => file.endsWith('.deps.json'));
  const packages = shippedPackages(depsFile
    ? JSON.parse(fs.readFileSync(path.join(folder, depsFile), 'utf8'))
    : depsFromExe(path.join(folder, 'migrate.exe')));
  if (packages.length === 0) problems.push(`${part}: no packages found`);

  const licenses = path.join(folder, 'licenses');
  fs.mkdirSync(licenses, { recursive: true });
  const lines = [];
  for (const [name, version] of packages) {
    const source = path.join(nuget, name.toLowerCase(), version);
    const nuspec = fs.readFileSync(path.join(source, `${name.toLowerCase()}.nuspec`), 'utf8');
    const read = tag => nuspec.match(new RegExp(`<${tag}[^>]*>([^<]*)`))?.[1].trim();
    const known = checked[name];
    const license = known
      ? hashLicense(path.join(source, known.file)) === known.hash && known.license
      : /<license type="expression">MIT</.test(nuspec) && 'MIT';
    if (!license) {
      problems.push(`${part}: check the license of ${name} ${version}`);
      continue;
    }
    lines.push(`${name} ${version}\n  ${license}. ${read('copyright') || `Copyright (c) ${read('authors')}`}`);
    if (license.startsWith('LGPL')) {
      // The LGPL asks for a way to get the source.
      const url = nuspec.match(/<repository[^>]* url="([^"]+)"/)?.[1];
      const commit = nuspec.match(/<repository[^>]* commit="([^"]+)"/)?.[1];
      if (url && commit) lines.push(`  Source code: ${url}, commit ${commit}`);
      else problems.push(`${part}: no source link for ${name} ${version}`);
    }
    for (const file of fs.readdirSync(source)) {
      if (/licen[sc]e|notice|copying/i.test(file)) {
        fs.cpSync(path.join(source, file), path.join(licenses, name, file), { recursive: true });
      }
    }
  }

  fs.copyFileSync('LICENSE', path.join(folder, 'LICENSE.txt'));
  fs.writeFileSync(path.join(licenses, 'MIT.txt'), mit);
  fs.writeFileSync(path.join(licenses, 'README.txt'), `Tavern Board is under the MIT License in LICENSE.txt. This package also contains the software below.

MIT packages use the text in MIT.txt with the copyright line shown here. A package with its own license or notice files has a folder here.

By using this package you accept the Microsoft Software License Terms in Microsoft.Data.SqlClient.SNI.runtime/LICENSE.txt. They cover Microsoft's SQL Server library.
${part === 'api' ? '\nThe dashboard\'s packages are in wwwroot/licenses.md, and its font\'s license is in wwwroot/fonts.\n' : ''}
${lines.join('\n')}
.NET app host (the .exe files)
  MIT. Copyright (c) .NET Foundation and Contributors
`);
  console.log(`${part}: ${packages.length} packages`);
}

if (problems.length) {
  console.error(problems.join('\n'));
  process.exit(1);
}
