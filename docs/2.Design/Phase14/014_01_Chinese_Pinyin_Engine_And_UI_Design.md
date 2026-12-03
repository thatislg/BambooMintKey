<!--
  BambooMintKey - Vietnamese Telex Input Method Editor for Windows
  Copyright (c) 2026 Dương Gia Long and LMO contributors
  SPDX-License-Identifier: MIT
-->

# 014_01 — Thiết Kế Chi Tiết: Engine Gõ Tiếng Trung Pinyin, Tách Âm Tiết & Popup Ứng Viên (`:;xuexi → 学习`)

**Mã tài liệu:** `014_01_Chinese_Pinyin_Engine_And_UI_Design`

**Giai đoạn:** Phase 14 — Gõ tiếng Trung (Giản thể / Phồn thể) không cần đổi bộ gõ

**Thuộc module:** `src/BambooMintKey.Core`, `src/BambooMintKey.NativeBridge`, `src/BambooMintKey.UI`, `tests/BambooMintKey.Core.Tests`

**Tài liệu liên quan:**
- [014_00_Chinese_Pinyin_Shortcode_Idea.md](./014_00_Chinese_Pinyin_Shortcode_Idea.md)
- [014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md](./014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md)
- [013_01_Symbol_Shortcode_Sample_Design.md](../Phase13/013_01_Symbol_Shortcode_Sample_Design.md)
- [013_03_Avalonia_Candidate_Popup_Design.md](../Phase13/013_03_Avalonia_Candidate_Popup_Design.md)
- [013_04_Symbol_Catalog_Design.md](../Phase13/013_04_Symbol_Catalog_Design.md)

**Trạng thái:** 📝 Bản thiết kế chi tiết — Chờ duyệt trước khi triển khai code.

---

## 1. Mục Tiêu Và Phạm Vi Thiết Kế

Tài liệu này cụ thể hóa ý tưởng trong `014_00` thành đặc tả kỹ thuật sẵn sàng triển khai cho phần **Engine xử lý Pinyin, thuật toán tách âm tiết, xếp hạng ứng viên Giản/Phồn, tích hợp TSF và nâng cấp Popup Avalonia**. Phần dữ liệu từ điển, bản quyền và cấu trúc file nhị phân `zh-pinyin.bin` được đặc tả riêng tại [014_02](./014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md).

### 1.1. Mục tiêu kỹ thuật cốt lõi

1. **Chèn chữ Hán mượt giữa câu tiếng Việt:** Gõ `:;xuexi` + `Space` → `学习`, tự động trở về chế độ Telex ngay sau khi chốt, không cần đổi bộ gõ hệ điều hành (`Win + Space`).
2. **Hỗ trợ song song Giản thể, Phồn thể & Nghĩa tiếng Việt phân biệt bằng màu sắc:**
   - `:;` kích hoạt chế độ mặc định (`DefaultChineseScript`, mặc định `Simplified`).
   - `:;;` kích hoạt chế độ đối ứng (`Traditional`).
   - Bấm `;` ngay khi Popup đang mở để lật tức thì toàn bộ danh sách `Giản ↔ Phồn` mà không mất chuỗi Pinyin đang gõ.
   - Popup hiển thị đầy đủ **Chữ chính + Chữ đối ứng + Nghĩa tiếng Việt rút gọn** (`学习   學習 · học tập`), trong đó **Giản thể, Phồn thể và Tiếng Việt mang 3 màu sắc ngữ nghĩa riêng biệt** để người dùng nhận diện hệ chữ và nghĩa trong tích tắc.
