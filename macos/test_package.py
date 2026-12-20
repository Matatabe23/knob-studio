"""Exercise the actual release ZIP using an isolated destination on each Mac runner."""
import hashlib
from pathlib import Path
import sys
import tempfile

import updates


def main(archive, tag):
    with archive.open('rb') as f:
        asset = dict(size=archive.stat().st_size,
                     digest='sha256:'+hashlib.file_digest(f, 'sha256').hexdigest())
    with tempfile.TemporaryDirectory() as root:
        folder = Path(root)
        candidate = updates.prepare(updates.Package(archive, tag, asset), folder)
        current = folder / 'Previous.app'
        current.mkdir()
        (current / 'previous').touch()

        def reject(_):
            raise OSError('Test launch failure')

        try:
            updates.replace_bundle(current, candidate, reject)
        except OSError:
            assert (current / 'previous').is_file()
        else:
            raise AssertionError('Expected rollback')
        updates.replace_bundle(current, candidate, lambda app: updates.validate_bundle(app, tag[1:]))
        assert not candidate.exists()
        assert not list(folder.glob('*.backup'))
        print('Release archive verified, launched offscreen, restored on failure and replaced')


if __name__ == '__main__':
    main(Path(sys.argv[1]), sys.argv[2])
