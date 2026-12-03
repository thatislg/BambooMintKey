<!--
  BambooMintKey - Vietnamese Telex Input Method Editor for Windows, macOS & Linux
  Copyright (c) 2026 Dương Gia Long and LMO contributors
  SPDX-License-Identifier: MIT
-->

# 014_04 — Thiết Kế Chi Tiết: Bộ Chuyển Đổi Romaji → Kana, Engine Tiếng Nhật & Giao Diện Popup (`:'nihongo → 日本語`)

**Mã tài liệu:** `014_04_Japanese_Kana_Engine_And_UI_Design`

**Giai đoạn:** Phase 14 (mở rộng) — Gõ tiếng Nhật (Hiragana / Katakana / Kanji) kèm âm Hán Việt & nghĩa tiếng Việt

**Thuộc module:** `src/BambooMintKey.Core`, `src/BambooMintKey.NativeBridge`, `src/BambooMintKey.UI`, `tests/BambooMintKey.Core.Tests`

**Tài liệu liên quan:**
- [014_03_Japanese_Romaji_Kana_Kanji_Idea.md](./014_03_Japanese_Romaji_Kana_Kanji_Idea.md)
- [014_05_Japanese_Dictionary_And_Vietnamese_Gloss_Design.md](./014_05_Japanese_Dictionary_And_Vietnamese_Gloss_Design.md)
- [014_01_Chinese_Pinyin_Engine_And_UI_Design.md](./014_01_Chinese_Pinyin_Engine_And_UI_Design.md)
- [014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md](./014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md)

**Trạng thái:** 📝 Bản thiết kế chi tiết — Chờ duyệt trước khi triển khai code.

---

## 1. Mục Tiêu Và Phạm Vi Thiết Kế

Tài liệu này đặc tả phần **lõi xử lý tiếng Nhật hai tầng (Romaji → Kana → Kanji), bước tái cấu trúc dùng chung với tiếng Trung (`CjkDictStore` & `CandidateNav`), tích hợp TSF và nâng cấp giao diện Avalonia Popup (`PopupMode = 3 | 4`)**. Thiết kế từ điển và quy trình tổng hợp nghĩa tiếng Việt được đặc tả riêng tại [014_05](./014_05_Japanese_Dictionary_And_Vietnamese_Gloss_Design.md).

### 1.1. Mục tiêu kỹ thuật cốt lõi

1. **Gõ tiếng Nhật tức thì giữa câu tiếng Việt:** Gõ `:'nihongo` + `Space` → `日本語`, hoặc `:''ko-hi-` + `Space` → `コーヒー`, tự động quay về Telex ngay sau khi chốt.
2. **Kiến trúc 2 tầng độc lập — chạy được ngay cả khi không có file từ điển:**
   - **Tầng 1 (`RomajiKana.fs`):** Quy tắc thuần túy trong bộ nhớ chuyển Romaji sang Hiragana / Katakana ngay khi gõ (`:'nihongo` hiển thị trực tiếp `:'にほんご`). Kể cả khi thiếu `ja-kana.bin`, người dùng vẫn luôn chọn và chốt được Hiragana / Katakana.
   - **Tầng 2 (`JaDictionary.fs` + `KanaEngine.fs`):** Tra cứu theo khóa **Hiragana UTF-8** trên `dicts/ja/ja-kana.bin` bằng `MemoryMappedFile` (dùng chung `CjkDictStore` với tiếng Trung, 0 MB GC Heap).
3. **Hiển thị trực quan dành riêng cho người Việt:**
   - Cột ứng viên sử dụng **phông chữ Nhật Bản chuẩn** (`Yu Gothic UI / Meiryo UI / Noto Sans CJK JP`) tránh biến dạng nét chữ Hán kiểu Trung.
   - Tách biệt màu sắc rõ ràng cho **Kanji/Hiragana**, **Katakana**, **cách đọc Kana**, **nhãn `HV` + âm Hán Việt** và **nghĩa tiếng Việt**.

### 1.2. Phân định phạm vi theo bước triển khai

