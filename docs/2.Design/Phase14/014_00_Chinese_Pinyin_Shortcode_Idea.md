<!--
  BambooMintKey - Vietnamese Telex Input Method Editor for Windows
  Copyright (c) 2026 Dương Gia Long and LMO contributors
  SPDX-License-Identifier: MIT
-->

# 014_00 — Ý Tưởng: Gõ Chữ Hán Bằng Pinyin Ngay Trong Bộ Gõ Tiếng Việt (`:;xuexi → 学习`)

**Mã tài liệu:** `014_00_Chinese_Pinyin_Shortcode_Idea`

**Giai đoạn:** Phase 14 — Gõ tiếng Trung (Giản thể / Phồn thể) không cần đổi bộ gõ

**Thuộc module (dự kiến):** `BambooMintKey.Core` (engine Pinyin + từ điển), `dicts/`, `scripts/tools/`, popup ứng viên Avalonia của `BambooMintKey.UI` (tái dùng từ Phase 13)

**Tài liệu liên quan:** [014_01_Chinese_Pinyin_Engine_And_UI_Design.md](./014_01_Chinese_Pinyin_Engine_And_UI_Design.md), [014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md](./014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md), [013_00_Symbol_Shortcode_Idea.md](../Phase13/013_00_Symbol_Shortcode_Idea.md), [013_01_Symbol_Shortcode_Sample_Design.md](../Phase13/013_01_Symbol_Shortcode_Sample_Design.md), [013_03_Avalonia_Candidate_Popup_Design.md](../Phase13/013_03_Avalonia_Candidate_Popup_Design.md), [013_04_Symbol_Catalog_Design.md](../Phase13/013_04_Symbol_Catalog_Design.md)

**Trạng thái:** 💡 Bản nháp ý tưởng (2026-12-02) → Đã lên thiết kế chi tiết tại `014_01` (Engine & UI) và `014_02` (Từ điển & Binary Format).

---

## 1. Bối Cảnh Và Vấn Đề

Người dùng viết tiếng Việt nhưng thỉnh thoảng cần chèn **một vài từ tiếng Trung** vào giữa câu: tên riêng, thuật ngữ, câu trích dẫn, ghi chú học tiếng Trung, chat với đối tác Trung Quốc / Đài Loan.

Hiện nay họ phải:

- bấm `Win + Space` đổi sang Microsoft Pinyin, gõ xong lại đổi về bộ gõ tiếng Việt (2 lần đổi cho vài chữ);
- hoặc tra từ trên mạng rồi copy-paste;
- và khi cần **Phồn thể** thì còn phải chỉnh thêm cài đặt của Microsoft Pinyin (hoặc cài thêm bộ gõ Bopomofo / ChangJie).

Phase 13 đã có sẵn khung **chuỗi kích hoạt `::` + popup ứng viên dọc + chốt rồi tự trở về Telex**. Gõ tiếng Trung về bản chất cũng là "gõ mã → chọn ứng viên → chốt", nên có thể tái dùng phần lớn khung này.

## 2. Ý Tưởng Cốt Lõi

Người dùng gõ chuỗi kích hoạt `:;`, tiếp theo là **pinyin không dấu thanh**. Bộ gõ hiện popup ứng viên chữ Hán, người dùng chọn rồi chốt. Sau khi chốt, bộ gõ **tự trở về gõ tiếng Việt**.

```text
Gõ:      :;xuexi
Hiện:    1 学习   2 学   3 雪   4 血   5 学校 ...
Bấm 1 / Space / Enter  →  thay ":;xuexi" bằng "学习"
Bấm Esc                →  giữ nguyên ":;xuexi"
```

```text
Câu thực tế:  Hôm nay tôi :;xuexi␣ tiếng Trung.
Kết quả:      Hôm nay tôi 学习 tiếng Trung.
```

### 2.1. So sánh với Phase 13

