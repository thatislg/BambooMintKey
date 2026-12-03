<!--
  BambooMintKey - Vietnamese Telex Input Method Editor for Windows
  Copyright (c) 2026 Dương Gia Long and LMO contributors
  SPDX-License-Identifier: MIT
-->

# 014_03 — Ý Tưởng: Gõ Tiếng Nhật Bằng Romaji Ngay Trong Bộ Gõ Tiếng Việt (`:'nihongo → 日本語`)

**Mã tài liệu:** `014_03_Japanese_Romaji_Kana_Kanji_Idea`

**Giai đoạn:** Phase 14 (mở rộng) — Gõ tiếng Nhật (Hiragana / Katakana / Kanji) kèm nghĩa tiếng Việt, không cần đổi bộ gõ. Làm trọn trong Phase 14, ngang hàng với tiếng Trung (QnA-4).

**Thuộc module (dự kiến):** `BambooMintKey.Core` (bộ chuyển Romaji → Kana, engine tiếng Nhật, từ điển), `dicts/ja/`, `scripts/tools/build_ja_dict.py`, popup ứng viên Avalonia của `BambooMintKey.UI` (tái dùng từ Phase 13/14)

**Tài liệu liên quan:** [014_04_Japanese_Kana_Engine_And_UI_Design.md](./014_04_Japanese_Kana_Engine_And_UI_Design.md), [014_05_Japanese_Dictionary_And_Vietnamese_Gloss_Design.md](./014_05_Japanese_Dictionary_And_Vietnamese_Gloss_Design.md), [014_00_Chinese_Pinyin_Shortcode_Idea.md](./014_00_Chinese_Pinyin_Shortcode_Idea.md), [014_01_Chinese_Pinyin_Engine_And_UI_Design.md](./014_01_Chinese_Pinyin_Engine_And_UI_Design.md), [014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md](./014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md), [013_03_Avalonia_Candidate_Popup_Design.md](../Phase13/013_03_Avalonia_Candidate_Popup_Design.md)

**Trạng thái:** 💡 Bản nháp ý tưởng (2026-12-03) → Đã lên thiết kế chi tiết tại `014_04` (Engine & Popup UI) và `014_05` (Từ điển Nhật–Việt mở đã kiểm chứng & Định dạng `BMKJ`).

---

## 1. Bối Cảnh Và Vấn Đề

Phase 14 đã cho phép chèn chữ Hán bằng `:;pinyin` mà không cần đổi bộ gõ. Nhóm người dùng Việt **sống/làm việc tại Nhật hoặc học tiếng Nhật** có cùng nhu cầu: viết tiếng Việt nhưng thỉnh thoảng chèn vài từ tiếng Nhật (tên ga, tên công ty, thuật ngữ, câu chào, ghi chú học từ vựng).

Hiện nay họ phải `Win + Space` sang Microsoft IME tiếng Nhật, bật chế độ Hiragana (`半角/全角`), gõ, chuyển đổi, rồi đổi lại bộ gõ tiếng Việt.

Khác với tiếng Trung, gõ tiếng Nhật có **hai tầng chuyển đổi**:

```text
Tầng 1 (xác định, không cần từ điển):   nihongo   →  にほんご     (Romaji → Kana)
Tầng 2 (cần từ điển, có nhập nhằng):     にほんご  →  日本語       (Kana → Kanji)
```

Điểm thuận lợi lớn: **Tầng 1 chạy được không cần từ điển**. Ngay cả khi chưa có dữ liệu Kanji, người dùng vẫn gõ được Hiragana / Katakana — đủ hữu ích để phát hành sớm.

## 2. Ý Tưởng Cốt Lõi

```text
Gõ:      :'nihongo
Ô soạn:  :'にほんご                       ◄ Romaji được chuyển sang Kana ngay khi gõ
Popup:   1 日本語   2 にほんご   3 ニホンゴ
Bấm 1 / Space / Enter  →  thay ":'nihongo" bằng "日本語"
Bấm Esc                →  giữ nguyên ":'nihongo"
```

```text
Câu thực tế:  Mai tôi đi :'shinjuku␣ gặp đối tác.
Kết quả:      Mai tôi đi 新宿 gặp đối tác.
```

Sau khi chốt, bộ gõ **tự trở về gõ tiếng Việt** — giống hệt Phase 13 (`::`) và tiếng Trung (`:;`).

### 2.1. So sánh với tiếng Trung (`:;`)

|                                 | Tiếng Trung (`:;`)                     | Tiếng Nhật (`:'`)                                                                        |
| ------------------------------- | ----------------------------------------- | -------------------------------------------------------------------------------------------- |
| Mã gõ                         | Pinyin không thanh                       | Romaji (Hepburn + kiểu gõ máy tính `si`, `tu`, `xtu`...)                           |
| Tầng chuyển đổi             | 1 tầng: pinyin → chữ Hán              | **2 tầng**: romaji → kana (quy tắc) → kanji (từ điển)                           |
| Khóa tra từ điển            | Pinyin ASCII tách âm tiết (`xue'xi`) | **Hiragana** (`にほんご`) — chuẩn hóa mọi cách gõ romaji về một khóa        |
| Nhập nhằng ranh giới         | `xian` / `xi'an`                      | Ít hơn: romaji → kana gần như xác định. Nhập nhằng chủ yếu nằm ở kana → kanji |
| Biến thể chữ                 | Giản / Phồn (lật bằng `;`)          | Kanji+Hiragana / **Katakana** (lật bằng `;`)                                       |
| Khi không có trong từ điển | Không có ứng viên                     | **Vẫn có**: Hiragana và Katakana luôn là ứng viên                               |
| Chia động từ                 | Không có                                | Có (`tabeta → 食べた`) — để Bước 2                                                  |
| Popup                           | Chữ + chữ đối ứng + nghĩa Việt     | Chữ + **cách đọc kana** + **âm Hán Việt** + **nghĩa tiếng Việt** (không hiện tiếng Anh) |

## 3. Chuỗi Kích Hoạt

### 3.1. Đề xuất: `:'`

Giữ đúng nguyên tắc của Phase 14: **mọi chế độ đều rẽ nhánh từ `PendingColon`**, chỉ thêm **một nhánh** mới, không thêm trạng thái chờ mới.