| Hạng mục | Bước 1 (Triển khai ngay trong Phase 14) | Bước 2 (Mở rộng tiếp theo) | Ngoài phạm vi |
|---|---|---|---|
| Tái cấu trúc `CjkDictStore` & `CandidateNav` | ✅ Dùng chung cho Trung & Nhật | — | — |
| Kích hoạt `:'` (`あ`) / `:''` (`ア`) + phím `;` lật chế độ | ✅ Có (đọc ký tự kích hoạt từ cấu hình) | Cài phím tắt tùy chỉnh cho bàn phím JIS (`:@`) | Gõ Kana trực tiếp JIS (`かな入力`) |
| Chuyển Romaji → Hiragana / Katakana (~310 quy tắc) | ✅ Đầy đủ Hepburn, Kunrei, Wapuro, `っ`, `ん`, `ー` | Tuỳ chọn `z.` → `。`, `z,` → `、` | Katakana nửa độ rộng (`半角カナ`) |
| Tra cứu Kanji + Âm Hán Việt + Nghĩa tiếng Việt | ✅ Đầy đủ qua `ja-kana.bin` (`BMKJ` v1) | Bổ sung tên riêng địa danh mở rộng | Phân tích cả câu dài đa văn tiết (Mozc) |
| Chia động từ / tính từ & Chốt từng phần | — *(đã lưu sẵn `PosFlags` trong `.bin`)* | ✅ `JaDeinflect.fs` (`tabeta → 食べた`) + Partial commit | Học thói quen người dùng |

---

## 2. Tái Cấu Trúc Nền Dùng Chung Với Tiếng Trung (Bước 0)

Trước khi thêm nhánh tiếng Nhật, hai phần dùng chung giữa tiếng Trung (`:;`) và tiếng Nhật (`:'`) được gom gọn để tránh nhân đôi mã nguồn và giữ kiểm thử đơn giản:

```mermaid
flowchart TD
    subgraph "Core Dùng Chung (Mới tách ra)"
        NAV["Engine/CandidateNav.fs\n(Phân trang 7 mục, ↑↓←→, Tab, phím 1-7)"]
        STORE["Dictionary/CjkDictStore.fs\n(MemoryMappedFile BMKZ & BMKJ,\nbinary search UTF-8 + PosFlags)"]
    end

    SYM["Engine/SymbolEngine.fs (::)"] --> NAV
    PY["Engine/PinyinEngine.fs (:;)"] --> NAV
    KA["Engine/KanaEngine.fs (:')"] --> NAV

    ZH["Dictionary/ZhDictionary.fs\n(Magic = 'BMKZ')"] --> STORE
    JA["Dictionary/JaDictionary.fs\n(Magic = 'BMKJ')"] --> STORE
    PY --> ZH
    KA --> JA
```

1. **`Dictionary/CjkDictStore.fs`:**
   - Tách lớp `ZhDictStore` hiện tại thành `CjkDictStore(expectedMagic: uint32)` và hàm tìm kiếm nhị phân/tiền tố theo khóa `Encoding.UTF8` (vì chuỗi Pinyin ASCII là tập con 1–1 của UTF-8 nên tốc độ và kết quả của tiếng Trung giữ nguyên 100%).
   - Đọc thêm trường `PosFlags: uint16` tại offset `14..15` của mỗi `DictEntryRecord` (với `BMKZ` luôn là `0us`, với `BMKJ` mang cờ từ loại & Katakana).
2. **`Engine/CandidateNav.fs`:**
   - Cung cấp các hàm thuần: `nextIndex`, `prevIndex`, `nextPageIndex`, `prevPageIndex`, `tryGetPageTargetIndex (pageSize = 7) (digitChar)`.
   - Chạy lại toàn bộ 562 test hiện có để xác nhận không thay đổi bất kỳ hành vi nào của `::` và `:;`.

---

## 3. Thiết Kế Tầng 1: Bộ Chuyển Đổi Romaji → Kana (`Dictionary/RomajiKana.fs`)

### 3.1. Bảng quy tắc toàn diện (~310 tổ hợp Wapuro Romaji)

Hỗ trợ đồng thời cả chuẩn **Hepburn**, **Kunrei-shiki** và thói quen gõ máy tính trên Windows/macOS:

