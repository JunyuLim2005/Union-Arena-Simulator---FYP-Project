"""Fail-closed report-case aggregation from fresh Unity NUnit execution evidence."""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import xml.etree.ElementTree as ET
from datetime import datetime, timedelta, timezone


def evaluate_case(case, evidence):
    selected, missing = [], []
    for requirement in case.get('required', []):
        matches = [e for e in evidence if e['method'] == requirement['method']
                   and e['platform'] == requirement['platform']]
        # Never combine separate attempts to manufacture a complete parameter set.
        if matches:
            latest = matches[-1]['run']
            matches = [e for e in matches if e['run'] == latest]
        matches = list({e['identity']: e for e in matches}.values())
        selected.extend(matches)
        expected = requirement['instances']
        if len(matches) != expected:
            missing.append(f"{requirement['method']}: expected {expected} instances, observed {len(matches)}")
    limitations = list(case.get('limitations', []))
    failed = [e for e in selected if e['result'] == 'Failed']
    incomplete = [e for e in selected if e['result'] != 'Passed']
    if failed:
        status = 'Fail'
    elif not selected:
        status = 'Not Run'
    elif missing or limitations or incomplete or not case.get('required'):
        status = 'Blocked'
    else:
        status = 'Pass'
    return {'status': status, 'evidence': selected, 'missing': missing,
            'limitations': limitations, 'passed_instances': sum(e['result'] == 'Passed' for e in selected),
            'failed_instances': len(failed)}


def read_evidence(run_path):
    run_path = Path(run_path)
    info = json.loads((run_path / 'run-info.json').read_text(encoding='utf-8-sig'))
    before = (run_path / 'source-before.csv').read_bytes()
    after = (run_path / 'source-after.csv').read_bytes()
    if before != after:
        raise ValueError(f'Source changed during execution; refuse certification: {run_path}')
    pinned_manifest = (run_path / 'manifest.json').read_bytes()
    if hashlib.sha256(pinned_manifest).hexdigest().lower() != info.get('manifest_sha256', '').lower():
        raise ValueError(f'Missing or mismatched pinned report manifest: {run_path}')
    if not (run_path / 'exit.json').exists():
        raise ValueError(f'Execution has not finished: {run_path}')
    exit_code = json.loads((run_path / 'exit.json').read_text(encoding='utf-8-sig'))['exit_code']
    if exit_code not in (0, 2):
        raise ValueError(f'Abnormal Unity/player exit {exit_code}: {run_path}')
    root = ET.parse(run_path / 'results.xml').getroot()
    if not root.get('end-time') or int(root.get('total', '-1')) != len(list(root.iter('test-case'))):
        raise ValueError(f'Incomplete NUnit execution XML: {run_path}')
    if exit_code == 2 and not root.get('result', '').startswith('Failed'):
        raise ValueError(f'Unity failed but NUnit XML does not explain the failure: {run_path}')
    parent_failures = {}
    for suite in root.iter('test-suite'):
        message = suite.findtext('failure/message')
        if suite.get('result', '').startswith('Failed') and suite.get('site') != 'Child' and message:
            for test in suite.iter('test-case'):
                parent_failures[id(test)] = 'Fixture/suite failure: ' + message
    entries = []
    for test in root.iter('test-case'):
        classname = test.get('classname', '')
        methodname = test.get('methodname') or test.get('name', '').split('(')[0]
        method = f'{classname}.{methodname}' if classname else test.get('fullname', '').split('(')[0]
        entries.append({'method': method, 'identity': test.get('fullname', test.get('name')),
                        'result': 'Failed' if id(test) in parent_failures else test.get('result'), 'platform': info['platform'], 'run': info['run_id'],
                        'xml': str((run_path / 'results.xml').resolve()),
                        'message': parent_failures.get(id(test)) or test.findtext('failure/message') or test.findtext('reason/message') or '',
                        'output': test.findtext('output') or '', 'duration': test.get('duration', '')})
    if not entries:
        raise ValueError(f'No executed NUnit instances in {run_path}')
    start = root.get('start-time', '')
    if not start or start.startswith('0001-'):
        # UTF standalone aggregation can use default DateTime for its wrapper.
        # Actual child instance timestamps are the execution evidence, not launch time.
        starts = [test.get('start-time') for test in root.iter('test-case')
                  if test.get('start-time') and not test.get('start-time').startswith('0001-')]
        start = min(starts) if starts else ''
    malaysia = ''
    if start:
        instant = datetime.fromisoformat(start.replace('Z', '+00:00'))
        if instant.tzinfo is None: instant = instant.replace(tzinfo=timezone.utc)
        malaysia = instant.astimezone(timezone(timedelta(hours=8))).isoformat()
    return entries, {'run_id': info['run_id'], 'platform': info['platform'],
                     'execution_started_utc': start, 'execution_started_malaysia': malaysia,
                     'instances': len(entries), 'source_consistent': True,
                     'source_fingerprint': hashlib.sha256(before).hexdigest(),
                     'manifest_fingerprint': hashlib.sha256(json.dumps(json.loads(pinned_manifest), sort_keys=True).encode()).hexdigest(),
                     'font_fingerprint_policy': info.get('font_fingerprint_policy', ''),
                     'xml_sha256': hashlib.sha256((run_path / 'results.xml').read_bytes()).hexdigest()}


