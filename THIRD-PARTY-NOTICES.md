# Third-Party Software and Data Notices

## Tổng Quan Bản Quyền Dữ Liệu

Toàn bộ mã nguồn BambooMintKey được phát hành theo **MIT License** (xem `LICENSE`).

Dữ liệu từ điển phân phối cùng sản phẩm (`dicts/vietnamese-syllables-mit.dict`,
`dicts/english-20k.dict`) là tập hợp các đơn vị từ vựng tồn tại khách quan trong
ngôn ngữ tự nhiên (âm tiết tiếng Việt và từ tiếng Anh thông dụng). Chúng được
**tự sinh** từ ma trận ngữ âm học và được làm sạch, chuẩn hóa trong dự án
BambooMintKey, phát hành theo **MIT License / Creative Commons Zero (CC0)**.
Chi tiết quy trình xem `scripts/generate_mit_dict.py` và tài liệu
`docs/2.Design/Phase8/008_02_MIT_Dictionary_And_Corpus_Design.md`.

Các nguồn bên dưới chỉ được dùng làm **ngữ liệu tham chiếu (corpus reference)**
trong quá trình tạo/lọc dữ liệu, KHÔNG được nhúng hay phân phối trực tiếp trong
binary. Đây là dữ kiện ngôn ngữ tự nhiên, không phải tác phẩm sáng tạo được
bảo hộ bản quyền.

---

## 1. IBus-Bamboo

- **Description:** Vietnamese syllable validation data (`vietnamese.cm.dict`)
- **Vai trò:** Ngữ liệu tham chiếu âm tiết tiếng Việt thực tế (corpus reference)
- **Author:** Luong Thanh Lam and IBus-Bamboo contributors
- **Source:** https://github.com/BambooEngine/ibus-bamboo
- **License:** GNU General Public License v3.0 (GPL-3.0)

## 2. Vietnamese Wordlist (Viet74K)

- **Description:** Vietnamese compound word list
- **Vai trò:** Ngữ liệu tham chiếu từ ghép tiếng Việt (corpus reference)
- **Author:** Ho Ngoc Duc (compiled/distributed by Duyet)
- **Source:** https://github.com/duyet/vietnamese-wordlist
- **Original:** http://www.informatik.uni-leipzig.de/~duc/software/misc/wordlist.html
- **License:** GNU General Public License (GPL)

## 3. Google 20,000 English Words

- **Description:** English frequency wordlist (20,000 most common words)
- **Vai trò:** Nguồn chuẩn hóa danh mục `dicts/english-20k.dict`
- **Author / Maintainer:** Josh Kaufman (first20hours)
- **Source:** https://github.com/first20hours/google-10000-english
- **Derived from:** Google Web Trillion Word Corpus (Peter Norvig)
- **License:** MIT License / Public Domain (Open Data)

---

## 4. Từ Điển Tiếng Trung – Việt (`dicts/zh/`) — Phân Phối Tách Rời (Separate Data Works)

Khác với các từ điển tiếng Việt / tiếng Anh được nhúng trong assembly MIT, dữ liệu từ điển gõ Pinyin tiếng Trung (`dicts/zh/zh-pinyin.tsv`, `dicts/zh/zh-pinyin.bin`) được **phân phối như tệp dữ liệu độc lập** (không nhúng vào mã nguồn hay tệp thực thi `.dll`/`.exe` của BambooMintKey) dưới giấy phép **Creative Commons Attribution-ShareAlike 4.0 International (CC BY-SA 4.0)** kèm tệp `dicts/zh/LICENSE.txt`.

### 4.1. CVDICT (Từ điển Trung – Việt)
- **Description:** Chinese–Vietnamese dictionary dataset derived from CC-CEDICT
- **Author / Maintainer:** Phong Phan (`ph0ngp`)
- **Source:** https://github.com/ph0ngp/CVDICT
- **License:** Creative Commons Attribution-ShareAlike 4.0 International (CC BY-SA 4.0)

### 4.2. CC-CEDICT
- **Description:** Community-maintained Chinese–English dictionary
- **Maintainer:** MDBG (baseline by Paul Denisowski)
- **Source:** https://www.mdbg.net/chinese/dictionary?page=cc-cedict
- **License:** Creative Commons Attribution-ShareAlike 4.0 International (CC BY-SA 4.0)

### 4.3. Unicode Unihan Database
- **Description:** Han character readings (`kMandarin`, `kHanyuPinlu`, `kTGHZ2013`, `kFrequency`, `kVietnamese`)
- **Author:** Unicode, Inc.
- **Source:** https://www.unicode.org/charts/unihan.html
- **License:** Unicode License v3

### 4.4. OpenCC (Open Chinese Convert)
- **Description:** Simplified–Traditional Chinese conversion tables (`STCharacters.txt`)
- **Author:** Carbo Kuo (BYVoid) and contributors
- **Source:** https://github.com/BYVoid/OpenCC
- **License:** Apache License 2.0

---

## 5. Từ Điển Tiếng Nhật – Việt (`dicts/ja/`) — Phân Phối Tách Rời (Separate Data Works)

Dữ liệu từ điển gõ tiếng Nhật (`dicts/ja/ja-kana.tsv`, `dicts/ja/ja-kana.bin`) được **phân phối như tệp dữ liệu độc lập** (không nhúng vào mã nguồn hay tệp thực thi `.dll`/`.exe` của BambooMintKey) dưới giấy phép **Creative Commons Attribution-ShareAlike 4.0 International (CC BY-SA 4.0)** kèm tệp `dicts/ja/LICENSE.txt`.

### 5.1. JMdict & KANJIDIC2 (EDRDG)
- **Description:** Japanese–Multilingual Dictionary (`JMdict`) and Kanji Database (`KANJIDIC2`)
- **Copyright:** The Electronic Dictionary Research and Development Group (EDRDG)
- **Source & Official Licence:** https://www.edrdg.org/edrdg/licence.html
- **License:** Creative Commons Attribution-ShareAlike 4.0 International (CC BY-SA 4.0)

### 5.2. Vietnamese Wiktionary (via Kaikki.org / Wiktextract)
- **Description:** Vietnamese lexical definitions and translations from `vi.wiktionary.org`
- **Authors:** Wiktionary contributors; structured extraction by Tatu Ylonen (`wiktextract`)
- **Source:** https://vi.wiktionary.org/ · https://kaikki.org/
- **License:** Creative Commons Attribution-ShareAlike 4.0 International (CC BY-SA 4.0)

### 5.3. OpenCC (`JPShinjitaiCharacters.txt`) & Unicode Unihan (`kVietnamese`)
- **OpenCC:** Carbo Kuo (BYVoid) and contributors (https://github.com/BYVoid/OpenCC) — Apache License 2.0
- **Unicode Unihan:** Copyright (c) 1991–2026 Unicode, Inc. (https://www.unicode.org/charts/unihan.html) — Unicode License v3
