"""Export this fresh NUnit batch into auditable per-card evidence files."""
from pathlib import Path
from collections import Counter
from datetime import datetime, timezone, timedelta
import copy
import csv
import hashlib
import json
import re
import shutil
import xml.etree.ElementTree as ET

RAW = Path(__file__).resolve().parent
OUT = RAW.parent.parent
PROJECT = OUT.parent
SOURCE = RAW / "Unity-CardEffects.xml"
run = json.loads((RAW / "run-info.json").read_text(encoding="utf-8-sig"))
exit_info = json.loads((RAW / "exit-info.json").read_text(encoding="utf-8-sig"))
tree = ET.parse(SOURCE)
root = tree.getroot()
cases = root.findall(".//test-case")
parents = {child: parent for parent in root.iter() for child in parent}

def report_ids(case):
    """NUnit puts method properties on parameterised parent suites."""
    result = set()
    node = case
    while node is not None:
        result.update(prop.get("value") for prop in node.findall("./properties/property")
                      if prop.get("name") == "ReportCaseId")
        node = parents.get(node)
    return result
assert cases and len(cases) == int(root.attrib["total"])
assert len({c.attrib["fullname"] for c in cases}) == len(cases)
assert exit_info["exit_code"] == 0 or int(root.get("failed", "0")) > 0

CARDS = {
    "069": "UA44BT/EVA-1-069C", "084": "UA44BT/EVA-1-084C",
    "074": "UA44BT/EVA-1-074U", "070": "UAPR/EVA-1-070U",
    "071": "UA44BT/EVA-1-071R", "102": "UA44ST/EVA-1-102R",
    "085": "UA44BT/EVA-1-085R", "093": "UA44BT/EVA-1-093C",
    "075": "UA44BT/EVA-1-075R", "105": "UA44ST/EVA-1-105SR",
    "080": "UA44BT/EVA-1-080SR★", "079": "UAPR/EVA-1-079UR",
    "094": "UA44BT/EVA-1-094C", "100": "UA44BT/EVA-1-100U",
}