| | Phase 13 (`::`) | Phase 14 (`:;`) |
|---|---|---|
| Mã gõ | Từ khóa tiếng Việt không dấu (`mui`) | Pinyin không dấu thanh (`xuexi`) |
| Từ điển | ~100 từ khóa, tự biên soạn | ~100k mục, sinh tự động từ nguồn mở |
| Tra cứu | Khớp chính xác + tiền tố | **Tách âm tiết pinyin** + khớp cụm từ + tiền tố |
| Số ứng viên | Ít (≤ 20) | Nhiều (`shi` có hàng trăm chữ) → cần phân trang sâu |
| Biến thể | Không | **Giản thể / Phồn thể** |
| Popup | Avalonia dọc 7 mục | **Tái dùng**, thêm cột chữ đối ứng (Giản ↔ Phồn) |

## 3. Kiến Trúc Dữ Liệu: Lưu Một Lần, Ánh Xạ Hai Đầu

### 3.1. Một bảng duy nhất

Không tách 2 từ điển Giản / Phồn (nặng gấp đôi, khó bảo trì). Dùng **một bảng** dạng TSV:

```text
# pinyin       giản_thể   phồn_thể   trọng_số
xue'xi         学习        學習        950
ni'hao         你好                    900
xue'xiao       学校        學校        870
fa             发          發          800
fa             发          髮          420
hou            后          後          780
hou            后                      300
```

Quy tắc:

- **Pinyin không dấu thanh, âm tiết ngăn cách bằng `'`** (`xue'xi`). Giữ ranh giới âm tiết để phân biệt `xi'an` (西安) với `xian` (先).
- **Cột Phồn thể để trống khi giống Giản thể** (như `你好`). Khi đọc: rỗng → lấy cột Giản thể.
- **Cho phép trùng Giản thể khác Phồn thể.** Chuyển đổi Giản → Phồn **không phải 1-1** (`发 → 發 / 髮`, `后 → 後 / 后`, `干 → 乾 / 幹 / 干`). Mỗi cặp là một dòng riêng với trọng số riêng.
  - Ở chế độ Giản thể: gộp các dòng trùng `(pinyin, giản_thể)`, lấy trọng số cao nhất.
  - Ở chế độ Phồn thể: hiện đủ các biến thể (`發`, `髮`) để người dùng chọn.
- `ü` được viết là `v` (`lv`, `nv`, `lve`), theo quy ước chung của các bộ gõ pinyin.

> **Đính chính so với bản draft:** chuyển Giản ↔ Phồn **không thể chính xác 100%** chỉ bằng bảng ánh xạ. Tra theo cụm từ giúp đúng hơn nhiều so với từng chữ đơn lẻ, nhưng vẫn có trường hợp một chữ Giản thể ứng với nhiều chữ Phồn thể tùy nghĩa. Thiết kế "cho phép trùng dòng" ở trên là để xử lý đúng chỗ này.

### 3.2. Nguồn dữ liệu (cần kiểm tra giấy phép trước khi đóng gói)

| Dữ liệu cần | Ứng viên nguồn | Giấy phép | Ghi chú |
|---|---|---|---|
| Từ / cụm từ + pinyin + cặp Giản/Phồn | **CC-CEDICT** | CC BY-SA 3.0 | Mỗi mục đã có sẵn cả chữ Phồn thể, chữ Giản thể và pinyin có số thanh (`學習 学习 [xue2 xi2]`) → bỏ số thanh là ra đúng định dạng 3.1. |
| Chuyển đổi Giản ↔ Phồn theo cụm từ (bổ sung/kiểm tra chéo) | **OpenCC** (`STPhrases`, `TSPhrases`, biến thể Đài Loan / Hồng Kông) | Apache-2.0 | Dùng khi cần phân biệt chuẩn Phồn thể Đài Loan (`臺`) và Hồng Kông. |
| Âm đọc & tần suất chữ đơn | **Unicode Unihan** (`kMandarin`, `kHanyuPinlu`...) | Unicode License v3 | Bổ sung chữ đơn còn thiếu, ước lượng trọng số chữ đơn. |
| Tần suất từ (trọng số) | *Chưa chốt* | — | CC-CEDICT **không có tần suất**. Cần tìm nguồn tần suất có giấy phép rõ ràng (xem Q3). |

**Lưu ý giấy phép (quan trọng):** BambooMintKey là MIT, nhưng CC-CEDICT là **CC BY-SA 3.0 (share-alike)**:

