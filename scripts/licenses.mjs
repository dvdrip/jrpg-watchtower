// Adds a licenses folder to each release package. Usage: node scripts/licenses.mjs <out folder>
// Stops if a package has a license nobody has checked yet.
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const out = process.argv[2];
const nuget = process.env.NUGET_PACKAGES ?? path.join(os.homedir(), '.nuget/packages');

// Packages with their own license file, read and fine to pass on.
const checked = {
  'Hangfire.AspNetCore': 'LGPL-3.0-or-later',
  'Hangfire.Core': 'LGPL-3.0-or-later',
  'Hangfire.NetCore': 'LGPL-3.0-or-later',
  'Hangfire.SqlServer': 'LGPL-3.0-or-later',
  'Microsoft.Data.SqlClient.SNI.runtime': 'Microsoft Software License Terms',
};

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
    const license = checked[name] ?? (/<license type="expression">MIT</.test(nuspec) && 'MIT');
    if (!license) {
      problems.push(`${part}: check the license of ${name} ${version}`);
      continue;
    }
    lines.push(`${name} ${version}\n  ${license}. ${read('copyright') || `Copyright (c) ${read('authors')}`}`);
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
${part === 'api' ? '\nThe dashboard\'s packages are in wwwroot/licenses.md, and its font\'s license is in wwwroot/fonts.\n' : ''}
${lines.join('\n')}
.NET app host (the .exe files)
  MIT. Copyright (c) .NET Foundation and Contributors
`);
  console.log(`${part}: ${lines.length} packages`);
}

if (problems.length) {
  console.error(problems.join('\n'));
  process.exit(1);
}
