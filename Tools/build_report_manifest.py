"""Build the original report inventory and explicit source-method requirements."""
import argparse
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
ID = r'UA_(?:EFFECT_\d{3}_\d{2}|(?:FUNC|NET|NFR|MATCH)_\d{3})'


def attributes_before(text, position):
    blocks = []
    cursor = position - 1
    while cursor >= 0 and text[cursor].isspace(): cursor -= 1
    while cursor >= 0 and text[cursor] == ']':
        end, depth, quoted = cursor + 1, 0, False
        while cursor >= 0:
            char = text[cursor]
            if char == '"':
                backslashes, previous = 0, cursor - 1
                while previous >= 0 and text[previous] == '\\':
                    backslashes += 1; previous -= 1
                if backslashes % 2 == 0: quoted = not quoted
            if not quoted:
                if char == ']': depth += 1
                elif char == '[':
                    depth -= 1
                    if depth == 0: break
            cursor -= 1
        if cursor < 0: raise ValueError('Unbalanced NUnit attribute block')
        blocks.insert(0, text[cursor:end])
        cursor -= 1
        while cursor >= 0 and text[cursor].isspace(): cursor -= 1
    return '\n'.join(blocks)


def tagged_methods(path, platform):
    text = path.read_text(encoding='utf-8-sig')
    namespace = re.search(r'namespace\s+([\w.]+)', text)[1]
    # Class boundaries matter because promo/event tests use multiple fixtures.
    classes = list(re.finditer(r'\bclass\s+(\w+)', text))
    found = []
    for match in re.finditer(r'\bpublic\s+(?:void|IEnumerator)\s+(\w+)\s*\(', text):
        attrs, method = attributes_before(text, match.start()), match[1]
        cases = re.findall(r'Property\("ReportCaseId",\s*"(' + ID + r')"\)', attrs)
        if not cases:
            continue
        owner = [c for c in classes if c.start() < match.start()][-1][1]
        count = len(re.findall(r'\bTestCase\(', attrs)) or 1
        for case_id in cases:
            target = 'StandaloneWindows64' if case_id == 'UA_NFR_004' else platform
            found.append((case_id, {'method': f'{namespace}.{owner}.{method}', 'instances': count, 'platform': target}))
    return found


