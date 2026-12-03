<!--
  BambooMintKey - Vietnamese Telex Input Method Editor for Windows
  Copyright (c) 2026 Dương Gia Long and LMO contributors
  SPDX-License-Identifier: MIT
-->

# 014_02 — Thiết Kế Từ Điển Pinyin Tiếng Trung: Nguồn Dữ Liệu, Trọng Số Tần Suất & Định Dạng Nhị Phân Memory-Mapped (`zh-pinyin.bin`)

**Mã tài liệu:** `014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design`

**Giai đoạn:** Phase 14 — Gõ tiếng Trung (Giản thể / Phồn thể) không cần đổi bộ gõ

**Thuộc module:** `dicts/zh/`, `scripts/tools/build_zh_dict.py`, `src/BambooMintKey.Core/Dictionary/ZhDictionary.fs`, `src/BambooMintKey.UI/TsfBootstrapper.fs`, `THIRD-PARTY-NOTICES.md`

**Tài liệu liên quan:**

- [014_00_Chinese_Pinyin_Shortcode_Idea.md](./014_00_Chinese_Pinyin_Shortcode_Idea.md)
- [014_01_Chinese_Pinyin_Engine_And_UI_Design.md](./014_01_Chinese_Pinyin_Engine_And_UI_Design.md)
- [008_02_MIT_Dictionary_And_Corpus_Design.md](../Phase8/008_02_MIT_Dictionary_And_Corpus_Design.md)

**Trạng thái:** 📝 Bản thiết kế chi tiết — Chờ duyệt trước khi triển khai script sinh từ điển và trình đọc mmap.

---

## 1. Mục Tiêu Thiết Kế Từ Điển

Khác với từ điển ký hiệu `dicts/symbols-vi.json` (~80 từ khóa, nhúng thẳng vào DLL) hay từ điển âm tiết tiếng Việt `vietnamese-syllables-mit.dict` (~7.800 dòng), từ điển gõ Pinyin tiếng Trung có quy mô **~115.000 mục từ** kèm ánh xạ hai chiều **Giản thể ↔ Phồn thể**, **nghĩa tiếng Việt rút gọn**, và yêu cầu **xếp hạng theo mức độ thông dụng**.

Thiết kế này giải quyết trọn vẹn 6 bài toán:

1. **Tự động hóa 100% quy trình tạo từ điển (`build_zh_dict.py`):** Tải và tổng hợp tự động từ các nguồn mở chuẩn mực (CVDICT + CC-CEDICT + Unicode Unihan + OpenCC + tần suất ngữ liệu mở), tái lập kết quả giống hệt nhau (deterministic build).
2. **Hiển thị nghĩa tiếng Việt sát nghĩa ngay trên Popup:** Tích hợp nghĩa tiếng Việt từ **CVDICT** (kèm fallback âm Hán Việt từ Unihan `kVietnamese`), giúp người Việt phân biệt tức thì các chữ đồng âm hoặc biến thể Phồn thể (`發 · phát; gửi đi` vs `髮 · tóc`).
3. **Cách ly bản quyền sạch sẽ:** Giữ nguyên giấy phép **MIT** cho toàn bộ mã nguồn và tệp thực thi `.dll`/`.exe` của BambooMintKey, đồng thời tuân thủ đầy đủ giấy phép **CC BY-SA 4.0** cho tệp dữ liệu từ điển rời `dicts/zh/`.
4. **Ánh xạ chính xác cặp 1–nhiều Giản ↔ Phồn:** Một bảng dữ liệu duy nhất xử lý đúng các chữ đa ánh xạ (`发 → 發 / 髮`, `后 → 後 / 后`, `干 → 乾 / 幹 / 干`, `台 → 臺 / 台`).
5. **Trọng số tần suất thực tế (`Weight: uint16`):** Đảm bảo các chữ và cụm từ phổ biến nhất (`是`, `的`, `一`, `你好`, `学习`) luôn đứng ở Trang 1 ngay từ bản đầu tiên, không đẩy chữ hiếm lên đầu.
6. **Tiêu thụ 0 MB RAM riêng trên mỗi tiến trình (`MemoryMappedFile`):** Tệp `zh-pinyin.bin` (~4,9 MB) chỉ mở khi người dùng thực sự gõ `:;`, được hệ điều hành chia sẻ cùng trang nhớ vật lý giữa mọi ứng dụng (kể cả Microsoft Edge LPAC và UWP AppContainer).

---

## 2. Nguồn Dữ Liệu & Chiến Lược Pháp Lý Bản Quyền

### 2.1. Năm nguồn dữ liệu đầu vào

