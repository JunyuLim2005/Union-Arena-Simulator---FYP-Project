import importlib
import json
import sys
import tempfile
import unittest
from pathlib import Path


SCRIPTS = Path(__file__).resolve().parents[2] / 'Assets/Resources/UA-Cards'


def page(cardno='UA44BT-EVA-1-003', name='Rei Ayanami', effect='First.@Second.', trigger=True):
    payload = [['ShallowReactive', 1], {'data': 2}, ['ShallowReactive', 3],
               {'card-detail:ua:en:' + cardno: 4}, {'card': 5},
               {'cardno': 6, 'name': 7, 'effect': 8, 'trigger': 9},
               cardno, name, effect, {'kind': 10, 'text': 11} if trigger else None,
               'Draw', 'Draw a card.']
    return '<script type="application/json">' + json.dumps(payload) + '</script>'


class EnglishCrawlerTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        sys.path.insert(0, str(SCRIPTS))
        cls.crawler = importlib.import_module('eva_en_crawler')

    def test_identity_covers_printings_and_action_points(self):
        for external, expected in [('UA44BT-EVA-1-003-ALT12', 'EVA-1-003'),
                                   ('UA44ST-EVA-1-101', 'EVA-1-101'),
                                   ('UAPR-EVA-1-102', 'EVA-1-102'),
                                   ('UAPR-EVA-P-001', 'EVA-P-001'),
                                   ('UAPB-EVA-AP01', 'EVA-AP01')]:
            with self.subTest(external=external):
                self.assertEqual(self.crawler.external_card_key(external), expected)
        with self.assertRaises(ValueError):
            self.crawler.external_card_key('UA01BT-HTR-1-001')

    def test_flattened_nuxt_page_preserves_order_and_trigger(self):
        record = self.crawler.parse_card_page(page())
        self.assertEqual(record['CanonicalKey'], 'EVA-1-003')
        self.assertEqual(record['Name'], 'Rei Ayanami')
        self.assertEqual(record['EffectText'], ['First.', 'Second.'])
        self.assertEqual(record['TriggerEffect'], '[Draw] Draw a card.')
        empty = self.crawler.parse_card_page(page(effect='', trigger=False))
        self.assertEqual(empty['EffectText'], [])
        self.assertEqual(empty['TriggerEffect'], '-')

    def test_discovery_deduplicates_only_eva_detail_links(self):
        html = '<a href="/ua/cards/UA44BT-EVA-1-003">A</a>' * 2
        html += '<a href="https://other.test/ua/cards/UA44BT-EVA-1-004">X</a>'
        self.assertEqual(self.crawler.discover_card_links(html),
                         ['https://exburst.dev/ua/cards/UA44BT-EVA-1-003'])

    def test_nuxt_status_reference_is_not_a_second_card_detail(self):
        html = page().replace(']</script>', ', {"card-detail:ua:en:UA44BT-EVA-1-003":-1}]</script>')
        self.assertEqual(self.crawler.parse_card_page(html)['Name'], 'Rei Ayanami')
        promotional = self.crawler.parse_card_page(page('UAPR-EVA-P-001'))
        self.assertEqual(promotional['CanonicalKey'], 'EVA-P-001')

    def test_empty_trigger_object_is_absent_but_partial_trigger_is_rejected(self):
        html = page().replace('"Draw", "Draw a card."', 'null, null')
        self.assertEqual(self.crawler.parse_card_page(html)['TriggerEffect'], '-')
        partial = page().replace('"Draw", "Draw a card."', '"Draw", null')
        with self.assertRaises(ValueError):
            self.crawler.parse_card_page(partial)

    def test_variants_merge_but_any_field_conflict_rejects_batch(self):
        original = self.crawler.parse_card_page(page())
        alternate = self.crawler.parse_card_page(page('UA44BT-EVA-1-003-ALT1'))
        official = [{'CardId': 'UA44BT/EVA-1-003U'}]
        catalog = self.crawler.build_catalog([original, alternate], official)
        self.assertEqual(len(catalog['Translations']), 1)
        for field, value in [('Name', 'Other'), ('EffectText', ['Other']),
                             ('TriggerEffect', '-')]:
            with self.subTest(field=field), self.assertRaisesRegex(ValueError, 'EVA-1-003'):
                self.crawler.build_catalog([original, {**alternate, field: value}], official)

    def test_conflict_report_lists_every_key_and_its_printing_sources(self):
        records = [self.crawler.parse_card_page(page(cardno, effect=effect))
                   for cardno, effect in [('UA44BT-EVA-1-003', 'A'), ('UA44BT-EVA-1-003-ALT1', 'B'),
                                          ('UA44BT-EVA-1-004', 'C'), ('UA44BT-EVA-1-004-ALT1', 'D')]]
        sources = ['base003', 'alternate003', 'base004', 'alternate004']
        official = [{'CardId': 'UA44BT/EVA-1-003U'}, {'CardId': 'UA44BT/EVA-1-004U'}]
        with self.assertRaises(ValueError) as caught:
            self.crawler.build_catalog(records, official, sources=sources)
        for expected in ['EVA-1-003', 'EVA-1-004', *sources]:
            self.assertIn(expected, str(caught.exception))

    def test_original_ordinary_effect_wins_over_alternate_and_promotional_text(self):
        sources = ['UA44BT-EVA-1-003-ALT1', 'UAPR-EVA-1-003', 'UA44BT-EVA-1-003']
        records = [self.crawler.parse_card_page(page(source, effect=effect))
                   for source, effect in zip(sources, ['-2[Your Turn] Effect.', '[Your turn] Effect.', '[Your Turn] Effect.'])]
        official = [{'CardId': 'UA44BT/EVA-1-003U'}]
        for indices in [(0, 1, 2), (2, 1, 0)]:
            result = self.crawler.build_catalog([records[i] for i in indices], official,
                sources=[sources[i] for i in indices])
            self.assertEqual(result['Translations'][0]['EffectText'], ['[Your Turn] Effect.'])

    def test_ordinary_effect_priority_does_not_hide_name_or_trigger_conflicts(self):
        sources = ['UA44BT-EVA-1-003', 'UA44BT-EVA-1-003-ALT1']
        original = self.crawler.parse_card_page(page(sources[0]))
        alternate = self.crawler.parse_card_page(page(sources[1]))
        for field in ('Name', 'TriggerEffect'):
            with self.subTest(field=field), self.assertRaises(ValueError):
                self.crawler.build_catalog([original, {**alternate, field: 'Different'}],
                    [{'CardId': 'UA44BT/EVA-1-003U'}], sources=sources)

    def test_verified_source_prefixes_are_removed_after_selecting_ordinary_effects(self):
        verified = {
            '013': ('7', '[On Play]'), '018': ('2', "[Opponent's Turn]"),
            '033': ('3', '[Raid]'), '034': ('3', '[Raid]'), '036': ('2', '[Raid]'),
            '042': ('5', '[Raid]'), '043': ('6', '[Raid]'), '053': ('2', '[Raid]'),
            '058': ('3', '[On Play]'), '075': ('2', '[Main]'), '079': ('9', '[Raid]'),
            '080': ('2', '[Raid]'), '081': ('4', '[Raid]'), '082': ('2', '[Raid]'),
            '092': ('4', "[Opponent's Turn]"), '104': ('3', '[Raid]'),
        }
        for number, (digit, marker) in verified.items():
            with self.subTest(number=number):
                key = 'EVA-1-' + number
                source = 'UA44BT-' + key
                correct = marker + ' Draw 2 cards. [Pay 1 AP]'
                ordinary = self.crawler.parse_card_page(page(source, effect=digit + ' ' + correct + '@9 [Raid] Unreviewed later effect.'))
                alternate = self.crawler.parse_card_page(page(source + '-ALT1', effect='Different alternate effect.'))
                result = self.crawler.build_catalog([alternate, ordinary], [{'CardId': 'UA44BT/' + key + 'SR'}],
                    sources=[source + '-ALT1', source])
                self.assertEqual(result['Translations'][0]['EffectText'], [correct, '9 [Raid] Unreviewed later effect.'])
                self.assertEqual(ordinary['EffectText'][0], digit + ' ' + correct)
                self.assertEqual(result['Translations'][0]['TriggerEffect'], ordinary['TriggerEffect'])

    def test_prefix_correction_preserves_fixed_sources_unknown_cards_and_real_numbers(self):
        for key, effect in [('EVA-1-080', '[Raid] Draw 2 cards.'),
                            ('EVA-1-080', '3 [Raid] Different source prefix.'),
                            ('EVA-1-080', '2 cards with [Raid].'),
                            ('EVA-1-080', '-2 [Raid] Different source prefix.'),
                            ('EVA-1-003', '2 [Raid] Unreviewed card.')]:
            with self.subTest(key=key, effect=effect):
                record = self.crawler.parse_card_page(page('UA44BT-' + key, effect=effect))
                result = self.crawler.build_catalog([record], [{'CardId': 'UA44BT/' + key + 'SR'}])
                self.assertEqual(result['Translations'][0]['EffectText'], [effect])

    def test_catalog_rejects_unknown_fields_keys_and_versions(self):
        record = self.crawler.parse_card_page(page())
        official = [{'CardId': 'UA44BT/EVA-1-003U'}]
        catalog = self.crawler.build_catalog([record], official)
        for bad in [{**catalog, 'SchemaVersion': 2}, {**catalog, 'Source': 'other'},
                    {**catalog, 'Unknown': 1},
                    {**catalog, 'Translations': [record, record]},
                    {**catalog, 'Translations': [{**record, 'Name': ''}]},
                    {**catalog, 'Translations': [{**record, 'Unknown': 1}]}]:
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                self.crawler.validate_catalog(bad, official)
        with self.assertRaises(ValueError):
            self.crawler.build_catalog([record], [])

    def test_crawl_is_stable_and_partial_failure_preserves_output(self):
        with tempfile.TemporaryDirectory() as temporary:
            output = Path(temporary) / 'english.json'
            official = [{'CardId': 'UA44BT/EVA-1-003U'}, {'CardId': 'UA44BT/EVA-1-004R'}]
            links = '<a href="/ua/cards/UA44BT-EVA-1-003">A</a><a href="/ua/cards/UA44BT-EVA-1-004">B</a>'
            def fetch(url):
                if url == self.crawler.EVA_SERIES_URL:
                    return links
                return page(url.rsplit('/', 1)[1])
            report = self.crawler.crawl(official, output, fetch=fetch)
            first = output.read_bytes()
            self.crawler.crawl(official, output, fetch=fetch)
            self.assertEqual(output.read_bytes(), first)
            self.assertEqual(report.translated_count, 2)
            self.assertEqual(report.fallback_count, 0)
            def failed(url):
                if url.endswith('004'):
                    raise RuntimeError('detail unavailable')
                return fetch(url)
            with self.assertRaisesRegex(ValueError, 'detail unavailable'):
                self.crawler.crawl(official, output, fetch=failed)
            self.assertEqual(output.read_bytes(), first)

    def test_formal_output_is_rejected_before_fetch(self):
        for target in [SCRIPTS / 'ua_card_text_en.json', SCRIPTS.parents[1] / 'RemoteContent/UA-Cards/data/ua_card_text_en.json']:
            with self.subTest(target=target), self.assertRaises(ValueError):
                self.crawler.crawl([], target, fetch=lambda _: self.fail('fetched'))


if __name__ == '__main__':
    unittest.main()