```text
:  →  PendingColon
      ├── :  →  TriggerReady         (Phase 13 — ký hiệu)
      ├── ;  →  ZhTriggerReady       (Phase 14 — tiếng Trung)
      ├── '  →  JaTriggerReady       (Phase 14 — tiếng Nhật)   ◄ MỚI
      └── khác → chốt ":" + xử lý tiếp như cũ
```

Lý do chọn `'`:

- `:'` gần như không xuất hiện trong văn bản tiếng Việt / code ở **đầu từ** (`'` sau `:` thường nằm giữa chuỗi như `{'a':'b'}` — không ở đầu từ nên không kích hoạt).
- Trên bàn phím US, `'` nằm ngay cạnh `;` → `:;` (Trung) và `:'` (Nhật) là hai phím kề nhau, dễ nhớ.
- Romaji không bao giờ **bắt đầu** bằng `'` → không nhập nhằng.

> ✅ **Đã chốt (QnA-1):** tạm thời dùng cố định `:'`. Trên bàn phím **JIS**, `'` là `Shift + 7`, gõ kém thuận hơn `:;` → sau này sẽ cho người dùng **tự cài phím tắt riêng** (`Japanese.Trigger` trong config, ví dụ `:@`). MVP chưa cần làm phần cài đặt này, nhưng code nên đọc chuỗi kích hoạt từ một chỗ duy nhất để dễ mở rộng.

### 3.2. Chế độ ra chữ: `:'` và `:''`

Tương tự `:;` / `:;;` của tiếng Trung:

| Tiền tố | Chế độ                                | Ứng viên đầu tiên                                                            |
| --------- | ---------------------------------------- | --------------------------------------------------------------------------------- |
| `:'`    | **Kanji + Hiragana** (mặc định) | Kanji theo trọng số, sau đó Hiragana, Katakana                                |
| `:''`   | **Katakana**                       | Katakana đứng đầu (tiện cho từ mượn: `:''konpyu-ta- → コンピューター`) |

- Bấm `;` khi popup đang mở → lật giữa hai chế độ, giữ nguyên chuỗi đang gõ (cùng phím lật với tiếng Trung → người dùng học một lần).
- `:'''` → thoát an toàn, chốt nguyên văn.

### 3.3. Điều kiện kích hoạt & thoát an toàn

Kế thừa nguyên Phase 13/14:

| Gõ               | Kết quả                                                             | Lý do                            |
| ----------------- | --------------------------------------------------------------------- | --------------------------------- |
| `:'nihongo`     | kích hoạt                                                           | đầu từ, sau đó là chữ cái |
| `:''kohi-`      | kích hoạt (Katakana)                                                | —                                |
| `a:'b`          | bình thường                                                        | không ở đầu từ               |
| `:' ` / `:'1` | chốt nguyên văn                                                    | sau `:'` không phải chữ cái |
| `:'xyzq`        | chỉ hiện chuỗi chưa chuyển được, `Space` chốt nguyên văn | romaji không hợp lệ            |
| `Esc`           | trả lại nguyên văn `:'romaji`                                   | —                                |
| `Backspace`     | xóa **từng ký tự romaji** (không xóa nguyên một kana)   | xem 4.4                           |

## 4. Tầng 1: Chuyển Romaji → Kana

### 4.1. Bảng quy tắc

Bảng cố định (~300 quy tắc), nhúng thẳng vào Core như bảng âm tiết Pinyin. Hỗ trợ đồng thời các kiểu gõ phổ biến của Microsoft IME / Google IME:

| Nhóm            | Ví dụ                                                                                                                                                     |
| ---------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Hepburn & Kunrei | `shi`/`si → し`, `chi`/`ti → ち`, `tsu`/`tu → つ`, `fu`/`hu → ふ`, `ji`/`zi → じ`                                                  |
| Âm ghép (拗音) | `kya → きゃ`, `sha`/`sya → しゃ`, `cha`/`tya`/`cya → ちゃ`, `ja`/`jya`/`zya → じゃ`                                                   |
| Âm ngoại lai   | `fa → ふぁ`, `thi → てぃ`, `dhi → でぃ`, `tsa → つぁ`, `vu → ゔ`, `che → ちぇ`                                                            |
| Kana nhỏ        | `xa`/`la → ぁ`, `xtu`/`ltu → っ`, `xya`/`lya → ゃ`                                                                                           |
| Âm ngắt (促音) | Phụ âm đôi (trừ `n`) → `っ`: `kitte → きって`, `matcha → まっちゃ`                                                                          |
| Âm mũi `ん`  | `nn → ん`; `n` + phụ âm khác (trừ `y`) → `ん`: `kanji → かんじ`; `n'` → `ん`: `kan'i → かんい` (phân biệt với `kani → かに`) |
| Trường âm     | `-` → `ー` (`ko-hi- → こーひー`)                                                                                                                    |
| Khác            | `wo → を`, `di → ぢ`, `du → づ`                                                                                                                    |

### 4.2. Thuật toán

- Trie khớp dài nhất, xử lý từng phím: kana đã chuyển được nối vào `Kana`, phần romaji chưa đủ để chuyển giữ lại ở `PendingRomaji` (`nihon` → `にほ` + `n`).
- `n` cuối chuỗi: hiển thị `n`; khi tra từ điển / chốt thì coi là `ん` (giống IME thông thường).
- Composition hiển thị kana + phần romaji đang chờ: `:'にほn`.

### 4.3. Phím `'` và `-` bên trong phiên

- `'`: chỉ có nghĩa "kết thúc `n`" (`n'` → `ん`). Ngoài trường hợp đó bỏ qua.
- `-`: trong phiên luôn là `ー`, **không** chốt phiên như dấu câu khác.
- Pinyin không cần hai phím này theo cách đó, nên đây là quy tắc riêng của nhánh tiếng Nhật.

### 4.4. Backspace

Lưu **chuỗi romaji gốc** (`RawRomaji`) và chuyển lại từ đầu mỗi lần (chuỗi rất ngắn, ≤ 32 ký tự, chi phí không đáng kể). `Backspace` xóa một ký tự romaji → `:'nihongo` → `:'nihong` → `:'にほんg`. Cách này đơn giản và luôn trả về đúng nguyên văn khi `Esc`.

> Khác với Microsoft IME (xóa nguyên một kana). Nếu người dùng thấy lạ thì đổi sau (Q6).

## 5. Tầng 2: Chuyển Kana → Kanji