3. **Không ảnh hưởng hiệu năng gõ tiếng Việt:**
   - Toàn bộ logic nằm trong `BambooMintKey.Core` (F# thuần, NativeAOT-safe).
   - Khi chưa từng gõ `:;`, từ điển tiếng Trung tốn **0 byte RAM** trên tiến trình ứng dụng.
   - Khi `EnableChinesePinyin = false`, nhánh kiểm tra bị bỏ qua với chi phí `O(1)`.

### 1.2. Phân định phạm vi theo bước triển khai

| Hạng mục | Bước 1 (MVP) | Bước 2 (Hoàn thiện trải nghiệm) | Ngoài phạm vi Phase 14 |
|---|---|---|---|
| Chuỗi kích hoạt `:;` / `:;;` ở đầu từ | ✅ Có | — | Gõ Pinyin có số thanh (`ni3hao3`) |
| Bảng ~413 âm tiết chuẩn + tách âm tiết đa phương án | ✅ Có (`xuexiao`, `xi'an`, `fangan`) | Gõ tắt phụ âm đầu (`:;xx → 学习`) | Gõ mờ (Fuzzy Pinyin `zh/z`, `in/ing`) |
| Tra cứu mmap `zh-pinyin.bin` + xếp hạng trọng số | ✅ Có | — | Mô hình ngôn ngữ N-gram cả câu dài |
| Chốt ứng viên | ✅ Chốt toàn cụm (Full commit) | ✅ Chốt từng phần (Partial commit) | Học tần suất thói quen người dùng |
| Lật nhanh Giản ↔ Phồn | ✅ Tiền tố `:;`/`:;;` + phím `;` trong phiên | Tab cài đặt "Tiếng Trung" trong GUI | Chú âm (Bopomofo), Thương Hiệt |
| Hiển thị ứng viên | ✅ Inline Preview + Avalonia Popup `_v2` (3 màu Giản / Phồn / nghĩa Việt) | Đa nền tảng Fcitx5 / macOS IMK | Tra ngược bằng âm Hán Việt (`:;hoctap`) |

---

## 2. Kiến Trúc Tổng Thể Và Luồng Tương Tác

Phase 14 mở rộng trực tiếp từ khung `SymbolEngine` và `CandidatePopupWindow` của Phase 13 thay vì tạo một đường ống song song mới.

```mermaid
flowchart TD
    A["Phím bấm từ OS (TSF KeyEventSinkImpl)"] --> B["BridgeStateManager"]
    B --> C["TelexEngine.processKey"]
    C --> D{"SymbolState != Idle hoặc gặp ':' đầu từ?"}
    D -- "Không" --> E["Luồng Telex tiếng Việt (không đổi)"]
    D -- "Có" --> F["SymbolEngine.processKey"]
    F -- "PendingColon + ':'" --> G["Chế độ Ký hiệu Phase 13 (::mui)"]
    F -- "PendingColon + ';'" --> H["PinyinEngine.processKey (:;xuexi)"]
    H --> I["PinyinSyllables.segment (Tách âm tiết DAG)"]
    I --> J["ZhDictionary.lookup (mmap zh-pinyin.bin)"]
    J --> H
    H --> K["EngineAction + CandidatePage (Mode = 1|2)"]
    K --> L["TSF SetText (':;xue\\'xi') + SharedMemory _v2"]
    L --> M["BambooMintKey.UI: CandidatePopupWindow (简/繁)"]
```

---

## 3. Thiết Kế Trải Nghiệm Người Dùng & Quy Tắc Gõ

### 3.1. Kích hoạt, chọn chế độ chữ và thoát an toàn

| Tình huống gõ | Kết quả hiển thị / hành vi | Giải thích |
|---|---|---|
| `:;xuexi` + `Space` | Chốt `"学习"` | Chế độ mặc định (`Simplified`) |
| `:;;xuexi` + `Space` | Chốt `"學習"` | Tiền tố `:;;` đảo sang chế độ đối ứng (`Traditional`) |
| `:;fa` → bấm `;` → chọn `2` | Popup lật từ `1 发 (發 / 髮)` sang `1 發 (发), 2 髮 (发)` → chốt `"髮"` | Phím `;` lật trực tiếp `Giản ↔ Phồn` trong phiên đang mở |
| `:;xi'an` + `Space` | Chốt `"西安"` | Dấu `'` ép ranh giới âm tiết, tách khỏi `xian` (`先`) |
| `:;nv'er` hoặc `:;nver` | Hiện `1 女儿   女兒` | Quy ước chuẩn `v` = `ü`; hỗ trợ cả `xve` → `xue` |
| `a:;xuexi` / `color:;` | Không kích hoạt, gõ bình thường | `CanStartSymbolTrigger = false` (không ở đầu từ) |
| `:; ` / `:;1` / `:;; ` | Chốt nguyên văn `":; "`, `":;1"`, `":;; "` | Sau `:;`/`:;;` phải là chữ cái `a–z` |
| `:;abcxyz` + `Space` | Không hiện popup, chốt `":;abcxyz "` | Không tách được thành âm tiết Pinyin hợp lệ |
| `:;xuexi` + `Esc` | Chốt nguyên văn `":;xuexi"` | Hủy an toàn, giữ đúng chuỗi người dùng đã gõ |

### 3.2. Hiển thị Composition và Avalonia Popup

#### 1. Khi `BambooMintKey.UI` đang chạy (Chế độ chuẩn có Popup)
- **Trong ô soạn thảo (TSF Composition):** hiển thị gọn tiền tố kèm **chuỗi Pinyin đã tách âm tiết bằng `'`** để người dùng nhận biết ngay bộ gõ đang hiểu ranh giới âm tiết như thế nào:
  - Ví dụ gõ `:;xuexiao` → composition hiện `:;xue'xiao`.
  - Ví dụ gõ `:;;nihao` → composition hiện `:;;ni'hao`.
  - Nếu người dùng đã tự gõ `'`, không chèn trùng `''`.
- **Trên cửa sổ Avalonia Popup (`CandidatePopupWindow`) — Hiển thị 3 thành phần với màu sắc phân biệt:**

```text
 ┌──────────────────────────────────────────────────┐
 │ :;xue'xi                                  简 · 9 │
 │ ┃ 1  学习     學習     học tập; học              │  ◄ [Xanh ngọc]  [Hổ phách]  [Xanh xám]
 │   2  学       學       học; môn học              │
 │   3  雪                tuyết                     │  ◄ Giản == Phồn: ẩn cột đối ứng
 │   4  血                máu; huyết                │
 │   5  学校     學校     trường học                │
 │   6  学期     學期     học kỳ                    │
 │   7  削                gọt; cắt                  │
 ├──────────────────────────────────────────────────┤
 │ ↑↓/Tab · 1-7 · ←→ · ;                       1/2  │
 └──────────────────────────────────────────────────┘
```

#### Quy ước bảng màu ngữ nghĩa (Semantic Color Coding)

Thay vì tô màu theo vị trí cột cố định, **màu sắc gắn liền với bản chất ngôn ngữ/văn tự** (Giản thể luôn một màu, Phồn thể luôn một màu, Tiếng Việt luôn một màu — kể cả khi người dùng bấm `;` lật Giản ↔ Phồn):

| Thành phần | Màu chữ chính (Cột 1) | Màu khi ở cột phụ | Màu nền Badge Header | Ý nghĩa thị giác & Độ tương phản |
|---|---|---|---|---|
| **Chữ Giản thể (`简`)** | **`#0D5C3A`** *(Xanh ngọc rừng đậm)* | **`#1B7A50`** *(Xanh ngọc dịu)* | Nền `#E8F5EE`, chữ `#0D5C3A` | Đồng bộ nhận diện xanh BambooMintKey; tương phản `> 7.5:1` trên cả nền trắng `#FCFCFD` và nền dòng đang chọn `#E8F5EE`. |
| **Chữ Phồn thể (`繁`)** | **`#9A4D0A`** *(Nâu hổ phách đậm)* | **`#B35E14`** *(Hổ phách ấm)* | Nền `#FFF6E5`, chữ `#9A4D0A` | Tông hổ phách cổ điển tách biệt hoàn toàn khỏi màu xanh Giản thể; kể cả chữ giống nhau (`你好`, `雪`) nhìn màu chữ là biết ngay đang ở chế độ Phồn hay Giản. |
| **Nghĩa tiếng Việt** | — | **`#4B5E78`** *(Xanh đá phiến)* | — | Tông trung tính mát, dễ đọc chữ Quốc ngữ có dấu nhưng không lấn át mặt chữ Hán. |
| **Ký hiệu Phase 13 (`::`)** | **`#1F2328`** *(Đen mực chuẩn)* | **`#4B5E78`** *(Nhãn mô tả Việt)* | — | Giữ nguyên giao diện chuẩn của chế độ gõ ký hiệu. |

#### 2. Khi `BambooMintKey.UI` không chạy (Fallback Inline Preview)
- Kế thừa cơ chế an toàn của Phase 13:
  - `0` ứng viên: `:;abcxyz`
  - `1` ứng viên: `:;ni'hao 你好`
  - `> 1` ứng viên: `:;xue'xi 学习 (1/9)`

---

## 4. Thiết Kế Chi Tiết `BambooMintKey.Core` (F#)

### 4.1. Mở rộng `Domain/SymbolTypes.fs` và `Domain/EngineConfig.fs`

#### `Domain/SymbolTypes.fs`

Mở rộng kiểu dữ liệu dùng chung cho cả Ký hiệu (`::`) và Tiếng Trung (`:;`) để không nhân đôi đường truyền ra `NativeBridge` và `UI`:

```fsharp
namespace BambooMintKey.Core.Domain

/// Chế độ chữ Hán đầu ra.
[<Struct; RequireQualifiedAccess>]
type ZhScript =
    | Simplified
    | Traditional
    member this.Flip() =
        match this with
        | Simplified -> Traditional
        | Traditional -> Simplified

/// Nhãn chế độ hiển thị trên header của cửa sổ Popup.
[<Struct; RequireQualifiedAccess>]
type CandidatePopupMode =
    | Symbol = 0
    | ChineseSimplified = 1
    | ChineseTraditional = 2

/// Một mục ứng viên hiển thị trên Popup (dùng chung cho Ký hiệu Phase 13 v2 và Tiếng Trung Phase 14).
[<Struct>]
type CandidateItem = {
    /// Chuỗi chính sẽ được commit khi người dùng chọn (vd: "→", "学习", "學習").
    PrimaryText: string
    /// Chữ Hán đối ứng (vd: "學習" khi đang gõ Giản thể, "学习" khi đang gõ Phồn thể; "" nếu giống nhau hoặc ở chế độ Ký hiệu).
    CounterpartText: string
    /// Nghĩa tiếng Việt rút gọn (vd: "học tập; học") hoặc nhãn mô tả ký hiệu Phase 13 (vd: "thuận nghịch").
    VietnameseGloss: string
}

/// Một ứng viên chữ Hán trong phiên Pinyin (kèm thông tin phục vụ xếp hạng và partial commit ở Bước 2).
type ZhCandidate = {
    PrimaryText: string
    CounterpartText: string
    VietnameseGloss: string
    /// Số âm tiết từ đầu câu truy vấn mà ứng viên này tiêu thụ (dùng cho chốt từng phần Bước 2).
    MatchedSyllables: int
    /// Độ dài ký tự trong RawQuery tương ứng với phần đã khớp.
    ConsumedRawLength: int
}

/// Phiên gõ Pinyin đang hoạt động sau ":;" hoặc ":;;".
type ZhSession = {
    /// Tiền tố kích hoạt người dùng đã gõ (":;" hoặc ":;;") để Esc trả lại nguyên văn.
    TriggerPrefix: string
    /// Chế độ chữ hiện tại (có thể đảo trực tiếp bằng phím ';').
    Script: ZhScript
    /// Chuỗi thô người dùng gõ sau tiền tố (chỉ gồm a-z, A-Z và dấu nháy đơn ').
    RawQuery: string
    /// Chuỗi Pinyin đã tách âm tiết tốt nhất để hiển thị (vd: "xue'xi"). Rỗng nếu không hợp lệ.
    SegmentedDisplay: string
    /// Danh sách ứng viên đã xếp hạng và khử trùng lặp theo Script.
    Candidates: ZhCandidate array
    /// Chỉ số ứng viên đang chọn (0-based).
    SelectedIndex: int
}

/// Trang ứng viên (tối đa 7 mục/trang) gửi sang cửa sổ Popup.
type CandidatePage = {
    Mode: CandidatePopupMode
    Items: CandidateItem array
    SelectedInPage: int
    PageIndex: int
    TotalPages: int
    TotalCount: int
    /// Chuỗi hiển thị ở pill góc trái header (vd: "::mui" hoặc ":;xue'xi").
    HeaderQuery: string
}

/// Máy trạng thái hợp nhất cho bộ lệnh bắt đầu bằng ':'.
[<RequireQualifiedAccess>]
type SymbolModeState =
    | Idle
    | PendingColon
    // Nhánh Phase 13 (::)
    | TriggerReady
    | Collecting of SymbolSession
    // Nhánh Phase 14 (:; / :;;)
    | ZhTriggerReady of script: ZhScript * triggerPrefix: string
    | ZhCollecting of ZhSession
```

#### `Domain/EngineConfig.fs`

Bổ sung cấu hình tiếng Trung (tương thích mặc định an toàn):

```fsharp
type EngineConfig = {
    // ... các trường hiện có ...
    EnableSymbolShortcode: bool
    /// Bật/tắt chế độ gõ chữ Hán bằng Pinyin ":;" (Phase 14). Mặc định: true.
    EnableChinesePinyin: bool
    /// Chế độ chữ mặc định khi gõ ":;" (Simplified hoặc Traditional). Mặc định: Simplified.
    DefaultChineseScript: ZhScript
    /// Số lượng ứng viên tiếng Trung tối đa trả về cho mỗi truy vấn. Mặc định: 63 (9 trang × 7).
    MaxChineseCandidates: int
}
```

---

### 4.2. Module mới: `Dictionary/PinyinSyllables.fs` (Bảng Âm Tiết & Thuật Toán Tách DAG)

#### 1. Bảng âm tiết chuẩn (~413 âm tiết không thanh điệu)
- Lưu dưới dạng mảng chuỗi hằng đã sắp xếp (`string array`) và cấu trúc tra cứu nhanh (`FrozenSet<string>` cho khớp hoàn chỉnh + mảng tiền tố hợp lệ `ValidPrefixes: FrozenSet<string>`).
- Bao phủ toàn bộ ~410 âm tiết Hán ngữ Bính âm chuẩn (`a`, `ai`, `an`, `ang`, `ao`, ..., `zhuang`, `zhui`, `zhun`, `zhuo`, `zi`, `zong`, `zou`, `zu`, `zuan`, `zui`, `zun`, `zuo`) cộng với 4 âm tiết có `ü` viết bằng `v`: **`nv` (`女`), `lv` (`绿`), `nve` (`虐`), `lve` (`略`)**.

#### 2. Quy tắc chuẩn hóa Pinyin đầu vào (`normalizePinyinInput`)
1. Chuyển toàn bộ chữ cái về chữ thường (`ToLowerInvariant`).
2. Chuẩn hóa thói quen gõ `v` sau `j, q, x, y` (rất phổ biến ở người học tiếng Trung):
   - Trong Hán ngữ Bính âm, `ü` đi sau `j, q, x, y` luôn bỏ hai dấu chấm và viết là `u` (`ju`, `qu`, `xu`, `yu`, `juan`, `quan`, `xuan`, `yuan`, `jue`, `que`, `xue`, `yue`, `jun`, `qun`, `xun`, `yun`).
   - Nếu người dùng gõ `jv`, `qv`, `xv`, `yv`, `xve`, `lve`...: tự động đổi `v → u` **chỉ khi đứng ngay sau `j`, `q`, `x`, `y`**; giữ nguyên `v` khi đứng sau `n`, `l` (`nv`, `lv`, `nve`, `lve`).

#### 3. Thuật toán tách âm tiết đa phương án (`segment: string -> SegmentationPath list`)

Một chuỗi Pinyin không dấu cách thường có nhập nhằng ranh giới âm tiết:
- `xian` → `["xian"]` (`先`) hoặc `["xi"; "an"]` (`西安`).
- `fangan` → `["fang"; "an"]` (`方案`) hoặc `["fan"; "gan"]` (`反感`).
- `changan` → `["chang"; "an"]` (`长安`) hoặc `["chan"; "gan"]`.

Nếu chỉ dùng thuật toán tham lam trái-sang-phải (greedy longest-match), `changan` hay `fangan` sẽ bỏ sót từ đúng khi âm tiết đầu tham lam lấy mất phụ âm `g` của âm tiết sau. Vì chiều dài chuỗi Pinyin gõ một lần rất ngắn (giới hạn `MaxRawQueryLen = 32`), ta dùng **Quy hoạch động trên DAG ranh giới âm tiết**:

```fsharp
type SyllableToken = {
    Text: string
    RawStart: int
    RawEnd: int
    IsComplete: bool   // true = âm tiết hoàn chỉnh; false = tiền tố âm tiết đang gõ dở (chỉ hợp lệ ở cuối chuỗi)
}

type SegmentationPath = {
    Tokens: SyllableToken array
    /// Điểm phạt cấu trúc (càng nhỏ càng ưu tiên):
    /// +100 cho mỗi âm tiết (ưu tiên ít âm tiết hơn: "xian" < "xi'an"),
    /// +30 nếu âm tiết cuối là tiền tố chưa hoàn chỉnh ("xue'x").
    StructuralPenalty: int
}
```

**Các bước thực thi:**
1. **Kiểm tra độ dài & ký tự:** Chỉ nhận `a–z` và `'`. Không chấp nhận `'` ở đầu hoặc `''` liên tiếp (nếu người dùng gõ `'` ở cuối như `:;xi'`, coi là ranh giới chờ âm tiết tiếp theo).
2. **Chia đoạn theo dấu `'` tường minh:** Mọi dấu `'` do người dùng gõ là ranh giới cứng bắt buộc.
3. **Tìm đường đi trên từng đoạn:**
   - Tại vị trí `i` (0 ≤ `i` < `len`), thử độ dài âm tiết `L` từ `min 6 (len - i)` xuống `1`:
     - Nếu `i + L < len` (không phải cuối chuỗi tổng): `sub` **bắt buộc** thuộc `ValidSyllables` (`IsComplete = true`).
     - Nếu `i + L = len` (cuối chuỗi tổng): `sub` thuộc `ValidSyllables` (`IsComplete = true`) **hoặc** thuộc `ValidPrefixes` (`IsComplete = false`, ví dụ `zh`, `ch`, `sh`, `x`, `xi`...).
4. **Chọn Top `K = 4` cách tách tốt nhất:**
   - Sắp xếp theo `StructuralPenalty` tăng dần; nếu bằng nhau (như `["fang"; "an"]` vs `["fan"; "gan"]`), ưu tiên cách tách có khớp cụm từ trọng số cao hơn trong `ZhDictionary` (tie-breaker bằng tra cứu `O(log N)` trên bảng khóa).
   - Nếu không tồn tại đường đi nào phủ hết chuỗi → trả về `[]` (Pinyin không hợp lệ → thoát an toàn).

---

### 4.3. Chiến lược Tra cứu & Xếp hạng Ứng viên (`PinyinEngine.rankCandidates`)

Với danh sách `paths` (`1..4` cách tách tốt nhất) từ `PinyinSyllables.segment`, engine tổng hợp ứng viên theo **3 tầng ưu tiên**:

| Tầng | Mô tả | Ví dụ với `:;xuexi` | Ví dụ với `:;xuex` (âm cuối dở) |
|---|---|---|---|
| **Tầng 1: Khớp toàn chuỗi (Full Match)** | Khớp toàn bộ các âm tiết trong `paths` (trên mọi cách tách hợp lệ để cả `方案` và `反感` cùng xuất hiện khi gõ `fangan`). Sắp theo `Weight` giảm dần. | Khóa `"xue'xi"` → `学习`, `血洗`... | Khóa 2 âm tiết có tiền tố `"xue'x*"` → `学习` (`xue'xi`), `学校` (`xue'xiao`), `血型` (`xue'xing`)... |
| **Tầng 2: Gợi ý mở rộng cụm từ (Prefix Phrase)** | Khi âm cuối đã hoàn chỉnh và Tầng 1 ít kết quả, lấy tối đa `5` cụm dài hơn có tiền tố `"<key>'"` trọng số cao nhất. | `"xue'xi'*"` → `学习班` | *(Bỏ qua vì Tầng 1 đã quét tiền tố)* |
| **Tầng 3: Ứng viên âm tiết đầu (Leading Partial / Single Char)** | Khi chuỗi có `≥ 2` âm tiết, bổ sung các cụm ngắn hơn / chữ đơn của âm tiết đầu tiên (`s_1`) để luôn có phương án dự phòng nếu từ ghép không có trong từ điển. | Khóa `"xue"` → `学`, `雪`, `血`, `削`... | Khóa `"xue"` → `学`, `雪`, `血`... |

#### Quy tắc Ánh xạ Giản thể / Phồn thể / Nghĩa tiếng Việt & Khử trùng lặp (`projectByScript`)

Từ các bản ghi thô `(Simp, TradOrEmpty, GlossVi, Weight)` đọc từ `ZhDictionary` (trong đó `Trad = if TradOrEmpty = "" then Simp else TradOrEmpty`):

1. **Khi `Script = ZhScript.Simplified`:**
   - `PrimaryText = Simp`.
   - Gom nhóm các bản ghi trùng `Simp` (giữ vị trí xuất hiện đầu tiên có `Weight` cao nhất).
   - `CounterpartText`: thu thập các biến thể `Trad` khác `Simp` của từ đó (tối đa 2 biến thể phổ biến nhất ngăn cách bởi `" / "`).
   - `VietnameseGloss`: nếu chỉ có 1 bản ghi thì giữ nguyên `GlossVi`; nếu gộp nhiều biến thể (như `发` có `發` và `髮`) thì ghép nét nghĩa đầu của tối đa 2 biến thể ngăn cách bởi `" / "` (cắt gọn `<= 38` ký tự).
     - Ví dụ chữ `发`: gộp `(发, 發, "phát; gửi đi", 56200)` và `(发, 髮, "tóc", 44800)` → `PrimaryText = "发"`, `CounterpartText = "發 / 髮"`, `VietnameseGloss = "phát; gửi đi / tóc"`.
     - Ví dụ từ `你好`: `(你好, "", "xin chào", 61200)` → `PrimaryText = "你好"`, `CounterpartText = ""`, `VietnameseGloss = "xin chào"`.
2. **Khi `Script = ZhScript.Traditional`:**
   - `PrimaryText = Trad`.
   - Giữ riêng từng biến thể `Trad` khác nhau kèm nghĩa tiếng Việt riêng của biến thể đó để người dùng chọn chính xác chữ:
     - Dòng 1: `PrimaryText = "發"`, `CounterpartText = "发"`, `VietnameseGloss = "phát; gửi đi"`
     - Dòng 2: `PrimaryText = "髮"`, `CounterpartText = "发"`, `VietnameseGloss = "tóc"`
   - Khử trùng lặp theo `PrimaryText`.
3. Cắt danh sách kết quả theo `config.MaxChineseCandidates` (mặc định `63`).

---

### 4.4. Máy Trạng Thái Chi Tiết (`PinyinEngine.fs` & `SymbolEngine.fs`)

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> PendingColon : ":" (đầu từ)
    PendingColon --> TriggerReady : ":" (Phase 13 Symbol)
    PendingColon --> ZhTriggerReady_Def : ";" (EnableChinesePinyin=true)

    ZhTriggerReady_Def --> ZhTriggerReady_Alt : ";" (đảo Default <-> Alt, ":;;")
    ZhTriggerReady_Alt --> Idle : ";" (commit ":;;;")
    ZhTriggerReady_Def --> ZhCollecting : Chữ cái a-z / A-Z
    ZhTriggerReady_Alt --> ZhCollecting : Chữ cái a-z / A-Z
    ZhTriggerReady_Alt --> ZhTriggerReady_Def : Backspace (về ":;")
    ZhTriggerReady_Def --> PendingColon : Backspace (về ":")
    ZhTriggerReady_Def --> Idle : Space / Số / Dấu câu / Esc (commit nguyên văn)

    ZhCollecting --> ZhCollecting : a-z / "'" (tách âm tiết + tra lại, idx=0)
    ZhCollecting --> ZhCollecting : ";" (khi Candidates > 0 -> lật Giản/Phồn ngay tại chỗ!)
    ZhCollecting --> ZhCollecting : ↑↓ / ←→ / Tab / Shift+Tab (di chuyển chọn)
    ZhCollecting --> ZhCollecting : Backspace (RawQuery.Length > 1)
    ZhCollecting --> ZhTriggerReady_Def : Backspace (RawQuery.Length == 1)
    ZhCollecting --> Idle : 1-7 / Space / Enter (Candidates > 0 -> commit chữ Hán)
    ZhCollecting --> Idle : Space / Enter / Dấu câu (Candidates == 0 -> commit nguyên văn)
    ZhCollecting --> Idle : Esc (commit TriggerPrefix + RawQuery)
```

#### Bảng chuyển trạng thái chi tiết cho nhánh Tiếng Trung

| Trạng thái | Đầu vào (`KeyInput`) | Trạng thái mới | `EngineAction` trả về | Ghi chú |
|---|---|---|---|---|
| `PendingColon` | `WordBreak ';'` (`EnableChinesePinyin = true`) | `ZhTriggerReady (cfg.DefaultChineseScript, ":;")` | `UpdateComposition ":;"` | Kích hoạt nhánh tiếng Trung |
| `ZhTriggerReady (s, ":;")` | `WordBreak ';'` | `ZhTriggerReady (s.Flip(), ":;;")` | `UpdateComposition ":;;"` | Đổi sang chế độ chữ đối ứng |
| `ZhTriggerReady (_, ":;;")` | `WordBreak ';'` | `Idle` | `Commit ":;;;"` | Thoát an toàn khi gõ `:;;;` |
| `ZhTriggerReady (s, pfx)` | `Char c` (`isAsciiLetter c`) | `ZhCollecting session` | `UpdateComposition (formatZhPreview session)` | Tạm ngừng Telex, bắt đầu tách Pinyin |
| `ZhTriggerReady (_, pfx)` | `Backspace` | Nếu `pfx = ":;;"` → `ZhTriggerReady (cfg.DefaultChineseScript, ":;")`<br>Nếu `pfx = ":;"` → `PendingColon` | `UpdateComposition ":;"` hoặc `":"` | Lùi từng ký tự mượt mà |
| `ZhTriggerReady (_, pfx)` | `Escape` | `Idle` | `Commit pfx` | Hủy an toàn |
| `ZhTriggerReady (_, pfx)` | `Char c` (khác chữ cái) / `WordBreak c` / `Tab _` | `Idle` | `Commit (pfx + trailing)` | Bảo vệ `:; `, `:;1` |
| `ZhCollecting s` | `Char c` (`1..7`, khi `Candidates.Length > 0`) | `Idle` *(Bước 1)* | `Commit chosen.PrimaryText` | Nếu số lớn hơn số mục trên trang hiện tại → giữ nguyên phiên |
| `ZhCollecting s` | `Char c` (`isAsciiLetter c`) hoặc `WordBreak '\''` | `ZhCollecting s'` | `UpdateComposition (formatZhPreview s')` | Nối ký tự vào `RawQuery`, tách âm tiết & tra lại, `SelectedIndex = 0` |
| `ZhCollecting s` | `WordBreak ';'` (khi `Candidates.Length > 0`) | `ZhCollecting sFlipped` | `UpdateComposition (formatZhPreview sFlipped)` | **Lật nhanh `Simplified ↔ Traditional`**, giữ nguyên trang/chỉ số tương ứng nếu có |
| `ZhCollecting s` | `Backspace` | Nếu `RawQuery.Length = 1` → `ZhTriggerReady (s.Script, s.TriggerPrefix)`<br>Ngược lại → `ZhCollecting sTrimmed` | `UpdateComposition` | Cắt ký tự cuối và tra lại |
| `ZhCollecting s` | `Tab isShift` / `ArrowUp` / `ArrowDown` / `ArrowLeft` / `ArrowRight` | Như `SymbolEngine.Collecting` | `UpdateComposition` | Dùng chung 100% logic phân trang 7 mục của Phase 13 |
| `ZhCollecting s` | `WordBreak ' '` hoặc `'\r'`/`'\n'` | `Idle` | Nếu `Candidates.Length > 0`: `Commit chosen.PrimaryText`<br>Nếu `= 0`: `Commit (s.TriggerPrefix + s.RawQuery + trailing)` | Khi chốt chữ Hán, tiêu thụ `Space`/`Enter` (không chèn khoảng trắng thừa) |
| `ZhCollecting s` | `WordBreak c` (dấu câu khác) / `Char c` (số `0, 8, 9` hoặc khi `Candidates = 0`) | `Idle` | `Commit (s.TriggerPrefix + s.RawQuery + string c)` | Thoát an toàn |
| `ZhCollecting s` | `Escape` | `Idle` | `Commit (s.TriggerPrefix + s.RawQuery)` | Hủy an toàn, trả nguyên văn |

> **Thiết kế sẵn cho Bước 2 (Chốt từng phần — Partial Commit):**
> `ZhCandidate` đã lưu sẵn `ConsumedRawLength`. Ở Bước 2, khi `chosen.ConsumedRawLength < s.RawQuery.Length` (ví dụ gõ `:;xuexiao` nhưng bấm số `2` chọn chữ đơn `学` có `ConsumedRawLength = 3`), thay vì về `Idle`, engine phát hành hành động kép hoặc chốt `"学"` vào đầu và tái khởi tạo `ZhCollecting` cho phần còn lại `"xiao"` (`:;xiao`). Ở Bước 1 (MVP), mọi thao tác chọn đều chốt và về `Idle` để giữ `TextEditSession` của TSF đơn giản tuyệt đối.

---

## 5. Nâng Cấp Giao Thức SharedMemory `_v2` Và Avalonia Popup

### 5.1. Định dạng SharedMemory `Local\BambooMintKey_CandidatePopup_v2` (4096 bytes)

Nâng cấp từ `_v1` (1024 bytes) lên `_v2` (**4096 bytes** = đúng 1 trang nhớ vật lý 4 KB của Windows, không tốn thêm trang RAM nào so với 1024 bytes nhưng tăng gấp 4 lần không gian bộ đệm) để truyền đầy đủ 3 trường `PrimaryText`, `CounterpartText` và `VietnameseGloss` tiếng Việt UTF-8:

- **File Mapping:** `Local\BambooMintKey_CandidatePopup_v2` (`4096` bytes, `UniversalSddl`)
- **Named Event:** `Local\BambooMintKey_CandidatePopupEvent_v2` (AutoReset)

| Offset | Kiểu | Trường | Ý nghĩa |
|---|---|---|---|
| `0` | `int32` | `Sequence` | Số thứ tự tăng dần mỗi lần cập nhật (ghi payload trước, ghi `Sequence` volatile sau cùng) |
| `4` | `int32` | `Visible` | `1` = hiện popup, `0` = ẩn popup |
| `8..23` | `4 × int32` | `AnchorLeft/Top/Right/Bottom` | Tọa độ màn hình (physical px) |
| `24` | `int32` | `SelectedInPage` | Chỉ số đang chọn trên trang (`0..6`) |
| `28` | `int32` | `PageIndex` | Chỉ số trang hiện tại (0-based) |
| `32` | `int32` | `TotalPages` | Tổng số trang (`>= 1`) |
| `36` | `int32` | `TotalCount` | Tổng số ứng viên khớp |
| `40` | `int32` | `ItemCount` | Số ứng viên trên trang (`0..7`) |
| `44` | `int32` | `HasCaretAnchor` | `1` = từ `GetGUIThreadInfo`, `0` = từ `GetCursorPos` |
| `48` | `int32` | `PopupMode` | `0` = Symbol (`::`), `1` = Chinese Simplified (`简`), `2` = Chinese Traditional (`繁`) |
| `52` | `int32` | `PayloadByteLen` | Độ dài UTF-8 của payload (`<= 4040`) |
| `56..4095` | `byte[4040]` | `PayloadUtf8` | Dòng 0 = `HeaderQuery` (vd `:;xue'xi`).<br>Dòng `1..ItemCount` = `<PrimaryText>\t<CounterpartText>\t<VietnameseGloss>` (ngăn cách dòng bằng `\n`). |

