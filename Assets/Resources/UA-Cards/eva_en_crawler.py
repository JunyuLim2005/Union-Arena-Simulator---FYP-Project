"""Fetch EVA display text from ExBurst; never replace authoritative card data."""

import argparse
import json
import os
import re
import tempfile
import time
from dataclasses import dataclass
from html.parser import HTMLParser
from pathlib import Path
from urllib.parse import urljoin, urlparse

from card_identity import canonical_card_key, load_json_strict


BASE_URL = 'https://exburst.dev'
EVA_SERIES_URL = BASE_URL + '/ua/series/EVA'
REQUEST_TIMEOUT = 20
REQUEST_DELAY = 0.5
SCRIPT_DIRECTORY = Path(__file__).resolve().parent
FORMAL_PATHS = {SCRIPT_DIRECTORY / 'ua_card_text_en.json',
                SCRIPT_DIRECTORY.parents[1] / 'RemoteContent/UA-Cards/data/ua_card_text_en.json'}
FIELDS = {'CanonicalKey', 'Name', 'EffectText', 'TriggerEffect'}
# Verified against official Japanese first effects; never strip numbers globally.
VERIFIED_EFFECT_PREFIXES = {
    'EVA-1-013': '7 [On Play]', 'EVA-1-018': "2 [Opponent's Turn]",
    'EVA-1-033': '3 [Raid]', 'EVA-1-034': '3 [Raid]', 'EVA-1-036': '2 [Raid]',
    'EVA-1-042': '5 [Raid]', 'EVA-1-043': '6 [Raid]', 'EVA-1-053': '2 [Raid]',
    'EVA-1-058': '3 [On Play]', 'EVA-1-075': '2 [Main]', 'EVA-1-079': '9 [Raid]',
    'EVA-1-080': '2 [Raid]', 'EVA-1-081': '4 [Raid]', 'EVA-1-082': '2 [Raid]',
    'EVA-1-092': "4 [Opponent's Turn]", 'EVA-1-104': '3 [Raid]',
}


@dataclass(frozen=True)
class EnglishCrawlReport:
    printing_count: int
    canonical_count: int
    translated_count: int
    fallback_count: int


class _Page(HTMLParser):
    def __init__(self, html):
        super().__init__()
        self.links = []
        self.scripts = []
        self._script = None
        self.feed(html)

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == 'a' and attrs.get('href'):
            self.links.append(attrs['href'])
        if tag == 'script' and attrs.get('type') == 'application/json':
            self._script = []

    def handle_data(self, data):
        if self._script is not None:
            self._script.append(data)

    def handle_endtag(self, tag):
        if tag == 'script' and self._script is not None:
            self.scripts.append(''.join(self._script))
            self._script = None


def external_card_key(card_number):
    if not isinstance(card_number, str):
        raise ValueError('ExBurst card number must be a string.')
    base = re.sub(r'-ALT\d+$', '', card_number.strip(), flags=re.IGNORECASE)
    match = re.fullmatch(r'([A-Z0-9]+)-(EVA-(?:[A-Z0-9]+-)*[A-Z0-9]+)', base)
    if match is None:
        raise ValueError(f'Invalid ExBurst EVA card number: {card_number}')
    return canonical_card_key('/'.join(match.groups()))


def discover_card_links(html):
    links = []
    for href in _Page(html).links:
        url = urljoin(BASE_URL, href)
        parsed = urlparse(url)
        if parsed.scheme != 'https' or parsed.netloc != 'exburst.dev':
            continue
        if not re.fullmatch(r'/ua/cards/[A-Z0-9]+-EVA-[A-Z0-9-]+', parsed.path):
            continue
        url = BASE_URL + parsed.path
        if url not in links:
            links.append(url)
    if not links:
        raise ValueError('No ExBurst EVA detail links were found.')
    return links


def _slot(payload, reference):
    seen = set()
    while True:
        if reference == -1:
            return None  # Nuxt/devalue undefined sentinel.
        if type(reference) is not int or reference < 0 or reference >= len(payload):
            raise ValueError('Invalid Nuxt reference.')
        if reference in seen:
            raise ValueError('Cyclic Nuxt reference.')
        seen.add(reference)
        value = payload[reference]
        if (isinstance(value, list) and len(value) == 2
                and isinstance(value[0], str) and value[0] in {'ShallowReactive', 'Reactive'}):
            reference = value[1]
        else:
            return value