### 5.1. Phạm vi: chuyển theo **từ**, không chuyển cả câu

Bộ gõ tiếng Nhật đầy đủ (Microsoft IME, Mozc) chuyển **cả câu** bằng phân đoạn văn tiết (文節) + mô hình ngôn ngữ + bảng chi phí nối từ loại. Đó là cả một dự án riêng.

Mục tiêu của BambooMintKey là **chèn vài từ tiếng Nhật giữa câu tiếng Việt**, nên:

| Bước                    | Phạm vi chuyển đổi                                                 | Ví dụ                                                                                 |
| ------------------------- | ---------------------------------------------------------------------- | --------------------------------------------------------------------------------------- |
| **MVP**             | Một từ / cụm từ có trong từ điển, chốt cả cụm               | `:'shinjuku → 新宿`, `:'arigatou → ありがとう / 有難う`                           |
| **Bước 2**        | Chốt từng phần + nhận diện chia động từ / tính từ (mục 5.4) | `:'tabeta → 食べた`, `:'nihongowobenkyou` → chốt `日本語` rồi tiếp `を`... |
| **Ngoài phạm vi** | Chuyển cả câu dài, dự đoán theo ngữ cảnh                      | Dùng Microsoft IME cho văn bản tiếng Nhật dài                                     |

### 5.2. Thứ tự ứng viên

Chế độ `:'` (Kanji + Hiragana):

1. **Từ khớp toàn bộ** cách đọc (`にほんご → 日本語`), xếp theo trọng số.
2. **Hiragana** nguyên văn (`にほんご`) — luôn có, chèn ở vị trí cố định (sau tối đa 5 Kanji đầu, để luôn nằm ở trang 1).
3. **Katakana** nguyên văn (`ニホンゴ`) — luôn có, ngay sau Hiragana.
4. **Từ dài hơn có tiền tố khớp** (gợi ý trước: `にほん → 日本人`, `日本語`), giới hạn số lượng.

Chế độ `:''` (Katakana): Katakana đứng đầu, rồi các từ Katakana trong từ điển (gairaigo), rồi Hiragana và Kanji.

Khi không có từ điển / không khớp: danh sách chỉ còn `[ひらがな, カタカナ]` → vẫn dùng được.

Giới hạn số ứng viên: dùng chung cơ chế `MaxCandidates` (gợi ý 63 = 9 trang × 7) như tiếng Trung.

### 5.3. Khóa tra cứu là Hiragana

Tra theo **Hiragana**, không tra theo romaji:

- Romaji có nhiều cách viết cho một âm (`shi`/`si`, `tsu`/`tu`, `cha`/`tya`). Chuyển về kana trước thì mọi cách gõ dẫn đến cùng một khóa.
- Từ Katakana trong từ điển (`コーヒー`) cũng lưu khóa là Hiragana (`こーひー`) → một phép tra phục vụ cả hai chế độ.
- Hiragana UTF-8 (3 byte/chữ) sắp xếp theo byte vẫn đúng thứ tự Unicode → dùng lại nguyên thuật toán tìm nhị phân + quét tiền tố của `ZhDictionary`.

### 5.4. Chia động từ / tính từ (Bước 2)

Từ điển chỉ chứa **dạng từ điển** (`食べる`, `高い`). Người dùng hay gõ dạng đã chia (`tabeta`, `takakatta`, `ikimasu`).

Đề xuất: **bỏ đuôi chia ngược (de-inflection) lúc tra**, không sinh sẵn mọi dạng chia vào từ điển (tránh phình dữ liệu gấp nhiều lần):

```text
たべた   →  luật "た ← る (nhóm 2 / v1)"   →  たべる  →  食べる [v1]  →  chia lại  →  食べた ✔
いきます →  luật "きます ← く (v5k)"       →  いく    →  行く [v5k]   →  chia lại  →  行きます ✔
```

- Bảng ~100 luật bỏ đuôi (`た`, `て`, `ない`, `ます`, `ました`, `たい`, `れる`, `られる`, `ば`, `よう`, `かった`...), áp dụng lặp tối đa 2–3 lần.
- Mỗi luật chỉ chấp nhận kết quả nếu **loại từ** trong từ điển khớp (`v1`, `v5k`, `adj-i`...). Loại từ lưu trong 2 byte `Reserved` của bản ghi nhị phân (xem 6.3) → không cần đổi định dạng.

## 6. Dữ Liệu Từ Điển

### 6.1. Nguồn dữ liệu (cần kiểm tra giấy phép trước khi đóng gói)

| Dữ liệu cần                                                                         | Ứng viên nguồn                                            | Giấy phép                                      | Ghi chú                                                                                                                                                           |
| -------------------------------------------------------------------------------------- | ------------------------------------------------------------ | ------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Từ vựng: cách viết Kanji + cách đọc kana + loại từ + nghĩa tiếng Anh        | **JMdict** (EDRDG)                                     | CC BY-SA 4.0                                     | ~210k mục. Có nhãn ưu tiên `news1`, `ichi1`, `spec1`, `nf01..nf48` → dùng làm trọng số. Loại từ (`v1`, `v5k`, `adj-i`...) phục vụ 5.4. **Nghĩa tiếng Anh chỉ dùng nội bộ lúc build** để kiểm chéo nghĩa (7.2), không đưa lên popup. |
| Nghĩa tiếng Việt (mượn từ tiếng Trung, có kiểm chéo)                              | **CVDICT** + **CC-CEDICT** (đã có trong pipeline `build_zh_dict.py`) | CC BY-SA 4.0 / 3.0                    | Chỉ nhận nghĩa khi nghĩa Nhật và nghĩa Trung trùng nhau (7.2, lớp 2).                                                                                         |
| Nghĩa tiếng Việt cho từ tiếng Nhật                                                  | **Wiktionary tiếng Việt** (mục từ tiếng Nhật)          | CC BY-SA 4.0                                     | Cần đo độ phủ thực tế (7.2, lớp 3).                                                                                                                                  |
| Nghĩa tiếng Việt cho từ thông dụng còn thiếu (kana, Katakana)                     | **Danh sách tự biên soạn** `ja-vi-core.tsv`           | Của dự án                                       | ~2–3k từ thông dụng (7.2, lớp 4).                                                                                                                                      |
| Chữ Kanji đơn: âm On/Kun + tần suất                                              | **KANJIDIC2** (EDRDG)                                  | CC BY-SA 4.0                                     | Bổ sung Kanji đơn còn thiếu; trường `freq` (1–2500) làm trọng số.                                                                                     |
| Âm Hán Việt của từng chữ Kanji                                                   | **Unicode Unihan** (`kVietnamese`)                   | Unicode License v3                               | Đã dùng ở Phase 14. Cần bảng chữ Nhật Tân tự thể → chữ Phồn thể (mục 7.2).                                                                         |
| Ánh xạ Tân tự thể Nhật ↔ Phồn thể (`学 ↔ 學`, `気 ↔ 氣`)                | **OpenCC** (`JPVariants`, `JPShinjitaiCharacters`) | Apache-2.0                                       | Đã dùng OpenCC ở Phase 14.                                                                                                                                     |
| Tên riêng (địa danh, họ tên)                                                     | **JMnedict** (EDRDG)                                   | CC BY-SA 4.0                                     | ~740k mục, rất lớn → để sau / gói tùy chọn.                                                                                                               |
| *(Phương án B, chỉ khi muốn chuyển cả câu)* Từ điển + bảng chi phí nối | **Mozc OSS dictionary**                                | Cần kiểm tra (BSD-3 + phần phái sinh IPAdic) | Ngoài phạm vi MVP.                                                                                                                                               |

