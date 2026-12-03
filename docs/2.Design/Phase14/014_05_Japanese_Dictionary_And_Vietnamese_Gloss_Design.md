<!--
  BambooMintKey - Vietnamese Telex Input Method Editor for Windows, macOS & Linux
  Copyright (c) 2026 Dương Gia Long and LMO contributors
  SPDX-License-Identifier: MIT
-->

# 014_05 — Thiết Kế Từ Điển Tiếng Nhật & Tổng Hợp Nghĩa Tiếng Việt: Nguồn Mở Đã Kiểm Chứng & Định Dạng Nhị Phân `BMKJ` (`ja-kana.bin`)

**Mã tài liệu:** `014_05_Japanese_Dictionary_And_Vietnamese_Gloss_Design`

**Giai đoạn:** Phase 14 (mở rộng) — Gõ tiếng Nhật (Hiragana / Katakana / Kanji) kèm âm Hán Việt & nghĩa tiếng Việt

**Thuộc module:** `dicts/ja/`, `scripts/tools/build_ja_dict.py`, `src/BambooMintKey.Core/Dictionary/CjkDictStore.fs`, `src/BambooMintKey.Core/Dictionary/JaDictionary.fs`, `src/BambooMintKey.UI/TsfBootstrapper.fs`, `THIRD-PARTY-NOTICES.md`

**Tài liệu liên quan:**
- [014_03_Japanese_Romaji_Kana_Kanji_Idea.md](./014_03_Japanese_Romaji_Kana_Kanji_Idea.md)
- [014_04_Japanese_Kana_Engine_And_UI_Design.md](./014_04_Japanese_Kana_Engine_And_UI_Design.md)
- [014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md](./014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md)

**Trạng thái:** 📝 Bản thiết kế chi tiết (đã kiểm chứng thực nghiệm URL, giấy phép và độ phủ dữ liệu ngày 2026-12-03) — Chờ duyệt trước khi triển khai.

---

## 1. Mục Tiêu Và Thách Thức Đặc Thù Của Từ Điển Nhật – Việt

Khác với tiếng Trung (nơi đã có dự án **CVDICT** dịch trực tiếp >122.000 mục CC-CEDICT sang tiếng Việt dưới giấy phép CC BY-SA 4.0), hệ sinh thái mã nguồn mở tiếng Nhật có đặc thù rất khác:

1. **Từ điển gốc tiếng Nhật cực mạnh về cấu trúc và tần suất:** Dự án **JMdict** và **KANJIDIC2** của EDRDG (Monash University) cung cấp ~210.000 mục từ kèm cách đọc Kana chính xác, nhãn từ loại (`v1`, `v5k`, `adj-i`, `uk`...) và thang tần suất báo chí 48 bậc (`nf01..nf48`) dưới giấy phép **CC BY-SA 4.0**, nhưng chỉ có nghĩa tiếng Anh/Pháp/Đức/Nga — **không có tiếng Việt**.
2. **Các bộ từ điển Nhật–Việt rời rạc trên mạng có bẫy bản quyền lớn:** Nhiều gói từ điển Yomitan/StarDict cộng đồng không khai báo giấy phép, cào dữ liệu từ web thương mại, hoặc mang giấy phép **GPLv2** không tương thích hai chiều với **CC BY-SA 4.0**.
3. **Yêu cầu sản phẩm (đã chốt tại `014_03` QnA-2):** Trên Popup của BambooMintKey **chỉ hiển thị tiếng Việt** (Âm Hán Việt + Nghĩa tiếng Việt), **không hiển thị tiếng Anh**.

Tài liệu này trình bày kết quả khảo sát thực nghiệm các nguồn dữ liệu mở và đặc tả kiến trúc tổng hợp từ điển **`dicts/ja/ja-kana.bin` (`BMKJ` v1)** đạt cả 3 tiêu chí: **100% sạch bản quyền**, **độ phủ nghĩa tiếng Việt cao cho từ thông dụng**, và **dùng chung trình đọc `MemoryMappedFile` zero-GC với tiếng Trung**.

---

## 2. Kết Quả Điều Tra Thực Nghiệm Nguồn Dữ Liệu Nhật – Việt (2026-12-03)

### 2.1. Các nguồn ĐÃ KHẢO SÁT NHƯNG LOẠI TRỪ (Không đưa vào sản phẩm)