def _text(value):
    if not isinstance(value, str):
        raise ValueError('Expected English text string.')
    return ' '.join(value.split())


def parse_card_page(html):
    for script in _Page(html).scripts:
        if 'card-detail:ua:en:' not in script:
            continue
        payload = json.loads(script)
        if not isinstance(payload, list):
            raise ValueError('Expected flattened Nuxt payload.')
        references = list(dict.fromkeys(reference for node in payload if isinstance(node, dict)
                      for key, reference in node.items() if key.startswith('card-detail:ua:en:')
                      and type(reference) is int and reference >= 0))
        if len(references) != 1:
            raise ValueError('Expected exactly one English card detail.')
        detail = _slot(payload, references[0])
        card = _slot(payload, detail['card'])
        def field(name):
            return _slot(payload, card[name])
        effect_value = field('effect')
        effects = '' if effect_value is None else _text(effect_value)
        trigger = field('trigger')
        trigger_text = '-'
        if trigger is not None:
            kind_value = _slot(payload, trigger['kind'])
            text_value = _slot(payload, trigger['text'])
            if kind_value is not None or text_value is not None:
                kind, text = _text(kind_value), _text(text_value)
                if not kind or not text:
                    raise ValueError('Incomplete ExBurst trigger.')
                trigger_text = f'[{kind.strip("[]")}] {text}'
        record = {'CanonicalKey': external_card_key(field('cardno')),
                  'Name': _text(field('name')),
                  'EffectText': [_text(part) for part in effects.split('@') if part.strip()],
                  'TriggerEffect': trigger_text}
        _validate_record(record)
        return record
    raise ValueError('No structured English card detail found.')


def _official_keys(official_cards):
    return {key for card in official_cards
            if (key := canonical_card_key(card['CardId'])).startswith('EVA-')}


def _validate_record(record):
    if not isinstance(record, dict) or set(record) != FIELDS:
        raise ValueError('Unknown or missing English translation fields.')
    key = record['CanonicalKey']
    if not isinstance(key, str) or not re.fullmatch(r'EVA-(?:[A-Z0-9]+-)*[A-Z0-9]+', key):
        raise ValueError(f'Invalid EVA canonical key: {key}')
    for name in ('Name', 'TriggerEffect'):
        if not isinstance(record[name], str) or not record[name].strip():
            raise ValueError(f'{key}: {name} must be nonempty.')
    effects = record['EffectText']
    if not isinstance(effects, list) or any(not isinstance(x, str) or not x.strip() for x in effects):
        raise ValueError(f'{key}: EffectText must contain nonempty strings.')


def validate_catalog(catalog, official_cards):
    if not isinstance(catalog, dict) or set(catalog) != {'SchemaVersion', 'Source', 'Translations'}:
        raise ValueError('Invalid English catalog fields.')
    if type(catalog['SchemaVersion']) is not int or catalog['SchemaVersion'] != 1:
        raise ValueError('Unsupported English schema version.')
    if catalog['Source'] != EVA_SERIES_URL or not isinstance(catalog['Translations'], list):
        raise ValueError('Invalid English source or translations.')
    official = _official_keys(official_cards)
    seen = set()
    for record in catalog['Translations']:
        _validate_record(record)
        key = record['CanonicalKey']
        if key not in official or key in seen:
            raise ValueError(f'Unknown or duplicate English canonical key: {key}')
        seen.add(key)
    return catalog


def _ordinary_rank(source, key):
    if not isinstance(source, str):
        return None
    number = source.rsplit('/', 1)[-1]
    if re.search(r'-ALT\d+$', number, re.IGNORECASE):
        return None
    if not re.fullmatch(r'(?:UA\d+(?:BT|ST)|UAPR|UAPB)-EVA-[A-Z0-9-]+', number):
        return None
    if external_card_key(number) != key:
        raise ValueError(f'English source does not match canonical key: {source}')
    return 0 if re.match(r'UA\d+(?:BT|ST)-', number) else 1