| Nhóm quy tắc | Các tổ hợp hỗ trợ tiêu biểu | Kết quả Hiragana |
|---|---|---|
| Nguyên âm & 50 âm cơ bản | `a, i, u, e, o`, `ka..ko`, `sa..so`, `ta..to`, `na..no`, `ha..ho`, `ma..mo`, `ya, yu, yo`, `ra..ro`, `wa, wo` | `あ..ん`, `を` |
| Biến thể Hepburn / Kunrei | `shi`/`si`, `chi`/`ti`, `tsu`/`tu`, `fu`/`hu`, `ji`/`zi`, `di`, `du`/`dzu` | `し`, `ち`, `つ`, `ふ`, `じ`, `ぢ`, `づ` |
| Âm đục & Bán đục | `ga..go`, `za..zo`, `da..do`, `ba..bo`, `pa..po` | `が..ぽ` |
| Âm ghép Youon (`拗音`) | `kya/kyu/kyo`, `gya..`, `sha/shu/sho` (`sya/syu/syo`), `ja/ju/jo` (`jya/zya..`), `cha/chu/cho` (`tya/cya..`), `nya..`, `hya..`, `bya..`, `pya..`, `mya..`, `rya..` | `きゃ`, `しゃ`, `じゃ`, `ちゃ`... |
| Âm ngoại lai hiện đại | `fa/fi/fe/fo`, `va/vi/vu/ve/vo`, `she`/`je`/`che`, `tsa/tsi/tse/tso`, `thi/the/thu` (`twu`), `dhi/dhe/dhu` (`dwu`), `wi/we`, `kwa/gwa` | `ふぁ..ふぉ`, `ゔぁ..ゔぉ`, `しぇ/じぇ/ちぇ`, `てぃ/でぃ`, `うぃ/うぇ`... |
| Kana nhỏ tường minh (`x...` / `l...`) | `xa/la`, `xi/li`, `xu/lu`, `xe/le`, `xo/lo`, `xya/lya`, `xyu/lyu`, `xyo/lyo`, `xtu/ltu/xtsu/ltsu`, `xwa/lwa`, `xka/lka`, `xke/lke` | `ぁ..ぉ`, `ゃ/ゅ/ょ`, `っ`, `ゎ`, `ヵ/ヶ` |
| Trường âm (`長音符`) | `-` (dấu gạch ngang đơn trong phiên) | `ー` (`U+30FC`) |

### 3.2. Thuật toán chuyển đổi trạng thái xác định (`convertRomaji`)

Đầu vào là chuỗi `rawRomaji` (gồm `a–z`, `A–Z`, `'` và `-`). Thuật toán quét từ trái sang phải và trả về cấu trúc:

```fsharp
[<Struct>]
type KanaConversion = {
    /// Phần đã chuyển hoàn chỉnh sang Hiragana (vd với "nihon" -> "にほ").
    ConvertedHiragana: string
    /// Phần đuôi Romaji đang gõ dở chờ phím tiếp theo (vd với "nihon" -> "n", với "kya" ở bước "ky" -> "ky").
    PendingRomaji: string
    /// Chuỗi hiển thị trong ô soạn thảo / header popup (vd "にほn", "にほんご").
    DisplayText: string
    /// Khóa Hiragana dùng để tra từ điển & chốt chữ (tự động đổi "n" lẻ ở cuối thành "ん": "nihon" -> "にほん").
    LookupHiragana: string
    /// true nếu chuỗi có ít nhất 1 Kana hợp lệ và không chứa phụ âm rác không thể ghép (như "xyzq").
    IsValidCandidate: bool
}
```

#### Bốn quy tắc xử lý biên quan trọng:

1. **Âm mũi `ん` (`n`):**
   - `nn` → sinh `ん` (tiêu thụ cả 2 chữ `n`, vì trong tiếng Nhật gõ `nn` là cách chuẩn để chốt chữ `ん` trước nguyên âm).
   - `n'` → sinh `ん` (tiêu thụ cả `n` và `'`, giúp gõ `kan'i → かんい`, phân biệt với `kani → かに`).
   - `n` đứng trước một phụ âm **khác `n` và khác `y`** (ví dụ `kanji`, `nihongo`, `shinbun`, `sanpo`) → sinh `ん` (tiêu thụ 1 chữ `n`), giữ lại phụ âm sau cho vòng lặp tiếp.
   - `n` nằm ở **cuối chuỗi** (`nihon`):
     - Giữ `PendingRomaji = "n"` để `DisplayText = "にほn"` (nếu người dùng gõ tiếp `a` sẽ thành `にほな`, gõ tiếp `g` + `o` thành `にほんご`).
     - Đồng thời `LookupHiragana` tự động coi `"n"` cuối là `"ん"` → `"にほん"`, giúp Popup **hiện ngay ứng viên `1 日本` khi vừa gõ `:'nihon`** mà không bắt người dùng phải gõ thừa `:'nihonn`!
2. **Âm ngắt `っ` (Sokuon — Phụ âm đôi):**
   - Khi hai chữ cái đầu liên tiếp giống nhau `c1 = c2` và thuộc tập phụ âm cho phép gấp đôi (`bcdfghjklmpqrstvwxyz` trừ `n`): sinh `っ` (tiêu thụ 1 ký tự đầu), giữ lại ký tự thứ hai (`kitte` → `っ` + `kite` → `きって`; `matcha` / `maccha`: hỗ trợ đặc biệt cụm `tch` → `っ` + `ch` → `まっちゃ`).
3. **Dấu `'` và `-` trong phiên `JaCollecting`:**
   - `-` luôn chuyển thành trường âm `ー` (`ko-hi- → こーひー`).
   - `'` ngay sau `n` chốt `ん`; ở vị trí khác (như vô tình gõ lặp `''`) thì bỏ qua hoặc giữ ranh giới, không làm vỡ phiên.