**Kiểm tra dung lượng xấu nhất:**
- 7 ứng viên × (24B chữ chính + 1B `\t` + 24B chữ đối ứng + 1B `\t` + 90B nghĩa tiếng Việt UTF-8 + 1B `\n`) + 40B `HeaderQuery` ≈ `1.027 bytes` ≪ `4.040 bytes`. Không bao giờ tràn bộ đệm.

### 5.2. Cập nhật giao diện `CandidatePopupWindow.fs` (`BambooMintKey.UI`)

1. **Header Badge (`简` / `繁`) đồng bộ màu chữ:**
   - Thêm một pill nhỏ bên phải header (cạnh `headerCountText`), hiển thị khi `PopupMode` là `1` hoặc `2`:
     - `PopupMode = 1` (`Simplified`): nhãn `"简"`, nền `#E8F5EE`, chữ `#0D5C3A` (xanh ngọc đậm).
     - `PopupMode = 2` (`Traditional`): nhãn `"繁"`, nền `#FFF6E5`, chữ `#9A4D0A` (nâu hổ phách đậm).
2. **Bố cục dòng 5 cột với 3 màu ngữ nghĩa riêng biệt (`buildRow`):**
   - Cột 0 (`6px`): thanh nhấn dọc cho dòng đang chọn (`#1B8A5A` khi Giản thể/Symbol, `#B35E14` khi Phồn thể).
   - Cột 1 (`22px`): chỉ số phím tắt `1..7`.
   - Cột 2 (`Auto`, `MinWidth = 44px`): **`PrimaryText`** (`FontSize = 16.5`, `FontWeight = Medium`):
     - Màu `#0D5C3A` khi `PopupMode = 1` (Giản thể)
     - Màu `#9A4D0A` khi `PopupMode = 2` (Phồn thể)
     - Màu `#1F2328` khi `PopupMode = 0` (Ký hiệu `::`)
   - Cột 3 (`Auto`, `Margin = Thickness(10, 0, 0, 0)`): **`CounterpartText`** (`FontSize = 13.5`, ẩn khi chuỗi rỗng):
     - Màu `#B35E14` (Phồn thể ấm) khi `PopupMode = 1`
     - Màu `#1B7A50` (Giản thể dịu) khi `PopupMode = 2`
   - Cột 4 (`Star`, `Margin = Thickness(12, 0, 0, 0)`): **`VietnameseGloss`** (`FontSize = 12.5`, `TextTrimming = CharacterEllipsis`, `MaxWidth = 210px`, ẩn khi chuỗi rỗng):
     - Màu `#4B5E78` (Xanh đá phiến) thống nhất cho tiếng Việt, font `"Inter, Segoe UI, sans-serif"` tách riêng với font CJK để dấu tiếng Việt hiển thị thanh thoát nhất.
