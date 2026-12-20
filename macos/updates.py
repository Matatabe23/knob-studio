"""Download a stable build. Replacement only happens on an explicit update click."""
import os
import plistlib
import shutil
import subprocess
import sys
import uuid
from typing import NamedTuple
import hashlib
import json
from pathlib import Path
import platform
import re
import ssl
import tempfile
from urllib.parse import urlsplit
from urllib.request import build_opener, HTTPRedirectHandler, HTTPSHandler, Request

VERSION = (2, 6, 0)
REPO = "Matatabe23/knob-studio"


class Redirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        url = urlsplit(newurl)
        if url.scheme != 'https' or url.netloc not in (
                'github.com', 'api.github.com', 'objects.githubusercontent.com',
                'release-assets.githubusercontent.com'):
            raise ValueError('Untrusted redirect')
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def select(release, arch, current=VERSION):
    tag = release.get('tag_name', '')
    if arch not in ('arm64', 'x86_64') or release.get('draft') or release.get('prerelease'):
        return
    if not re.fullmatch(r'v[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}', tag):
        return
    if tuple(map(int, tag[1:].split('.'))) <= current:
        return
    name = f'KnobStudio-macOS-{arch}.zip'
    for asset in release.get('assets', []):
        if (asset.get('name') == name and 0 < asset.get('size', 0) <= 268435456
                and re.fullmatch(r'sha256:[a-f0-9]{64}', asset.get('digest') or '')):
            return asset


def matches(path, asset):
    with path.open('rb') as f:
        return (path.stat().st_size == asset['size'] and
                'sha256:'+hashlib.file_digest(f, 'sha256').hexdigest() == asset['digest'])


class Package(NamedTuple):
    path: Path
    tag: str
    asset: dict


def download(root, fetch, arch, current=VERSION, details=False):
    with fetch(f'https://api.github.com/repos/{REPO}/releases/latest') as response:
        data = response.read(1048577)
        if len(data) > 1048576:
            raise ValueError('Metadata too large')
        release = json.loads(data)
    asset = select(release, arch, current)
    if not asset:
        return
    tag = release['tag_name']
    folder = root / 'Knob Studio' / tag
    folder.mkdir(parents=True, exist_ok=True)
    target = folder / asset['name']
    if target.exists():
        if matches(target, asset):
            return Package(target, tag, asset) if details else target
        raise ValueError('Existing file differs')
    url = f'https://github.com/{REPO}/releases/download/{tag}/{target.name}'
    with tempfile.TemporaryDirectory(dir=folder) as temp:
        partial = Path(temp) / 'update.part'
        with fetch(url) as response, partial.open('xb') as f:
            while block := response.read(65536):
                if f.tell()+len(block) > asset['size']:
                    raise ValueError('Download too large')
                f.write(block)
        if not matches(partial, asset):
            raise ValueError('Checksum mismatch')
        target.hardlink_to(partial)
    return Package(target, tag, asset) if details else target


def check():
    import certifi
    tls = ssl.create_default_context(cafile=certifi.where())
    opener = build_opener(Redirect, HTTPSHandler(context=tls))

    def fetch(url):
        return opener.open(Request(url, headers={'User-Agent':'KnobStudio-Updater'}), timeout=20)

    return download(Path.home() / 'Downloads', fetch, platform.machine(), details=True)


def validate_bundle(bundle, version=None):
    if bundle.is_symlink() or bundle.suffix != '.app':
        raise ValueError('Unexpected bundle')
    with (bundle / 'Contents/Info.plist').open('rb') as stream:
        props = plistlib.load(stream)
    if (props.get('CFBundleIdentifier') != 'com.matatabe23.knobstudio' or
            props.get('CFBundleExecutable') != 'Knob Studio' or
            version and props.get('CFBundleShortVersionString') != version):
        raise ValueError('Unexpected application or release')


def replace_bundle(current, candidate, launch):
    backup = current.with_name('.KnobStudio-' + uuid.uuid4().hex + '.backup')
    current.rename(backup)
    try:
        candidate.rename(current)
        try:
            launch(current)
        except Exception:
            current.rename(candidate)
            raise
    except Exception:
        backup.rename(current)
        raise
    # Only the previous, verified application bundle is removed after launch.
    shutil.rmtree(backup, ignore_errors=True)


def prepare(package, stage):
    archive = stage / 'release.zip'
    shutil.copyfile(package.path, archive)
    if not matches(archive, package.asset):
        raise ValueError('Checksum mismatch')
    subprocess.run(['/usr/bin/ditto', '-x', '-k', str(archive), str(stage)], check=True, timeout=120)
    bundle = stage / 'Knob Studio.app'
    validate_bundle(bundle, package.tag[1:])
    subprocess.run(['/usr/bin/codesign', '--verify', '--deep', '--strict', str(bundle)],
                   check=True, timeout=60)
    # Check that the packaged GUI starts on this architecture before touching the live app.
    env = dict(os.environ, PYINSTALLER_RESET_ENVIRONMENT='1', QT_QPA_PLATFORM='offscreen')
    env.pop('DYLD_LIBRARY_PATH', None)
    subprocess.run([str(bundle / 'Contents/MacOS/Knob Studio'), '--smoke'],
                   env=env, check=True, timeout=60)
    return bundle


def install(package):
    if sys.platform != 'darwin' or not getattr(sys, 'frozen', False):
        raise RuntimeError('Open the packaged application')
    current = Path(sys.executable).parents[2]
    validate_bundle(current)
    if select(dict(tag_name=package.tag, assets=[package.asset]), platform.machine()) is None:
        raise ValueError('Invalid update')
    with tempfile.TemporaryDirectory(prefix='.knob-update-', dir=current.parent) as temp:
        candidate = prepare(package, Path(temp))
        def launch(bundle):
            subprocess.run(['/usr/bin/open', '-n', str(bundle)], check=True, timeout=30)
        replace_bundle(current, candidate, launch)