4. **Phát hiện chuỗi phi tiếng Nhật (`IsValidCandidate`):**
   - Nếu người dùng gõ nhầm từ viết tắt tiếng Anh / mã code (ví dụ `:'xyzq`, `:'bcdf`, `:'str`): `ConvertedHiragana` rỗng hoặc `PendingRomaji` dài `>= 4` ký tự không khớp bất kỳ tiền tố nào trong bảng Romaji → đặt `IsValidCandidate = false`, ẩn Popup để `Space` chốt nguyên văn `":'xyzq "` an toàn.

### 3.3. Chuyển đổi hai chiều Hiragana ↔ Katakana

- Hiragana `U+3041..U+3096` (`ぁ..ゖ`) cộng `+0x60` sang Katakana `U+30A1..U+30F6` (`ァ..ヶ`), và ngược lại trừ `-0x60`.
- Ký tự `ゔ` (`U+3094`) ↔ `ヴ` (`U+30F4`); dấu trường âm `ー` (`U+30FC`) giữ nguyên ở cả hai bảng chữ.

---

## 4. Thiết Kế Tầng 2: Máy Trạng Thái `KanaEngine.fs` & Xếp Hạng Ứng Viên

### 4.1. Mở rộng `Domain/SymbolTypes.fs` và `Domain/EngineConfig.fs`

```fsharp
/// Chế độ chữ tiếng Nhật đầu ra.
[<Struct; RequireQualifiedAccess>]
type JaScript =
    | KanjiHiragana   // Mặc định khi gõ :' (badge あ)
    | Katakana        // Khi gõ :'' hoặc bấm ';' đảo chế độ (badge ア)
    member this.Flip() =
        match this with
        | KanjiHiragana -> Katakana
        | Katakana -> KanjiHiragana

[<RequireQualifiedAccess>]
type CandidatePopupMode =
    | Symbol = 0
    | ChineseSimplified = 1
    | ChineseTraditional = 2
    | JapaneseHiragana = 3    // Mới: chế độ Kanji + Hiragana (badge あ)
    | JapaneseKatakana = 4    // Mới: chế độ ưu tiên Katakana (badge ア)

type JaSession = {
    TriggerPrefix: string     // ":'" hoặc ":''" (để Esc hoàn trả nguyên văn)
    Script: JaScript
    RawRomaji: string         // Chuỗi Romaji gốc người dùng đã gõ (Backspace xóa từng ký tự Romaji)
    DisplayKana: string       // Chuỗi hiển thị preedit (vd "にほんご", "にほn")
    LookupKana: string        // Khóa Hiragana tra cứu (vd "にほんご", "にほん")
    Candidates: ZhCandidate array
    SelectedIndex: int
}
```

Bổ sung vào `SymbolModeState`:
- `JaTriggerReady of script: JaScript * triggerPrefix: string`
- `JaCollecting of JaSession`

Bổ sung vào `EngineConfig`:
- `EnableJapanese: bool` (mặc định `true`)
- `JapaneseTriggerChar: char` (mặc định `'\''` — đọc từ một chỗ duy nhất để sau này dễ mở cấu hình `:@` cho bàn phím JIS theo QnA-1)
- `DefaultJapaneseScript: JaScript` (mặc định `JaScript.KanjiHiragana`)
- `MaxJapaneseCandidates: int` (mặc định `63`)

---

### 4.2. Chiến lược Xếp hạng Ứng viên (`rankJapaneseCandidates`)

Khi `KanaConversion.IsValidCandidate = true` với `hira = LookupHiragana` và `kata = hiraganaToKatakana hira` (nếu còn đuôi phụ âm đang gõ dở khác `'n'`, như `:'nihong`, phần tra cứu Kanji chỉ chạy khi `PendingRomaji = ""` hoặc `PendingRomaji = "n"`, còn ứng viên Kana nối thêm đuôi tạm hoặc chờ gõ nốt nguyên âm):

#### A. Chế độ `JaScript.KanjiHiragana` (`:'` — Badge `あ`)

1. **Tầng 1 — Khớp chính xác khóa `hira` trong `JaDictionary`:**
   - Sắp sẵn theo `Weight` giảm dần (`日本語`, `ありがとう`, `食べる`...).