- File từ điển sinh ra từ CC-CEDICT là tác phẩm phái sinh → **bản thân file đó phải giữ CC BY-SA 3.0** và ghi nguồn, không được gắn nhãn MIT.
- Mã nguồn MIT của dự án **không bị ảnh hưởng** nếu từ điển được phân phối như **một file dữ liệu tách riêng** (không trộn vào code).
- Vì vậy đề xuất: **không nhúng** từ điển tiếng Trung vào DLL như `EmbeddedResource` (khác với `symbols-vi.json`), mà để file riêng `dicts/zh/` kèm `LICENSE` riêng, đồng thời bổ sung vào `THIRD-PARTY-NOTICES.md`.

### 3.3. Định dạng lưu trữ & tải dữ liệu

`BambooMintKey.dll` chạy **in-process trong mọi ứng dụng** (Notepad, Edge, Word, VS Code...). Từ điển ~100k mục nếu mỗi tiến trình tự nạp vào RAM sẽ lãng phí lớn.

| Tầng | File | Mục đích |
|---|---|---|
| Nguồn (trong repo) | `dicts/zh/zh-pinyin.tsv` | Dạng text, đọc được, diff được, review được. |
| Build (đóng gói) | `dicts/zh/zh-pinyin.bin` | Mảng đã sắp xếp theo khóa pinyin + bảng chuỗi UTF-8, **mở bằng memory-mapped file**: OS chia sẻ cùng trang nhớ giữa mọi tiến trình, nạp lười khi gõ `:;` lần đầu. |

Không nạp gì khi người dùng chưa từng gõ `:;` → không ảnh hưởng tốc độ gõ tiếng Việt và benchmark `6.Benchmark`.

> Phương án dự phòng nếu mmap trong DLL in-proc gặp vấn đề với AppContainer / UWP: chuyển tra cứu sang tiến trình `BambooMintKey.UI` qua IPC (giống popup 013_03). Cần đo độ trễ trước khi chọn.

## 4. Quy Tắc Kích Hoạt

### 4.1. Chuỗi kích hoạt `:;`

Engine Phase 13 đã có trạng thái `PendingColon` (giữ `:` đầu từ trong composition). Phase 14 chỉ thêm **một nhánh**: khi đang `PendingColon` mà phím tiếp theo là `;` → vào chế độ tiếng Trung.

```text
:  →  PendingColon
      ├── :  →  TriggerReady         (Phase 13 — ký hiệu)
      ├── ;  →  ZhTriggerReady       (Phase 14 — tiếng Trung)   ◄ MỚI
      └── khác → chốt ":" + xử lý tiếp như cũ
```

Lý do chọn `:;`:

- `:;` gần như không xuất hiện trong văn bản tiếng Việt hay code thông thường.
- Cùng họ với `::` → dễ nhớ ("hai chấm là ký hiệu, hai chấm chấm phẩy là tiếng Trung").
- Trên bàn phím JIS (Nhật), `:` và `;` là hai phím riêng cạnh nhau, gõ rất nhanh. Trên bàn phím US, `:` là `Shift + ;` rồi nhả Shift bấm `;`.

### 4.2. Điều kiện kích hoạt

Giống Phase 13: `:;` phải **ở đầu từ**, gõ **liền nhau**, và ký tự tiếp theo phải là **chữ cái `a–z`** (bắt đầu pinyin) hoặc `;` (xem 5.1).

| Gõ | Kết quả | Lý do |
|---|---|---|
| `:;xuexi` | kích hoạt (Giản thể) | đầu từ, sau đó là chữ cái |
| `:;;xuexi` | kích hoạt (Phồn thể) | xem 5.1 |
| `a:;b` | bình thường | không ở đầu từ |
| `:; ` / `:;1` | bình thường, chốt nguyên văn | sau `:;` không phải chữ cái |

### 4.3. Thoát an toàn

Kế thừa nguyên Phase 13:

- Pinyin **không tách được** thành âm tiết hợp lệ (ví dụ `:;abcxyz`) → không hiện popup; `Space` chốt nguyên văn.
- `Esc` → trả lại nguyên văn `:;pinyin`.
- `Backspace` xóa dần pinyin; xóa hết về `:;` rồi `:`.

## 5. Giản Thể / Phồn Thể Khi Gõ

### 5.1. Đề xuất: kết hợp tiền tố + cột đối ứng trên popup

**(a) Hai tiền tố — chọn chế độ ngay từ đầu:**

