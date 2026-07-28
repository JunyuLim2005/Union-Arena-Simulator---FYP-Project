import copy
import json
import os
import re
import time
from urllib.parse import urljoin

import requests
from bs4 import BeautifulSoup


BASE_URL = "https://www.unionarena-tcg.com/jp/cardlist/"
SEARCH_URL = urljoin(BASE_URL, "index.php?search=true")
START_TITLE = "コードギアス 反逆のルルーシュ"

REQUEST_TIMEOUT = 20
REQUEST_DELAY = 1.0

COLORS = ['赤', '青', '緑', '紫', '黄', '無', '白', '黒']
VALID_CARD_TYPES = [
    "キャラクター",
    "イベント",
    "フィールド",
    "アクションポイント"
]

REQUIRED_ENERGY_ICON_PATTERN = re.compile(
    r"_energy_[a-z_]+?(?P<total>\d+)\.png(?:\?.*)?$"
)

def request_soup(session, url, method="get", data=None):
    if method == "post":
        response = session.post(
            url,
            data=data,
            timeout=REQUEST_TIMEOUT
        )
    else:
        response = session.get(
            url,
            timeout=REQUEST_TIMEOUT
        )

    response.raise_for_status()
    response.encoding = "utf-8"

    return BeautifulSoup(response.text, "html.parser")


def get_title_options(session):
    print("【初始化】正在获取作品列表...")

    soup = request_soup(session, BASE_URL)
    select_tag = soup.find("select", {"name": "selectTitle"})

    if not select_tag:
        raise RuntimeError("未找到 selectTitle，官网页面结构可能已经改变。")

    title_options = []

    for option in select_tag.find_all("option"):
        value = option.get("value", "").strip()
        name = option.get_text(strip=True)

        if value and name and name != "ALL":
            title_options.append({
                "value": value,
                "name": name
            })

    if not title_options:
        raise RuntimeError("作品列表为空，官网页面结构可能已经改变。")

    return title_options


def find_start_index(title_options):
    for index, title in enumerate(title_options):
        if START_TITLE in title["name"]:
            return index

    print(
        f"【警告】未找到起始作品：{START_TITLE}，"
        "将从第一个作品开始抓取。"
    )

    return 0


def get_card_links(session, title):
    payload = {
        "freewords": "",
        "selectTitle": title["value"]
    }

    soup = request_soup(
        session,
        SEARCH_URL,
        method="post",
        data=payload
    )

    links = []

    for anchor in soup.find_all("a", class_="modalCardDataOpen"):
        href = anchor.get("href", "").strip()

        if href:
            links.append(urljoin(BASE_URL, href))

    # 去重并保留官网原本顺序。
    return list(dict.fromkeys(links))


def get_number_value(block, class_name):
    tag = block.find("dl", class_=class_name)

    if not tag:
        return 0

    contents = tag.find("dd", class_="cardDataContents")

    if not contents:
        return 0

    parts = []

    for child in contents.descendants:
        if child.name == "img":
            alt = child.get("alt", "").strip()

            if alt:
                parts.append(alt)

        elif isinstance(child, str):
            text = child.strip()

            if text:
                parts.append(text)

    full_text = "".join(parts)
    full_text = full_text.replace("BP", "")
    full_text = full_text.replace("+", "")
    full_text = full_text.replace(",", "")

    match = re.search(r"\d+", full_text)

    return int(match.group()) if match else 0


def extract_color_requirement(text):
    parts = []

    for color in COLORS:
        count = text.count(color)

        if count > 0:
            parts.append(f"{color}{count}")

    return "".join(parts)


def extract_required_energy(block):
    contents = block.select_one(
        "dl.needEnergyData dd.cardDataContents"
    )

    # AP 卡没有必要能源区块。
    if not contents:
        return "0"

    icon = contents.find("img")

    if not icon:
        raise ValueError(
            "Required-energy block has no image."
        )

    source = icon.get("src", "").strip()
    alt = icon.get("alt", "").strip()

    match = REQUIRED_ENERGY_ICON_PATTERN.search(source)

    if not match:
        raise ValueError(
            f"Unknown required-energy icon: {source}"
        )

    color_requirement = extract_color_requirement(alt)

    if not color_requirement:
        raise ValueError(
            f"Required-energy icon has no known color: {alt}"
        )

    total = match.group("total")

    return f"{total}{color_requirement}"