2. **Tầng 2 — Ứng viên Hiragana & Katakana nguyên văn luôn hiện ở Trang 1:**
   - Nếu `hira` chưa xuất hiện trong Top 5 của Tầng 1, chèn ứng viên Hiragana nguyên văn (`PrimaryText = hira`, `CounterpartText = ""`, `VietnameseGloss = ""`) vào ngay sau tối đa 4 mục Kanji đầu tiên (vị trí `<= 5`, đảm bảo luôn chọn ngay được trên Trang 1 bằng phím `1–7`!).
   - Ngay kế tiếp là ứng viên Katakana nguyên văn (`PrimaryText = kata`), nếu chưa có trong Top 5.
3. **Tầng 3 — Phần còn lại của khớp chính xác + Gợi ý tiền tố từ dài hơn (`lookupPrefix`):**
   - Ví dụ gõ `:'nihon` (`にほん`): sau `日本`, `にほん`, `ニホン`, gợi ý tiếp tối đa `8` từ ghép phổ biến bắt đầu bằng `にほん*` (`日本語`, `日本人`, `日本料理`...).

#### B. Chế độ `JaScript.Katakana` (`:''` hoặc sau khi bấm `;` — Badge `ア`)

1. **Vị trí số 1 cố định:** Chuỗi **Katakana nguyên văn** (`kata`, ví dụ `:''konpyu-ta-` → `1 コンピューター`).
   - *Kế thừa nghĩa thông minh:* Nếu trong kết quả khớp chính xác từ điển có mục trùng bề mặt `kata` (ví dụ `コーヒー` có nghĩa `"cà phê"`), gán luôn `VietnameseGloss` đó vào ứng viên số 1!
2. **Tầng 2:** Các từ ngoại lai Katakana khớp chính xác và khớp tiền tố trong `JaDictionary` (`PosFlags & 8192 != 0`, ví dụ gõ `:''ko-hi-` gợi ý tiếp `コーヒー店`, `コーヒー豆`).
3. **Tầng 3:** Ứng viên Hiragana nguyên văn (`hira`) và các ứng viên Kanji khớp chính xác còn lại.

> **Bảo đảm hoạt động độc lập không cần từ điển:** Nếu không tìm thấy `dicts/ja/ja-kana.bin`, Tầng 1 & 3 trả về rỗng, danh sách ứng viên tự động còn `[hira; kata]` (ở chế độ `あ`) hoặc `[kata; hira]` (ở chế độ `ア`) — bộ gõ vẫn hoạt động trơn tru 100%!

---

### 4.3. Bảng chuyển trạng thái chi tiết cho nhánh Tiếng Nhật

| Trạng thái | Đầu vào (`KeyInput`) | Trạng thái mới | `EngineAction` trả về | Ghi chú |
|---|---|---|---|---|
| `PendingColon` | `WordBreak c` (`c = cfg.JapaneseTriggerChar && cfg.EnableJapanese`) | `JaTriggerReady (cfg.DefaultJapaneseScript, ":'")` | `UpdateComposition ":'"` | Nhánh mới cạnh `:` và `;` |
| `JaTriggerReady (s, ":'")` | `WordBreak '\''` | `JaTriggerReady (s.Flip(), ":''")` | `UpdateComposition ":''"` | Đổi sang ưu tiên Katakana |
| `JaTriggerReady (_, ":''")` | `WordBreak '\''` | `Idle` | `Commit ":'''"` | Thoát an toàn khi gõ `:'''` |
| `JaTriggerReady (s, pfx)` | `Char c` (`isAsciiLetter c`) | `JaCollecting session` | `UpdateComposition (formatJaPreview session)` | Chuyển sang Kana ngay từ chữ đầu |
| `JaTriggerReady (_, pfx)` | `Backspace` | Nếu `pfx = ":''"` → `JaTriggerReady (cfg.DefaultJapaneseScript, ":'")`<br>Nếu `pfx = ":'"` → `PendingColon` | `UpdateComposition ":'"` hoặc `":"` | Lùi từng bước |
| `JaTriggerReady (_, pfx)` | `Escape` / `Space` / Số / Dấu câu | `Idle` | `Commit` nguyên văn (+ ký tự) | Bảo vệ `:' `, `:'1` |
| `JaCollecting s` | `Char c` (`1..7`, khi `Candidates.Length > 0`) | `Idle` | `Commit chosen.PrimaryText` | Chốt nhanh ứng viên trên trang hiện tại |
| `JaCollecting s` | `Char c` (`isAsciiLetter c`) hoặc `WordBreak '-'` hoặc `WordBreak '\''` | `JaCollecting s'` | `UpdateComposition (formatJaPreview s')` | Nối vào `RawRomaji`, chuyển lại Kana & tra lại, `SelectedIndex = 0` |
| `JaCollecting s` | `WordBreak ';'` (khi `Candidates.Length > 0`) | `JaCollecting sFlipped` | `UpdateComposition (formatJaPreview sFlipped)` | **Lật tức thì `あ (Kanji/Hira) ↔ ア (Katakana)`** |
| `JaCollecting s` | `Backspace` | Nếu `RawRomaji.Length = 1` → `JaTriggerReady`<br>Ngược lại → xóa 1 ký tự `RawRomaji` cuối, tính lại Kana | `UpdateComposition` | Xóa từng ký tự Romaji (`Esc` luôn đúng nguyên văn) |
| `JaCollecting s` | `Tab` / `Shift+Tab` / `↑↓←→` | Dùng chung `CandidateNav` | `UpdateComposition` | Phân trang dọc 7 mục/trang |
| `JaCollecting s` | `WordBreak ' '` hoặc `'\r'`/`'\n'` | `Idle` | Nếu `Candidates > 0`: `Commit chosen.PrimaryText`<br>Nếu `= 0`: `Commit (s.TriggerPrefix + s.RawRomaji + trailing)` | Tiêu thụ `Space`/`Enter` giống `:;` và `::` |
| `JaCollecting s` | `Escape` | `Idle` | `Commit (s.TriggerPrefix + s.RawRomaji)` | Trả về đúng chuỗi Romaji gốc (vd `":'nihongo"`) |

