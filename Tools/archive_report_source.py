"""Archive the exact authored inputs identified by a completed report run."""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import shutil


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--run', required=True)
    parser.add_argument('--output', required=True)
    args = parser.parse_args()
    project = Path(__file__).resolve().parents[1]
    run = Path(args.run).resolve()
    destination = Path(args.output).resolve()
    destination.relative_to(project)
    destination.mkdir(parents=True, exist_ok=True)
    font_info = json.loads((run / 'font-cache-before.json').read_text(encoding='utf-8-sig'))
    if isinstance(font_info, dict): font_info = [font_info]
    fonts = {item['path']: item for item in font_info}
    archived = []
    with (run / 'source-before.csv').open(encoding='utf-8-sig', newline='') as stream:
        for row in csv.DictReader(stream):
            relative = Path(row['path'])
            source = (project / relative).resolve()
            source.relative_to(project)
            expected = row['sha256']
            if row['path'] in fonts:
                source = run / 'source-before' / relative.name
                expected = fonts[row['path']]['full_sha256']
            actual = hashlib.sha256(source.read_bytes()).hexdigest()
            if actual.lower() != expected.lower():
                raise ValueError(f'Source no longer matches execution evidence: {source}')
            target = destination / relative
            target.resolve().relative_to(destination)
            target.parent.mkdir(parents=True, exist_ok=True)
            if target.exists() and hashlib.sha256(target.read_bytes()).hexdigest() != actual:
                raise ValueError(f'Refuse to overwrite a different source snapshot: {target}')
            shutil.copy2(source, target)
            if hashlib.sha256(target.read_bytes()).hexdigest() != actual:
                raise ValueError(f'Archive copy verification failed: {target}')
            archived.append({'path': row['path'], 'archived_sha256': actual,
                             'authored_source_sha256': row['sha256']})
    (destination / 'archive-info.json').write_text(json.dumps({
        'source_run': str(run), 'files': archived,
        'font_cache_note': 'Font assets use exact pre-run cache snapshots; other raw runs retain their own before/after caches.'
    }, indent=2), encoding='utf-8')
    print(f'Archived and verified {len(archived)} source files: {destination}')