def extract_energy(block, title_keyword):
    target_contents = None

    for dl in block.find_all("dl"):
        title = dl.find("dt")

        if not title:
            continue

        if title_keyword in title.get_text(strip=True):
            target_contents = dl.find(
                "dd",
                class_="cardDataContents"
            )
            break

    if not target_contents:
        return "0"

    raw_values = []

    for child in target_contents.descendants:
        if child.name == "img":
            alt = child.get("alt", "").strip()

            if alt:
                raw_values.append(alt)

        elif isinstance(child, str):
            text = child.strip()

            if text:
                raw_values.append(text)

    if not raw_values:
        return "0"

    color_counts = {
        color: 0
        for color in COLORS
    }

    numbers = []

    for raw_value in raw_values:
        remaining_text = raw_value

        # 例如官网使用 alt="青青" 表示两个青能源。
        for color in COLORS:
            count = remaining_text.count(color)

            if count > 0:
                color_counts[color] += count
                remaining_text = remaining_text.replace(color, "")

        numbers.extend(
            re.findall(r"\d+", remaining_text)
        )

    parts = []

    if numbers:
        parts.append("".join(numbers))

    for color in COLORS:
        count = color_counts[color]

        if count > 0:
            parts.append(f"{color}{count}")

    return "".join(parts) if parts else "0"


def extract_card_name(block):
    name_tag = block.select_one(
        ".cardNameNumCol .cardNameCol"
    )

    if not name_tag:
        return "未知卡名"

    name_copy = copy.copy(name_tag)

    for span in name_copy.find_all("span"):
        span.decompose()

    return name_copy.get_text(" ", strip=True)


def extract_card_id(block):
    number_tag = block.select_one(
        ".cardNameNumCol .cardNumData"
    )
    rarity_tag = block.select_one(
        ".cardNameNumCol .rareData"
    )

    if not number_tag:
        return "UNKNOWN-ID"

    number = number_tag.get_text(strip=True)
    rarity = (
        rarity_tag.get_text(strip=True)
        if rarity_tag
        else ""
    )

    return f"{number}{rarity}"


def extract_card_type(block):
    type_tag = block.select_one(
        "dl.categoryData dd.cardDataContents"
    )

    if type_tag:
        card_type = type_tag.get_text(strip=True)

        if card_type:
            return card_type

    for element in block.descendants:
        if element.name == "img":
            value = element.get("alt", "").strip()
        elif isinstance(element, str):
            value = element.strip()
        else:
            continue

        if value in VALID_CARD_TYPES:
            return value

    return "-"


def extract_trait(block):
    trait_tag = block.select_one(
        "dl.attributeData dd.cardDataContents"
    )

    if not trait_tag:
        return "-"

    trait = trait_tag.get_text(strip=True)

    if not trait:
        return "-"

    return trait.replace("・", " / ")


def parse_effect_text(block, class_name):
    effect_tag = block.find("dl", class_=class_name)

    if not effect_tag:
        return [], "-"

    contents = effect_tag.find(
        "dd",
        class_="cardDataContents"
    )

    if not contents:
        return [], "-"

    contents_copy = copy.copy(contents)

    punctuation = {
        "〈", "〉", "［", "］",
        "：", "・", "〇", "×"
    }

    for image in contents_copy.find_all("img"):
        alt = image.get("alt", "").strip()

        if not alt:
            image.decompose()
        elif alt in punctuation or alt.isdigit():
            image.replace_with(alt)
        else:
            image.replace_with(f"[{alt}]")

    for span in contents_copy.find_all("span"):
        span_text = span.get_text(strip=True)

        if (
            span_text
            and not span_text.startswith("[")
            and not span_text.endswith("]")
        ):
            span.string = f"[{span_text}]"

    for line_break in contents_copy.find_all("br"):
        line_break.replace_with("\n")

    raw_text = contents_copy.get_text()

    effects = [
        line.strip()
        for line in raw_text.split("\n")
        if line.strip()
    ]

    raid_body = "-"

    for effect in effects:
        raid_match = re.search(
            r"\[レイド\]\s*[〈＜](.*?)[〉＞]",
            effect
        )

        if raid_match:
            raid_body = raid_match.group(1).strip()
            break

    return effects, raid_body