3. **Font CJK sắc nét theo từng cột văn tự:**
   - TextBlock hiển thị chữ Giản thể dùng `FontFamily("Microsoft YaHei UI, Noto Sans CJK SC, sans-serif")`.
   - TextBlock hiển thị chữ Phồn thể dùng `FontFamily("Microsoft JhengHei UI, Noto Sans CJK TC, sans-serif")`.
   - TextBlock hiển thị nghĩa tiếng Việt dùng `FontFamily("Inter, Segoe UI, sans-serif")`.
4. **Footer gợi ý phím:**
   - Khi ở chế độ tiếng Trung: `"↑↓/Tab · 1-7 · ←→ · ;"` (thêm gợi ý `;` lật Giản/Phồn).

### 5.3. Cập nhật TSF (`BambooMintKey.NativeBridge`)

Nhờ `IsSymbolModeActive` đã bao quát mọi trạng thái `SymbolState != Idle`, phần sửa ở `NativeBridge` cực nhỏ:
- Trong `KeyEventSinkImpl.cs`: đảm bảo phím `'` (nháy đơn) và `;` khi `IsSymbolModeActive == true` được ăn (`*pfEaten = 1`) và chuyển vào `BridgeStateManager.ProcessWordBreak(c)` (hiện tại `KeyEventSinkImpl` đã ăn mọi phím ký tự in được khi `inSymbol == true`, chỉ cần bổ sung unit test xác nhận `'` và `;`).
- Trong `CandidatePopupWindow.cs` (`NativeBridge`): cập nhật tên map sang `_v2` (`4096` bytes), ghi thêm `PopupMode` tại offset `48` và nối 3 trường `item.PrimaryText + "\t" + item.CounterpartText + "\t" + item.VietnameseGloss`.
- Trong `SharedMemoryManager.cs` / `SharedConfig.fs`: bổ sung 2 byte cấu hình tại vùng dự phòng của `BambooMintKey_SharedConfig_v1` (64 bytes, hiện mới dùng tới offset 24):
  - Offset `25`: `EnableSymbolShortcode` (`byte`, mặc định `1`)
  - Offset `26`: `EnableChinesePinyin` (`byte`, mặc định `1`)
  - Offset `27`: `DefaultChineseScript` (`byte`, `0` = Simplified, `1` = Traditional)