# Related evidence is deliberately not certification of every report-case branch.
# Each list position is the suffix of the report's current UA_EFFECT case ID.
LINKS = {
 "069": [["Eva069Generates"], ["Eva069Generates"], ["Eva069CannotPay"], ["Eva069Generates"]],
 "084": [["Eva084Draws"], ["Eva084Draws"], ["EvaDrawTriggers"]],
 "074": [["Eva074Costs", "Eva074Keeps"], ["Eva074OnPlay"], ["EvaActiveTrigger"], ["EvaActiveTrigger"]],
 "070": [["Eva070PromoOutsides"], ["Eva070PromoOutsides"], [], []],
 "071": [["Eva071Nullifies", "CharacterWithoutEva071"], ["Eva071Adds"], ["Eva071Requires"], ["Eva071Adds"]],
 "102": [["Eva102Keeps", "Eva102CanKeep"], [], ["EvaActiveTrigger"]],
 "085": [["Eva085Buff"], ["Eva085Move"], ["Eva085Buff", "Eva085Move"], ["EvaDrawTriggers"]],
 "093": [["Eva093Searches"], ["Eva093Searches", "Eva093Allows", "Eva093Zero", "Eva093Cancelling"], [], ["Eva093Activate"], ["Eva093Get"]],
 "075": [["Eva075OutsideActivationUses"], ["Eva075OutsideActivationRejects"], ["Eva075OnPlay"], ["Eva075OnPlay"], ["Eva075Color"]],
 "105": [["Eva105HasRaid", "NormallyPlayedRaid"], [], ["Eva105HasRaid"], ["Eva105WhenSidelined", "Eva105Deployment"], ["Eva105Declining", "Eva105WhenSidelined"], []],
 "080": [["Eva080Raids"], ["Eva080FrontActivation"], ["Eva080ActivationRequires"], ["Eva080Discount", "MultipleEva080"], ["Eva080FrontActivation", "Eva080RaidTrigger"]],
 "079": [["Eva079RaidAttaches"], ["Eva079RaidAttaches"], ["Eva079WithNo", "Eva079OneUnder"], ["Eva079TriggerTarget"], ["Eva079AttackEnd"], ["Eva079OneUnder", "Eva079PublicReveal", "Eva079OwnerCanReorder"], []],
 "094": [["Eva094MayBeUsed", "Eva094Rejects"], ["Eva094Retires"], ["Eva094Retires", "Eva094MayChooseNoRei", "Eva094Attached"], ["Eva094Special"]],
 "100": [["Eva100Pays", "Eva100Automatic"], ["Eva100Final", "MultipleEva100Finals"], ["Eva100Final"]],
}
GAPS = {
 "069_02": "Existing repeat-activation check does not explicitly reactivate the source before the second attempt.",
 "069_03": "Already-rested source is checked; the report also requests a wrong-phase variation.",
 "069_04": "Activated retirement is checked; a non-activated control is not explicit in the linked method.",
 "070_01": "Placement into Sideline and ordering are checked. The report must replace Removal Area with Sideline; see report-corrections.md. Verify all selection-limit variations.",
 "070_03": "No dedicated short-deck/private-inspection case is identified in these three selected fixtures.",
 "070_04": "The Draw trigger kind is asserted, but a dedicated executed Draw-trigger resolution for EVA-070 is not identified in this batch.",
 "071_03": "Distinct printed Energy values are checked; verify all requested colour/name/count negative variations.",
 "071_04": "Once-per-turn rejection is checked; the report also requests phase restrictions.",
 "102_01": "Keeping all and keeping none are checked; verify the one-card retention variation separately.",
 "102_02": "No dedicated fewer-than-two-cards scenario is identified in these selected fixtures.",
 "093_03": "Zero eligible candidates is covered separately; this is not the same as fewer than five cards remaining.",
 "075_02": "Insufficient discards are checked; verify AP, Energy, and source-zone variations separately.",
 "105_01": "Double Block/raid-state evidence is related; it is not alone proof of all Raid cost and movement checks.",
 "105_02": "No dedicated EVA-105 invalid-Raid command scenario is identified in this selected batch.",
 "105_06": "A Raid trigger-kind assertion is related evidence, but dedicated EVA-105 hand/Raid branch execution is not identified.",
 "079_07": "No dedicated EVA-079 Raid-trigger branch execution is identified in this selected batch.",
 "100_01": "Existing checks use automatic numeric AP recovery capped at maximum AP, not an AP-card selection interface.",
}

def method(c):
    return c.attrib.get("methodname", c.attrib["name"].split("(")[0])

def owners(c):
    name = method(c)
    result = set(re.findall(r"Eva(\d{3})", name)) & CARDS.keys()
    if name in {"EvaActiveTriggerUsesOpaqueFriendlyTargetAndExpiresEndOfTurn", "EvaDrawTriggersDrawExactlyOneCard"}:
        result = set(re.findall(r"EVA-1-(\d{3})", c.attrib["fullname"])) & CARDS.keys()
    if name == "NormallyPlayedRaidCardsDoNotEnablePostRaidAbilities":
        result = {"079", "080", "105"}
    if name == "SidelinedEffectCompletesBeforeEva079AttackEndEffect":
        result = {"079", "105"}
    return result

def clean(value):
    return str(value).replace("|", "\\|").replace("\n", " ").replace("\r", " ")

def human(name):
    name = re.sub(r"^Eva\d{3}", "", name)
    return re.sub(r"(?<=[a-z0-9])(?=[A-Z])", " ", name)

def status(c):
    return {"Passed": "Pass", "Failed": "Fail", "Skipped": "Not Run", "Inconclusive": "Blocked"}.get(c.get("result"), c.get("result", "Unknown"))

def source_info(c):
    cls = c.get("classname", "").split(".")[-1]
    path = PROJECT / "Assets" / "Tests" / "EditMode" / (cls + ".cs")
    lines = path.read_text(encoding="utf-8-sig").splitlines()
    start = next(i for i, line in enumerate(lines) if re.search(r"public\s+void\s+" + re.escape(method(c)) + r"\s*\(", line))
    end = next(i for i in range(start + 1, len(lines)) if re.fullmatch(r"        }\s*", lines[i]))
    return path, start + 1, "\n".join(lines[start:end + 1])