def build_catalog(records, official_cards, sources=None):
    records = list(records)
    origins = list(sources) if sources is not None else [None] * len(records)
    if len(origins) != len(records):
        raise ValueError('English records and printing sources must align.')
    grouped = {}
    for record, source in zip(records, origins):
        _validate_record(record)
        normalized = {**record, 'Name': _text(record['Name']),
                      'EffectText': [_text(x) for x in record['EffectText']],
                      'TriggerEffect': _text(record['TriggerEffect'])}
        grouped.setdefault(record['CanonicalKey'], []).append((normalized, source))
    merged, conflicts = {}, []
    for key, variants in grouped.items():
        selected = variants[0][0]
        if any(record != selected for record, _ in variants[1:]):
            # Only effect text has an approved ordinary-printing priority.
            other_fields_agree = all(record['Name'] == selected['Name'] and
                record['TriggerEffect'] == selected['TriggerEffect'] for record, _ in variants)
            ordinary = [(rank, record, source) for record, source in variants
                        if (rank := _ordinary_rank(source, key)) is not None]
            best = [v for v in ordinary if v[0] == min(x[0] for x in ordinary)] if ordinary else []
            if not other_fields_agree or not best or any(v[1] != best[0][1] for v in best[1:]):
                conflicts.append(f"{key} ({', '.join(str(source or 'unidentified printing') for _, source in variants)})")
                continue
            selected = best[0][1]
            print(f'English effect variants differ: {key}; using ordinary printing {best[0][2]}')
        prefix = VERIFIED_EFFECT_PREFIXES.get(key)
        effects = selected['EffectText']
        if prefix and effects and (effects[0] == prefix or effects[0].startswith(prefix + ' ')):
            selected = {**selected, 'EffectText': [effects[0].split(' ', 1)[1], *effects[1:]]}
        merged[key] = selected
    if conflicts:
        raise ValueError('Conflicting English translations: ' + '; '.join(sorted(conflicts)))
    catalog = {'SchemaVersion': 1, 'Source': EVA_SERIES_URL,
               'Translations': [merged[key] for key in sorted(merged)]}
    return validate_catalog(catalog, official_cards)


def crawl(official_cards, output_path, fetch=None):
    target = Path(output_path).resolve()
    if target in FORMAL_PATHS:
        raise ValueError('English crawler requires a cache path, not a formal file.')
    if fetch is None:
        import requests
        with requests.Session() as session:
            session.headers['User-Agent'] = 'Mozilla/5.0 (compatible; EVA card text updater)'
            last_start = [0.0]
            def request(url):
                for attempt in range(3):
                    time.sleep(max(0, REQUEST_DELAY - (time.monotonic() - last_start[0])))
                    last_start[0] = time.monotonic()
                    try:
                        response = session.get(url, timeout=REQUEST_TIMEOUT)
                        response.raise_for_status()
                        return response.text
                    except requests.RequestException:
                        if attempt == 2:
                            raise
                        time.sleep(attempt + 1)
            return crawl(official_cards, target, fetch=request)
    links = discover_card_links(fetch(EVA_SERIES_URL))
    records = []
    for url in links:
        try:
            record = parse_card_page(fetch(url))
            if record['CanonicalKey'] != external_card_key(url.rsplit('/', 1)[1]):
                raise ValueError('Detail card number does not match its URL.')
            records.append(record)
        except Exception as error:
            raise ValueError(f'English detail failed at {url}: {error}') from error
    catalog = build_catalog(records, official_cards, sources=links)
    target.parent.mkdir(parents=True, exist_ok=True)
    temporary = None
    try:
        with tempfile.NamedTemporaryFile(mode='w', encoding='utf-8', dir=target.parent,
                                         suffix='.tmp', delete=False, newline='\n') as stream:
            temporary = Path(stream.name)
            json.dump(catalog, stream, ensure_ascii=False, indent=2)
            stream.write('\n')
        validate_catalog(load_json_strict(temporary), official_cards)
        os.replace(temporary, target)
    finally:
        if temporary is not None:
            temporary.unlink(missing_ok=True)
    count = len(catalog['Translations'])
    return EnglishCrawlReport(len(links), count, count, len(_official_keys(official_cards)) - count)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--official-catalog', required=True)
    parser.add_argument('--output', required=True)
    args = parser.parse_args(argv)
    report = crawl(load_json_strict(args.official_catalog), args.output)
    print(f'English EVA: printings={report.printing_count}, keys={report.canonical_count}, '
          f'translated={report.translated_count}, fallback={report.fallback_count}')


if __name__ == '__main__':
    main()