---

## 5. Thiết Kế Giao Diện Avalonia Popup & Bảng Màu Ngữ Nghĩa Tiếng Nhật

### 5.1. Minh họa giao diện Popup (`CandidatePopupWindow.fs`)

#### Chế độ `:'` (`PopupMode = 3` — Kanji + Hiragana, Badge `あ`)
```text
 ┌────────────────────────────────────────────────────────────┐
 │ :'べんきょう                                        あ · 8 │
 │ ┃ 1  勉強       べんきょう   [HV miễn cưỡng]  học; học tập │
 │   2  べんきょう                                            │
 │   3  ベンキョウ                                            │
 │   4  勉強会     べんきょうかい [HV miễn cưỡng hội] buổi học│
 │   5  勉強中     べんきょうちゅう [HV miễn cưỡng trung] ... │
 ├────────────────────────────────────────────────────────────┤
 │ ↑↓/Tab · 1-7 · ←→ · ;                                 1/2  │
 └────────────────────────────────────────────────────────────┘
```

#### Chế độ `:''` (`PopupMode = 4` — Ưu tiên Katakana, Badge `ア`)
```text
 ┌────────────────────────────────────────────────────────────┐
 │ :''こーひー                                         ア · 5 │
 │ ┃ 1  コーヒー                             cà phê           │
 │   2  コーヒー店  こーひーてん             quán cà phê      │
 │   3  こーひー                                              │
 │   4  珈琲       こーひー     [HV gia phỉ] cà phê           │
 ├────────────────────────────────────────────────────────────┤
 │ ↑↓/Tab · 1-7 · ;                                           │
 └────────────────────────────────────────────────────────────┘
```

### 5.2. Bảng màu ngữ nghĩa toàn cục (Không trùng màu với Tiếng Trung)

Toàn bộ Phase 13 + Phase 14 tạo thành một hệ màu trực quan nhất quán: người dùng chỉ cần liếc mắt vào Popup là nhận biết ngay ngôn ngữ và chế độ chữ hiện tại:

| Chế độ / Thành phần | Màu chữ chính | Màu nền Badge / Chọn | Phông chữ bắt buộc | Ghi chú thiết kế |
|---|---|---|---|---|
| *(Trung — Giản thể `简`)* | `#0D5C3A` *(Xanh ngọc)* | `#E8F5EE` | `Microsoft YaHei UI` | Đã triển khai ở `014_01` |
| *(Trung — Phồn thể `繁`)* | `#9A4D0A` *(Hổ phách)* | `#FFF6E5` | `Microsoft JhengHei UI` | Đã triển khai ở `014_01` |
| **Nhật — Kanji/Hiragana (`あ`)** | **`#2B3F8C`** *(Chàm Indigo đậm)* | Badge `#EEF2FF`, dòng chọn `#F0F4FF`, thanh nhấn `#3B5BDB` | **`Yu Gothic UI, Meiryo UI, Noto Sans CJK JP`** | Chuẩn nét chữ Nhật (tránh lỗi Han Unification với phông Trung). |
| **Nhật — Katakana (`ア`)** | **`#6B2E7E`** *(Tím mận đậm)* | Badge `#F8EFFB`, dòng chọn `#FAF2FC`, thanh nhấn `#862E9C` | **`Yu Gothic UI, Meiryo UI, Noto Sans CJK JP`** | Tách biệt rõ với chế độ `あ` khi bấm `;`. |
| **Cách đọc Kana (Cột 2)** | **`#6B7280`** *(Xám trung tính)* | — | `Yu Gothic UI, Meiryo UI` (`12.5px`) | Tự động ẩn nếu `PrimaryText` đã là thuần Kana. |
| **Âm Hán Việt (`HV ...`)** | **`#7A8699`** *(Xám xanh nhạt)* | Viền/nền nhạt `#F1F5F9` cho nhãn nhỏ `HV` | `Inter, Segoe UI` (`11.5px`) | Màu nhạt có chủ đích để người dùng đọc tham khảo âm Hán, không nhầm thành nghĩa (`勉強` ≠ miễn cưỡng). |
| **Nghĩa tiếng Việt** | **`#4B5E78`** *(Xanh đá phiến)* | — | `Inter, Segoe UI` (`12.5px`) | Dùng chung màu "Tiếng Việt" trên toàn bộ sản phẩm. |