**Giấy phép:** JMdict / KANJIDIC2 là CC BY-SA 4.0 — **cùng giấy phép với từ điển tiếng Trung hiện tại** (`dicts/zh/LICENSE.txt`). Áp dụng nguyên mô hình cách ly của `014_02`: file dữ liệu tách riêng `dicts/ja/` kèm `LICENSE.txt`, không nhúng vào DLL MIT, bổ sung `THIRD-PARTY-NOTICES.md`. Riêng EDRDG còn yêu cầu **ghi nguồn và dẫn link** đến trang dự án JMdict trong phần mềm (mục About / Settings).

### 6.2. Định dạng nguồn `dicts/ja/ja-kana.tsv`

```text
# reading     surface    pos      weight   han_viet       gloss_vi        gloss_src
にほんご       日本語      n        61000    Nhật Bản ngữ   tiếng Nhật      zh-check
しんじゅく     新宿        place    52000    Tân Túc        (địa danh)      core
たべる         食べる      v1       58000    thực           ăn              core
いく           行く        v5k-s    63000    hành           đi              core
べんきょう     勉強        n,vs     57000    miễn cưỡng     học, học bài    core        ◄ nghĩa Trung bị loại khi kiểm chéo
こーひー       コーヒー    n        50000                   cà phê          core
ありがとう     ありがとう  int      60000                   cảm ơn          core
ありがとう     有難う      int      30000    hữu nan        cảm ơn          core
```

- `han_viet`: sinh tự động (7.2, lớp 1); để trống với từ thuần kana hoặc khi có chữ không tra được.
- `gloss_src`: nguồn của nghĩa (`zh-check` / `wikt` / `core`) để kiểm tra chất lượng và lọc khi build.

- Khóa là Hiragana; từ Katakana được đổi khóa sang Hiragana (`コーヒー → こーひー`).
- Một cách đọc có nhiều cách viết → nhiều dòng, mỗi dòng trọng số riêng (giống `fa → 發 / 髮`).

### 6.3. Định dạng nhị phân `dicts/ja/ja-kana.bin`

**Dùng lại bố cục `BMKZ` của `014_02`**, chỉ khác:

| Trường              | Tiếng Trung (`BMKZ`)   | Tiếng Nhật (`BMKJ`)                                                 |
| --------------------- | ------------------------- | ----------------------------------------------------------------------- |
| `Magic`             | `"BMKZ"`                | `"BMKJ"`                                                              |
| Khóa                 | Pinyin ASCII (`xue'xi`) | Hiragana UTF-8 (`にほんご`)                                           |
| `SyllableCount`     | Số âm tiết pinyin      | Số kana (mora)                                                         |
| `SimpOffset`        | Chữ Giản thể           | Cách viết (`日本語`)                                                |
| `TradOffset`        | Chữ Phồn thể           | Không dùng (`0xFFFFFFFF`) — dự phòng cho dạng chữ cũ (旧字体) |
| `GlossOffset`       | Nghĩa tiếng Việt       | `han_viet` + `\u001F` + `gloss_vi` (một chuỗi, tách khi hiển thị)  |
| `Reserved` (2 byte) | `0`                     | **Loại từ** (`v1`, `v5k`, `adj-i`...) cho 5.4             |

→ Đề xuất **tổng quát hóa `ZhDictStore` thành `CjkDictStore`** nhận `Magic` làm tham số, để hai ngôn ngữ dùng chung một trình đọc mmap (nạp lười, không cấp phát, an toàn AppContainer như đã giải quyết ở `014_02` mục 5.2).

**Ước lượng dung lượng:** ~200k mục × 16 B + ~110k khóa × 12 B + bảng chuỗi ≈ **7–9 MB** trên đĩa (≈ 3 MB sau nén MSIX). Lớn hơn từ điển tiếng Trung (~5 MB) → cân nhắc gói tùy chọn (Q9).

## 7. Popup & Phần Giải Nghĩa Cho Người Việt

### 7.1. Bố cục

Tái dùng 3 cột của popup tiếng Trung (`Primary \t Counterpart \t Gloss`), đổi ý nghĩa cột 2 thành **cách đọc**:

```text
 ┌──────────────────────────────────────────────────────┐
 │ :'べんきょう                                 あ · 5 │
 │ ┃ 1  勉強       べんきょう  HV miễn cưỡng · học, học bài │
 │   2  勉強会     べんきょうかい  HV miễn cưỡng hội · buổi học nhóm │
 │   3  べんきょう                                      │
 │   4  ベンキョウ                                      │
 │   5  勉強家     べんきょうか   HV miễn cưỡng gia · người chăm học │
 ├──────────────────────────────────────────────────────┤
 │ ↑↓/Tab · 1-7 · ←→ · ;                         1/1    │
 └──────────────────────────────────────────────────────┘
```

- Cột cách đọc ẩn khi ứng viên đã là kana.
- Cột giải nghĩa gồm **âm Hán Việt** (nhãn nhỏ `HV`, màu nhạt) rồi **nghĩa tiếng Việt**. Thiếu phần nào thì ẩn phần đó.
- Header badge: `あ` (Kanji+Hiragana) / `ア` (Katakana).