| Nguồn khảo sát | Quy mô | Lý do loại trừ (Pháp lý / Kỹ thuật) |
|---|---|---|
| **OVDP Nhật–Việt** (*Open Vietnamese Dictionary Project* / StarDict `jv`) | ~172.000 mục | Phát hành theo **GPLv2+**. Theo cả Creative Commons và FSF, **CC BY-SA 4.0 không tương thích với GPLv2** (chỉ tương thích một chiều sang GPLv3). Trộn dữ liệu GPLv2 với JMdict (CC BY-SA 4.0) trong cùng tệp `ja-kana.bin` gây xung đột giấy phép. |
| **`trungnt2910/KanjiDictVN`** | Chữ đơn Kanji | Trích xuất giải nghĩa từ `hvdic.thivien.net` (trang web không phát hành dữ liệu theo giấy phép mở). |
| **`vimitan/tu-dien-nhat-viet-yomitan`**, **`dreamofi/yomichan-Vietnamese-dictionary`** | Gói JSON Yomitan | Repo không đính kèm tệp `LICENSE` tường minh và dựa trên dữ liệu OVDP (GPLv2). |
| **Kaikki English Wiktionary — Japanese subset** (`kaikki.org-dictionary-Japanese.jsonl.gz`, `46.37 MB`) | Toàn bộ mục từ Nhật trên `en.wiktionary` | Đã tải kiểm chứng thực tế: có **0** bản dịch tiếng Việt trực tiếp (vì bảng `translations` đa ngữ của `en.wiktionary` đặt ở mục từ tiếng Anh, không đặt ở mục từ tiếng Nhật). Loại bỏ để tiết kiệm 46 MB tải vô ích. |
| **OMWN TUFS (`omwn/tufs/tufs-vocab.tsv`)** | 446 cặp khái niệm Nhật ↔ Việt | Dù mã nguồn repo là MIT và dữ liệu gốc TUFS là CC BY 4.0, cột khóa liên kết khái niệm (`cid`) dùng để nối Nhật ↔ Việt trong tệp này lại lấy từ bảng **Bunruigoihyou (`WLSP`) mang giấy phép `CC BY-NC-SA 3.0` (Non-Commercial — Phi thương mại)**. Để an toàn tuyệt đối cho phân phối Microsoft Store và giữ thuần khiết CC BY-SA 4.0, **loại bỏ nguồn này** (toàn bộ ~450 từ cơ bản N5/N4 được tự biên soạn sạch 100% trong `ja-vi-core.tsv`). |

---

### 2.2. Hệ sinh thái 6 nguồn chuẩn mực ĐƯỢC CHỌN (100% Thương mại hóa hợp pháp & Tương thích `CC BY-SA 4.0`)

Toàn bộ 6 nguồn dưới đây đều **cho phép sử dụng trong cả phần mềm mã nguồn mở lẫn phần mềm thương mại / Microsoft Store** (không có bất kỳ điều khoản `NC - Non-Commercial` hay `GPL` nào), đã được kiểm tra trực tiếp tệp `LICENSE` ngày 2026-12-03:

