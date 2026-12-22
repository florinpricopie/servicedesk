import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../../', import.meta.url));

test('reject inconsistent SDK, runtime, framework, EF and provider pins', t => {
  const cwd = mkdtempSync(join(tmpdir(), 'sd-versions-'));
  t.after(() => rmSync(cwd, { recursive: true, force: true }));
  mkdirSync(join(cwd, 'backend/.config'), { recursive: true });
  const fixtures = {
    'global.json': '{"sdk":{"version":"10.0.405"}}',
    'backend/Dockerfile': 'FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build\nFROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble AS final',
    'docker-compose.yml': 'services:\n  ef:\n    image: mcr.microsoft.com/dotnet/sdk:10.0.405\n',
    'backend/.config/dotnet-tools.json': '{"tools":{"dotnet-ef":{"version":"10.0.16"}}}',
    'backend/Test.csproj': `<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
      <ItemGroup>
        <PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.16" />
        <PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="10.0.3" />
      </ItemGroup></Project>`,
  };
  const run = () => spawnSync('python3', [join(root, '.github/scripts/check-dotnet.py')], { cwd, encoding: 'utf8' });
  for (const [file, text] of Object.entries(fixtures)) writeFileSync(join(cwd, file), text);
  const baseline = run();
  assert.equal(baseline.status, 0, baseline.stderr);
  for (const [file, before, after, error] of [
    ['backend/Dockerfile', '10.0.405', '11.0.101', /Dockerfile SDK/],
    ['docker-compose.yml', '10.0.405', '10.0.404', /EF SDK/],
    ['backend/Dockerfile', '10.0.16', '11.0.1', /runtime line/],
    ['backend/.config/dotnet-tools.json', '10.0.16', '10.0.17', /dotnet-ef/],
    ['backend/Test.csproj', 'net10.0', 'net11.0', /expected .*net10/],
    ['backend/Test.csproj', '10.0.16', '10.0.15', /EntityFrameworkCore.Design/],
    ['backend/Test.csproj', '10.0.3', '11.0.1', /Npgsql/],
  ]) {
    writeFileSync(join(cwd, file), fixtures[file].replace(before, after));
    const result = run();
    assert.equal(result.status, 1, file);
    assert.match(result.stderr, error);
    writeFileSync(join(cwd, file), fixtures[file]);
  }
});