### 7.2. Cột giải nghĩa: chỉ tiếng Việt (✅ QnA-2)

**Quyết định:** popup chỉ hiện **Nhật → Việt**, không hiện tiếng Anh.

Khó khăn: chưa có từ điển **Nhật–Việt** mã nguồn mở, giấy phép rõ ràng và đủ lớn (từ điển Nhật–Việt phổ biến hiện nay đều là sản phẩm thương mại). Vì vậy nghĩa tiếng Việt được ghép từ **4 lớp**, lớp trên ưu tiên hơn lớp dưới:

| Lớp | Nguồn | Hiển thị | Độ tin cậy |
|---|---|---|---|
| 1 | **Âm Hán Việt** sinh tự động | `HV Nhật Bản ngữ` | Luôn đúng *về âm*, **không phải nghĩa** |
| 2 | Nghĩa tiếng Việt của từ Hán **cùng mặt chữ** trong CVDICT, **chỉ nhận khi đã kiểm chéo** | `tiếng Nhật` | Cao (đã lọc) |
| 3 | Wiktionary tiếng Việt (mục từ tiếng Nhật) | | Trung bình, cần đo độ phủ |
| 4 | Danh sách tự biên soạn `ja-vi-core.tsv` (~2–3k từ thông dụng) | | Cao, ưu tiên cao nhất khi có |

> Thứ tự ưu tiên của **nghĩa**: lớp 4 → lớp 2 → lớp 3. Âm Hán Việt (lớp 1) luôn hiện kèm nếu có, độc lập với nghĩa.

**Lớp 1 — Âm Hán Việt:**

- Quy trình: chữ Tân tự thể Nhật → chữ Phồn thể (OpenCC `JPVariants`: `学 → 學`, `気 → 氣`) → Unihan `kVietnamese`.
- Chữ có nhiều âm → lấy âm đầu tiên; từ có chữ không tra được (chữ Nhật tự tạo `込`, `働`...) → bỏ âm Hán Việt cả từ (tránh nửa đúng nửa sai).
- Bẫy nghĩa giống QnA-1 của tiếng Trung: `勉強 → miễn cưỡng` (nghĩa thật: *học bài*), `大丈夫 → đại trượng phu` (nghĩa thật: *không sao*). Vì vậy âm Hán Việt luôn có nhãn `HV` và màu nhạt hơn nghĩa.

**Lớp 2 — Mượn nghĩa tiếng Trung, có kiểm chéo:**

Nhiều từ Hán dùng chung nghĩa ở cả hai ngôn ngữ (`日本語`, `経済`, `大学`, `電話`), nhưng không ít từ khác nghĩa hoàn toàn. Không thể lấy nghĩa CVDICT một cách mù quáng. Cách kiểm chéo **tự động lúc build**:

1. Đổi mặt chữ Nhật sang dạng Phồn thể / Giản thể (OpenCC) rồi tìm trong CVDICT + CC-CEDICT.
2. So **nghĩa tiếng Anh của JMdict** với **nghĩa tiếng Anh của CC-CEDICT** cho cùng mặt chữ (bỏ từ dừng như `to`, `a`, `the`, chuẩn hóa số ít / số nhiều).
3. Chỉ khi hai bên **có từ khóa nghĩa chung** mới lấy nghĩa tiếng Việt của CVDICT. Tiếng Anh chỉ là "cầu nối" lúc build, **không bao giờ hiện lên popup**.

| Từ | JMdict (EN) | CC-CEDICT (EN) | Kết quả |
|---|---|---|---|
| `日本語` | Japanese (language) | Japanese language | ✔ nhận: *tiếng Nhật* |
| `電話` | telephone, phone call | telephone | ✔ nhận: *điện thoại* |
| `勉強` | study | to force sb to do sth; reluctantly | ✘ loại |
| `手紙` | letter | toilet paper | ✘ loại |
| `大丈夫` | safe, all right | real man | ✘ loại |

**Lớp 3 — Wiktionary tiếng Việt:** có một số mục từ tiếng Nhật với định nghĩa tiếng Việt (CC BY-SA). Cần trích xuất thử và đo độ phủ trước khi quyết định đưa vào (Q11).

**Lớp 4 — Danh sách tự biên soạn:** cần cho các từ mà lớp 2 không xử lý được: **từ thuần kana** (`ありがとう`, `すみません`), **Katakana** (`コーヒー`, `パソコン`), **từ khác nghĩa với tiếng Trung** (`勉強`, `大丈夫`, `手紙`), và **động từ / tính từ thông dụng** (`食べる`, `行く`, `高い`). Phạm vi gợi ý: từ vựng trình độ N5–N3 (~2–3k từ), soạn dần và có người duyệt. File đặt ở `dicts/ja/`, giấy phép do dự án chọn.

Từ không có nghĩa ở cả 3 lớp: chỉ hiện âm Hán Việt (nếu có), hoặc để trống cột giải nghĩa.

### 7.3. Màu sắc & phông chữ

| Thành phần                                     | Màu đề xuất              | Ghi chú                                                             |
| ------------------------------------------------ | ---------------------------- | -------------------------------------------------------------------- |
| Kanji / Hiragana (chữ chính, chế độ `あ`) | Chàm `#2B3F8C`            | Tách biệt với xanh ngọc (Giản thể) và hổ phách (Phồn thể) |
| Katakana (chữ chính, chế độ `ア`)         | Tím mận `#6B2E7E`        | —                                                                   |
| Cách đọc kana (cột 2)                        | Xám `#6B7280`             | Chữ nhỏ, giống phiên âm                                         |
| Âm Hán Việt (nhãn `HV`)                      | Xám xanh nhạt `#7A8699`   | Nhạt hơn nghĩa, để không bị đọc nhầm là nghĩa                  |
| Nghĩa tiếng Việt                               | Xanh đá phiến `#4B5E78` | Dùng chung màu "tiếng Việt" của Phase 14                        |

**Phông chữ — quan trọng:** chữ Kanji Nhật **phải** dùng phông Nhật (`Yu Gothic UI, Meiryo UI, Noto Sans CJK JP`). Unicode gộp chung chữ Hán Trung/Nhật (Han unification), nên nếu dùng phông Trung (`Microsoft YaHei`) thì các chữ như `直`, `骨`, `今`, `角` sẽ hiển thị **sai nét kiểu Nhật**. Popup chọn phông theo `PopupMode`.