| # | Nguồn dữ liệu & URL chính thức | Kích thước tải | Giấy phép | Số lượng / Vai trò đã kiểm chứng |
|---|---|---|---|---|
| **1** | **EDRDG JMdict** (`http://ftp.edrdg.org/pub/Nihongo/JMdict_e.gz`) | `10.14 MB` | **CC BY-SA 4.0** | ~210.000 mục từ Nhật: cách viết Kanji (`keb`), cách đọc Kana (`reb`), nhãn ưu tiên tần suất (`ichi1`, `news1`, `spec1`, `gai1`, `nf01..nf48`), từ loại (`pos`, `uk`), và nghĩa tiếng Anh (chỉ dùng nội bộ lúc build để kiểm chéo nghĩa). |
| **2** | **EDRDG KANJIDIC2** (`http://www.edrdg.org/kanjidic/kanjidic2.xml.gz`) | `1.42 MB` | **CC BY-SA 4.0** | ~13.108 chữ Kanji đơn: âm `On`/`Kun`, tần suất báo chí `freq` (`1..2501`), cấp độ Jouyou/JLPT. |
| **3** | **Kaikki Vietnamese Wiktionary** (`https://kaikki.org/dictionary/downloads/vi/vi-extract.jsonl.gz`) | `32.83 MB` | **CC BY-SA 4.0** | Kho dữ liệu trích xuất từ `vi.wiktionary.org`, khai thác **3 chiều**:<br>• **6.846** mục từ tiếng Nhật (`lang_code="ja"`, chữ Hán/Kana thật sau khi lọc bỏ stub `"Rōmaji của..."`) có định nghĩa tiếng Việt trực tiếp.<br>• **1.168** cặp dịch ngược từ mục tiếng Việt sang tiếng Nhật (`ベトナム語 ← tiếng Việt`, `コンピュータ ← máy tính`).<br>• **133.427** mục từ Anh → Việt (`lang_code="en"`) làm cầu nối từ vựng mở cho từ Katakana ngoại lai & từ đơn nghĩa rõ ràng. |
| **4** | **CVDICT + CC-CEDICT** *(tái dùng từ `.cache/zh-sources/` của `014_02`)* | Đã có sẵn (`14.4 MB`) | **CC BY-SA 4.0** | 126.366 mục Trung–Việt + Trung–Anh dùng để đối chiếu và mượn nghĩa cho hàng chục nghìn từ ghép Hán–Nhật (`漢語` Kango) có kiểm chéo ngữ nghĩa. |
| **5** | **OpenCC `JPShinjitaiCharacters.txt`** (`https://raw.githubusercontent.com/BYVoid/OpenCC/master/data/dictionary/JPShinjitaiCharacters.txt`) + **Unicode Unihan** (`kVietnamese`) | `12 KB` + Đã có sẵn | **Apache-2.0** + **Unicode License v3** | Ánh xạ chữ Tân tự thể Nhật (`学 → 學`, `気 → 氣`, `駅 → 驛`, `読 → 讀`, `発 → 發`, `広 → 廣`...) sang chữ Hán chuẩn trong Unihan để sinh **Âm Hán Việt chính xác**. |
| **6** | **Từ điển cốt lõi nội tại `dicts/ja/ja-vi-core.tsv`** | `~80 KB` | **MIT / CC0** *(BambooMintKey)* | ~800–1.500 mục từ thông dụng nhất tự biên soạn mới (N5–N3: trợ từ/chào hỏi thuần Kana, động từ/tính từ cơ bản, Katakana thông dụng, và toàn bộ nhóm **đồng tự khác nghĩa Trung–Nhật** như `勉強`, `手紙`, `大丈夫`, `娘`, `新聞`, `汽車`, `邪魔`, `湯`...) luôn được ưu tiên cao nhất. |

> [!IMPORTANT]
> **Tuân thủ điều khoản ghi công của EDRDG (Q3):**
> Giống như `dicts/zh/`, tệp `dicts/ja/ja-kana.bin` được phân phối dưới dạng **tệp dữ liệu độc lập** theo giấy phép **CC BY-SA 4.0** (kèm `dicts/ja/LICENSE.txt`, tuyệt đối không nhúng `EmbeddedResource` vào DLL MIT). Ngoài ra, theo hướng dẫn chính thức của EDRDG cho JMdict/KANJIDIC2, phần **Giới thiệu (About)** trong `BambooMintKey.UI` và `THIRD-PARTY-NOTICES.md` sẽ ghi rõ câu ghi nhận bản quyền chuẩn và liên kết tới trang chủ EDRDG (`https://www.edrdg.org/`).

---

## 3. Kiến Trúc Tổng Hợp Giải Nghĩa Tiếng Việt Đa Tầng (`build_ja_dict.py`)

Mỗi mục từ trong từ điển tiếng Nhật có **2 kênh thông tin tiếng Việt độc lập** (hiển thị bằng 2 sắc độ màu khác nhau trên Popup theo `014_04`):
1. **`han_viet` (Âm Hán Việt):** Cho biết **âm đọc chữ Hán**, không phải nghĩa.
2. **`gloss_vi` (Nghĩa tiếng Việt):** Cho biết **nghĩa thực sự trong tiếng Nhật hiện đại**.

```mermaid
flowchart TD
    J["JMdict + KANJIDIC2\n(Cách viết, Kana, Từ loại, Trọng số, Gloss EN nội bộ)"] --> M["Bộ tổng hợp build_ja_dict.py"]

    subgraph "Kênh 1: Âm Hán Việt (han_viet)"
        S1["OpenCC JPShinjitaiCharacters\n(Tân tự thể -> Chữ truyền thống)"] --> S2["Unihan kVietnamese\n(+ xử lý lặp '々' & Okurigana)"]
    end
    S2 --> M

    subgraph "Kênh 2: Nghĩa tiếng Việt 4 Lớp ưu tiên (gloss_vi)"
        L1["Lớp 1 (Ưu tiên cao nhất - 'core'):\nja-vi-core.tsv (MIT/CC0 tự biên soạn)"]
        L2["Lớp 2 ('viwikt'):\nVietnamese Wiktionary trực tiếp (6.8k) + dịch ngược (1.1k)"]
        L3["Lớp 3 ('zh-check'):\nCVDICT kiểm chéo ngữ nghĩa JMdict(EN) ∩ CC-CEDICT(EN)"]
        L4["Lớp 4 ('en-pivot'):\nCầu nối từ đơn / Katakana qua viwiktionary en->vi (133k)"]
        L1 --> L2 --> L3 --> L4
    end
    L4 --> M

    M --> TSV["dicts/ja/ja-kana.tsv"]
    TSV --> BIN["dicts/ja/ja-kana.bin (BMKJ v1 mmap)"]
```

