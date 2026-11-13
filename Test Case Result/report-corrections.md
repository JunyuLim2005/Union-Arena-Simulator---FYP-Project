# Card-text correction required in the report

## UAPR/EVA-1-070U (also UA44BT/EVA-1-070U)

The project Japanese card-data record in `Assets/Resources/UA-Cards/ua_cards_unity.json` states:

> [登場時]自分の山札の上から3枚見る。その中から1枚まで場外に置き、残りを望む順で山札の上に置く。

The corresponding English text in `ua_card_text_en.json` says "Outside Area". In this application's domain, `Outside` is the Sideline; `Removed` is the separate Removal Area.

The report's Section 4.4 and the initial proposed case definitions incorrectly used "Removal Area" for this card. Use:

> [When Played] Look at the top three cards of your deck. Place up to one of them into your Sideline, then place the remaining cards on top of your deck in any order.

Update the matching wording and names in UA_EFFECT_070_01 and any other case that describes this destination. UA_EFFECT_070_03 tests short-deck handling and private choices using the corrected Sideline destination.

## Execution history

The initial extended run `_raw/20261106T141748Z` executed 120 instances: 118 passed and 2 failed. Both failures expected the selected EVA-070 card in `Removed`, while the game placed it in `Outside` as specified by the stored Japanese card text. The failed XML/log and pre-correction test-source snapshot are retained.

The test expectation was corrected using the card text. Production gameplay code was not changed for this correction. A subsequent fresh run is used for the current exported results.
