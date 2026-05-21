import requests
from bs4 import BeautifulSoup
import json
import time
import copy
import re
import os


def crawl_ua_cards():
    base_url = "https://www.unionarena-tcg.com/jp/cardlist/"
    search_url = "https://www.unionarena-tcg.com/jp/cardlist/index.php?search=true" 
    
    headers = {
        "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36",
        "Referer": "https://www.unionarena-tcg.com/jp/cardlist/"
    }

    session = requests.Session()
    session.headers.update(headers)

    print("【初始化】正在获取主页，提取所有可选的 IP (作品) 列表...")
    home_resp = session.get(base_url)
    home_resp.encoding = 'utf-8'
    home_soup = BeautifulSoup(home_resp.text, 'html.parser')

    title_options = []
    select_tag = home_soup.find('select', {'name': 'selectTitle'})
    
    if select_tag:
        for option in select_tag.find_all('option'):
            val = option.get('value')
            text = option.text.strip()
            if val and text != "ALL":  
                title_options.append({"value": val, "name": text})
                
    if not title_options:
        print("[错误] 未能找到IP列表，网页结构可能变了！")
        return
        
    # 找到《叛逆的鲁路修》在列表中的位置
    start_index = 0
    for i, ip in enumerate(title_options):
        if "コードギアス 反逆のルルーシュ" in ip['name']:
            start_index = i
            break

    card_list = [] # 用于存储所有抓取到的卡牌数据

    # ==========================================
    # 核心大循环：从《鲁路修》开始，遍历后续所有系列
    # ==========================================
    for ip in title_options[start_index:]:
        print(f"\n==================================================")
        print(f"【开始抓取系列】: {ip['name']}")
        print(f"==================================================")
        
        payload = {
            "freewords": "",     
            "selectTitle": ip['value']  
        }
        
        # 1. 获取该系列下的所有卡牌链接
        response = session.post(search_url, data=payload)
        response.encoding = 'utf-8'
        soup = BeautifulSoup(response.text, 'html.parser')

        card_links = []
        for a_tag in soup.find_all('a', class_='modalCardDataOpen'):
            href = a_tag.get('href')
            if href:
                full_url = href.replace('./', base_url)
                card_links.append(full_url)

        card_links = list(set(card_links))
        print(f"共发现 {len(card_links)} 张卡牌。正在逐一解析...\n")
        
        if len(card_links) == 0:
            print("该系列没有找到卡牌，跳过。")
            continue

        # 2. 遍历该系列的所有卡牌 (已移除 [:3] 测试限制)
        for index, detail_url in enumerate(card_links):
            # 每 50 张打印一次进度，避免控制台刷屏太快
            if (index + 1) % 10 == 0 or index == 0 or index == len(card_links) - 1:
                print(f"  -> 进度: ({index+1}/{len(card_links)})")
                
            try:
                detail_resp = session.get(detail_url)
                detail_resp.encoding = 'utf-8'
                detail_soup = BeautifulSoup(detail_resp.text, 'html.parser')

                block = detail_soup.find('div', class_='cardDetailCol')
                if not block:
                    continue

                # --- 提取名字和代号 ---
                name_num_block = block.find('div', class_='cardNameNumCol')
                card_name = "未知卡名"
                card_id = "UNKNOWN-ID"
                if name_num_block:
                    name_parts = name_num_block.find_all(recursive=False)
                    if len(name_parts) >= 2:
                        card_id = name_parts[-1].get_text(strip=True)
                        name_tag = copy.copy(name_parts[0])
                        for span in name_tag.find_all('span'):
                            span.decompose() 
                        card_name = name_tag.get_text(strip=True)
                    else:
                        strings = list(name_num_block.stripped_strings)
                        if len(strings) >= 2:
                            card_id = strings[-1]
                            card_name = strings[0]

                # --- 提取 BP 和 AP ---
                def get_number_val(class_name):
                    tag = block.find('dl', class_=class_name)
                    if not tag: return 0
                    dd = tag.find('dd', class_='cardDataContents')
                    if not dd: return 0
                    
                    text_parts = []
                    for child in dd.descendants:
                        if child.name == 'img':
                            alt = child.get('alt', '').strip()
                            if alt: text_parts.append(alt)
                        elif isinstance(child, str):
                            text_parts.append(child.strip())
                            
                    full_text = "".join(text_parts).replace('BP', '').replace('+', '').replace(',', '').strip()
                    match = re.search(r'\d+', full_text)
                    if match:
                        return int(match.group())
                    return 0

                # --- 提取 能量 (终极文本定位法) ---
                def extract_energy(dt_keyword):
                    for dl in block.find_all('dl'):
                        dt = dl.find('dt')
                        if dt and dt_keyword in dt.get_text(strip=True):
                            dd = dl.find('dd', class_='cardDataContents')
                            if not dd:
                                return "0"
                            
                            colors = ['赤', '青', '緑', '紫', '黄', '無', '白', '黒']
                            color_count = {c: 0 for c in colors}
                            numbers = []
                            
                            raw_texts = []
                            for child in dd.descendants:
                                if child.name == 'img':
                                    alt = child.get('alt', '').strip()
                                    if alt: raw_texts.append(alt)
                                elif isinstance(child, str):
                                    t = child.strip()
                                    if t: raw_texts.append(t)
                                    
                            if not raw_texts: return "0"
                                
                            for t in raw_texts:
                                if t in colors:
                                    color_count[t] += 1
                                else:
                                    for c in colors:
                                        if c in t and t not in colors:
                                            color_count[c] += 1
                                            t = t.replace(c, '')
                                    match = re.search(r'\d+', t)
                                    if match:
                                        numbers.append(match.group())
                                        
                            parts = []
                            if numbers: parts.append("".join(numbers)) 
                            for c in colors:
                                if color_count[c] > 0:
                                    parts.append(f"{c}{color_count[c]}") 
                                    
                            if not parts: return "0"
                            return "".join(parts) 
                    return "0"

                bp_val = get_number_val('bpData')
                ap_val = get_number_val('apData')
                req_energy = extract_energy('必要エナジー')  
                gen_energy = extract_energy('発生エナジー')  

                # ================= 修复：提取 卡牌类型 (CardType) =================
                card_type = "-"
                valid_types = ["キャラクター", "イベント", "フィールド"]

                # 💡 核心逻辑：地毯式搜索！因为官网的类型很可能是张图片 <img alt="キャラクター">
                # 所以我们必须同时检查文本字符串，以及所有图片的 alt 属性。

                # 1. 在当前卡牌详情区块 (block) 内逐个元素排查
                for element in block.descendants:
                    text_val = ""
                    if element.name == 'img':
                        text_val = element.get('alt', '').strip()
                    elif isinstance(element, str):
                        text_val = element.strip()
                        
                    # 只要完全等于这三个词中的一个，绝对就是卡牌类型！
                    if text_val in valid_types:
                        card_type = text_val
                        break

                # 2. 兜底方案：如果在详情区外，强制去 class 包含 "type" 的标签里找
                if card_type == "-":
                    for type_node in detail_soup.find_all(class_=re.compile('type', re.I)):
                        for child in type_node.descendants:
                            t = ""
                            if child.name == 'img':
                                t = child.get('alt', '').strip()
                            elif isinstance(child, str):
                                t = child.strip()
                                
                            if t in valid_types:
                                card_type = t
                                break
                        if card_type != "-":
                            break
                # =================================================================

                # --- 提取 特征 ---
                trait_text = "-"
                for dl in block.find_all('dl'):
                    dt = dl.find('dt')
                    if dt and '特徴' in dt.get_text():
                        dd = dl.find('dd', class_='cardDataContents')
                        if dd:
                            extracted_trait = dd.get_text(strip=True)
                            if extracted_trait: 
                                trait_text = extracted_trait.replace('・', ' / ')
                        break

                # --- 提取 效果文本与 Raid 母体 ---
                def parse_effect_text(class_name):
                    effect_tag = block.find('dl', class_=class_name)
                    if not effect_tag: return [], "-"
                    
                    dd = effect_tag.find('dd', class_='cardDataContents')
                    if not dd: return [], "-"
                    
                    dd_clone = copy.copy(dd)
                    
                    for img in dd_clone.find_all('img'):
                        alt_text = img.get('alt', '').strip()
                        if alt_text in ['〈', '〉', '［', '］', '：', '・', '〇', '×'] or alt_text.isdigit():
                            img.replace_with(alt_text)
                        elif alt_text:
                            img.replace_with(f"[{alt_text}]")
                            
                    for span in dd_clone.find_all('span'):
                        span_text = span.get_text(strip=True)
                        if span_text and not (span_text.startswith('[') and span_text.endswith(']')):
                            span.string = f"[{span_text}]"

                    for br in dd_clone.find_all('br'):
                        br.replace_with('\n')

                    raw_text = dd_clone.get_text()
                    effects = [line.strip() for line in raw_text.split('\n') if line.strip()]
                    
                    raid_body = "-"
                    for effect in effects:
                        match = re.search(r'\[レイド\]\s*[〈＜](.*?)[〉＞]', effect)
                        if match:
                            raid_body = match.group(1).strip()
                            break
                            
                    return effects, raid_body

                effect_texts, raid_body = parse_effect_text('effectData')
                trigger_texts, _ = parse_effect_text('triggerData')

                # --- 图片链接 ---
                img_tag = block.find('dd', class_='cardDataImgCol')
                image_filename = os.path.basename(image_url.split('?')[0])  # EX01BT_HTR-2-029_p1.png
                "ImageUrl": image_filename,

                # --- 组装卡牌字典 ---
                card = {
                    "CardId": card_id,
                    "Name": card_name,
                    "CardType": card_type,
                    "Series": ip['name'],
                    "Traits": trait_text,
                    "Body": raid_body,
                    "BP": bp_val,
                    "APConsumption": ap_val,
                    "EnergyReq": req_energy,
                    "GeneratedEnergy": gen_energy,
                    "ImageUrl": image_url,
                }
                
                if not effect_texts:
                    card["EffectText"] = "-"
                else:
                    for i, eff in enumerate(effect_texts):
                        card[f"EffectText{i+1}"] = eff
                        
                card["TriggerEffect"] = '\n'.join(trigger_texts) if trigger_texts else "-"

                card_list.append(card)

                # ⚠️ 必须的礼貌延时，防止服务器封禁 IP
                time.sleep(1)

            except Exception as e:
                print(f"    [!] 抓取卡牌失败 ({detail_url}): {e}")

        # 3. 每抓完一个 IP 系列，进行一次自动保存和排序
        print(f"【自动存档】{ip['name']} 抓取完毕。正在将已获取的 {len(card_list)} 张卡片保存到文件...")
        card_list.sort(key=lambda x: x["CardId"])
        with open('ua_cards_cloud.json', 'w', encoding='utf-8') as f:
            json.dump(card_list, f, ensure_ascii=False, indent=4)

    print(f"\n==================================================")
    print(f"🎉 全部抓取彻底完成！总共提取了 {len(card_list)} 张卡牌！文件已生成：ua_cards_cloud.json")
    print(f"==================================================")

if __name__ == "__main__":
    crawl_ua_cards()