### 3.1. Quy tắc sinh Âm Hán Việt chuẩn cho tiếng Nhật (`build_han_viet`)

1. **Điều kiện áp dụng:** Chỉ sinh `han_viet` khi bề mặt từ (`surface`) chứa **ít nhất 1 chữ Kanji**. Từ thuần Hiragana (`ありがとう`) hoặc thuần Katakana (`コーヒー`) có `han_viet = ""`.
2. **Tách Kanji khỏi Okurigana (đuôi Kana chia động từ/tính từ):**
   - Với từ ghép thuần Kanji (`日本語`, `勉強`, `新宿`): tra âm Hán Việt cho toàn bộ chuỗi chữ Hán → `"nhật bản ngữ"`, `"miễn cưỡng"`, `"tân túc"`.
   - Với từ pha Kanji + Okurigana (`食べる`, `行く`, `高い`, `静か`, `申し込み`): trích riêng các chữ Kanji theo thứ tự xuất hiện (`食` → `"thực"`, `行` → `"hành"`, `高` → `"cao"`, `静` → `"tĩnh"`, `申` + `込`...).
3. **Chuẩn hóa chữ Tân tự thể Nhật (Shinjitai) & ký tự lặp `々`:**
   - Trước khi tra `Unihan kVietnamese`, nếu chữ Kanji không có trực tiếp âm Việt chuẩn hoặc thuộc bảng `JPShinjitaiCharacters.txt` (`学→學`, `気→氣`, `国→國`, `駅→驛`, `読→讀`, `売→賣`, `発→發`, `広→廣`, `体→體`, `変→變`, `辺→邊`, `鉄→鐵`, `図→圖`...), ánh xạ sang chữ truyền thống để lấy đúng âm Hán Việt.
   - Ký tự lặp chữ Hán **`々` (`U+3005`)**: nhân đôi âm Hán Việt của chữ Kanji đứng ngay trước nó (`人々` → `"nhân nhân"`, `時々` → `"thời thời"`, `国々` → `"quốc quốc"`).
4. **Quy tắc toàn vẹn (All-or-Nothing cho chữ Hòa tự / Kokuji):**
   - Tiếng Nhật có một số chữ do người Nhật tự tạo (Kokuji) không có âm Hán Việt chuẩn như `働` (*lao động*), `込` (*vào/đông*), `畑` (*ruộng khô*), `峠` (*đèo*). Nếu bất kỳ chữ Kanji nào trong từ không tra được âm Hán Việt, đặt `han_viet = ""` cho cả từ đó (tránh hiển thị nửa chữ có nửa chữ mất).

---

### 3.2. Quy tắc 4 Lớp tổng hợp Nghĩa Tiếng Việt (`gloss_vi`)

Lấy kết quả đầu tiên khác rỗng theo thứ tự ưu tiên **Lớp 1 → Lớp 2 → Lớp 3 → Lớp 4**:

#### Lớp 1 (`core`) — `dicts/ja/ja-vi-core.tsv` (MIT / CC0 tự biên soạn)
- Khớp chính xác theo cặp `(reading_hiragana, surface)` (hoặc theo `surface` nếu từ duy nhất một cách đọc).
- Giải quyết triệt để:
  1. **Từ đồng tự khác nghĩa Trung–Nhật (False Friends):**
     - `勉強` (`べんきょう`) → `"học; học tập"` *(chặn nghĩa Trung "miễn cưỡng")*
     - `手紙` (`てがみ`) → `"bức thư"` *(chặn nghĩa Trung "giấy vệ sinh")*
     - `大丈夫` (`だいじょうぶ`) → `"không sao; ổn"` *(chặn nghĩa Trung "đại trượng phu")*
     - `娘` (`むすめ`) → `"con gái; thiếu nữ"` *(chặn nghĩa Trung "mẹ")*
     - `汽車` (`きしゃ`) → `"tàu hỏa"` *(chặn nghĩa Trung "ô tô")*
     - `新聞` (`しんぶん`) → `"báo chí; tờ báo"` *(chặn nghĩa Trung "tin tức")*
     - `先生` (`せんせい`) → `"thầy cô; bác sĩ; tiên sinh"`
     - `湯` (`ゆ`) → `"nước nóng"` *(chặn nghĩa Trung "canh/súp")*
     - `邪魔` (`じゃま`) → `"làm phiền; cản trở"`
     - `真面目` (`まじめ`) → `"nghiêm túc; chăm chỉ"`
  2. **Từ giao tiếp thuần Kana & Động/Tính từ N5–N3:** `ありがとう → cảm ơn`, `すみません → xin lỗi`, `おはよう → chào buổi sáng`, `食べる → ăn`, `飲む → uống`, `行く → đi`, `来る → đến`, `見る → xem; nhìn`, `高い → cao; đắt`, `おいしい → ngon`...