| Tiền tố | Chế độ |
|---|---|
| `:;` | Chữ mặc định (`Chinese.DefaultScript` trong config, mặc định **Giản thể**) |
| `:;;` | Chữ còn lại (mặc định là **Phồn thể**) |

- Người hay dùng Phồn thể chỉ cần đổi `DefaultScript = "Traditional"` → `:;` ra Phồn thể, `:;;` ra Giản thể.
- `:;;` không gây nhập nhằng: pinyin không bao giờ chứa `;`.
- **Không dùng `:;t`** như bản draft gợi ý: `t` là phụ âm đầu của pinyin (`ta`, `tian`, `tong`...), nên `:;tian` sẽ không phân biệt được "Phồn thể + `ian`" với "Giản thể + `tian`".

**(b) Cột đối ứng trên popup — luôn thấy chữ còn lại:**

Tái dùng cột nhãn mô tả (`d`) đã dự kiến cho popup ở `013_04` mục 4. Khi chữ Giản và Phồn khác nhau, hiện chữ đối ứng màu xám bên phải:

```text
 ┌────────────────────────────────┐
 │ :;xue'xi                  简 ▾ │
 │ ┃ 1  学习     學習              │  ◄ đang chọn
 │   2  学       學                │
 │   3  雪                         │
 │   4  血                         │
 │   5  学校     學校              │
 │   6  学期     學期              │
 │   7  削                         │
 ├────────────────────────────────┤
 │ ↑↓/Tab · 1-7 · ←→     1/9     │
 └────────────────────────────────┘
```

- Header có nhãn chế độ `简` / `繁` để người dùng luôn biết sẽ chốt ra chữ nào.
- Người dùng không cần nhớ mặt chữ Phồn thể vẫn đối chiếu được.

**(c) Phím lật toàn bộ danh sách Giản ↔ Phồn khi popup đang mở:** để **Bước 2**, cần chọn phím (xem Q5).

### 5.2. Các phương án đã cân nhắc nhưng không chọn

| Phương án | Lý do không chọn |
|---|---|
| `Shift + 1..7` để chốt Phồn thể | Engine nhận **ký tự sau khi áp layout**, không phải mã phím. `Shift+2` là `@` trên bàn phím US nhưng là `"` trên JIS → phụ thuộc layout. Muốn làm phải xử lý ở mức Virtual Key trong `NativeBridge`, phức tạp hóa tầng mà Phase 13 cố giữ mỏng. |
| `Tab` để lật Giản/Phồn | `Tab` / `Shift+Tab` đã dùng để di chuyển ứng viên ở Phase 13. Đổi nghĩa sẽ làm hai chế độ hành xử khác nhau. |
| Tiền tố `:;t` | Xung đột với pinyin bắt đầu bằng `t` (mục 5.1a). |

## 6. Tách Âm Tiết Pinyin & Xếp Hạng Ứng Viên

Đây là phần **khó nhất** của Phase 14 (Phase 13 không có).

### 6.1. Tách âm tiết

- Tiếng Phổ thông có khoảng 400 âm tiết không thanh → bảng cố định, nhúng thẳng vào Core.
- Thuật toán: **tách theo khớp dài nhất + quay lui** (`xuexiao → xue'xiao`), sinh vài cách tách hợp lệ khi nhập nhằng (`xian → xian` hoặc `xi'an`), cách tách nhiều âm tiết dài được ưu tiên.
- Người dùng gõ `'` để ép ranh giới: `:;xi'an → 西安`.
- Âm tiết cuối có thể **chưa gõ xong** (`:;xuex` → `xue'x…`) → cho phép khớp tiền tố ở âm tiết cuối.
- Composition hiển thị pinyin **đã tách** (`:;xue'xi`) để người dùng thấy bộ gõ hiểu đúng hay chưa.

### 6.2. Thứ tự ứng viên

1. **Cụm từ khớp toàn bộ** pinyin (`xue'xi → 学习`), xếp theo trọng số.
2. **Cụm từ dài hơn có tiền tố khớp** (gợi ý trước: `xue'xi → 学习班`) — giới hạn số lượng.
3. **Chữ đơn của âm tiết đầu** (`xue → 学 雪 血 削...`).

### 6.3. Chốt từng phần (partial commit)

