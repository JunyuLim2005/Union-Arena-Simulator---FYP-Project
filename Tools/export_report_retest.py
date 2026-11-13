"""Export a focused retest without rewriting the historical 83-case result."""
import argparse
import csv
import hashlib
import json
from pathlib import Path
from report_results import evaluate_case, markdown, read_evidence

IDS = ['UA_EFFECT_079_01', 'UA_EFFECT_080_01', 'UA_EFFECT_093_01',
       'UA_EFFECT_105_01', 'UA_NET_002', 'UA_NFR_003']


def export_retest(manifest_path, runs, output):
    manifest = json.loads(Path(manifest_path).read_text(encoding='utf-8-sig'))
    cases = [case for case in manifest['cases'] if case['case_id'] in IDS]
    if {case['case_id'] for case in cases} != set(IDS):
        raise ValueError('The six original failed cases must all be mapped.')
    entries, batches = [], []
    manifest_fingerprint = hashlib.sha256(json.dumps(manifest, sort_keys=True).encode()).hexdigest()
    for path in runs:
        evidence, batch = read_evidence(path)
        if batch['manifest_fingerprint'] != manifest_fingerprint:
            raise ValueError('Execution manifest differs from the retest manifest.')
        entries.extend(evidence); batches.append(batch)
    if len({batch['source_fingerprint'] for batch in batches}) != 1:
        raise ValueError('Retest batches use different source versions.')
    output = Path(output); output.mkdir(parents=True, exist_ok=True)
    rows, details = [], []
    for case in cases:
        historical_notes = []
        if case['case_id'] == 'UA_EFFECT_093_01':
            prediction = 'Public reveal assertion is expected to expose missing production behavior: Eva093Rule currently does not record a public reveal.'
            # This is an old defect prediction, not an unimplemented test clause.
            # Retain it as history; the unchanged public-reveal assertion decides the retest.
            if prediction in case.get('limitations', []):
                historical_notes.append(prediction)
                case = {**case, 'limitations': [note for note in case['limitations'] if note != prediction]}
        result = evaluate_case(case, entries)
        failures = [e['message'] for e in result['evidence'] if e['result'] != 'Passed']
        actual = f"{result['passed_instances']} mapped instances passed; {result['failed_instances']} failed."
        actual += ' ' + ' '.join(result['missing'] + result['limitations'] + failures)
        row = {'Test Case ID': case['case_id'], 'Test Case Name': case['name'],
               'Expected Result': case['expected'], 'Actual Result': actual.strip(), 'Test Status': result['status']}
        rows.append(row); details.append({'case_id': case['case_id'], 'historical_notes': historical_notes, **result})
        text = f"# Retest: {case['case_id']}\n\n"
        text += '| ' + ' | '.join(row) + ' |\n|' + '|'.join(['---'] * 5) + '|\n'
        text += '| ' + ' | '.join(markdown(value) for value in row.values()) + ' |\n\n'
        text += '## Execution evidence\n\n'
        if historical_notes:
            text += 'Historical metadata predicted a missing reveal. This is retained as history, not a coverage blocker; all original public-reveal assertions were re-executed unchanged.\n\n'
        for evidence in result['evidence']:
            text += f"- `{evidence['identity']}`: **{evidence['result']}**, {evidence['platform']}, run `{evidence['run']}`.\n"
            text += f"  XML: `{evidence['xml']}`\n"
            if evidence['message']: text += '\n```text\n' + evidence['message'] + '\n```\n'
        text += '\nScope: this retest does not re-execute the other 77 report cases.\n'
        (output / (case['case_id'] + '.md')).write_text(text, encoding='utf-8')
    with (output / 'retest-results.csv').open('w', encoding='utf-8-sig', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0])); writer.writeheader(); writer.writerows(rows)
    counts = {status: sum(row['Test Status'] == status for row in rows) for status in ('Pass', 'Fail', 'Blocked', 'Not Run')}
    summary = {'scope': 'Focused retest of six previously failed cases; other 77 not rerun.',
               'report_cases': 6, 'statuses': counts, 'runs': batches}
    (output / 'summary.json').write_text(json.dumps(summary, indent=2), encoding='utf-8')
    (output / 'case-evidence.json').write_text(json.dumps(details, indent=2), encoding='utf-8')
    (output / 'manifest.json').write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding='utf-8')
    lines = ['# Retest of Six Previously Failed Report Cases', '', '| Case | Previous | Retest | Details |', '|---|---|---|---|']
    lines += [f"| {row['Test Case ID']} | Fail | {row['Test Status']} | [Evidence]({row['Test Case ID']}.md) |" for row in rows]
    lines += ['', 'The other 77 report cases were not re-executed. Historical 83-case results remain unchanged.',
              '', 'Status totals: ' + ', '.join(f'{status}={count}' for status, count in counts.items())]
    (output / 'SUMMARY.md').write_text('\n'.join(lines) + '\n', encoding='utf-8')
    return summary


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--manifest', required=True)
    parser.add_argument('--run', action='append', required=True)
    parser.add_argument('--output', required=True)
    args = parser.parse_args()
    print(json.dumps(export_retest(args.manifest, args.run, args.output), indent=2))
