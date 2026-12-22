"""Build and validate self-contained Compose configurations and release archives."""
import hashlib
import json
import os
import re
import subprocess
import sys
import tarfile
from pathlib import Path

ARCHES = ('amd64', 'arm64')
SERVICES = ('backend', 'frontend')
REGISTRY = 'ghcr.io/florinpricopie/servicedesk'


def require(condition, message):
    if not condition:
        raise SystemExit(message)


def configuration(version, arch):
    # Only use committed Compose defaults. Never embed shell or .env overrides.
    env = {key: os.environ[key] for key in ('HOME', 'PATH')}
    env['RELEASE_TAG'] = version
    model = json.loads(subprocess.check_output([
        'docker', 'compose', '--env-file', os.devnull, '-p', 'sd-bundle',
        '-f', 'docker-compose.yml', '-f', 'docker-compose.release.yml',
        'config', '--format', 'json'], env=env))
    services = {key: model['services'][key] for key in ('db', *SERVICES)}
    for service in services.values():
        service.pop('networks', None)
        require('build' not in service, 'Unexpected build context')
    del services['db']['ports']
    if arch:
        for name in SERVICES:
            services[name]['image'] = f'servicedesk-ci/{name}:{version}-{arch}'
            services[name]['platform'] = 'linux/' + arch
            services[name]['pull_policy'] = 'never'
    return {'services': services, 'volumes': {'postgres_data': {}}}


def filename(version, arch):
    suffix = 'linux-' + arch if arch else 'compose'
    return f'servicedesk-{version}-{suffix}.tar.gz'


def package(version, arch, directory):
    config = directory / 'compose.yaml'
    config.write_text(json.dumps(configuration(version, arch), indent=2) + '\n')
    subprocess.run(['docker', 'compose', '-p', 'sd-bundle', '-f', config, 'config', '-q'], check=True)
    with tarfile.open(directory / filename(version, arch), 'w:gz', compresslevel=2) as archive:
        archive.add(config, 'compose.yaml')
        if arch:
            for service in SERVICES:
                archive.add(directory / (service + '.tar'), service + '.tar')
    config.unlink()


def checksum(path):
    digest = hashlib.sha256()
    with path.open('rb') as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b''):
            digest.update(chunk)
    return digest.hexdigest() + '  ' + path.name + '\n'


def assemble(version, directory):
    package(version, None, directory)
    with tarfile.open(directory / filename(version, None)) as archive:
        expected = json.load(archive.extractfile('compose.yaml'))
    for arch in ARCHES:
        with tarfile.open(directory / filename(version, arch)) as archive:
            require(sorted(archive.getnames()) == ['backend.tar', 'compose.yaml', 'frontend.tar'], 'Unexpected bundle contents')
            model = json.load(archive.extractfile('compose.yaml'))
            for name in SERVICES:
                service = model['services'][name]
                require(service.pop('platform') == 'linux/' + arch, 'Wrong platform')
                require(service.pop('pull_policy') == 'never', 'Expected offline app images')
                require(service['image'] == f'servicedesk-ci/{name}:{version}-{arch}', 'Wrong version')
                service['image'] = f'{REGISTRY}/{name}:{version}'
            require(model == expected, 'Compose configurations differ')
    files = [filename(version, arch) for arch in (None, *ARCHES)]
    (directory / 'SHA256SUMS').write_text(''.join(checksum(directory / file) for file in files))
    (directory / 'RELEASE.md').write_text(f"""## Run ServiceDesk {version}

Download SHA256SUMS and one archive. Use the Compose archive for GHCR or the Linux archive matching your CPU for bundled application images. Docker Compose pulls PostgreSQL separately. Use an empty directory.

```sh
archive={files[0]}
grep -F "  $archive" SHA256SUMS | shasum -a 256 -c - &&
  tar -xzf "$archive" &&
  docker compose up -d --wait --no-build
```

For a Linux archive, replace the filename and load both images after extraction and before startup with `docker load -i backend.tar` and `docker load -i frontend.tar`.

Open http://localhost:5173 and choose a demo account. Stop with `docker compose down`. This stack uses local demo credentials. See the [source and upgrade notes](https://github.com/florinpricopie/servicedesk/blob/{version}/docs/releases.md).
""")


if __name__ == '__main__':
    command, version, path, *args = sys.argv[1:]
    require(re.fullmatch(r'v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)|demo-[a-f0-9]{40}', version), 'Invalid version')
    if command == 'package' and len(args) == 1 and args[0] in ARCHES:
        package(version, args[0], Path(path))
    elif command == 'assemble' and version.startswith('v') and not args:
        assemble(version, Path(path))
    else:
        sys.exit('Expected package VERSION DIR ARCH or assemble VERSION DIR')