| Thành phần                                                | Nguồn dữ liệu chính thức                                                                                                                                                     | Giấy phép                                                       | Vai trò trong Pipeline                                                                                                                                                                    |
| ----------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| **1. Nghĩa tiếng Việt & Từ ghép Trung–Việt**   | **CVDICT** (`github.com/ph0ngp/CVDICT`, ~122.000 mục)                                                                                                                    | **CC BY-SA 4.0**                                            | Nguồn chính cung cấp cặp `Phồn Giản [pin1 yin1] /nghĩa tiếng Việt/` khớp trực tiếp cấu trúc CC-CEDICT.                                                                     |
| **2. Từ ghép chuẩn & Đối chiếu gốc**           | **MDBG CC-CEDICT** (`cedict_ts.u8`, ~122.000 mục)                                                                                                                        | **CC BY-SA 4.0**                                            | Đối chiếu chéo mục từ mới cập nhật và lọc nhãn phân loại (`archaic`, `old variant`, `surname`).                                                                        |
| **3. Chữ đơn chuẩn, Tần suất & Âm Hán Việt** | **Unicode Unihan Database** (`kMandarin`, `kHanyuPinlu`, `kTGHZ2013`, `kFrequency`, `kVietnamese`)                                                                | **Unicode License v3** *(Permissive, tương thích MIT)* | Bổ sung đủ 8.105 chữ Hán thông dụng chuẩn, **tần suất thực tế chữ đơn**, và fallback âm Hán Việt (`[học]`) cho chữ đơn hiếm chưa có nghĩa trong CVDICT. |
| **4. Tỷ lệ phân bổ biến thể Giản ↔ Phồn**    | **OpenCC** (`STCharacters.txt`, `STPhrases.txt`, `TWVariants.txt`)                                                                                                    | **Apache-2.0**                                              | Chuẩn hóa biến thể Phồn thể mặc định (Đài Loan / Phổ thông) và xác định biến thể chính/phụ cho chữ 1-nhiều (`发`: `發` đứng trước `髮`).                  |
| **5. Trọng số tần suất từ ghép**                | **Tần suất trích xuất từ Chinese Wikipedia (`zhwiki` dump)** *(tùy chọn nạp sẵn vào `dicts/zh/sources/zhwiki_freq.tsv`)* + **Unihan `kHanyuPinlu`** | **CC BY-SA 3.0**                                            | Xếp hạng độ phổ biến thực tế của từ ghép 2–4 chữ (`学习` > `血洗`, `时间` > `世间`).                                                                                  |

### 2.2. Kiến trúc Cách ly Bản quyền (Giải quyết câu hỏi Q2)

- **Tại sao tương thích hoàn toàn với dự án MIT?**
  - Theo điều khoản Creative Commons Attribution-ShareAlike (CC BY-SA), nghĩa vụ ShareAlike chỉ áp dụng cho **bản thân cơ sở dữ liệu / tệp từ điển phái sinh**, **không** lan sang phần mềm đọc tệp dữ liệu đó khi hai bên được phân phối như các tệp tách biệt (Separate Works / Mere Aggregation).
  - Vì tệp đầu ra `dicts/zh/zh-pinyin.tsv` và `dicts/zh/zh-pinyin.bin` đều được phát hành công khai theo **CC BY-SA 4.0** (tương thích xuôi từ CC BY-SA 3.0 của CC-CEDICT và Wikipedia), ta vừa tuân thủ tuyệt đối CC-CEDICT vừa có thể dùng hợp pháp bảng tần suất từ Wikipedia tiếng Trung mà không vướng bất kỳ xung đột GPL hay Non-Commercial nào.
