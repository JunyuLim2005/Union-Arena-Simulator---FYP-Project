# EVA-Only Crawler Design

## Goal

Create `Assets/Resources/UA-Cards/eva_crawler.py` as a focused research crawler for the official UNION ARENA title `ヱヴァンゲリヲン新劇場版`.

Running the script replaces `Assets/Resources/UA-Cards/ua_cards_cloud.json` with EVA-only card records. It does not create an EVA-specific JSON filename.

## Architecture

`eva_crawler.py` is a thin wrapper around the current `ua-crawler.py`. It loads the existing crawler module with `importlib.util.spec_from_file_location()` because the source filename contains a hyphen and cannot be imported with a normal Python import.

The wrapper reuses these existing interfaces:

- `request_soup(session, url, method="get", data=None)`
- `get_title_options(session)`
- `get_card_links(session, title)`
- `parse_card(detail_soup, series_name)`
- `save_cards(cards, output_path)`
- `BASE_URL`, `REQUEST_TIMEOUT`, and `REQUEST_DELAY`

This keeps required-energy, generated-energy, card type, effect, image URL, and card ID parsing identical between the full UA crawler and EVA research crawler.

## Data Flow

1. Load `ua-crawler.py` from the same directory.
2. Create a `requests.Session` with the existing browser headers.
3. Fetch title options from the official site.
4. Select the exact title name `ヱヴァンゲリヲン新劇場版`.
5. Fetch only that title's unique card-detail links.
6. Parse every detail page through the shared `parse_card()` function.
7. Verify that every discovered link produced one card record.
8. Save records to a temporary JSON file.
9. Atomically replace `ua_cards_cloud.json` only after complete success.

## Failure Behavior

- Missing EVA title: stop with a descriptive error and keep the existing JSON.
- Empty card-link list: stop and keep the existing JSON.
- Request or parse failure: record the failed URL, stop before replacement, and keep the existing JSON.
- Parsed count not equal to unique link count: stop and keep the existing JSON.
- Interrupted run: remove the temporary file when possible and keep the existing JSON.
- Successful run: replace `ua_cards_cloud.json` with EVA-only records.

No expected card count is hard-coded. The current database contains 173 EVA records, but the official site may add cards later.

## Output Contract

The output remains:

```text
Assets/Resources/UA-Cards/ua_cards_cloud.json
```

It contains only cards whose selected official title is exactly:

```text
ヱヴァンゲリヲン新劇場版
```

The script does not generate `ua_cards_unity.json` and does not download images. Those remain separate steps handled by `download_images.py`.

## Testing

Offline tests will verify:

- Exact EVA title selection.
- Other titles are not crawled.
- Successful parsing writes EVA-only records.
- A failed detail request does not overwrite the existing JSON.
- A parse-count mismatch does not overwrite the existing JSON.
- The wrapper uses the shared `parse_card()` path, including canonical required energy such as `0赤1`.

A live smoke test will fetch the EVA title, compare discovered and parsed counts, and verify every output record has `Series == "ヱヴァンゲリヲン新劇場版"`.

## Scope

Create only:

- `Assets/Resources/UA-Cards/eva_crawler.py`
- Focused tests for the wrapper

Do not modify:

- `Assets/Resources/UA-Cards/ua-crawler.py`
- `Assets/Script/CardTemplate&Database/UA/UACardTemplate.cs`
- Existing JSON files during automated tests