#### Lớp 2 (`viwikt`) — Wiktionary tiếng Việt (`vi-extract.jsonl.gz`)
- Chỉ nhận các mục `lang_code == "ja"` có bề mặt chữ chứa Kanji/Hiragana/Katakana khớp với mục từ JMdict và định nghĩa không chứa mẫu tự sinh `"Rōmaji của..."`, kết hợp với bảng dịch ngược từ mục `lang_code == "vi"` có `translations` tiếng Nhật khớp với JMdict.

#### Lớp 3 (`zh-check`) — Mượn nghĩa CVDICT có Kiểm chéo Ngữ nghĩa Tự động
- Áp dụng cho từ Kanji (`len >= 1`, không phải động từ chia đuôi nếu khác nghĩa):
  1. Chuyển mặt chữ Nhật sang Phồn thể (`JPShinjitaiCharacters` + OpenCC) và đối chiếu trong `CC-CEDICT` + `CVDICT`.
  2. Trích tập từ khóa nội dung tiếng Anh (`content_tokens`: chữ thường, bỏ từ dừng `to, a, an, the, of, in, on, for, sb, sth, person, thing`, chuẩn hóa hậu tố số nhiều `-s/-es` và `-ing/-ed` cơ bản) của cả `JMdict` và `CC-CEDICT`.
  3. **Điều kiện nhận:** `len(tokens_jmdict ∩ tokens_cedict) >= 1`!
  4. Khi thỏa điều kiện, lấy chuỗi nghĩa tiếng Việt đã rút gọn từ `CVDICT`. Tiếng Anh chỉ đóng vai trò hàm băm kiểm chứng ngữ nghĩa lúc chạy script Python, **hoàn toàn không lưu vào file từ điển đầu ra**.

#### Lớp 4 (`en-pivot`) — Cầu nối Từ vựng Mở cho Katakana Ngoại lai & Từ Thông dụng Đơn nghĩa
- Để giải quyết hàng nghìn từ mượn Katakana (`コーヒー` = *coffee*, `ホテル` = *hotel*, `レストラン` = *restaurant*, `ビール` = *beer*, `カメラ` = *camera*, `タクシー` = *taxi*, `エレベーター` = *elevator*, `インターネット` = *internet*) và các từ thông dụng (`ichi1`, `news1`, `spec1`, `gai1`, `nf01..30`) chưa có ở Lớp 1–3:
  1. Dựng từ điển ánh xạ sạch `en_headword -> vi_gloss` từ 133.427 mục tiếng Anh của `vi-extract.jsonl.gz` (chỉ giữ nghĩa ngắn gọn, loại bỏ định nghĩa ngữ pháp mơ hồ).
  2. Nếu nét nghĩa đầu tiên trong JMdict (sau khi bỏ tiền tố `"to "` cho động từ và chú thích `(...)`) khớp **chính xác nguyên cụm (exact lemma match)** với khóa trong `en_headword`:
     - Với từ Katakana (`gairaigo`): chấp nhận ngay (vì nghĩa gốc tiếng Anh của từ vay mượn Katakana trùng khớp gần như tuyệt đối).
     - Với từ Kanji/Hiragana có nhãn phổ biến: chấp nhận khi có **ít nhất 2 từ đồng nghĩa tiếng Anh trong cùng sense của JMdict dẫn về nghĩa Việt tương thích** hoặc từ khóa tiếng Anh đủ đặc trưng (`len >= 4`, không thuộc danh sách từ đa nghĩa mơ hồ như `get`, `make`, `take`, `set`, `run`, `go`, `put`).