Khi chọn một ứng viên **ngắn hơn** pinyin đã gõ (chọn `学` trong khi gõ `xuexiao`), bộ gõ chốt `学` rồi **giữ phần pinyin còn lại** (`xiao`) để chọn tiếp — giống mọi bộ gõ pinyin.

- **Bước 1 (MVP):** chưa làm. Chọn ứng viên nào là chốt luôn và kết thúc phiên.
- **Bước 2:** làm chốt từng phần.

### 6.4. Giới hạn số ứng viên

Phase 13 giới hạn 20 ứng viên. Tiếng Trung cần nhiều hơn (`shi`, `yi`, `ji` có rất nhiều chữ) → giới hạn riêng, ví dụ **63 ứng viên (9 trang × 7)**, cấu hình được.

## 7. Luồng Xử Lý Tổng Thể

1. **Nhận diện tiền tố:** `PendingColon` + `;` → `ZhTriggerReady(script = DefaultScript)`. Gặp thêm `;` → đảo `script`. **Tạm ngừng Telex** cho phần pinyin.
2. **Thu thập pinyin:** mỗi chữ cái nối vào `RawQuery`; tách âm tiết; tra bảng duy nhất (mmap); dựng danh sách ứng viên theo 6.2.
3. **Render theo `script`:**
   - `Simplified` → cột Giản thể (gộp trùng).
   - `Traditional` → cột Phồn thể, rỗng thì lấy Giản thể (giữ đủ biến thể).
   - Cột phụ trên popup = chữ của chế độ còn lại nếu khác.
4. **Chọn:** `1–7` chốt ngay; `↑↓` / `Tab` di chuyển; `←→` lật trang; `Space` / `Enter` chốt mục đang chọn; `Esc` trả nguyên văn.
5. **Chốt:** thay toàn bộ `:;...` bằng chữ Hán đã chọn, rồi **trở về trạng thái gõ tiếng Việt**.
6. **Cập nhật ưu tiên theo thói quen:** để **Bước 3** (xem 9 và Q6). Phase 13 đã quyết định chưa lưu dữ liệu riêng của người dùng ở bước đầu; Phase 14 giữ nhất quán.

### 7.1. Bảng chuyển trạng thái (bổ sung vào `SymbolModeState`)

| Trạng thái | Đầu vào | Trạng thái mới | `EngineAction` |
|---|---|---|---|
| `PendingColon` | `;` | `ZhTriggerReady Default` | `UpdateComposition ":;"` |
| `ZhTriggerReady s` | `;` (lần đầu) | `ZhTriggerReady (flip s)` | `UpdateComposition ":;;"` |
| `ZhTriggerReady _` | chữ cái `a–z` | `ZhCollecting` | `UpdateComposition` + cập nhật popup |
| `ZhTriggerReady _` | `Backspace` | lùi `:;;` → `:;` → `PendingColon` | `UpdateComposition` |
| `ZhTriggerReady _` | khoảng trắng / số / dấu câu / `Esc` | `Idle` | `Commit` nguyên văn (+ ký tự) |
| `ZhCollecting` | chữ cái / `'` | `ZhCollecting` | tách lại âm tiết, tra lại, `SelectedIndex = 0` |
| `ZhCollecting` | `1–7`, `↑↓←→`, `Tab`, `Space`, `Enter`, `Esc`, `Backspace` | như Phase 13 | như Phase 13 |

> Phím số `1–7` không xung đột: pinyin trong Phase 14 **không dùng số thanh** (`ni3hao3`), nên số luôn có nghĩa là chọn ứng viên — đúng tinh thần quy tắc "từ khóa không chứa chữ số" của `013_04`.

## 8. Tích Hợp Vào Kiến Trúc Hiện Tại

```text
BambooMintKey.Core (F#)
├── Domain/SymbolTypes.fs          // + ZhScript, ZhSession; SymbolModeState + ZhTriggerReady / ZhCollecting
├── Dictionary/PinyinSyllables.fs  // bảng ~400 âm tiết + thuật toán tách
├── Dictionary/ZhDictionary.fs     // mở zh-pinyin.bin bằng mmap (lười), tra theo khóa pinyin
└── Engine/PinyinEngine.fs         // máy trạng thái tiếng Trung, gọi từ SymbolEngine khi PendingColon + ';'
          ▲
          │  SymbolEngine chuyển nhánh khi PendingColon nhận ';'
          │
BambooMintKey.UI (Avalonia)
└── CandidatePopupWindow.fs        // + cột chữ đối ứng, nhãn 简/繁 ở header
NativeBridge / Core.Native / Fcitx5 / IMK
└── không đổi logic; chỉ truyền thêm dữ liệu cột phụ + chế độ qua SharedMemory
```