snapshots = RAW / "test-sources"
with (RAW / "source-sha256.csv").open(encoding="utf-8-sig", newline="") as f:
    baseline = list(csv.DictReader(f))
changed = [x["Path"] for x in baseline if hashlib.sha256(Path(x["Path"]).read_bytes()).hexdigest().upper() != x["Hash"].upper()]
assert not changed, "Source changed during the test run; do not certify this batch against the snapshot."
source_pairs = [(PROJECT / "Assets" / "Tests" / "EditMode" / (cls + ".cs"), snapshots / (cls + ".cs"))
                for cls in sorted({c.get("classname", "").split(".")[-1] for c in cases})]
for src, dest in source_pairs:
    assert not dest.exists() or dest.read_bytes() == src.read_bytes(), "Refusing to overwrite preserved source evidence."
snapshots.mkdir(exist_ok=True)
for src, dest in source_pairs:
    if not dest.exists():
        shutil.copy2(src, dest)
(RAW / "source-consistency.json").write_text(json.dumps({"changed_since_start": changed, "files_checked": len(baseline)}, indent=2), encoding="utf-8")

case_ids = {c.attrib["fullname"]: f"AUTO_{i:03d}" for i, c in enumerate(cases, 1)}
summary = []
mapping_rows = []
all_owned = set()
for code, card in CARDS.items():
    selected = [c for c in cases if code in owners(c)]
    assert selected, f"No executed evidence for {card}"
    all_owned.update(c.attrib["fullname"] for c in selected)
    filename = card.replace("/", "_").replace("★", "_star")
    counts = Counter(c.attrib["result"] for c in selected)
    attrs = {"id": "derived-" + code, "name": card, "result": "Failed" if counts["Failed"] else "Passed" if counts["Passed"] == len(selected) else "Inconclusive", "total": str(len(selected)), "testcasecount": str(len(selected)), "passed": str(counts["Passed"]), "failed": str(counts["Failed"]), "skipped": str(counts["Skipped"]), "inconclusive": str(counts["Inconclusive"]), "start-time": root.get("start-time", ""), "end-time": root.get("end-time", ""), "duration": str(sum(float(c.get("duration", "0")) for c in selected))}
    derived = ET.Element("test-run", attrs)
    props = ET.SubElement(derived, "properties")
    for key, value in {"CardId": card, "RunId": run["run_id"], "DerivedFrom": str(SOURCE), "Scope": "Filtered evidence from one Unity batch; shared cases may appear in several card files."}.items():
        ET.SubElement(props, "property", {"name": key, "value": value})
    suite = ET.SubElement(derived, "test-suite", {"type": "TestSuite", "name": card, "result": attrs["result"]})
    for c in selected:
        suite.append(copy.deepcopy(c))
    ET.indent(derived)
    ET.ElementTree(derived).write(OUT / (filename + ".xml"), encoding="utf-8", xml_declaration=True)
    lines = [f"# {card} - Automated Test Results", "", f"- Run ID: `{run['run_id']}`", f"- Test start (UTC): {root.get('start-time')}", f"- Test end (UTC): {root.get('end-time')}", "- Local timezone: Malaysia (UTC+08:00)", "- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests", f"- Source commit: `{run['git_commit']}`; working tree contains local changes.", f"- Source consistency: {len(baseline)} C# files matched their pre-run SHA-256 fingerprints.", f"- Executed automated instances for this card: **{len(selected)}**; Pass: **{counts['Passed']}**; Fail: **{counts['Failed']}**.", f"- Full batch XML: `{SOURCE.relative_to(OUT)}`", f"- Per-card XML: `{filename}.xml`", "", "These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.", "", "## Executed automated checks", "", "| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |", "|---|---|---|---|---|"]
    for c in selected:
        path, line, body = source_info(c)
        identity = case_ids[c.attrib["fullname"]]
        expected = "Assertions must hold: " + human(method(c)) + "."
        actual = f"Unity/NUnit: {c.get('result')}; duration {c.get('duration', '0')} s."
        failure = c.findtext("failure/message")
        if failure:
            actual += " " + failure
        lines.append(f"| {identity} | {clean(c.get('name'))} | {clean(expected)} | {clean(actual)} | {status(c)} |")
    lines += ["", "## Report-case evidence links", "", "These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.", "", "| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |", "|---|---|---|---|"]
    for n, prefixes in enumerate(LINKS[code], 1):
        report_id = f"UA_EFFECT_{code}_{n:02d}"
        dedicated = [c for c in selected if report_id in report_ids(c)]
        linked = [c for c in selected if c in dedicated or any(method(c).startswith(prefix) for prefix in prefixes)]
        ids = ", ".join(case_ids[c.attrib["fullname"]] for c in linked)
        outcome = "No dedicated check identified" if not linked else "Fail" if any(c.get("result") == "Failed" for c in linked) else "Pass" if all(c.get("result") == "Passed" for c in linked) else "Incomplete execution"
        note = (f"Dedicated report-case automation executed: {len(dedicated)} parameterised instance(s). Review the listed source assertions and any remaining integration requirements."
                if dedicated else GAPS.get(f"{code}_{n:02d}", "Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition."))
        if report_id == "UA_EFFECT_070_03":
            note += " Destination is Sideline (Japanese 場外), not Removal Area; see report-corrections.md."
        lines.append(f"| {report_id} | {ids or '-'} | {outcome} | {clean(note)} |")
        coverage = ("Dedicated checks passed" if all(c.get("result") == "Passed" for c in dedicated)
                    else "Dedicated checks failed") if dedicated else ("Not covered in selected batch" if not linked else "Review required")
        mapping_rows.append({"Card ID": card, "Report Test Case ID": report_id, "Executed Evidence IDs": ids, "Automation Result": outcome, "Report Coverage Status": coverage, "Coverage Notes": note})
    lines += ["", "## Exact execution references", ""]
    for c in selected:
        identity = case_ids[c.attrib["fullname"]]
        path, line, body = source_info(c)
        lines += [f"### {identity}", "", f"- NUnit full name: `{c.attrib['fullname']}`", f"- Original test-case ID: `{c.get('id')}`", f"- Source: `{path.relative_to(PROJECT)}:{line}`", f"- Preserved source: `{(snapshots / path.name).relative_to(OUT)}`", ""]
    (OUT / (filename + ".md")).write_text("\n".join(lines) + "\n", encoding="utf-8")
    summary.append({"Card ID": card, "Automated Instances": len(selected), "Pass": counts["Passed"], "Fail": counts["Failed"], "Skipped": counts["Skipped"], "Report File": filename + ".md", "XML File": filename + ".xml"})