def extract_image_url(block):
    image_tag = block.select_one(
        "dd.cardDataImgCol img"
    )

    if not image_tag:
        return "-"

    image_source = image_tag.get("src", "").strip()

    if not image_source:
        return "-"

    return urljoin(BASE_URL, image_source)


def parse_card(detail_soup, series_name):
    block = detail_soup.find(
        "div",
        class_="cardDetailCol"
    )

    if not block:
        return None

    effect_texts, raid_body = parse_effect_text(
        block,
        "effectData"
    )
    trigger_texts, _ = parse_effect_text(
        block,
        "triggerData"
    )

    card = {
        "CardId": extract_card_id(block),
        "Name": extract_card_name(block),
        "CardType": extract_card_type(block),
        "Series": series_name,
        "Traits": extract_trait(block),
        "Body": raid_body,
        "BP": get_number_value(block, "bpData"),
        "APConsumption": get_number_value(
            block,
            "apData"
        ),
        "EnergyReq": extract_required_energy(block),
        "GeneratedEnergy": extract_energy(
            block,
            "発生エナジー"
        ),
        "ImageUrl": extract_image_url(block)
    }

    if effect_texts:
        for index, effect in enumerate(
            effect_texts,
            start=1
        ):
            card[f"EffectText{index}"] = effect
    else:
        card["EffectText"] = "-"

    card["TriggerEffect"] = (
        "\n".join(trigger_texts)
        if trigger_texts
        else "-"
    )

    return card


def save_cards(cards, output_path):
    cards.sort(
        key=lambda card: card.get("CardId", "")
    )

    with open(
        output_path,
        "w",
        encoding="utf-8"
    ) as output_file:
        json.dump(
            cards,
            output_file,
            ensure_ascii=False,
            indent=4
        )


def crawl_ua_cards():
    headers = {
        "User-Agent": (
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
            "AppleWebKit/537.36 (KHTML, like Gecko) "
            "Chrome/120.0.0.0 Safari/537.36"
        ),
        "Referer": BASE_URL
    }

    session = requests.Session()
    session.headers.update(headers)

    script_directory = os.path.dirname(
        os.path.abspath(__file__)
    )
    output_path = os.path.join(
        script_directory,
        "ua_cards_cloud.json"
    )

    title_options = get_title_options(session)
    start_index = find_start_index(title_options)

    cards = []

    for title in title_options[start_index:]:
        print("\n========================================")
        print(f"【开始抓取系列】{title['name']}")
        print("========================================")

        try:
            card_links = get_card_links(
                session,
                title
            )
        except requests.RequestException as error:
            print(f"[失败] 无法取得系列列表：{error}")
            continue

        print(f"共发现 {len(card_links)} 张卡牌。")

        for index, detail_url in enumerate(
            card_links,
            start=1
        ):
            if (
                index == 1
                or index % 10 == 0
                or index == len(card_links)
            ):
                print(
                    f"  -> 进度："
                    f"{index}/{len(card_links)}"
                )

            try:
                detail_soup = request_soup(
                    session,
                    detail_url
                )

                card = parse_card(
                    detail_soup,
                    title["name"]
                )

                if card:
                    cards.append(card)
                else:
                    print(
                        f"    [跳过] 找不到详情区域："
                        f"{detail_url}"
                    )

            except requests.RequestException as error:
                print(
                    f"    [请求失败] {detail_url}: "
                    f"{error}"
                )

            except Exception as error:
                print(
                    f"    [解析失败] {detail_url}: "
                    f"{error}"
                )

            time.sleep(REQUEST_DELAY)

        save_cards(cards, output_path)

        print(
            f"【自动存档】目前已保存 "
            f"{len(cards)} 张卡牌。"
        )

    print("\n========================================")
    print(f"全部完成，共抓取 {len(cards)} 张卡牌。")
    print(f"输出文件：{output_path}")
    print("========================================")


if __name__ == "__main__":
    try:
        crawl_ua_cards()

    except requests.RequestException as error:
        print(f"【网络错误】{error}")

    except KeyboardInterrupt:
        print("\n【已停止】用户中止了抓取。")

    except Exception as error:
        print(f"【程序错误】{error}")