def build(source):
    pages = json.loads(Path(source).read_text(encoding='utf-8-sig'))
    text = '\n'.join(page['text'] for page in pages if 136 <= page['page'] <= 153)
    positions = list(re.finditer(ID, text))
    cases = {}
    for i, match in enumerate(positions):
        case_id = match[0]
        end = positions[i+1].start() if i+1 < len(positions) else len(text)
        chunk = text[match.end():end]
        if not re.search(r'Same\s+as\s+expected\s+result', chunk):
            continue
        raw = re.split(r'Same\s+as\s+expected\s+result', chunk)[0]
        lines = [' '.join(line.split()) for line in raw.splitlines() if line.strip()]
        name = lines[0]
        expected = ' '.join(lines[1:])
        cases[case_id] = {'case_id': case_id, 'name': name, 'expected': expected,
                          'report_expected': expected, 'checks': [], 'required': [],
                          'limitations': [], 'oracle_notes': []}
    # A few PDF table cells share a line or continue on the next page.
    cases['UA_FUNC_006']['name'] = 'Initialise a Match'
    cases['UA_FUNC_006']['expected'] = 'Both players receive the required initial zones and resources. Opening-hand and Mulligan processing preserve card counts and follow the defined setup rules.'
    cases['UA_EFFECT_084_01']['expected'] = "Playing the character draws one card, then places one selected hand card into the Sideline in the correct order."
    cases['UA_EFFECT_094_03']['expected'] = "Up to one Rei Ayanami from the player's Sideline can be placed face down under an eligible friendly Shinji Ikari with no face-down cards underneath. Invalid selections are rejected."
    # Restore complete original cells split across PDF pages or sharing a title line.
    for case_id in ('UA_FUNC_006', 'UA_EFFECT_084_01', 'UA_EFFECT_094_03'):
        cases[case_id]['report_expected'] = cases[case_id]['expected']
    cases['UA_EFFECT_100_01']['name'] = 'Activate Up to Two AP'
    cases['UA_EFFECT_100_01']['report_expected'] = 'Adding 2 AP to the player.'
    cases['UA_EFFECT_100_01']['expected'] = 'After paying the Event cost, the player recovers up to two AP without exceeding the maximum AP.'
    for case_id in ('UA_EFFECT_070_01', 'UA_EFFECT_070_02', 'UA_EFFECT_070_03', 'UA_EFFECT_105_04', 'UA_EFFECT_105_05'):
        cases[case_id]['oracle_notes'].append('Printed Japanese 場外 means Sideline, a different zone from Removal Area. Report wording is retained in report_expected; the test oracle uses Sideline.')
    cases['UA_EFFECT_070_01']['name'] = 'Inspect Cards and Select Sideline Placement'
    cases['UA_EFFECT_070_01']['expected'] = 'The player views the top three cards and can place zero or one into the Sideline. Selecting more than one is prevented.'
    cases['UA_EFFECT_070_02']['expected'] = 'Inspected cards not placed into the Sideline return to the top of the deck in the selected order, without duplication or loss.'
    cases['UA_EFFECT_105_04']['expected'] = 'Being sidelined draws two cards. After optionally placing one hand card into the Sideline, the player can deploy up to one eligible red Rei Ayanami from the Sideline in Rested state.'
    cases['UA_EFFECT_105_05']['name'] = 'Validate Optional Discard and Recovery'
    cases['UA_EFFECT_105_05']['expected'] = 'Declining the optional hand-card discard prevents conditional deployment. Declining deployment is permitted, and ineligible recovery targets cannot be selected.'
    cases['UA_EFFECT_100_01']['oracle_notes'].append('Current AP model automatically restores numeric AP after payment, capped at MaximumActionPoints; it does not provide an AP-card selection interface.')
    sources = [
        ('Assets/Tests/EditMode/ReportCardCases069To085Tests.cs', 'EditMode'),
        ('Assets/Tests/EditMode/ReportCardCasesPromoAndEventsTests.cs', 'EditMode'),
        ('Assets/Script/Editor/Tests/ReportApplicationCasesTests.cs', 'EditMode'),
        ('Assets/Tests/PlayMode/ReportInterfaceCasesTests.cs', 'PlayMode'),
        ('Assets/Tests/EditMode/ReportCoreFunctionalCasesTests.cs', 'EditMode'),
        ('Assets/Tests/PlayMode/ReportNetworkCasesTests.cs', 'PlayMode'),
        ('Assets/Tests/PlayMode/ReportNormalRaidDropTests.cs', 'PlayMode'),
    ]
    for path, platform in sources:
        if not (ROOT / path).exists():
            continue
        for case_id, requirement in tagged_methods(ROOT / path, platform):
            cases[case_id]['required'].append(requirement)
    for file in ('report-card-a-coverage.json', 'report-card-b-coverage.json', 'report-app-coverage.json', 'report-core-coverage.json', 'report-network-coverage.json'):
        path = ROOT / 'docs/testing' / file
        if not path.exists():
            continue
        data = json.loads(path.read_text(encoding='utf-8-sig'))
        if isinstance(data, dict): data = data.get('cases', [])
        for item in data:
            case = cases[item['case_id']]
            case['checks'].extend(item.get('checks', []))
            case['limitations'].extend(item.get('limitations', []))
            case.setdefault('scope_notes', []).extend(item.get('scope_notes', []))
            case['oracle_notes'].extend(item.get('assumptions', []))
            case['required'].extend(item.get('external_required', []))
    if len(cases) != 83:
        raise ValueError(f'Expected 83 report cases; extracted {len(cases)}')
    for case in cases.values():
        if not case['required']:
            case['limitations'].append('No executable mapping was established for this report case.')
    return {'report_source': str(Path(source).resolve()), 'report_modified': False,
            'inventory': {'EFFECT': 61, 'FUNC': 10, 'NET': 6, 'NFR': 4, 'MATCH': 2},
            'cases': sorted(cases.values(), key=lambda case: case['case_id'])}


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', required=True)
    parser.add_argument('--output', required=True)
    args = parser.parse_args()
    result = build(args.source)
    Path(args.output).write_text(json.dumps(result, indent=2, ensure_ascii=False), encoding='utf-8')
    print(f"Manifest: {len(result['cases'])} cases, {sum(len(c['required']) for c in result['cases'])} required methods")