---

## 4. Công Thức Tính Trọng Số (`Weight: uint16`) & Xử Lý Nhãn `uk`

Thang điểm `uint16` (`1..65535`) quyết định thứ tự ứng viên khi cùng cách đọc Hiragana (ví dụ `こうしょう` có hơn 40 từ đồng âm, hay `ありがとう` vs `有難う`):

1. **Điểm tần suất gốc từ nhãn ưu tiên của JMdict (`PriorityScore`):**
   - Có trong `ja-vi-core.tsv` (từ vựng cốt lõi hằng ngày): `60.000`
   - Nhãn tần suất báo chí `nfXX` (`XX = 01..48`):
     $$\text{Score}_{\text{nf}} = 62000 - (XX - 1) \times 450$$
     *(Ví dụ: `nf01` = `62.000`, `nf05` = `60.200`, `nf20` = `53.450`, `nf48` = `40.850`).*
   - Nhãn `ichi1` hoặc `spec1`: `57.000`
   - Nhãn `news1` hoặc `gai1`: `53.000`
   - Nhãn `ichi2`, `news2`, `spec2`, `gai2`: `40.000`
   - Chữ Kanji đơn từ KANJIDIC2 có `freq` (`1..2501`):
     $$\text{Score}_{\text{kanji}} = 50000 - \text{freq} \times 12$$
   - Mục từ thông thường khác trong JMdict: `22.000` (lấy giá trị `max` nếu một mục có nhiều nhãn).
2. **Quy tắc vàng cho nhãn `<misc>&uk;</misc>` (*Usually written using kana alone*):**
   - Trong JMdict, những từ như `ありがとう` (`有難う`), `すみません` (`済みません`), `かわいい` (`可愛い`), `コーヒー` (`珈琲`), `たくさん` (`沢山`) có kèm mặt chữ Kanji hiếm/Ateji nhưng được gắn cờ `uk`.
   - Nếu mục từ mang cờ **`uk`**:
     - Sinh một bản ghi riêng cho bề mặt Kana (`ありがとう`, `コーヒー`) với **`Weight` giữ nguyên 100% + thưởng `+3.000`** để đứng đầu danh sách kèm đầy đủ nghĩa tiếng Việt (`cảm ơn`, `cà phê`).
     - Bản ghi mặt chữ Kanji Ateji (`有難う`, `珈琲`) bị **nhân hệ số `0.55`** để lùi xuống dưới bản viết Kana chuẩn!
   - Nếu mục từ mang cờ `rK` (*rarely-used kanji form*) hoặc `oK` (*out-dated kanji*): nhân hệ số `0.40` (hoặc loại bỏ nếu không thông dụng).
3. **Thưởng độ phủ tiếng Việt:** Cộng nhẹ `+1.500` cho mục có `gloss_vi` đã xác thực để giữa hai từ đồng âm ngang bậc hiếm, từ thông dụng có nghĩa tiếng Việt rõ ràng được ưu tiên.

---

## 5. Định Dạng Dữ Liệu Hai Tầng & Khống Chế Kích Thước Đóng Gói (`Q9`)

### 5.1. Tầng văn bản nguồn: `dicts/ja/ja-kana.tsv`

7 cột phân tách bằng Tab (`\t`), sắp xếp theo thứ tự byte UTF-8 của `reading_hiragana` tăng dần, rồi `weight` giảm dần:

```tsv
# BambooMintKey Japanese-Vietnamese Kana-Kanji Dictionary v1
# License: CC BY-SA 4.0 (Derived from JMdict, KANJIDIC2, Vietnamese Wiktionary, CVDICT, OpenCC, Unihan)
# Columns: reading_hiragana<TAB>surface<TAB>pos_flags<TAB>weight<TAB>han_viet<TAB>gloss_vi<TAB>gloss_src
ありがとう	ありがとう	0	63000		cảm ơn	core
ありがとう	有難う	0	33000	hữu nan	cảm ơn	core
いく	行く	4	61500	hành	đi; đến	core
こーひー	コーヒー	8192	59000		cà phê	core
こーひー	珈琲	0	30800	gia phỉ	cà phê	core
しんじゅく	新宿	0	54500	tân túc	Shinjuku (khu phố tại Tokyo)	core
たべる	食べる	1	61000	thực	ăn	core
でんわ	電話	1024	60500	điện thoại	điện thoại; gọi điện	zh-check
にほんご	日本語	0	61800	nhật bản ngữ	tiếng Nhật	core
べんきょう	勉強	1024	60200	miễn cưỡng	học; học tập	core
てがみ	手紙	0	58500	thủ chỉ	bức thư; thư từ	core
```