## 8. Tích Hợp Vào Kiến Trúc Hiện Tại

```text
BambooMintKey.Core (F#)
├── Domain/SymbolTypes.fs          // + JaScript (KanjiHiragana | Katakana), JaSession;
│                                  //   SymbolModeState + JaTriggerReady / JaCollecting;
│                                  //   CandidatePopupMode + JapaneseHiragana = 3 | JapaneseKatakana = 4
├── Dictionary/RomajiKana.fs       // bảng ~300 quy tắc, trie, hiragana ↔ katakana
├── Dictionary/CjkDictStore.fs     // (tách từ ZhDictionary) trình đọc mmap chung BMKZ / BMKJ
├── Dictionary/JaDictionary.fs     // mở ja-kana.bin (lười), tra chính xác + tiền tố theo khóa kana
├── Dictionary/JaDeinflect.fs      // (Bước 2) luật bỏ đuôi chia động từ / tính từ
└── Engine/KanaEngine.fs           // máy trạng thái tiếng Nhật, gọi từ SymbolEngine khi PendingColon + '\''
          ▲
          │  SymbolEngine: PendingColon nhận '\'' → KanaEngine.enterTriggerReady
          │
BambooMintKey.UI (Avalonia)
└── CandidatePopupWindow.fs        // + PopupMode 3/4: badge あ/ア, phông JP, cột cách đọc
NativeBridge
└── Không đổi giao thức: SharedMemory _v2 đã có PopupMode + payload 3 cột; chỉ thêm giá trị mode 3/4
    và 1 byte cấu hình EnableJapanese trong SharedConfig (offset 28).
```

### 8.1. Phần dùng chung với tiếng Trung — nên tách trước

`PinyinEngine.fs` hiện tự xử lý phân trang 7 mục, di chuyển `↑↓←→/Tab`, chọn `1–7`, `Esc`, phím lật `;`. Tiếng Nhật cần y hệt. Đề xuất bước tái cấu trúc nhỏ trước khi làm tiếng Nhật:

- Tách logic điều hướng + phân trang thành module chung (ví dụ `CandidateNav`), `PinyinEngine` và `KanaEngine` chỉ còn phần riêng: **chuẩn hóa đầu vào → khóa tra cứu → danh sách ứng viên**.
- Tách trình đọc `BMKZ` thành `CjkDictStore` dùng chung.
- Chạy lại toàn bộ `PinyinEngineTests` / `ZhDictionaryTests` để bảo đảm không đổi hành vi.

### 8.2. Bảng chuyển trạng thái (bổ sung vào `SymbolModeState`)

| Trạng thái                  | Đầu vào                                                                    | Trạng thái mới                        | `EngineAction`                                   |
| ----------------------------- | ----------------------------------------------------------------------------- | ---------------------------------------- | -------------------------------------------------- |
| `PendingColon`              | `'` (`EnableJapanese`)                                                    | `JaTriggerReady (KanjiHiragana, ":'")` | `UpdateComposition ":'"`                         |
| `JaTriggerReady (_, ":'")`  | `'`                                                                         | `JaTriggerReady (Katakana, ":''")`     | `UpdateComposition ":''"`                        |
| `JaTriggerReady (_, ":''")` | `'`                                                                         | `Idle`                                 | `Commit ":'''"`                                  |
| `JaTriggerReady`            | chữ cái `a–z`                                                            | `JaCollecting`                         | chuyển kana, tra, cập nhật popup                |
| `JaTriggerReady`            | `Backspace`                                                                 | `:''` → `:'` → `PendingColon`    | `UpdateComposition`                              |
| `JaTriggerReady`            | khoảng trắng / số / dấu câu / `Esc`                                    | `Idle`                                 | `Commit` nguyên văn                            |
| `JaCollecting`              | chữ cái / `'` / `-`                                                     | `JaCollecting`                         | chuyển lại kana, tra lại, `SelectedIndex = 0` |
| `JaCollecting`              | `;`                                                                         | `JaCollecting` (lật `あ ↔ ア`)     | cập nhật popup                                   |
| `JaCollecting`              | `1–7`, `↑↓←→`, `Tab`, `Space`, `Enter`, `Esc`, `Backspace` | như tiếng Trung                        | như tiếng Trung                                  |

> Phím số `1–7` không xung đột: romaji không dùng chữ số.
>
> Khi chốt **Hiragana/Katakana** mà còn `PendingRomaji` (ví dụ `nihon` + `Space`): `n` cuối → `ん`; phụ âm lẻ khác được giữ nguyên dạng chữ Latin.

### 8.3. Cấu hình dự kiến

```json
{
  "Japanese": {
    "Enabled": true,
    "Trigger": ":'",
    "DefaultScript": "KanjiHiragana",
    "ShowSinoVietnamese": true,
    "ShowVietnameseGloss": true,
    "MaxCandidates": 63
  }
}
```

- `Trigger` cố định `:'` ở MVP; mục cài phím tắt riêng làm sau (QnA-1).
- **Dự phòng (chưa làm, QnA-3):** nếu thực tế thấy `Space` = chốt không hợp, thêm `"SpaceAction": "Commit" | "NextCandidate"`. Với `NextCandidate`: `Space` chuyển ứng viên tiếp (kiểu IME Nhật), `Enter` / `1–7` chốt.

Khi `Japanese.Enabled = false`: nhánh `'` trong `PendingColon` bị bỏ qua, chi phí 1 phép kiểm tra boolean, không nạp từ điển.

## 9. Phạm Vi

| Trong phạm vi                                            | Ngoài phạm vi / để sau                                              |
| --------------------------------------------------------- | ----------------------------------------------------------------------- |
| Romaji → Hiragana / Katakana (đủ bảng IME phổ biến) | Gõ kana trực tiếp theo bàn phím JIS (かな入力)                     |
| Kana → Kanji theo từ / cụm từ                         | Chuyển cả câu, phân đoạn văn tiết, dự đoán ngữ cảnh        |
| Hiragana / Katakana luôn có trong ứng viên            | Katakana nửa độ rộng (半角カナ), chữ Latin toàn độ rộng        |
| Âm Hán Việt + nghĩa tiếng Việt trên popup (4 lớp, 7.2) | Nghĩa tiếng Việt cho mọi từ (chưa có nguồn mở đủ lớn); hiển thị nghĩa tiếng Anh |
| Chốt từng phần + chia động từ (Bước 2)            | Từ điển người dùng, học thói quen                               |
|                                                           | Dấu câu Nhật tự động (`.` → `。`, `,` → `、`) — xem Q7 |
|                                                           | Tên riêng JMnedict (gói tùy chọn)                                  |