### 5.3. Quy ước truyền dữ liệu qua SharedMemory `_v2` (Không cần lên `_v3`!)

Giao thức `Local\BambooMintKey_CandidatePopup_v2` (`4096 bytes`) đã thiết kế ở `014_01` **đủ sức phục vụ nguyên vẹn cho tiếng Nhật mà không cần sửa cấu trúc bộ nhớ**:
- `PopupMode` (offset `48`): nhận thêm giá trị `3` (`JapaneseHiragana`) và `4` (`JapaneseKatakana`).
- `HeaderQuery`: truyền `":'にほんご"` hoặc `":''こーひー"`.
- Mỗi dòng ứng viên `<PrimaryText>\t<CounterpartText>\t<VietnameseGloss>`:
  - `PrimaryText` = bề mặt từ (`"勉強"`, `"コーヒー"`).
  - `CounterpartText` = cách đọc Hiragana nếu `PrimaryText` có chứa Kanji (`"べんきょう"`), ngược lại `""`.
  - `VietnameseGloss` = chuỗi `<han_viet>\x1f<gloss_vi>` (nếu có âm Hán Việt) hoặc `<gloss_vi>`. Khi `PopupMode` là `3` hoặc `4`, `CandidatePopupWindow.fs` tách theo ký tự `\x1f` (`'\u001F'`) để vẽ nhãn `HV <han_viet>` màu `#7A8699` đứng trước `<gloss_vi>` màu `#4B5E78`!

### 5.4. Đồng bộ cấu hình trong `BambooMintKey_SharedConfig_v1`

Sử dụng tiếp 2 byte trống tại offset `29..30` của vùng nhớ `SharedConfig_v1` (64 bytes):
- Offset `29`: `EnableJapanese` (`byte`, mặc định `1`)
- Offset `30`: `DefaultJapaneseScript` (`byte`, `0` = `KanjiHiragana`, `1` = `Katakana`)
- Nâng giá trị marker khởi tạo tại offset `28` hoặc dùng thêm marker riêng tại offset `31` (`0xA6`) để tương thích nóng với các tiến trình đang chạy.

---

## 6. Danh Sách Tệp Dự Kiến Tạo Mới / Chỉnh Sửa