def markdown(value):
    return str(value).replace('|', '\\|').replace('\r', '').replace('\n', '<br>')


def export(manifest, runs, output):
    cases = manifest['cases']
    ids = [case['case_id'] for case in cases]
    card_counts = {'069': 4, '084': 3, '074': 4, '070': 4, '071': 4, '102': 3, '085': 4,
                   '093': 5, '075': 5, '105': 6, '080': 5, '079': 7, '094': 4, '100': 3}
    original_ids = {f'UA_EFFECT_{card}_{i:02}' for card, count in card_counts.items() for i in range(1, count+1)}
    original_ids.update(f'UA_{group}_{i:03}' for group, count in [('FUNC', 10), ('NET', 6), ('NFR', 4), ('MATCH', 2)] for i in range(1, count+1))
    if len(ids) != 83 or set(ids) != original_ids:
        raise ValueError('Manifest must contain exactly 83 unique original report cases')
    evidence, run_summaries, execution_errors = [], [], []
    for path in runs:
        try:
            entries, summary = read_evidence(path)
        except (ValueError, OSError, ET.ParseError) as error:
            info_path = Path(path) / 'run-info.json'
            info = json.loads(info_path.read_text(encoding='utf-8-sig')) if info_path.exists() else {}
            execution_errors.append({'run': str(path), 'platform': info.get('platform', 'Unknown'), 'error': str(error)})
            continue
        evidence.extend(entries)
        run_summaries.append(summary)
    if len({run['source_fingerprint'] for run in run_summaries}) > 1:
        raise ValueError('Runs use different source versions; rerun every platform against the same source.')
    expected_manifest = hashlib.sha256(json.dumps(manifest, sort_keys=True).encode()).hexdigest()
    if any(run['manifest_fingerprint'] != expected_manifest for run in run_summaries):
        raise ValueError('The export manifest differs from the manifest pinned at execution time.')
    output = Path(output)
    output.mkdir(parents=True, exist_ok=True)
    rows = []
    evaluated = []
    for case in cases:
        result = evaluate_case(case, evidence)
        blocked_platforms = {r['platform'] for r in case.get('required', [])}
        errors = [e for e in execution_errors if e['platform'] in blocked_platforms or e['platform'] == 'Unknown']
        if errors:
            result['missing'].extend('Execution prerequisite: ' + e['error'] for e in errors)
            if result['status'] != 'Fail':
                result['status'] = 'Blocked'
        actual = (f"{result['passed_instances']} mapped instances passed; "
                  f"{result['failed_instances']} failed. " +
                  ' '.join(result['missing'] + result['limitations']))
        failures = [e['message'] for e in result['evidence'] if e['result'] != 'Passed']
        if failures:
            actual += ' Observed: ' + ' | '.join(failures)
        row = {'Test Case ID': case['case_id'], 'Test Case Name': case['name'],
               'Expected Result': case['expected'], 'Actual Result': actual.strip(),
               'Test Status': result['status']}
        rows.append(row)
        text = f"# {case['case_id']} — {case['name']}\n\n"
        text += '| ' + ' | '.join(row.keys()) + ' |\n|' + '|'.join(['---'] * 5) + '|\n'
        text += '| ' + ' | '.join(markdown(value) for value in row.values()) + ' |\n\n'
        if case.get('oracle_notes'):
            text += '## Expected-result corrections (report unchanged)\n\n' + '\n'.join('- ' + n for n in case['oracle_notes']) + '\n\n'
        text += '## Original report expected result\n\n' + case.get('report_expected', case['expected']) + '\n\n'
        text += '## Required checks\n\n' + '\n'.join('- ' + item for item in case.get('checks', [])) + '\n\n'
        if case.get('scope_notes'):
            text += '## Test conditions and scope\n\n' + '\n'.join('- ' + item for item in case['scope_notes']) + '\n\n'
        text += '## Actual execution evidence\n\n'
        for e in result['evidence']:
            text += f"- `{e['identity']}`: **{e['result']}**, {e['platform']}, run `{e['run']}`, {e['duration']} seconds.\n"
            text += f"  XML: `{e['xml']}`\n"
            if e['message']:
                text += '\n```text\n' + e['message'] + '\n```\n'
            if e['output']:
                text += '\n```text\n' + e['output'] + '\n```\n'
        (output / (case['case_id'] + '.md')).write_text(text, encoding='utf-8')
        evaluated.append({'case_id': case['case_id'], **result})
    with (output / 'report-83-results.csv').open('w', encoding='utf-8-sig', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0]))
        writer.writeheader(); writer.writerows(rows)
    counts = {status: sum(row['Test Status'] == status for row in rows)
              for status in ('Pass', 'Fail', 'Blocked', 'Not Run')}
    summary = {'report_cases': 83, 'statuses': counts, 'runs': run_summaries, 'execution_errors': execution_errors,
               'scope': 'Original report IDs; NUnit instance counts are separate. Actual NGO tests use loopback, not physical LAN.'}
    (output / 'summary.json').write_text(json.dumps(summary, indent=2), encoding='utf-8')
    (output / 'case-evidence.json').write_text(json.dumps(evaluated, indent=2), encoding='utf-8')
    (output / 'manifest.json').write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding='utf-8')
    lines = ['# Original 83 Report Case Results', '', '| Status | Cases |', '|---|---:|']
    lines += [f'| {key} | {value} |' for key, value in counts.items()]
    lines += ['', 'A Pass requires every mapped check and parameterized instance to pass on its required platform.',
              'Blocked includes incomplete coverage or an unmet execution prerequisite; it is not silently counted as Pass.',
              'The report was not modified. Original expected-result wording and separate oracle corrections are retained.',
              '', '| Case | Status | Evidence |', '|---|---|---|']
    lines += [f"| {row['Test Case ID']} | {row['Test Status']} | [{row['Test Case ID']}.md]({row['Test Case ID']}.md) |" for row in rows]
    (output / 'SUMMARY.md').write_text('\n'.join(lines) + '\n', encoding='utf-8')
    card_ids = {'069':'UA44BT_EVA-1-069C', '084':'UA44BT_EVA-1-084C', '074':'UA44BT_EVA-1-074U',
                '070':'UAPR_EVA-1-070U', '071':'UA44BT_EVA-1-071R', '102':'UA44ST_EVA-1-102R',
                '085':'UA44BT_EVA-1-085R', '093':'UA44BT_EVA-1-093C', '075':'UA44BT_EVA-1-075R',
                '105':'UA44ST_EVA-1-105SR', '080':'UA44BT_EVA-1-080SR_star', '079':'UAPR_EVA-1-079UR',
                '094':'UA44BT_EVA-1-094C', '100':'UA44BT_EVA-1-100U'}
    card_output = output / 'Cards'
    card_output.mkdir(exist_ok=True)
    for number, card_id in card_ids.items():
        card_rows = [row for row in rows if row['Test Case ID'].startswith('UA_EFFECT_' + number + '_')]
        printed_id = card_id.replace('_EVA', '/EVA').replace('_star', '★')
        text = '# ' + printed_id + '\n\n| Case | Status | Evidence |\n|---|---|---|\n'
        text += '\n'.join(f"| {row['Test Case ID']} | {row['Test Status']} | [Result](../{row['Test Case ID']}.md) |" for row in card_rows)
        (card_output / (card_id + '.md')).write_text(text + '\n', encoding='utf-8')
    return summary


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--manifest', required=True)
    parser.add_argument('--run', action='append', required=True)
    parser.add_argument('--output', required=True)
    args = parser.parse_args()
    data = json.loads(Path(args.manifest).read_text(encoding='utf-8-sig'))
    print(json.dumps(export(data, args.run, args.output), indent=2))