- **3 quy tắc bắt buộc khi đóng gói:**
  1. **KHÔNG dùng `<EmbeddedResource>`** để nhúng `zh-pinyin.tsv` hay `zh-pinyin.bin` vào `BambooMintKey.Core.dll` hoặc `BambooMintKey.dll`.
  2. Đặt kèm tệp `dicts/zh/LICENSE.txt` ngay trong thư mục `dicts/zh/` (cả trong mã nguồn lẫn trong thư mục cài đặt `C:\ProgramData\BambooMintKey\dicts\zh\`), ghi rõ bản quyền CVDICT (Phong Phan), CC-CEDICT (MDBG), Unicode Unihan, OpenCC và Chinese Wikipedia.
  3. Cập nhật mục thông báo tương ứng trong `THIRD-PARTY-NOTICES.md` ở gốc dự án.

---

## 3. Quy Trình Xử Lý & Xây Dựng Từ Điển (`scripts/tools/build_zh_dict.py`)

```mermaid
flowchart LR
    A["1. CVDICT + CC-CEDICT\n(Phồn, Giản, Pinyin,\nNghĩa tiếng Việt)"] --> E["build_zh_dict.py\n(Chuẩn hóa Pinyin + Rút gọn nghĩa Việt\n+ Tính Weight uint16)"]
    B["2. Unicode Unihan\n(kMandarin, kHanyuPinlu,\nkTGHZ2013, kVietnamese)"] --> E
    C["3. OpenCC\n(STCharacters / TWVariants)"] --> E
    D["4. zhwiki_freq.tsv\n(Tần suất từ ghép mở)"] --> E
    E --> F["dicts/zh/zh-pinyin.tsv\n(5 cột UTF-8, diffable)"]
    F --> G["Compiler nhị phân\n(build_zh_dict.py --compile)"]
    G --> H["dicts/zh/zh-pinyin.bin\n(~4.9 MB, BMKZ v1 mmap)"]
```

### 3.1. Quy tắc làm sạch và chuẩn hóa mục từ

1. **Lọc ký tự hợp lệ:**
   - Chỉ giữ các mục mà cả chuỗi Giản thể và Phồn thể đều thuộc vùng chữ Hán Unicode chuẩn (CJK Unified Ideographs `U+4E00..U+9FFF`, Extension A `U+3400..U+4DBF`, và ký tự lặp `〇` `U+3007`), độ dài từ **1 đến 8 chữ Hán**.
   - Loại bỏ các mục pha chữ Latinh/số/dấu câu của CC-CEDICT (ví dụ `A咖`, `3C产品`, `AA制`, câu thành ngữ dài có dấu phẩy `，`).
2. **Chuẩn hóa khóa Pinyin (`pinyin_key`):**
   - Mỗi dòng CC-CEDICT có dạng: `學習 学习 [xue2 xi2] /to learn; to study/`.
   - Bỏ chữ số thanh điệu `1..5` ở cuối mỗi âm tiết (`xue2` → `xue`, `ma5` → `ma`).
   - Đưa toàn bộ về chữ thường (`Beijing [Bei3 jing1]` → `bei'jing`).
   - **Xử lý nguyên âm `ü` (`u:` trong CC-CEDICT, `ü` trong Unihan):**
     - Sau `n` và `l`: chuyển `u:` / `ü` thành **`v`** (`nu:3` → `nv`, `lu:4` → `lv`, `lu:e4` → `lve`, `nu:e4` → `nve`).
     - Sau `j`, `q`, `x`, `y`: chuyển `u:` / `ü` thành **`u`** (`ju`, `qu`, `xu`, `yu`, `xue`, `yuan`).
   - **Xử lý âm cuốn lưỡi `r5` (儿化音 — Erhua):**
     - Trong CC-CEDICT, `一点儿` được ghi là `[yi1 dian3 r5]` (3 token) trong khi người dùng thường gõ cả `:;yidianr` (`yi'dianr` — nếu hỗ trợ) hoặc `:;yidian'er` (`yi'dian'er`). Quy chuẩn trong từ điển: chuyển token rời `r` sau âm tiết thành `'er` (`yi'dian'er`) đồng thời đối chiếu hợp lệ với bảng ~413 âm tiết chuẩn của `PinyinSyllables.fs`; mọi mục chứa âm tiết lạ ngoài bảng chuẩn đều bị loại để đảm bảo 100% mục trong từ điển đều gõ tới được.
   - Nối các âm tiết bằng dấu nháy đơn `'` (`["xue", "xi"]` → `"xue'xi"`).
3. **Chuẩn hóa cột Phồn thể & Biến thể 1–nhiều:**
   - Nếu `Traditional == Simplified` (ví dụ `你好` == `你好`): ghi cột `traditional` là chuỗi rỗng `""` trong TSV và `0xFFFFFFFF` trong binary.
   - Giữ nguyên các dòng có cùng `(pinyin_key, simplified)` nhưng khác `traditional` (ví dụ `(fa, 发, 發)` và `(fa, 发, 髮)`), lọc bỏ các dòng chú thích dị thể cổ (`old variant of ...`, `archaic variant of ...`) để danh sách Phồn thể không bị loãng bởi chữ cổ hiếm gặp.
4. **Làm sạch và rút gọn cột nghĩa tiếng Việt (`clean_vi_gloss`):**
   - Dữ liệu thô từ CVDICT có dạng `/nét nghĩa 1; nghĩa phụ/nét nghĩa 2/CL:個|个[ge4]/`. Nếu hiển thị nguyên văn sẽ quá dài đối với cửa sổ Popup của bộ gõ.
   - Quy tắc rút gọn tự động trong `build_zh_dict.py`:
     - Loại bỏ các mục kỹ thuật: lượng từ (`CL:...`, `lượng từ:...`), mã phiên âm `[...]`, tham chiếu chéo (`xem ...`, `biến thể của ...`).
     - Rút bỏ phần giải thích ngữ cảnh dài trong ngoặc đơn `(...)` ở đầu câu nếu phía sau đã có từ dịch ngắn gọn (ví dụ `/(đối với đồ vật) bền bỉ/` → `"bền bỉ"`).
     - Giữ tối đa **2 nét nghĩa ngắn đầu tiên**, nối bằng `"; "`, cắt theo ranh giới từ tiếng Việt ở độ dài tối đa **`36` ký tự** (thêm `"…"` nếu vượt).
     - Với chữ đơn hiếm từ Unihan chưa có trong CVDICT: điền âm Hán Việt từ trường `kVietnamese` đặt trong ngoặc vuông (ví dụ `"[học]"`).

### 3.2. Công thức tính Trọng số Tần suất (`Weight: uint16`, `1..65535`)

Giải quyết triệt để vấn đề thứ tự ứng viên (Q3) bằng thang điểm `uint16` (`1..65535`):

#### A. Đối với Chữ đơn (1 chữ Hán, ~12.000 cặp chữ–âm)

Kết hợp 3 tầng dữ liệu khách quan từ Unihan + OpenCC + CC-CEDICT:

1. **Điểm tần suất gốc (`BaseScore`):**
   - Nếu chữ + âm đọc xuất hiện trong **`kHanyuPinlu`** (có số đếm tần suất thực `freq`):
     $$
     \text{BaseScore} = 40000 + \min\left(25000,\ \lfloor 2800 \times \ln(1 + \text{freq}) \rfloor\right)
     $$

     *(Đảm bảo ~3.800 chữ thông dụng nhất luôn nằm ở dải điểm cao `40.000 – 65.000`, ví dụ `的`, `一`, `是`, `不`, `了` đạt `> 60.000`).*
   - Nếu không có trong `kHanyuPinlu` nhưng có trong **`kTGHZ2013`** (Bảng 8.105 chữ Hán thông dụng chuẩn) hoặc **`kFrequency` (`1..5`)**:
     $$
     \text{BaseScore} = 20000 + (6 - \text{kFreq}) \times 3500
     $$
   - Các chữ Hán còn lại trong CC-CEDICT / Unihan CJK Unified:
     $$
     \text{BaseScore} = 5000
     $$
2. **Hệ số âm đọc chính vs. âm đọc phụ (Chữ đa âm — 多音字):**
   - Ví dụ chữ `还` có âm chính `hai` ("vẫn còn", rất phổ biến) và âm `huan` ("trả lại"); chữ `长` có `chang` và `zhang`; chữ `的` có `de` (trợ từ) vượt xa `di` / `di4`.
   - `kHanyuPinlu` gắn tần suất cho **từng âm đọc riêng biệt** (`de` có tần suất cao gấp hàng trăm lần `di`), nên tự động xếp đúng! Với chữ không có trong `kHanyuPinlu`, âm đọc đầu tiên trong `kMandarin` giữ 100% điểm, các âm đọc phụ nhân `0.65`.
3. **Hệ số biến thể Phồn thể 1–nhiều:**
   - Trong `OpenCC/STCharacters.txt`, các chữ Phồn thể ứng với một chữ Giản thể được liệt kê **theo thứ tự ưu tiên chuẩn** (ví dụ `发 → 發 髮`, `后 → 後 后`, `干 → 幹 乾 干`).
   - Biến thể đứng đầu giữ 100% điểm; biến thể thứ 2 nhân `0.85`; biến thể thứ 3 nhân `0.70` (trừ khi đã có tần suất riêng cao hơn từ ngữ liệu Phồn thể).

#### B. Đối với Từ ghép (2–8 chữ Hán, ~103.000 mục)

1. **Nếu có trong bảng tần suất ngữ liệu mở (`zhwiki_freq`):**
   $$
   \text{PhraseScore} = 30000 + \min\left(35000,\ \lfloor 2600 \times \ln(1 + \text{wiki\_count}) \rfloor\right)
   $$
2. **Nếu chưa có trong bảng tần suất (Fallback nội tại không phụ thuộc file ngoài):**
   - Ước lượng từ trung bình hình học điểm chữ đơn thành phần (`GeoMeanCharScore`), thưởng nhẹ cho từ ghép 2 chữ phổ biến (vì từ tiếng Trung hiện đại đa số là từ song âm tiết) và phạt nhẹ các mục tên riêng chuyên ngành / từ cổ trong CC-CEDICT:

   $$
   \text{PhraseScore} = \lfloor 0.72 \times \text{GeoMeanCharScore} \rfloor + \text{CommonGlossBonus}
   $$

   *(Trong đó `CommonGlossBonus = +4000` nếu mục từ không mang nhãn `surname`, `(archaic)`, `(literary)`, `(dialect)`).*

---

## 4. Định Dạng Dữ Liệu Hai Tầng (`zh-pinyin.tsv` & `zh-pinyin.bin`)

### 4.1. Tầng văn bản nguồn: `dicts/zh/zh-pinyin.tsv`

Dùng để kiểm tra chất lượng bằng mắt thường, viết test và theo dõi thay đổi qua Git (hoặc lưu cấu hình nguồn sinh ra nó):

```tsv
# BambooMintKey Chinese Pinyin Dictionary v1
# License: CC BY-SA 4.0 (Derived from CVDICT, CC-CEDICT, Unicode Unihan, OpenCC, zhwiki)
# Columns: pinyin_key<TAB>simplified<TAB>traditional_if_diff<TAB>weight<TAB>gloss_vi
de	的		65200	của; trợ từ kết cấu
shi	是		64800	là; đúng; phải
yi	一		64500	một; thứ nhất
bu	不		63900	không; chẳng
le	了		63500	rồi; trợ từ hoàn thành
ni'hao	你好		61200	xin chào
xue'xi	学习	學習	59400	học tập; học
xue'xiao	学校	學校	57800	trường học
fa	发	發	56200	phát; gửi đi
fa	发	髮	44800	tóc
hou	后	後	55900	sau; phía sau
hou	后		46100	hoàng hậu
xi'an	西安		51200	Tây An
xian	先		58100	trước; tiên sinh
nv'er	女儿	女兒	53400	con gái
```

**Bất biến sắp xếp của `zh-pinyin.tsv`:**

1. Sắp xếp chính theo `pinyin_key` tăng dần theo thứ tự byte ASCII (`StringComparer.Ordinal`).
2. Trong cùng một `pinyin_key`: sắp xếp theo `weight` giảm dần, rồi theo `simplified` Ordinal.

---

### 4.2. Tầng nhị phân đóng gói: `dicts/zh/zh-pinyin.bin` (`BMKZ` Format v1)

Thiết kế chuyên biệt để đọc trực tiếp từ `MemoryMappedViewAccessor` / con trỏ `byte*` (NativeAOT + `Span<byte>`), **không giải nén, không parse text, không cấp phát đối tượng lên Managed Heap khi khởi tạo**.

#### Sơ đồ bố cục tệp (Little-Endian)

```text
Offset 0x00000000 ┌──────────────────────────────────────────────────────┐
                  │ 1. HEADER (32 bytes)                                 │
                  │    Magic = "BMKZ" | Version = 1 | Counts & Offsets   │
Offset 0x00000020 ├──────────────────────────────────────────────────────┤
                  │ 2. KEY INDEX TABLE (KeyGroupCount × 12 bytes)        │
                  │    Đã sắp tăng dần theo chuỗi ASCII pinyin_key       │
                  │    Cho phép Binary Search O(log G) & Prefix Scan     │
                  ├──────────────────────────────────────────────────────┤
                  │ 3. ENTRY TABLE (EntryCount × 16 bytes, 16B-aligned)  │
                  │    SimpOffset | TradOffset | GlossOffset | Weight    │
                  ├──────────────────────────────────────────────────────┤
                  │ 4. UTF-8 STRING POOL (Length-Prefixed Interned Pool) │
                  │    Mỗi chuỗi: [ByteLen: uint8][UTF-8 bytes...]       │
EOF               └──────────────────────────────────────────────────────┘
```

#### 1. Cấu trúc Header (32 bytes cố định)

| Offset     | Kiểu      | Trường             | Giá trị / Ý nghĩa                                                                   |
| ---------- | ---------- | -------------------- | --------------------------------------------------------------------------------------- |
| `0..3`   | `uint32` | `Magic`            | `0x5A4B4D42` (ASCII `"BMKZ"`)                                                       |
| `4..5`   | `uint16` | `Version`          | `1`                                                                                   |
| `6..7`   | `uint16` | `Flags`            | `0` (dự phòng cho bảng chữ cái đầu Q7 ở v1.1)                                 |
| `8..11`  | `uint32` | `KeyGroupCount`    | Tổng số khóa `pinyin_key` phân biệt (~`45.000`)                                |
| `12..15` | `uint32` | `EntryCount`       | Tổng số bản ghi từ vựng (~`115.000`)                                             |
| `16..19` | `uint32` | `KeyIndexOffset`   | Offset bắt đầu bảng `KeyIndex` (`32`)                                           |
| `20..23` | `uint32` | `EntryTableOffset` | Offset bắt đầu bảng `EntryTable` (`32 + KeyGroupCount * 12`)                    |
| `24..27` | `uint32` | `StringPoolOffset` | Offset bắt đầu vùng `StringPool`                                                  |
| `28..31` | `uint32` | `TotalFileBytes`   | Tổng kích thước file tính bằng byte (để kiểm tra toàn vẹn ngay khi mở mmap) |

#### 2. Cấu trúc phần tử `KeyIndexRecord` (12 bytes/khóa)

Mỗi khóa `pinyin_key` duy nhất (ví dụ `"shi"` hay `"xue'xi"`) chỉ chiếm **1 dòng 12 byte** trong bảng chỉ mục và trỏ tới dải liên tiếp các mục từ trong `EntryTable`:

| Offset trong record | Kiểu      | Trường            | Ý nghĩa                                                                                                                   |
| ------------------- | ---------- | ------------------- | --------------------------------------------------------------------------------------------------------------------------- |
| `0..3`            | `uint32` | `KeyStrOffset`    | Vị trí chuỗi `pinyin_key` trong `StringPool`                                                                         |
| `4..7`            | `uint32` | `FirstEntryIndex` | Chỉ số phần tử đầu tiên trong `EntryTable`                                                                         |
| `8..9`            | `uint16` | `EntryCount`      | Số lượng mục từ thuộc khóa này (`1..65535`)                                                                       |
| `10`              | `uint8`  | `KeyByteLen`      | Độ dài byte ASCII của `pinyin_key`                                                                                    |
| `11`              | `uint8`  | `SyllableCount`   | Số âm tiết của khóa (`1 + số dấu '\''`) — giúp lọc siêu nhanh theo số âm tiết mà không cần quét chuỗi! |

#### 3. Cấu trúc phần tử `DictEntryRecord` (16 bytes/mục — căn biên chẵn 16 byte)

Mọi chuỗi trong `StringPool` được lưu theo định dạng **`[ByteLen: uint8][UTF-8 bytes...]`** (hỗ trợ độ dài tới `255 bytes` UTF-8 cho mỗi chuỗi mà không cần tách trường độ dài rời hay ghép bit phức tạp; riêng `KeyStrOffset` của `KeyIndexRecord` trỏ thẳng vào byte ký tự đầu tiên để binary search không mất thêm phép cộng):

| Offset trong record | Kiểu      | Trường        | Ý nghĩa                                                                                                              |
| ------------------- | ---------- | --------------- | ---------------------------------------------------------------------------------------------------------------------- |
| `0..3`            | `uint32` | `SimpOffset`  | Vị trí chuỗi Giản thể `[len][utf8]` trong `StringPool`                                                        |
| `4..7`            | `uint32` | `TradOffset`  | Vị trí chuỗi Phồn thể `[len][utf8]` trong `StringPool`; **`0xFFFFFFFFu` nếu giống hệt Giản thể** |
| `8..11`           | `uint32` | `GlossOffset` | Vị trí chuỗi nghĩa tiếng Việt `[len][utf8]` trong `StringPool`; **`0xFFFFFFFFu` nếu rỗng**         |
| `12..13`          | `uint16` | `Weight`      | Trọng số xếp hạng (`1..65535`)                                                                                   |
| `14..15`          | `uint16` | `Reserved`    | `0` (căn biên chẵn `16 bytes` — truy cập phần tử thứ `i` bằng dịch bit `i <<< 4`)                    |

#### 4. Tính toán dung lượng thực tế (Giải đáp câu hỏi Q9)

| Phân vùng                                                                                    | Số lượng ước tính                                  | Kích thước thực |
| ---------------------------------------------------------------------------------------------- | -------------------------------------------------------- | ------------------- |
| `Header`                                                                                     | 1                                                        | `32 B`            |
| `KeyIndex`                                                                                   | `~45.000 × 12 B`                                      | `~540 KB`         |
| `EntryTable`                                                                                 | `~115.000 × 16 B`                                     | `~1,84 MB`        |
| `StringPool` (khử trùng lặp UTF-8 cho Pinyin + chữ Hán + nghĩa tiếng Việt rút gọn) | ~45k khóa + ~140k chuỗi Hán + ~85k nghĩa Việt ngắn | `~2,55 MB`        |
| **Tổng cộng `zh-pinyin.bin` trên đĩa**                                            |                                                          | **~4,93 MB**  |
| **Kích thước tăng thêm trong gói cài MSIX (sau nén Deflate)**                    |                                                          | **~1,9 MB**   |

---

## 5. Thiết Kế `ZhDictionary.fs` & Triển Khai Đa Nền Tảng / AppContainer

### 5.1. Thuật toán đọc Zero-Allocation trên `ReadOnlySpan<byte>`

Trong `BambooMintKey.Core/Dictionary/ZhDictionary.fs`:

1. **Nạp lười an toàn đa luồng (`Lazy<ZhMmapHandle option>`):**
   - Khởi tạo **chỉ khi** hàm `ZhDictionary.lookupExact` hoặc `ZhDictionary.lookupPrefix` được gọi lần đầu tiên (tức là khi người dùng gõ `:;` + chữ cái đầu tiên).
   - Mở tệp bằng `MemoryMappedFile.CreateFromFile(fileStream, null, 0L, MemoryMappedFileAccess.Read, HandleInheritability.None, false)` với `FileStream(..., FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)`.
   - Kiểm tra an toàn một lần duy nhất lúc mở:
     - `fileLen >= 32`
     - `Magic = 0x5A4B4D42u`, `Version = 1us`, `TotalFileBytes = uint32 fileLen`
     - Kiểm tra không tràn biên `KeyIndexOffset`, `EntryTableOffset`, `StringPoolOffset`.
     - Nếu thiếu tệp hoặc sai định dạng → trả về `None`, mọi thao tác tra cứu sau đó trả về mảng rỗng `[||]` mà **không ném ngoại lệ**.
2. **So sánh khóa trực tiếp không tạo `string` (`compareKeyAt`):**
   - Chuỗi truy vấn ASCII `queryBytes: ReadOnlySpan<byte>` được so sánh trực tiếp với lát cắt `poolSpan.Slice(int keyStrOffset, int keyByteLen)` bằng `SequenceCompareTo`.
   - **Khớp chính xác (`lookupExact`):** Tìm kiếm nhị phân trên `KeyGroupCount` (~45.000 khóa → tối đa **16 phép so sánh span** ≈ `1–2 µs`!). Chỉ giải mã UTF-8 (`Encoding.UTF8.GetString`) cho đúng `N` ứng viên hàng đầu được chọn ra hiển thị.
   - **Khớp tiền tố âm tiết cuối (`lookupPrefix`, ví dụ `"xue'x"` với `expectedSyllables = 2`):**
     - Dùng `lowerBound("xue'x")` nhảy thẳng đến khóa đầu tiên `>= "xue'x"`.
     - Quét tuần tự về phía trước chừng nào khóa còn bắt đầu bằng `"xue'x"`; lọc nhanh bằng trường `SyllableCount == 2` ngay trên `KeyIndexRecord` (1 phép so sánh byte!) trước khi lấy các entry có `Weight` cao nhất.

### 5.2. Giải quyết Triệt để Bài toán AppContainer / UWP / Microsoft Edge (Câu hỏi Q4)

Một mối lo lớn ở `014_00` (Q4) là: *"`BambooMintKey.dll` nạp vào bên trong Microsoft Edge (LPAC) hoặc ứng dụng UWP (AppContainer) có mở mmap tệp từ điển được không?"*

**Câu trả lời từ kiến trúc hiện có của dự án: CÓ — chạy trực tiếp 100%, không cần vòng qua IPC!**

Lý do kỹ thuật:

- Trong `src/BambooMintKey.UI/TsfBootstrapper.fs` (dòng 28–36 & 114–120), BambooMintKey đã thiết lập thư mục triển khai dùng chung tại `C:\ProgramData\BambooMintKey\` và cấp ACL tường minh bằng `icacls`:
  - `*S-1-15-2-1:(OI)(CI)RX` (**ALL APPLICATION PACKAGES** — mọi ứng dụng UWP / MSIX AppContainer)
  - `*S-1-15-2-2:(OI)(CI)RX` (**ALL RESTRICTED APPLICATION PACKAGES / LPAC** — sandbox nghiêm ngặt của Microsoft Edge / WinUI)
  - `*S-1-1-0:(OI)(CI)RX` (**Everyone**)
  - Cờ kế thừa `(OI)(CI)` (Object Inherit + Container Inherit) tự động truyền quyền `Read` xuống mọi thư mục con và tệp con bên trong `C:\ProgramData\BambooMintKey\`.
- Nhờ đó, `TsfBootstrapper` chỉ cần copy thêm:
  - `dicts\zh\zh-pinyin.bin` → `C:\ProgramData\BambooMintKey\dicts\zh\zh-pinyin.bin`
  - `dicts\zh\LICENSE.txt` → `C:\ProgramData\BambooMintKey\dicts\zh\LICENSE.txt`
- Mọi tiến trình (Notepad, Word, Explorer, Edge, UWP) đều mở `zh-pinyin.bin` ở chế độ **chỉ đọc (`FileAccess.Read`, `MemoryMappedFileAccess.Read`)** hoàn toàn hợp lệ bên trong sandbox của Windows, đồng thời Kernel Windows chỉ nạp các trang `4 KB` cần thiết vào Physical RAM **đúng một lần duy nhất cho toàn máy**.

### 5.3. Thứ tự dò tìm đường dẫn `zh-pinyin.bin` đa nền tảng

Để hoạt động đồng nhất trên Windows (MSIX & bản portable), Linux (Fcitx5), macOS (IMK) và môi trường chạy Unit Test / DevHarness, `ZhDictionary` dò tìm theo thứ tự ưu tiên:

1. Đường dẫn ghi đè tường minh qua API nội bộ `ZhDictionary.setCustomPath` hoặc biến môi trường `BMK_ZH_DICT_PATH` (phục vụ Unit Test & công cụ benchmark).
2. Ngay cạnh thư mục chứa binary hiện tại: `<BaseDir>/dicts/zh/zh-pinyin.bin`.
3. Thư mục dữ liệu chung theo hệ điều hành:
   - **Windows:** `C:\ProgramData\BambooMintKey\dicts\zh\zh-pinyin.bin` (`SpecialFolder.CommonApplicationData`).
   - **Linux:** `/usr/share/bamboomintkey/dicts/zh/zh-pinyin.bin` rồi `~/.local/share/bamboomintkey/dicts/zh/zh-pinyin.bin`.
   - **macOS:** `/Library/Input Methods/BambooMintKey.app/Contents/Resources/dicts/zh/zh-pinyin.bin`.

*(Trong Unit Test `BambooMintKey.Core.Tests`, hỗ trợ thêm hàm `ZhDictionary.fromBytes (rawBytes: byte array)` đọc trực tiếp từ bộ đệm RAM để test tách biệt 100% với ổ đĩa).*

---

## 6. Giao Diện Dòng Lệnh Của Công Cụ Build (`scripts/tools/build_zh_dict.py`)

Script viết bằng **Python 3.11+ chỉ dùng thư viện chuẩn (`urllib`, `zipfile`, `gzip`, `struct`, `unicodedata`, `math`)**, không cần cài gói bên thứ ba nặng nề:

```powershell
# Bước 1: Tự động tải CC-CEDICT + Unihan + OpenCC về thư mục tạm (.cache/zh-sources/)
#         chuẩn hóa, chấm điểm trọng số và xuất dicts/zh/zh-pinyin.tsv + dicts/zh/LICENSE.txt
python scripts/tools/build_zh_dict.py --fetch --out-tsv dicts/zh/zh-pinyin.tsv

# Bước 2: Biên dịch dicts/zh/zh-pinyin.tsv sang định dạng nhị phân dicts/zh/zh-pinyin.bin
#         kèm kiểm tra tự động (sanity check: tra thử Top 20 khóa phổ biến như shi, de, xue'xi, fa, xi'an)
python scripts/tools/build_zh_dict.py --compile dicts/zh/zh-pinyin.tsv --out-bin dicts/zh/zh-pinyin.bin
```

### Bộ kiểm tra chất lượng tự động (Sanity Assertions ngay lúc build)

Quá trình `--compile` sẽ báo lỗi ngay (fail-fast) nếu vi phạm bất kỳ tiêu chí chất lượng nào sau đây:

1. Tổng số mục `< 80.000` (phát hiện lỗi tải thiếu nguồn).
2. Khóa `"shi"` ở chế độ Giản thể: chữ `"是"` phải nằm trong Top 3.
3. Khóa `"de"` ở chế độ Giản thể: chữ `"的"` phải đứng vị trí số 1.
4. Khóa `"xue'xi"`: `"学习"` / `"學習"` phải đứng vị trí số 1 và có `gloss_vi` chứa `"học"`.
5. Khóa `"fa"`: phải tồn tại cả cặp `(发, 發)` lẫn `(发, 髮)` với `Weight(發) > Weight(髮)` và nghĩa tiếng Việt phân biệt rõ (`"phát"` vs `"tóc"`).
6. Khóa `"nv'er"`: phải tồn tại `"女儿"` / `"女兒"` kèm nghĩa `"con gái"` (kiểm chứng chuẩn hóa `u:` → `v`).
7. Mọi âm tiết thành phần trong toàn bộ `KeyIndex` phải thuộc tập `ValidSyllables` của Engine.

---

## 7. Danh Sách Tệp Liên Quan Tới Từ Điển

| Thao tác                | Đường dẫn                      | Đưa vào Git?                                          | Ghi chú                                                                                                               |
| ------------------------ | ---------------------------------- | -------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------- |
| **Tạo mới**      | `scripts/tools/build_zh_dict.py` | ✅ Có (MIT)                                             | Script tải CVDICT + CC-CEDICT + Unihan + OpenCC, tính trọng số, làm sạch nghĩa Việt, xuất `.tsv` & `.bin` |
| **Tạo mới**      | `dicts/zh/LICENSE.txt`           | ✅ Có                                                   | Văn bản giấy phép CC BY-SA 4.0 + ghi công CVDICT, CC-CEDICT, Unihan, OpenCC                                       |
| **Tạo mới**      | `dicts/zh/zh-pinyin.tsv`         | Tùy chọn *(hoặc nén `.tsv.gz` / sinh khi build)* | Nguồn dữ liệu phẳng 5 cột (~4,6 MB) dễ kiểm chứng                                                              |
| **Sinh khi build** | `dicts/zh/zh-pinyin.bin`         | ❌ `.gitignore` (sinh lúc build/CI)                   | File nhị phân mmap ~4,9 MB đóng gói vào bản phát hành                                                         |
| **Chỉnh sửa**    | `THIRD-PARTY-NOTICES.md`         | ✅ Có                                                   | Bổ sung mục ghi nhận bản quyền cho CVDICT, CC-CEDICT, Unicode Unihan và OpenCC <br />                           |