---

## 6. Danh Sách File Dự Kiến Tạo Mới / Chỉnh Sửa

| Thao tác | Đường dẫn | Nội dung |
|---|---|---|
| **Tạo mới** | `src/BambooMintKey.Core/Dictionary/PinyinSyllables.fs` | Bảng ~413 âm tiết chuẩn, chuẩn hóa `u:`/`v`, thuật toán tách âm tiết DAG đa phương án |
| **Tạo mới** | `src/BambooMintKey.Core/Dictionary/ZhDictionary.fs` | Trình đọc nhị phân `zh-pinyin.bin` bằng `MemoryMappedFile` (nạp lười, thread-safe, zero-GC) |
| **Tạo mới** | `src/BambooMintKey.Core/Engine/PinyinEngine.fs` | Máy trạng thái `:;`/`:;;`, xếp hạng 3 tầng, gộp/tách Giản–Phồn, lật `;` |
| **Chỉnh sửa** | `src/BambooMintKey.Core/Domain/SymbolTypes.fs` | Thêm `ZhScript`, `CandidatePopupMode`, `CandidateItem`, `ZhCandidate`, `ZhSession`, mở rộng `SymbolModeState` |
| **Chỉnh sửa** | `src/BambooMintKey.Core/Domain/EngineConfig.fs` | Thêm `EnableChinesePinyin`, `DefaultChineseScript`, `MaxChineseCandidates` |
| **Chỉnh sửa** | `src/BambooMintKey.Core/Engine/SymbolEngine.fs` | Chuyển nhánh `PendingColon + ';'` sang `PinyinEngine`; nâng `CandidatePage` dùng `CandidateItem` |
| **Chỉnh sửa** | `src/BambooMintKey.Core/BambooMintKey.Core.fsproj` | Khai báo thứ tự biên dịch `PinyinSyllables.fs`, `ZhDictionary.fs`, `PinyinEngine.fs` (KHÔNG nhúng `EmbeddedResource` cho dữ liệu Trung) |
| **Chỉnh sửa** | `src/BambooMintKey.NativeBridge/Common/SharedMemoryManager.cs` | Đọc/ghi offset `25..27` cho cấu hình Symbol & Chinese |
| **Chỉnh sửa** | `src/BambooMintKey.NativeBridge/TSF/BridgeStateManager.cs` | Ánh xạ `EnableChinesePinyin`, `DefaultChineseScript` vào `EngineConfig` |
| **Chỉnh sửa** | `src/BambooMintKey.NativeBridge/TSF/CandidatePopupWindow.cs` | Nâng cấp giao thức SharedMemory lên `_v2` (4096 bytes, `PopupMode`, `Primary\tCounterpart\tGlossVi`) |
| **Chỉnh sửa** | `src/BambooMintKey.UI/CandidatePopupWindow.fs` | Đọc SharedMemory `_v2`, vẽ 3 cột màu riêng cho Giản thể / Phồn thể / Tiếng Việt, badge `简`/`繁` và font riêng từng ngôn ngữ |
| **Chỉnh sửa** | `src/BambooMintKey.UI/TsfBootstrapper.fs` | Đồng bộ thư mục `dicts\zh\` sang `C:\ProgramData\BambooMintKey\dicts\zh\` cho MSIX/AppContainer |
| **Tạo mới** | `tests/BambooMintKey.Core.Tests/PinyinSyllablesTests.fs` | Unit test tách âm tiết, nhập nhằng (`xian`, `xi'an`, `fangan`, `changan`), `v`/`ü`, âm tiết dở, chuỗi rác |
| **Tạo mới** | `tests/BambooMintKey.Core.Tests/ZhDictionaryTests.fs` | Unit test đọc binary header, tìm kiếm chính xác/tiền tố trên bộ đệm mẫu in-memory |
| **Tạo mới** | `tests/BambooMintKey.Core.Tests/PinyinEngineTests.fs` | Unit test toàn diện `:;`, `:;;`, phím lật `;`, gộp Giản / tách Phồn (`发 → 發/髮`), phân trang, `Esc`, `Backspace`, chống kích hoạt nhầm |

