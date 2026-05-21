import requests
from bs4 import BeautifulSoup
import json

TEST_URLS = [
    "https://www.unionarena-tcg.com/jp/cardlist/?card=UA01BT/CGH-1-001",
    "https://www.unionarena-tcg.com/jp/cardlist/?card=UA01BT/CGH-1-002",
    "https://www.unionarena-tcg.com/jp/cardlist/?card=UA01BT/CGH-1-003"
]

def run_test():
    headers = {
        "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36"
    }
    
    results = []
    
    for url in TEST_URLS:
        print(f"正在测试抓取: {url}")
        resp = requests.get(url, headers=headers)
        resp.encoding = 'utf-8'
        detail_soup = BeautifulSoup(resp.text, 'html.parser')
        
        # 🎯 关键修正：使用和主爬虫一模一样的定位器 cardDetailCol
        block = detail_soup.find('div', class_='cardDetailCol')
        
        if not block:
            print("  -> ❌ 找不到卡牌信息区块！")
            continue
            
        card = {}
        
        # 提取卡号 (用于核对)
        name_num_block = block.find('div', class_='cardNameNumCol')
        card["CardId"] = "-"
        if name_num_block:
            strings = list(name_num_block.stripped_strings)
            if len(strings) >= 2:
                card["CardId"] = strings[-1]
        
        # 🎯 重点测试：CardType 逻辑
        card_type = "-"
        
        # 方案 A: 找 table
        type_table = block.find('table', class_='cardTypeCol')
        if type_table:
            type_td = type_table.find('td', class_='type')
            if type_td:
                card_type = type_td.get_text(strip=True)

        # 方案 B: 找 dl
        if card_type == "-":
            for dl in block.find_all('dl'):
                dt = dl.find('dt')
                if dt and 'カードタイプ' in dt.get_text(strip=True):
                    dd = dl.find('dd', class_='cardDataContents')
                    if dd:
                        card_type = dd.get_text(strip=True)
                    break
        
        card["CardType"] = card_type
        results.append(card)

    print("\n========= 🎉 测试结果 =========")
    print(json.dumps(results, ensure_ascii=False, indent=4))

if __name__ == "__main__":
    run_test()