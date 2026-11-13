import importlib.util
from pathlib import Path
import tempfile
import unittest
import json
import hashlib


class ReportEvidenceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        path = Path(__file__).parents[1] / 'report_results.py'
        spec = importlib.util.spec_from_file_location('report_results', path)
        cls.module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(cls.module)
        cls.temp_root = Path(__file__).parents[2] / 'tmp' / 'report-exporter-tests'
        cls.temp_root.mkdir(parents=True, exist_ok=True)

    def evaluate(self, results, required=2, limitations=()):
        case = {'case_id': 'UA_EFFECT_070_01', 'required': [
            {'method': 'Suite.Check', 'instances': required, 'platform': 'EditMode'}],
            'limitations': list(limitations)}
        evidence = [{'method': 'Suite.Check', 'result': result, 'platform': 'EditMode',
                     'identity': str(i), 'run': 'run1', 'message': ''}
                    for i, result in enumerate(results)]
        return self.module.evaluate_case(case, evidence)

    def test_all_variations_required(self):
        self.assertEqual(self.evaluate(['Passed'])['status'], 'Blocked')
        self.assertEqual(self.evaluate(['Passed', 'Passed'])['status'], 'Pass')

    def test_failed_branch_is_not_hidden_by_passing_branches(self):
        self.assertEqual(self.evaluate(['Passed', 'Failed'])['status'], 'Fail')

    def test_skip_and_inconclusive_do_not_pass(self):
        for result in ['Skipped', 'Inconclusive', 'Ignored']:
            with self.subTest(result=result):
                self.assertEqual(self.evaluate(['Passed', result])['status'], 'Blocked')

    def test_no_evidence_is_not_run(self):
        self.assertEqual(self.evaluate([])['status'], 'Not Run')

    def test_known_uncovered_clause_is_blocked_even_with_green_checks(self):
        self.assertEqual(self.evaluate(['Passed', 'Passed'], limitations=['optional stay absent'])['status'], 'Blocked')

    def test_wrong_platform_does_not_certify_standalone(self):
        case = {'case_id': 'UA_NFR_004', 'required': [
            {'method': 'Suite.Check', 'instances': 1, 'platform': 'StandaloneWindows64'}], 'limitations': []}
        evidence = [{'method': 'Suite.Check', 'result': 'Passed', 'platform': 'PlayMode',
                     'identity': 'x', 'run': 'run1', 'message': ''}]
        self.assertEqual(self.module.evaluate_case(case, evidence)['status'], 'Not Run')

    def test_duplicate_xml_must_not_fill_missing_variations(self):
        case = {'case_id': 'X', 'required': [{'method': 'Suite.Check', 'instances': 2, 'platform': 'EditMode'}]}
        item = {'method': 'Suite.Check', 'result': 'Passed', 'platform': 'EditMode',
                'identity': 'same-instance', 'run': 'run1', 'message': ''}
        self.assertEqual(self.module.evaluate_case(case, [item, dict(item)])['status'], 'Blocked')

    def test_unexpected_extra_instance_is_not_silently_accepted(self):
        self.assertEqual(self.evaluate(['Passed'] * 3)['status'], 'Blocked')

    def make_run(self, folder, exit_code=0, parent_failure=False, complete=True):
        manifest = b'{"cases": []}'
        info = {'run_id': 'test', 'platform': 'EditMode',
                'manifest_sha256': hashlib.sha256(manifest).hexdigest()}
        (folder / 'run-info.json').write_text(json.dumps(info))
        (folder / 'manifest.json').write_bytes(manifest)
        (folder / 'source-before.csv').write_text('source-a')
        (folder / 'source-after.csv').write_text('source-a')
        (folder / 'exit.json').write_text(json.dumps({'exit_code': exit_code}))
        result = 'Failed' if parent_failure else 'Passed'
        failure = '<failure><message>OneTimeTearDown failed</message></failure>' if parent_failure else ''
        ending = 'end-time="2026-11-06 17:00:01Z"' if complete else ''
        xml = f'<test-run total="1" result="{result}" {ending}><test-suite result="{result}">{failure}'
        xml += '<test-case classname="Suite" methodname="Check" fullname="Suite.Check" result="Passed"/></test-suite></test-run>'
        (folder / 'results.xml').write_text(xml)

    def test_crash_cannot_certify_previously_flushed_passes(self):
        with tempfile.TemporaryDirectory(dir=self.temp_root) as tmp:
            folder = Path(tmp); self.make_run(folder, exit_code=-1)
            with self.assertRaisesRegex(ValueError, 'Abnormal'):
                self.module.read_evidence(folder)

    def test_suite_teardown_failure_invalidates_passing_children(self):
        with tempfile.TemporaryDirectory(dir=self.temp_root) as tmp:
            folder = Path(tmp); self.make_run(folder, exit_code=2, parent_failure=True)
            entries, _ = self.module.read_evidence(folder)
            self.assertEqual(entries[0]['result'], 'Failed')
            self.assertIn('OneTimeTearDown', entries[0]['message'])

    def test_child_failure_summary_does_not_fail_passing_siblings(self):
        with tempfile.TemporaryDirectory(dir=self.temp_root) as tmp:
            folder = Path(tmp); self.make_run(folder, exit_code=2, parent_failure=True)
            xml = (folder / 'results.xml').read_text().replace(
                '<test-suite result="Failed">', '<test-suite result="Failed" site="Child">').replace(
                'OneTimeTearDown failed', 'One or more child tests had errors')
            (folder / 'results.xml').write_text(xml)
            entries, _ = self.module.read_evidence(folder)
            self.assertEqual(entries[0]['result'], 'Passed')

    def test_unfinished_xml_cannot_certify_passes(self):
        with tempfile.TemporaryDirectory(dir=self.temp_root) as tmp:
            folder = Path(tmp); self.make_run(folder, complete=False)
            with self.assertRaisesRegex(ValueError, 'Incomplete'):
                self.module.read_evidence(folder)

    def test_changed_source_is_rejected(self):
        with tempfile.TemporaryDirectory(dir=self.temp_root) as tmp:
            folder = Path(tmp); self.make_run(folder)
            (folder / 'source-after.csv').write_text('source-b')
            with self.assertRaisesRegex(ValueError, 'Source changed'):
                self.module.read_evidence(folder)

    def test_changed_manifest_is_rejected(self):
        with tempfile.TemporaryDirectory(dir=self.temp_root) as tmp:
            folder = Path(tmp); self.make_run(folder)
            (folder / 'manifest.json').write_text('{"cases": [1]}')
            with self.assertRaisesRegex(ValueError, 'manifest'):
                self.module.read_evidence(folder)

    def test_source_inventory_counts_array_arguments_in_parameterized_attributes(self):
        path = Path(__file__).parents[1] / 'build_report_manifest.py'
        spec = importlib.util.spec_from_file_location('build_report_manifest', path)
        builder = importlib.util.module_from_spec(spec); spec.loader.exec_module(builder)
        source = '''namespace Suite { public class Tests {
        [TestCase("a", new[] { 1, 2 })]
        [TestCase("b", new[] { 3 })]
        [TestCase("c", new int[0])]
        [Property("ReportCaseId", "UA_FUNC_001")]
        public void Search(string name, int[] ids) { }
        } }'''
        with tempfile.TemporaryDirectory(dir=self.temp_root) as tmp:
            fixture = Path(tmp) / 'Example.cs'; fixture.write_text(source)
            methods = builder.tagged_methods(fixture, 'EditMode')
            self.assertEqual(methods[0][1]['instances'], 3)


if __name__ == '__main__':
    unittest.main()