---

## 7. Kế Hoạch Kiểm Thử & Tiêu Chí Nghiệm Thu

1. **Kiểm thử thuật toán tách âm tiết (`PinyinSyllablesTests`):**
   - Khớp chuẩn cụm đa âm tiết: `xuexiao → xue'xiao`, `zhonghuarenmingongheguo` tách đúng 7 âm tiết trong `< 0.1 ms`.
   - Xử lý nhập nhằng hai chiều: `xian` trả về cả `["xian"]` (ưu tiên 1) và `["xi"; "an"]` (ưu tiên 2); `xi'an` chỉ trả về `["xi"; "an"]`; `fangan` trả về cả `["fang"; "an"]` và `["fan"; "gan"]`; `changan` có `["chang"; "an"]`.
   - Chuẩn hóa `ü`: `nver → nv'er`, `lve → lve`, `xve → xue`, `jv → ju`.
   - Tiền tố âm cuối đang gõ dở: `xuex → xue'x`, `shizh → shi'zh`.
   - Từ chối chuỗi phi Pinyin: `abcxyz`, `kaka` (`ka` hợp lệ nhưng `kk` không hợp lệ), `vvv` → trả về rỗng.
2. **Kiểm thử xếp hạng & Giản/Phồn (`PinyinEngineTests`):**
   - `:;fa`: ở `Simplified` chỉ có **1** mục `"发"` với cột phụ `"發 / 髮"`; bấm `;` (hoặc gõ `:;;fa`) tách thành **2** mục riêng `"發"` (phụ `"发"`) và `"髮"` (phụ `"发"`).
   - `:;xuexi` không bị Telex biến `u` + `w` hay `x` (dấu ngã) thành chữ tiếng Việt.
   - Sau khi chốt `"学习"`, gõ tiếp `" tiếng Việt"` hoạt động Telex đầy đủ 100%.
3. **Kiểm thử hiệu năng & bộ nhớ:**
   - Benchmark luồng gõ tiếng Việt (`6.Benchmark`): độ trễ không đổi (0 regression, không chạm vào `ZhDictionary`).
   - Thời gian mở mmap lần đầu `< 2 ms`, thời gian mỗi lần tra cứu + xếp hạng `< 0.2 ms`.