Nguyên tắc (giữ nguyên Phase 13):

- **Toàn bộ logic trong F# Core**, dùng chung Windows / Linux / macOS.
- Engine thuần, unit test được: đầu vào chuỗi phím → đầu ra composition + ứng viên + lệnh chốt.
- Khi `Chinese.Enabled = false`: nhánh `;` trong `PendingColon` bị bỏ qua, chi phí 1 phép kiểm tra boolean.

**SharedMemory popup (`013_03`):** payload hiện tại 972 byte. Chữ Hán UTF-8 mất 3 byte/chữ; 7 ứng viên × (tối đa ~4 chữ + cột phụ) ≈ 200 byte → vẫn vừa. Cần thêm:

- 1 trường `Mode` (`0` = ký hiệu, `1` = Giản thể, `2` = Phồn thể) cho nhãn header;
- quy ước dòng payload `ứng_viên\tchữ_đối_ứng` (tab ngăn cách). Nên tăng phiên bản vùng nhớ lên `_v2` để tránh lẫn với bản cũ.

Cấu hình dự kiến (`config.json`):

```json
{
  "Chinese": {
    "Enabled": true,
    "Trigger": ":;",
    "DefaultScript": "Simplified",
    "TraditionalVariant": "Taiwan",
    "MaxCandidates": 63
  }
}
```

## 9. Phạm Vi

| Trong Phase 14 | Ngoài Phase 14 / để sau |
|---|---|
| Pinyin không dấu thanh, đầy đủ âm tiết | Pinyin có số thanh (`ni3`) — xung đột phím chọn `1–7` |
| Giản thể + Phồn thể (một biến thể Phồn thể mặc định) | Chú âm (Bopomofo), Thương Hiệt (Cangjie), tiếng Quảng Đông (Jyutping) |
| Từ điển mặc định đi kèm | Từ điển người dùng, học thói quen, danh sách "gần đây" |
| Chốt cả cụm (MVP) → chốt từng phần (Bước 2) | Gõ cả câu dài liên tục, dự đoán theo ngữ cảnh câu |
| Gõ tắt phụ âm đầu (`xx → 学习`)? → xem Q7 | Gõ mờ (fuzzy: `zh/z`, `in/ing`...) |
| | Tra chữ Hán bằng âm Hán Việt (đã loại, xem Q10) |

## 10. Điểm Khác Biệt

- Chèn tiếng Trung **giữa câu tiếng Việt mà không đổi bộ gõ**, không mất trạng thái Telex.
- Giản thể và Phồn thể **trong cùng một bộ gõ**, đổi bằng một phím `;`, luôn thấy chữ đối ứng trên popup.
- Dùng chung một popup, một cách thao tác với ký hiệu Phase 13 → người dùng học một lần.
- Phù hợp người Việt học tiếng Trung, làm việc với đối tác Trung Quốc / Đài Loan / Hồng Kông.

## 11. Rủi Ro Và Câu Hỏi Mở