## 10. Rủi Ro Chính

| Rủi ro                                                                                                                    | Mức        | Giảm thiểu                                                                            |
| -------------------------------------------------------------------------------------------------------------------------- | ----------- | --------------------------------------------------------------------------------------- |
| Người dùng quen Microsoft IME kỳ vọng `Space` = "chuyển đổi / ứng viên tiếp", còn ở đây `Space` = chốt | Trung bình | Giữ thống nhất với Phase 13/14 (QnA-3); ghi rõ trong hướng dẫn; dự phòng `SpaceAction` (8.3) |
| Không có chia động từ ở MVP → gõ `tabeta` không ra Kanji                                                        | Trung bình | MVP vẫn ra `たべた`; ưu tiên Bước 2 (de-inflection) sớm                         |
| Âm Hán Việt gây hiểu nhầm nghĩa (`勉強`)                                                                          | Thấp       | Màu nhạt + nhãn `HV`, luôn đặt trước nghĩa tiếng Việt khi có                  |
| Độ phủ nghĩa tiếng Việt thấp (không có nguồn Nhật–Việt mở)                                                       | Cao        | 4 lớp nguồn (7.2); đo độ phủ ở Bước 2; ưu tiên soạn `ja-vi-core.tsv` cho từ thông dụng |
| Kiểm chéo lớp 2 nhận nhầm nghĩa khi nghĩa tiếng Anh trùng ngẫu nhiên                                          | Trung bình | Lấy mẫu ngẫu nhiên ~200 từ để người duyệt; cho phép ghi đè bằng `ja-vi-core.tsv`         |
| Kích thước gói tăng thêm ~3 MB                                                                                       | Thấp       | Gói từ điển tùy chọn, hoặc lọc chỉ mục có nhãn ưu tiên (~60k mục, ~2 MB) |
| Hiển thị sai nét chữ vì dùng phông Trung                                                                            | Thấp       | Chọn phông theo `PopupMode` (7.3)                                                   |

## 11. Lộ Trình Đề Xuất

| Bước | Nội dung                                                                                                                                                      | Kết quả                                        |
| ------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------ |
| 0      | Tái cấu trúc: tách `CandidateNav` + `CjkDictStore` từ code tiếng Trung, test tiếng Trung vẫn xanh                                                  | Nền dùng chung                                 |
| 1      | `RomajiKana.fs` + `KanaEngine.fs` **chưa có từ điển**: `:'` / `:''` ra Hiragana / Katakana; nối `SymbolEngine`; unit test bảng romaji   | Gõ được kana hằng ngày — phát hành sớm |
| 2      | Điều tra giấy phép (Q3), `build_ja_dict.py` sinh `ja-kana.tsv` → `ja-kana.bin` (BMKJ) từ JMdict + KANJIDIC2; `JaDictionary.fs`; ứng viên Kanji; âm Hán Việt (lớp 1) + kiểm chéo CVDICT (lớp 2); đo độ phủ nghĩa tiếng Việt | Chuyển Kanji theo từ, có nghĩa tiếng Việt  |
| 3      | Popup: PopupMode 3/4, badge `あ/ア`, phông JP, cột cách đọc, cột `HV` + nghĩa tiếng Việt; bắt đầu soạn `ja-vi-core.tsv` (lớp 4), thử Wiktionary (lớp 3)     | Trải nghiệm đầy đủ cho người Việt       |
| 4      | Chốt từng phần, `JaDeinflect.fs` (chia động từ / tính từ)                                                                                            | Gõ được câu ngắn                           |
| 5      | Fcitx5 / macOS IMK; tab "Tiếng Nhật" trong Settings; gói từ điển tùy chọn; JMnedict                                                                    | Đa nền tảng                                   |

## 12. Câu Hỏi Mở

| #   | Câu hỏi                                                                                                       | Ghi chú / Đề xuất                                                                                                                           |
| --- | --------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------- |
| ~~Q1~~  | ~~Chuỗi kích hoạt: `:'` hay `:@` (thuận cho JIS) hay khác?~~                                               | ✅ **Đã chốt (QnA-1):** tạm dùng `:'`, sau này cho cài phím tắt riêng.              |
| Q2  | `:''` cho Katakana + phím `;` lật `あ ↔ ア` trong phiên có ổn không?                               | Thống nhất với `:;` / `:;;` của tiếng Trung.                                                                                           |
| Q3  | Chấp nhận JMdict / KANJIDIC2 (CC BY-SA 4.0, yêu cầu ghi nguồn EDRDG trong phần mềm)?                     | Cùng mô hình cách ly với `dicts/zh/`. Cần thêm dòng ghi nguồn ở About.                                                              |
| ~~Q4~~  | ~~Cột giải nghĩa hiển thị gì: Âm Hán Việt, nghĩa tiếng Anh, hay cả hai?~~                               | ✅ **Đã chốt (QnA-2):** chỉ Nhật → Việt (âm Hán Việt + nghĩa tiếng Việt), không hiện tiếng Anh.                                      |
| ~~Q5~~  | ~~`Space` chốt ngay (như Phase 13/14) hay giống IME Nhật?~~ | ✅ **Đã chốt (QnA-3):** theo tiếng Trung (`Space` = chốt). Ghi dự phòng `SpaceAction` (8.3).                                                                  |
| Q6  | `Backspace` xóa từng ký tự romaji hay nguyên một kana?                                                  | Đề xuất từng ký tự romaji (đơn giản, `Esc` luôn đúng nguyên văn).                                                               |
| Q7  | Trong phiên tiếng Nhật, `.` `,` có tự đổi thành `。` `、` không?                               | MVP: không, dấu câu chốt phiên như hiện tại. Có thể thêm `z.` → `。`, `z,` → `、` sau.                                     |
| Q8  | MVP có cần chia động từ ngay không, hay để Bước 4?                                                    | Đề xuất để sau: Hiragana fallback đã đủ dùng tạm.                                                                                    |
| Q9  | Từ điển tiếng Nhật đóng gói mặc định hay tải về tùy chọn?                                        | ~3 MB nén. Có thể chỉ đóng gói bản lọc theo nhãn ưu tiên (~2 MB).                                                                   |
| ~~Q10~~ | ~~Để tài liệu tiếng Nhật trong Phase 14 hay tách thành Phase 15?~~                                          | ✅ **Đã chốt (QnA-4):** giữ trong Phase 14. Thiết kế chi tiết tiếp theo: `014_04` (Engine & UI), `014_05` (Từ điển & nghĩa tiếng Việt). |
| Q11 | Lớp nghĩa tiếng Việt: có dùng Wiktionary (lớp 3) không, và ai soạn / duyệt `ja-vi-core.tsv` (lớp 4)?        | Chờ kết quả đo độ phủ của lớp 2 + 3 ở Bước 2 rồi quyết định quy mô lớp 4. |