| Thao tác | Đường dẫn | Nội dung |
|---|---|---|
| **Tạo mới** | `src/BambooMintKey.Core/Dictionary/CjkDictStore.fs` | Trình đọc mmap tổng quát cho cả `BMKZ` (Trung) và `BMKJ` (Nhật), hỗ trợ khóa UTF-8 và `PosFlags` |
| **Tạo mới** | `src/BambooMintKey.Core/Engine/CandidateNav.fs` | Logic điều hướng & phân trang 7 mục dùng chung cho `SymbolEngine`, `PinyinEngine`, `KanaEngine` |
| **Tạo mới** | `src/BambooMintKey.Core/Dictionary/RomajiKana.fs` | Bảng ~310 quy tắc Romaji → Hiragana/Katakana, xử lý `っ`, `ん`, `ー`, `n'` |
| **Tạo mới** | `src/BambooMintKey.Core/Dictionary/JaDictionary.fs` | Mở lười `dicts/ja/ja-kana.bin` (`BMKJ`), tra cứu chính xác & tiền tố theo khóa Hiragana |
| **Tạo mới** | `src/BambooMintKey.Core/Engine/KanaEngine.fs` | Máy trạng thái `:'` / `:''`, xếp hạng Kanji/Hiragana/Katakana, lật `;`, thoát an toàn |
| **Chỉnh sửa** | `src/BambooMintKey.Core/Dictionary/ZhDictionary.fs` | Chuyển sang gọi `CjkDictStore` dùng chung |
| **Chỉnh sửa** | `src/BambooMintKey.Core/Domain/SymbolTypes.fs` | Thêm `JaScript`, `JaSession`, `PopupMode` `3`/`4`, mở rộng `SymbolModeState` |
| **Chỉnh sửa** | `src/BambooMintKey.Core/Domain/EngineConfig.fs` | Thêm `EnableJapanese`, `JapaneseTriggerChar`, `DefaultJapaneseScript`, `MaxJapaneseCandidates` |
| **Chỉnh sửa** | `src/BambooMintKey.Core/Engine/SymbolEngine.fs` | Chuyển nhánh `PendingColon + JapaneseTriggerChar` sang `KanaEngine` |
| **Chỉnh sửa** | `src/BambooMintKey.NativeBridge/...` | Đồng bộ `EnableJapanese` & `DefaultJapaneseScript` qua `SharedMemoryManager` và `BridgeStateManager` |
| **Chỉnh sửa** | `src/BambooMintKey.UI/CandidatePopupWindow.fs` | Hỗ trợ `PopupMode = 3 | 4` (badge `あ`/`ア`, phông Nhật, tách màu `HV` và nghĩa Việt) |
| **Chỉnh sửa** | `src/BambooMintKey.UI/TsfBootstrapper.fs` & `.wapproj` | Đồng bộ và đóng gói `dicts\ja\ja-kana.bin` + `dicts\ja\LICENSE.txt` cùng cơ chế với `dicts\zh\` |
| **Tạo mới** | `tests/BambooMintKey.Core.Tests/RomajiKanaTests.fs` | Kiểm thử toàn bộ bảng Romaji, Hepburn/Kunrei, `っ`, `ん` (`nn`/`n'`/`nihon`/`kani`/`kan'i`), `ー`, chuỗi rác |
| **Tạo mới** | `tests/BambooMintKey.Core.Tests/JaDictionaryTests.fs` | Kiểm thử đọc `BMKJ` in-memory và trên file thật `dicts/ja/ja-kana.bin` |
| **Tạo mới** | `tests/BambooMintKey.Core.Tests/KanaEngineTests.fs` | Kiểm thử luồng `:'nihongo`, `:''ko-hi-`, phím `;`, fallback không từ điển, `Backspace`, `Esc` |

---

## 7. Kế Hoạch Kiểm Thử & Tiêu Chí Nghiệm Thu

1. **Kiểm thử bảng chuyển đổi Romaji → Kana (`RomajiKanaTests`):**
   - Khớp đồng nhất các cách viết tương đương: `shi = si = し`, `tsu = tu = つ`, `chi = ti = ち`, `fu = hu = ふ`, `ji = zi = じ`, `sha = sya = しゃ`, `cha = tya = cya = ちゃ`.
   - Ranh giới âm `ん`: `kani → かに`, `kan'i → かんい`, `kanni → かんに`, `kanji → かんじ`, `nihon` → `DisplayText = "にほn"` nhưng `LookupHiragana = "にほん"`.
   - Âm ngắt & âm ngoại lai: `kitte → きって`, `matcha → まっちゃ`, `ko-hi- → こーひー`, `fa → ふぁ`, `thi → てぃ`, `vu → ゔ`.
   - Từ chối chuỗi rác: `xyzq`, `bcdf` → `IsValidCandidate = false`.
2. **Kiểm thử Engine & Từ điển (`KanaEngineTests` & `JaDictionaryTests`):**
   - `:'nihongo` + `Space` → `"日本語"`, cột giải nghĩa có cả `HV nhật bản ngữ` và `tiếng Nhật`.
   - `:'benkyou` → `"勉強"` có `HV miễn cưỡng` nhưng nghĩa tiếng Việt là `"học; học tập"`.
   - `:'arigatou` → `"ありがとう"` đứng trên `"有難う"` nhờ xử lý cờ `uk`.
   - `:''ko-hi-` → `"コーヒー"` đứng số 1 kèm nghĩa `"cà phê"`; bấm `;` đảo qua lại mượt giữa `あ` và `ア`.
   - Chế độ không từ điển (`storeOpt = None`): `:'nihongo` vẫn trả về `[ "にほんご"; "ニホンゴ" ]` và chốt chuẩn xác.
   - `Esc` trên `:'Nihongo` trả về đúng nguyên văn `":'Nihongo"`; sau khi chốt tự trở về gõ Telex tiếng Việt bình thường.
3. **Kiểm thử an toàn NativeAOT:**
   - Mở rộng `SourceCodeAudit_SymbolCoreFiles_MustNotUseNativeAotUnsafePrintf` kiểm tra thêm toàn bộ các file F# mới (`CjkDictStore.fs`, `CandidateNav.fs`, `RomajiKana.fs`, `JaDictionary.fs`, `KanaEngine.fs`).