| # | Câu hỏi | Ghi chú |
|---|---|---|
| ~~Q1~~ | ~~Chốt `:;` / `:;;` cho Giản / Phồn và cột đối ứng trên popup (mục 5.1)?~~ | ✅ **Đã chốt (2026-12-02).** |
| Q2 | Giấy phép CC BY-SA 3.0 của CC-CEDICT: chấp nhận phân phối từ điển như file dữ liệu tách riêng (không nhúng DLL)? | Cần ghi rõ trong `THIRD-PARTY-NOTICES.md` và `dicts/zh/LICENSE`. Kiểm tra lại điều khoản trước khi đóng gói (MSIX). Ý định (2026-12-02): kết hợp CC-CEDICT + OpenCC thành một bộ dữ liệu, hiển thị trên popup. Lưu ý: OpenCC chỉ chuyển Giản ↔ Phồn, không có nghĩa tiếng Việt; CC-CEDICT chỉ có nghĩa tiếng Anh. Nếu muốn popup hiện nghĩa tiếng Việt thì cần thêm một nguồn Trung–Việt có giấy phép rõ ràng (chưa tìm được). |
| Q3 | Lấy **trọng số tần suất** từ đâu với giấy phép rõ ràng? | CC-CEDICT không có tần suất. Nhiều bộ tần suất phổ biến có giấy phép học thuật/không rõ, hoặc GPL/LGPL (không hợp đóng gói chung với MIT một cách thoải mái). Cần điều tra riêng ở `1.Investigation`. Đề xuất (2026-12-02): MVP chưa cần, xếp theo độ dài cụm từ + thứ tự CC-CEDICT; bổ sung trọng số khi thấy thứ tự ứng viên gây khó chịu. |
| Q4 | mmap từ điển trong DLL in-proc có chạy ổn trong Edge / UWP (AppContainer) không? | Nếu không: tra cứu ở `BambooMintKey.UI` qua IPC. Đo độ trễ. |
| Q5 | Phím lật toàn danh sách Giản ↔ Phồn khi popup mở (Bước 2) dùng phím nào? | Tránh `Tab` (đã dùng), tránh tổ hợp phụ thuộc layout. Ứng viên: `` ` `` hoặc `;` ngay trong phiên (vì pinyin không có `;`). |
| Q6 | Có học thói quen (tăng trọng số từ đã chọn) không, lưu ở đâu? | Nhất quán với Phase 13: để sau. Không học trong ô mật khẩu. |
| Q7 | Có hỗ trợ gõ tắt phụ âm đầu (`:;xx → 学习`) từ đầu không? | Tăng nhập nhằng, nhưng tiện khi gõ từ quen. |
| Q8 | Phồn thể mặc định theo chuẩn Đài Loan hay Hồng Kông? | `TraditionalVariant` trong config; OpenCC có dữ liệu cho cả hai. |
| Q9 | Kích thước gói MSIX tăng bao nhiêu? | Ước lượng vài MB cho `zh-pinyin.bin`. Cân nhắc tải từ điển như gói tùy chọn. |
| ~~Q10~~ | ~~Tra bằng âm Hán Việt (`:;hoctap → 学习`)?~~ | ❌ **Đã loại khỏi phạm vi (2026-12-02).** Phase 14 chỉ cần gõ pinyin ra chữ Hán. Lý do: thiếu dữ liệu Hán Việt sạch và có giấy phép rõ ràng, một âm ứng với nhiều chữ, và dễ ra từ sai nghĩa với tiếng Trung hiện đại (`bác sĩ → 博士`). Chỉ xem xét lại nếu sau này có nhu cầu thật. |

## 12. Lộ Trình Đề Xuất

| Bước | Nội dung | Kết quả |
|---|---|---|
| 0 | Điều tra nguồn dữ liệu & giấy phép (Q2, Q3), viết `1.Investigation` | Chốt nguồn dữ liệu đóng gói được |
| 1 | `scripts/tools/build_zh_dict.py` sinh `zh-pinyin.tsv` → `zh-pinyin.bin`; `PinyinSyllables` + `ZhDictionary` + `PinyinEngine` trong Core; unit test tách âm tiết, xếp hạng, Giản/Phồn | Engine chạy trong test / DevHarness |
| 2 | Nối vào `SymbolEngine` (`PendingColon` + `;`), Windows TSF, inline preview fallback (`:;xuexi 学习 (1/9)`) | Dùng được hằng ngày trên Windows |
| 3 | Popup Avalonia: cột đối ứng, nhãn `简/繁`, SharedMemory `_v2` | Trải nghiệm đầy đủ |
| 4 | Chốt từng phần (6.3), phím lật Giản/Phồn trong popup (Q5) | Gõ cụm dài thoải mái |
| 5 | Fcitx5 / macOS IMK; tab "Tiếng Trung" trong Settings; học thói quen (Q6) | Đa nền tảng, cá nhân hóa |

## 13. Nhật Ký Hỏi Đáp (QnA) — 2026-12-02

> Ghi lại để xem lại sau. Những điểm có ✅ là đã chốt, ⏳ là còn mở.

### QnA-1. Tra chữ Hán bằng âm Hán Việt (Q10) — ❌ Không làm

- **Hỏi:** Tra ngược từ âm Hán Việt ra chữ Trung có vẻ khó hơn?
- **Đáp:** Đúng, khó hơn pinyin vì:
  1. Một âm Hán Việt ứng với rất nhiều chữ (`phong → 風 豐 峰 封 鋒 楓 蜂...`), và một chữ có thể có nhiều âm (`行`: hành / hàng / hạnh; `樂`: lạc / nhạc).
  2. Thiếu dữ liệu sạch, giấy phép rõ ràng: Unihan `kVietnamese` phủ chưa đủ và lẫn âm Nôm (cần kiểm chứng); các từ điển Hán Việt kinh điển và bản số hóa của chúng cần kiểm tra bản quyền riêng.
  3. Bẫy nghĩa: đúng chữ Hán nhưng sai nghĩa với tiếng Trung hiện đại (`bác sĩ → 博士` = tiến sĩ; bác sĩ là `医生`; `phương tiện → 方便` = tiện lợi).
  - Điểm thuận lợi (để tham khảo nếu sau này làm): gõ có dấu bằng chính Telex giúp loại bớt đồng âm; chiều Phồn → Giản dễ hơn Giản → Phồn.
- **Quyết định ✅:** Tạm thời không cần. Phase 14 chỉ cần **gõ pinyin → hiển thị chữ Hán**.

### QnA-2. Chế độ Giản / Phồn (Q1) — ✅ Đã chốt

- `:;` → chữ mặc định (`DefaultScript`, mặc định Giản thể); `:;;` → chữ còn lại.
- Popup hiện cột chữ đối ứng (xám) khi Giản và Phồn khác nhau, header có nhãn `简` / `繁`.

### QnA-3. Nguồn dữ liệu & nghĩa tiếng Việt trên Popup (Q2) — ✅ Đã chốt (2026-12-03)

- **Quyết định ✅:** Tích hợp **nghĩa tiếng Việt rút gọn** ngay trên Popup kết hợp từ **CVDICT (`ph0ngp/CVDICT`, CC BY-SA 4.0)** + **CC-CEDICT** + **Unicode Unihan (`kVietnamese` fallback)** + **OpenCC**.
- **Cách ly bản quyền:** Đặt riêng ở `dicts/zh/` (`zh-pinyin.bin` + `LICENSE.txt` CC BY-SA 4.0), không nhúng vào DLL MIT. Chi tiết tại `014_02`.

### QnA-4. Trọng số tần suất (Q3) — ✅ Đã thiết kế (2026-12-03)

- **Hỏi:** Chưa rõ trọng số cần để làm gì.
- **Đáp:** Trọng số quyết định **thứ tự ứng viên** trên popup (ví dụ `:;shi` ra `是` đầu tiên thay vì chữ hiếm).
- **Giải pháp trong `014_02`:** Tính `Weight: uint16` tự động từ `Unihan kHanyuPinlu` (tần suất thực theo từng âm đọc, Unicode License v3) + `kTGHZ2013` + tần suất `zhwiki` (CC BY-SA).

### QnA-5. Phân biệt màu sắc Giản thể / Phồn thể / Tiếng Việt trên Popup — ✅ Đã chốt (2026-12-03)

- **Yêu cầu:** Khi hiển thị trên Popup, Giản thể, Phồn thể và nghĩa tiếng Việt phải dùng **3 màu sắc khác nhau**.
- **Quyết định ✅ (đặc tả tại `014_01` mục 3.2 & 5.2):** Gắn màu theo bản chất ngôn ngữ/văn tự (kể cả khi bấm `;` đảo Giản ↔ Phồn):
  - **Giản thể (`简`):** Xanh ngọc rừng đậm (`#0D5C3A` khi là chữ chính / `#1B7A50` khi ở cột phụ).
  - **Phồn thể (`繁`):** Nâu hổ phách ấm (`#9A4D0A` khi là chữ chính / `#B35E14` khi ở cột phụ).
  - **Nghĩa tiếng Việt:** Xanh đá phiến (`#4B5E78`), dùng font chữ Quốc ngữ riêng tách khỏi font CJK.