## 13. Nhật Ký Hỏi Đáp (QnA) — 2026-12-03

> Những điểm có ✅ là đã chốt, ⏳ là còn mở.

### QnA-1. Chuỗi kích hoạt (Q1) — ✅

- **Quyết định:** tạm thời dùng `:'`. Sau này sẽ cho người dùng cài phím tắt riêng (nhất là bàn phím JIS, nơi `'` = `Shift + 7`).
- **Ảnh hưởng thiết kế:** code đọc chuỗi kích hoạt từ một chỗ duy nhất; MVP chưa làm UI cài đặt.

### QnA-2. Giải nghĩa trên popup (Q4) — ✅

- **Quyết định:** với tiếng Nhật chỉ cần **Nhật → Việt**, chưa cần tiếng Anh.
- **Ảnh hưởng thiết kế:** bỏ cột nghĩa tiếng Anh. Nghĩa tiếng Việt ghép từ 4 lớp (7.2): âm Hán Việt, nghĩa CVDICT đã kiểm chéo, Wiktionary tiếng Việt, danh sách tự biên soạn. Tiếng Anh của JMdict / CC-CEDICT chỉ dùng nội bộ lúc build để kiểm chéo nghĩa.
- ⏳ Còn mở: độ phủ thực tế và quy mô danh sách tự biên soạn (Q11).

### QnA-3. Hành vi phím `Space` (Q5) — ✅

- **Quyết định:** theo hướng tiếng Trung (`Space` = chốt ứng viên đang chọn), vì tiếng Nhật ở đây không phải ngôn ngữ gõ chính, cần thao tác thống nhất với `::` và `:;`.
- **Dự phòng:** nếu dùng thực tế thấy không hợp, thêm cấu hình `SpaceAction = NextCandidate` (kiểu IME Nhật: `Space` = ứng viên tiếp, `Enter` = chốt). Chưa làm ở MVP.

### QnA-4. Vị trí trong lộ trình (Q10) — ✅

- **Quyết định:** giữ trong **Phase 14**, hỗ trợ ngang hàng tiếng Trung: khi gõ hiện chữ tiếng Nhật **kèm nghĩa tiếng Việt** để hỗ trợ người dùng.
- **Tài liệu tiếp theo:** `014_04_Japanese_Kana_Engine_And_UI_Design.md`, `014_05_Japanese_Dictionary_And_Vietnamese_Gloss_Design.md`.

### QnA-5. Kết quả điều tra thực nghiệm nguồn từ điển Nhật–Việt mở (Q3, Q9, Q11) — ✅ Đã xác minh (2026-12-03)

- **Các nguồn loại trừ do vướng giấy phép / không hiệu quả:**
  - *OVDP Nhật–Việt (~172k mục):* Giấy phép **GPLv2+**, không tương thích pháp lý khi gộp chung với **CC BY-SA 4.0** của JMdict/KANJIDIC2.
  - *KanjiDictVN / Yomitan cộng đồng (`dreamofi`, `vimitan`):* Dựa trên OVDP hoặc `hvdic.thivien.net` (không có giấy phép mở).
  - *OMWN TUFS (`tufs-vocab.tsv`):* Cột mã khái niệm nối Nhật ↔ Việt (`cid`) tham chiếu bảng `WLSP` mang giấy phép **`CC BY-NC-SA 3.0` (Non-Commercial)** → loại bỏ để an toàn tuyệt đối cho phân phối Microsoft Store.
  - *Kaikki `en.wiktionary` Japanese (`46.4 MB`):* Qua đo thực tế có **0** bản dịch tiếng Việt trực tiếp trên mục tiếng Nhật → bỏ qua.
- **Tổ hợp 6 nguồn mở 100% hợp pháp (không GPL, không NC) được chọn trong [014_05](./014_05_Japanese_Dictionary_And_Vietnamese_Gloss_Design.md):**
  1. **EDRDG JMdict (`10.1 MB`) & KANJIDIC2 (`1.4 MB`)** — CC BY-SA 4.0 (có cờ tần suất `nf01..48`, `ichi1`, cờ `uk` ưu tiên Kana cho `ありがとう` > `有難う`).
  2. **Kaikki Vietnamese Wiktionary (`vi-extract.jsonl.gz`, `32.8 MB`, CC BY-SA 4.0):** Đo thực tế được **6.846** mục Nhật → Việt thật (sau khi lọc bỏ stub Romaji), **1.168** cặp dịch ngược Việt → Nhật, và **133.427** mục Anh → Việt làm cầu nối cho Katakana ngoại lai (`コーヒー → coffee → cà phê`) & từ đơn nghĩa.
  3. **CVDICT + CC-CEDICT (CC BY-SA 4.0):** Kiểm chéo tự động qua tập token tiếng Anh `JMdict(EN) ∩ CC-CEDICT(EN)` cho hàng chục nghìn từ Hán–Nhật (chặn sạch `勉強`, `手紙`, `大丈夫`).
  4. **OpenCC `JPShinjitaiCharacters.txt` (Apache-2.0) + Unihan `kVietnamese`:** Chuyển Tân tự thể Nhật (`学→學`, `気→氣`, `駅→驛`) sang chữ truyền thống để sinh Âm Hán Việt chuẩn + lặp `々` (`人々 → nhân nhân`).
  5. **`dicts/ja/ja-vi-core.tsv` (MIT/CC0 của dự án):** Ưu tiên số 1 cho nhóm N5–N3 cốt lõi và toàn bộ từ đồng tự khác nghĩa Trung–Nhật.