### 5.2. Định dạng nhị phân `dicts/ja/ja-kana.bin` (`BMKJ` Format v1)

Tái sử dụng **chính xác 100% bố cục byte của `BMKZ` v1** trong [014_02](./014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md#L180-L245) để dùng chung một trình đọc `CjkDictStore` (`MemoryMappedFile` zero-GC):

| Thành phần | Giá trị / Quy ước trong `BMKJ` v1 |
|---|---|
| `Header.Magic` (`0..3`) | `0x4A4B4D42` (ASCII **`"BMKJ"`**) |
| `Header.Version` (`4..5`) | `1` |
| `KeyIndexRecord.KeyStrOffset` & `KeyByteLen` | Khóa **Hiragana ở dạng byte UTF-8** (mọi Katakana đã đổi về Hiragana; giữ nguyên dấu trường âm `ー` `U+30FC`). Thứ tự byte UTF-8 bảo toàn 100% thứ tự Unicode nên `SequenceCompareTo` hoạt động không đổi! |
| `KeyIndexRecord.SyllableCount` (`byte 11`) | Số ký tự Kana (`mora/char length`) của khóa truy vấn. |
| `DictEntryRecord.SimpOffset` (`0..3`) | Chuỗi bề mặt tiếng Nhật cần chốt (`日本語`, `食べる`, `コーヒー`). |
| `DictEntryRecord.TradOffset` (`4..7`) | `0xFFFFFFFFu` (không dùng ở MVP; để dành nếu sau này cần hiển thị chữ Cựu tự thể 旧字体). |
| `DictEntryRecord.GlossOffset` (`8..11`) | Chuỗi `[ByteLen: uint8][UTF-8]`: nếu có cả `han_viet` và `gloss_vi` thì lưu `<han_viet>\x1f<gloss_vi>`; nếu chỉ có `han_viet` thì `<han_viet>\x1f`; nếu chỉ có `gloss_vi` thì `<gloss_vi>`. |
| `DictEntryRecord.Weight` (`12..13`) | Trọng số `uint16` (`1..65535`). |
| `DictEntryRecord.PosFlags` (`14..15`) | Tận dụng 2 byte `Reserved` của `BMKZ` để lưu **bitmask từ loại `uint16`** (phục vụ lọc nhanh Katakana và chia động từ `JaDeinflect` ở Bước 2 mà không phải đổi định dạng file!). |

#### Bảng bitmask `PosFlags` (`uint16` tại offset `14..15` của `DictEntryRecord`)

| Bit | Giá trị | Ý nghĩa từ loại (JMdict POS) |
|---|---|---|
| `0` | `1` | Động từ nhóm 2 Ichidan (`v1`: `食べる`, `見る`) |
| `1..9` | `2..512` | Động từ nhóm 1 Godan theo âm cuối (`v5u`, `v5k`, `v5g`, `v5s`, `v5t`, `v5n`, `v5b`, `v5m`, `v5r`) |
| `10` | `1024` | Danh động từ `suru` (`vs`: `勉強`, `電話`) |
| `11` | `2048` | Động từ bất quy tắc (`vk` `来る`, `vs-i` `する`, `v5k-s` `行く`) |
| `12` | `4096` | Tính từ đuôi `-i` (`adj-i`: `高い`, `新しい`) |
| `13` | `8192` | Bề mặt từ là **Katakana** (`コーヒー`, `パソコン`) — giúp chế độ `:''` ưu tiên từ ngoại lai tức thì |

### 5.3. Chiến lược Chế độ Build & Kích thước Gói cài MSIX (Giải quyết Q9)

`scripts/tools/build_ja_dict.py` hỗ trợ cờ `--profile`:

| Profile | Tiêu chí lọc mục từ | Số mục ước tính | Kích thước `ja-kana.bin` | Tăng thêm trong MSIX (nén) |
|---|---|---|---|---|
| **`standard`** *(Mặc định đóng gói)* | Giữ 100% mục có nhãn tần suất JMdict (`ichi/news/spec/gai/nf`), 100% Kanji đơn Jouyou/Jinmeiyo, 100% mục có nghĩa tiếng Việt xác thực (Lớp 1–4), và mọi từ vựng phổ thông `<= 6` mora (loại bỏ các thuật ngữ chuyên ngành dài/hiếm không có nghĩa Việt). | **~115.000 – 135.000 mục** | **~5,8 – 6,8 MB** | **~2,2 – 2,5 MB** |
| **`full`** *(Tùy chọn mở rộng)* | Giữ toàn bộ ~210.000 mục của JMdict + KANJIDIC2. | **~220.000 mục** | **~9,5 MB** | **~3,6 MB** |

→ Với profile `standard`, kích thước đóng gói tương đương từ điển tiếng Trung, đủ nhẹ để **đóng gói sẵn mặc định** trong bộ cài và đồng bộ tự động qua `TsfBootstrapper` vào `C:\ProgramData\BambooMintKey\dicts\ja\ja-kana.bin` (tương thích 100% với Microsoft Edge LPAC và UWP AppContainer).

---

## 6. Bộ Kiểm Tra Chất Lượng Tự Động Lúc Build (`Sanity Checks`)

Quá trình `python scripts/tools/build_ja_dict.py` bắt buộc vượt qua toàn bộ 8 bài kiểm tra tự động trước khi xuất `ja-kana.bin`:

1. **Tổng số mục từ:** `>= 90.000` mục với khóa sắp xếp tăng dần nghiêm ngặt theo byte UTF-8.
2. **Từ cơ bản `にほんご`:** `"日本語"` đứng số 1, `han_viet = "nhật bản ngữ"`, `gloss_vi` chứa `"tiếng nhật"`.
3. **Chống bẫy nghĩa Hán–Nhật (`勉強`, `手紙`, `大丈夫`):**
   - `べんきょう` (`勉強`): `han_viet = "miễn cưỡng"`, nhưng `gloss_vi` **bắt buộc** chứa `"học"` và **không** chứa `"miễn cưỡng"` hay `"ép buộc"`.
   - `てがみ` (`手紙`): `gloss_vi` chứa `"thư"` và **không** chứa `"vệ sinh"`.
   - `だいじょうぶ` (`大丈夫`): `gloss_vi` chứa `"không sao"` hoặc `"ổn"`.
4. **Ưu tiên nhãn `uk` (`ありがとう` vs `有難う`):** Với khóa `ありがとう`, mục `"ありがとう"` phải có `Weight` cao hơn `"有難う"`.
5. **Từ ngoại lai Katakana (`こーひー`):** `"コーヒー"` có cờ `Katakana` (`PosFlags & 8192 != 0`) và `gloss_vi` chứa `"cà phê"`.
6. **Tân tự thể Shinjitai (`がっこう` / `でんき`):** `学校` có `han_viet = "học hiệu"` (ánh xạ đúng `学 → 學`), `電気` có `han_viet = "điện khí"` (ánh xạ đúng `気 → 氣`).
7. **Ký tự lặp `々` (`ひとびと`):** `人々` có `han_viet = "nhân nhân"`.
8. **Không rò rỉ tiếng Anh:** Kiểm tra mẫu các từ phổ biến không bị lọt chuỗi tiếng Anh thô vào `gloss_vi`.

---

## 7. Danh Sách Tệp Liên Quan Tới Từ Điển Tiếng Nhật

| Thao tác | Đường dẫn | Đưa vào Git? | Ghi chú |
|---|---|---|---|
| **Tạo mới** | `dicts/ja/ja-vi-core.tsv` | ✅ Có (MIT/CC0) | Danh mục từ vựng cốt lõi N5–N3 & từ đồng tự khác nghĩa Trung–Nhật |
| **Tạo mới** | `scripts/tools/build_ja_dict.py` | ✅ Có (MIT) | Script tải JMdict + KANJIDIC2 + Wiktionary + OpenCC, kiểm chéo nghĩa và biên dịch `.bin` |
| **Tạo mới** | `dicts/ja/LICENSE.txt` | ✅ Có | Giấy phép CC BY-SA 4.0 + tuyên bố ghi nguồn EDRDG JMdict/KANJIDIC2, Wiktionary, CVDICT, OpenCC, Unihan |
| **Tạo mới** | `dicts/ja/ja-kana.tsv` | Tùy chọn | Bảng phẳng 7 cột UTF-8 để kiểm tra/review chất lượng từ điển |
| **Sinh khi build** | `dicts/ja/ja-kana.bin` | ❌ `.gitignore` | Tệp nhị phân `BMKJ` v1 (~6 MB) nạp bằng `MemoryMappedFile` |
| **Chỉnh sửa** | `THIRD-PARTY-NOTICES.md` & tab `About` UI | ✅ Có | Ghi nhận bản quyền EDRDG (JMdict & KANJIDIC2) kèm liên kết chính thức |