assert len(summary) == 14 and len(mapping_rows) == 61
for name, rows in [("card-summary.csv", summary), ("report-case-mapping.csv", mapping_rows)]:
    with (OUT / name).open("w", newline="", encoding="utf-8-sig") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)
shared = [c for c in cases if c.attrib["fullname"] not in all_owned]
(RAW / "shared-checks.json").write_text(json.dumps([dict(c.attrib) for c in shared], ensure_ascii=False, indent=2), encoding="utf-8")
manifest = {"run_id": run["run_id"], "unique_automated_instances": len(cases), "passed": int(root.get("passed", "0")), "failed": int(root.get("failed", "0")), "skipped": int(root.get("skipped", "0")), "per_card_files": summary, "shared_checks_not_assigned_to_one_card": len(shared), "unique_checks_assigned_to_cards": len(all_owned), "report_case_links": len(mapping_rows), "report_cases_without_linked_evidence": [r["Report Test Case ID"] for r in mapping_rows if not r["Executed Evidence IDs"]], "report_cases_requiring_coverage_review": [r["Report Test Case ID"] for r in mapping_rows if r["Report Coverage Status"] == "Review required"], "source_files_unchanged": not changed, "full_xml_sha256": hashlib.sha256(SOURCE.read_bytes()).hexdigest()}
manifest["dedicated_report_case_results"] = {
    identity: {"total": len(items), "passed": sum(c.get("result") == "Passed" for c in items),
               "failed": sum(c.get("result") == "Failed" for c in items),
               "methods": sorted({method(c) for c in items})}
    for identity in sorted(set().union(*(report_ids(c) for c in cases)))
    for items in [[c for c in cases if identity in report_ids(c)]]
}
(RAW / "export-manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
malaysia = timezone(timedelta(hours=8))
start_local = datetime.strptime(root.attrib["start-time"], "%Y-%m-%d %H:%M:%SZ").replace(tzinfo=timezone.utc).astimezone(malaysia)
lines = ["# Card Effect Automated Test Results", "", f"Run: `{run['run_id']}`", f"Execution: {start_local.isoformat()} (Malaysia)", "", f"Fresh Unity batch: **{len(cases)} automated instances, {root.get('passed')} passed, {root.get('failed')} failed, {root.get('skipped')} skipped**. Unity exit code: {exit_info['exit_code']}.", "", "14 cards each have a Markdown result file and a derived XML evidence file. The XML files are filtered views of one actual batch, not separate Unity launches. Shared checks can appear in more than one card file, so per-card counts must not be added to calculate the unique batch total.", "", "## Per-card files", "", "| Card ID | Automated Instances | Pass | Fail | Result File |", "|---|---:|---:|---:|---|"]
for row in summary:
    lines.append(f"| {row['Card ID']} | {row['Automated Instances']} | {row['Pass']} | {row['Fail']} | [{row['Report File']}]({row['Report File']}) |")
lines += ["", "## Previously missing dedicated checks", "", "| Report Test Case | Executed Variations | Passed | Failed |", "|---|---:|---:|---:|"]
for identity, result in manifest["dedicated_report_case_results"].items():
    lines.append(f"| {identity} | {result['total']} | {result['passed']} | {result['failed']} |")
lines += ["", "The seven previous evidence gaps now have explicit report-case test methods. This does not automatically establish complete coverage for the other report cases, whose broader variations still require review.", "", "EVA-070 correction: Japanese 場外 is Sideline. See `report-corrections.md` before updating Section 4.4 or the appendix. The first extended run's two failures and exact executed source are retained under `_raw/20261106T141748Z`; only the incorrect test expectation was corrected."]
lines += ["", "## Scope and report use", "", "- These are existing domain/card-rule assertions, not standalone UI, performance, or physical-LAN tests.", "- `report-case-mapping.csv` links the report's current 61 card cases to related automated checks. It does not declare the 61 report cases all passed.", "- Review complete report-case variations before changing their statuses. Missing dedicated evidence is explicitly identified.", f"- {len(shared)} additional registry/invariant/shared checks are preserved in the raw XML and `shared-checks.json`.", "- Expected results should ultimately be checked against card text and applicable official rulings; this execution does not independently audit the rulings.", "", "## Raw evidence", "", f"- NUnit XML: `{SOURCE.relative_to(OUT)}`", f"- Editor log: `{(RAW / 'Unity-CardEffects.log').relative_to(OUT)}`", f"- Run configuration: `{(RAW / 'run-info.json').relative_to(OUT)}`", f"- Source fingerprints: `{(RAW / 'source-sha256.csv').relative_to(OUT)}`", f"- Source consistency check: `{(RAW / 'source-consistency.json').relative_to(OUT)}`", f"- Export manifest: `{(RAW / 'export-manifest.json').relative_to(OUT)}`", "", "The earlier sandbox attempt could not connect to Unity Licensing Client and did not execute tests. Its logs are preserved separately under `_raw/20261106T135107Z`."]
(OUT / "SUMMARY.md").write_text("\n".join(lines) + "\n", encoding="utf-8")

# One runnable output check: parsed subsets must exactly match their raw cases.
for row in summary:
    subset = ET.parse(OUT / row["XML File"]).getroot()
    leaves = subset.findall(".//test-case")
    assert len(leaves) == row["Automated Instances"]
    for c in leaves:
        original = next(x for x in cases if x.attrib["fullname"] == c.attrib["fullname"])
        def contract(element):
            return [(node.tag, node.attrib, node.text if node.text and node.text.strip() else None) for node in element.iter()]
        assert contract(original) == contract(c)
assert len(list(OUT.glob("UA*.md"))) == 14
assert len(list(OUT.glob("UA*.xml"))) == 14
print(json.dumps(manifest, ensure_ascii=False, indent=2))
