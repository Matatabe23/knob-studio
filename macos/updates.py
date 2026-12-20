"""Download a newer stable build without executing it."""
import hashlib
import json
from pathlib import Path
import platform
import re
import ssl
import tempfile
from urllib.parse import urlsplit
from urllib.request import build_opener, HTTPRedirectHandler, HTTPSHandler, Request

VERSION = (2, 5, 0)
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


def download(root, fetch, arch, current=VERSION):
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
            return target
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
    return target


def check():
    import certifi
    tls = ssl.create_default_context(cafile=certifi.where())
    opener = build_opener(Redirect, HTTPSHandler(context=tls))

    def fetch(url):
        return opener.open(Request(url, headers={'User-Agent':'KnobStudio-Updater'}), timeout=20)

    return download(Path.home() / 'Downloads', fetch, platform.machine())
