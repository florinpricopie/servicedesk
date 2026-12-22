"""Check the SDK pins and the runtime/EF release line without downloading packages."""
import json
import re
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path


def check(actual, expected, source):
    if actual != expected:
        sys.exit(f'{source}: expected {expected}, found {actual}')


def release_line(version, source):
    if not re.fullmatch(r'\d+\.\d+\.\d+', version):
        sys.exit(f'{source}: expected a stable version, found {version}')
    return version.rsplit('.', 1)[0]


def docker_version(image):
    pattern = rf'^FROM\s+mcr\.microsoft\.com/dotnet/{image}:(\d+\.\d+\.\d+)(?:-[\w.-]+)?(?:@sha256:[a-f0-9]+)?(?=\s|$)'
    versions = re.findall(pattern, Path('backend/Dockerfile').read_text(), re.M | re.I)
    check(len(versions), 1, f'backend/Dockerfile: {image} image count')
    return versions[0]


sdk = json.loads(Path('global.json').read_text())['sdk']['version']
line = release_line(sdk, 'global.json')
check(docker_version('sdk'), sdk, 'backend/Dockerfile SDK')
compose = json.loads(subprocess.check_output([
    'docker', 'compose', '--env-file', '/dev/null', '-f', 'docker-compose.yml',
    'config', '--no-interpolate', '--format', 'json',
]))
check(compose['services']['ef']['image'].split('@')[0],
      'mcr.microsoft.com/dotnet/sdk:' + sdk, 'docker-compose.yml EF SDK')

runtime = docker_version('aspnet')
check(release_line(runtime, 'ASP.NET runtime'), line, 'backend/Dockerfile runtime line')
tools = json.loads(Path('backend/.config/dotnet-tools.json').read_text())
check(tools['tools']['dotnet-ef']['version'], runtime, 'dotnet-ef')

projects = [p for p in Path('backend').rglob('*.csproj') if not {'bin', 'obj'}.intersection(p.parts)]
if not projects:
    sys.exit('No backend projects found')
ef_count = 0
for path in projects:
    project = ET.parse(path)
    check([node.text for node in project.iter('TargetFramework')], ['net' + line], path)
    for package in project.iter('PackageReference'):
        name = package.get('Include', '')
        version = package.get('Version') or package.findtext('Version', '')
        if name.startswith('Microsoft.EntityFrameworkCore'):
            check(version, runtime, f'{path}: {name}')
            ef_count += 1
        elif name.startswith(('Microsoft.AspNetCore.', 'Microsoft.Extensions.', 'Microsoft.Bcl.',
                              'Npgsql.EntityFrameworkCore.')):
            check(release_line(version, name), line, f'{path}: {name} release line')
if not ef_count:
    sys.exit('No Microsoft EF Core references found')
print(f'{len(projects)} projects aligned on net{line}, SDK {sdk}, runtime and EF Core {runtime}')
