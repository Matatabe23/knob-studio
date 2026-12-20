import hashlib
import io
import json
from pathlib import Path
import tempfile
import unittest
from updates import download, select


class Updates(unittest.TestCase):
    def test_select_download_and_reject_corruption(self):
        payload = b'test package'
        asset = dict(name='KnobStudio-macOS-arm64.zip', size=len(payload),
                     digest='sha256:'+hashlib.sha256(payload).hexdigest())
        latest = dict(tag_name='v2.10.0', assets=[asset])
        self.assertIsNone(select(latest, 'x86_64', (2,9,9)))
        self.assertIsNone(select(latest, 'arm64', (2,10,0)))
        self.assertIsNone(select(dict(latest, prerelease=True), 'arm64', (2,9,9)))
        self.assertEqual(select(latest, 'arm64', (2,9,9)), asset)
        with tempfile.TemporaryDirectory() as root:
            def fetch(url):
                return io.BytesIO(payload if url.endswith('.zip') else json.dumps(latest).encode())
            path = download(Path(root), fetch, 'arm64', (2,9,9))
            self.assertEqual(path.read_bytes(), payload)
            path.unlink()
            payload = b'fake package'
            with self.assertRaises(ValueError):
                download(Path(root), fetch, 'arm64', (2,9,9))
            self.assertFalse(path.exists())
