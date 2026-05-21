import json
import os
import requests
import time

INPUT_FILE  = 'ua_cards_cloud.json'
OUTPUT_FILE = 'ua_cards_unity.json'
IMAGE_DIR   = 'images'

# ══════════════════════════════════════════════════════════
# 功能 1：生成 ua_cards_unity.json（修改 ImageUrl 为本地路径）
# ══════════════════════════════════════════════════════════
def generate_unity_json():
    with open(INPUT_FILE, 'r', encoding='utf-8') as f:
        cards = json.load(f)

    for card in cards:
        card_id = card.get('CardId', '')
        safe_name = card_id.replace('/', '_')
        card['ImageUrl'] = f"{IMAGE_DIR}/{safe_name}"

    with open(OUTPUT_FILE, 'w', encoding='utf-8') as f:
        json.dump(cards, f, ensure_ascii=False, indent=4)

    print(f"\n✅ 已生成 {OUTPUT_FILE}，共 {len(cards)} 张卡牌。")
    print(f"   ImageUrl 格式示例: {cards[0]['ImageUrl'] if cards else 'N/A'}")

# ══════════════════════════════════════════════════════════
# 功能 2：下载图片
# ══════════════════════════════════════════════════════════
def download_images():
    with open(INPUT_FILE, 'r', encoding='utf-8') as f:
        cards = json.load(f)

    if not os.path.exists(IMAGE_DIR):
        os.makedirs(IMAGE_DIR)

    total      = len(cards)
    downloaded = 0
    skipped    = 0
    failed     = 0

    print(f"\n准备下载 {total} 张卡牌图片...\n")

    for i, card in enumerate(cards):
        img_url = card.get('ImageUrl', '')
        card_id = card.get('CardId', '')

        # 跳过空值或已经是本地路径的
        if not img_url or img_url == '-' or not img_url.startswith('http'):
            skipped += 1
            continue

        safe_name    = card_id.replace('/', '_')
        safe_filename = safe_name + '.png'
        local_path   = os.path.join(IMAGE_DIR, safe_filename)

        if os.path.exists(local_path):
            skipped += 1
            continue

        print(f"[{i+1}/{total}] 下载: {card_id}")
        try:
            headers  = {"User-Agent": "Mozilla/5.0"}
            img_data = requests.get(img_url, headers=headers, timeout=10).content
            with open(local_path, 'wb') as img_file:
                img_file.write(img_data)
            downloaded += 1
            time.sleep(0.5)
        except Exception as e:
            print(f"  -> 失败: {e}")
            failed += 1

    print(f"\n✅ 下载完成！")
    print(f"   新下载: {downloaded} 张 | 已跳过: {skipped} 张 | 失败: {failed} 张")

# ══════════════════════════════════════════════════════════
# 主菜单
# ══════════════════════════════════════════════════════════
def main():
    print("=" * 50)
    print("  Union Arena - Unity 数据本地化工具")
    print("=" * 50)
    print()
    print("  [1] 只生成 ua_cards_unity.json")
    print("      （修改 ImageUrl 为本地路径格式）")
    print()
    print("  [2] 只下载图片")
    print("      （从网络下载所有卡牌图片到 images/ 文件夹）")
    print()
    print("  [3] 全部执行（生成 JSON + 下载图片）")
    print()
    print("=" * 50)

    choice = input("请输入选项 (1 / 2 / 3): ").strip()

    if choice == '1':
        print("\n【执行】生成 ua_cards_unity.json ...")
        generate_unity_json()

    elif choice == '2':
        print("\n【执行】下载图片 ...")
        download_images()

    elif choice == '3':
        print("\n【执行】生成 JSON + 下载图片 ...")
        generate_unity_json()
        download_images()

    else:
        print("\n❌ 无效选项，请输入 1、2 或 3。")
        return

    print("\n完成！下一步：")
    print("  把 ua_cards_unity.json 和 images/ 文件夹拖到 Assets/Resources/ 目录中。")

if __name__ == "__main__":
    main()