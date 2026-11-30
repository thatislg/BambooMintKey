<!--
  BambooMintKey - Vietnamese Telex Input Method Editor for Windows
  Copyright (c) 2026 Dương Gia Long and LMO contributors
  SPDX-License-Identifier: MIT
-->

# 013_04 — Thiết Kế Danh Mục Ký Hiệu & Quy Chuẩn Mở Rộng Từ Điển (`symbols-vi.json`)

**Mã tài liệu:** `013_04_Symbol_Catalog_Design`

**Giai đoạn:** Phase 13 — Gõ ký hiệu, icon, emoji (Tài liệu sống — cập nhật và mở rộng theo từng loại input)

**Thuộc module:** `dicts/symbols-vi.json`, `src/BambooMintKey.Core/Dictionary/SymbolDictionary.fs`, `src/BambooMintKey.UI/CandidatePopupWindow.fs`

**Tài liệu liên quan:** [013_00_Symbol_Shortcode_Idea.md](./013_00_Symbol_Shortcode_Idea.md), [013_03_Avalonia_Candidate_Popup_Design.md](./013_03_Avalonia_Candidate_Popup_Design.md)

**Trạng thái:** 📚 Tài liệu thiết kế sống (Living Spec) — Dùng để quản lý, rà soát và mở rộng dần từng nhóm ký hiệu.

---

## 1. Nguyên Tắc Thiết Kế Từ Khóa (Naming Convention)

Để danh mục có thể mở rộng lên hàng trăm ký hiệu mà người dùng vẫn **dễ nhớ, gõ nhanh và không xung đột phím**, mọi mục thêm vào `dicts/symbols-vi.json` phải tuân theo 5 quy tắc:

1. **Chỉ dùng chữ cái thường không dấu, không khoảng trắng, KHÔNG chứa chữ số (`a–z`):**
   - Bắt buộc không có chữ số trong từ khóa để phím `1`–`7` trong Popup Avalonia luôn có ý nghĩa duy nhất là **chọn nhanh ứng viên thứ 1–7** trên trang hiện tại.
2. **Ngắn gọn theo phản xạ tiếng Việt (1–2 âm tiết):**
   - Ưu tiên từ khóa chính ngắn (`::tron`, `::vuong`, `::mu`, `::duoi`, `::hoa`, `::toan`), có thể kèm 1 alias dễ đoán nếu cần (`::sotron`, `::sovuong`).
3. **Sắp xếp 7 ký tự phổ biến nhất lên Trang 1:**
   - Vì Popup Avalonia hiển thị **7 mục/trang**, 7 ký tự hay dùng nhất của mỗi từ khóa phải nằm ở vị trí đầu mảng (chốt ngay trong 1 lần bấm số `1–7`, không cần lật trang `→`).
4. **Chuẩn Unicode phẳng, hiển thị tốt đa nền tảng:**
   - Chỉ dùng ký tự Unicode chuẩn (hiển thị đúng trên Windows, Linux, macOS, trình duyệt, Word, Markdown mà không cần cài font riêng hay LaTeX).
   - Không dùng vùng Private Use Area (PUA); hạn chế emoji quá mới dễ bị hiện ô vuông `□` trên máy cũ.
5. **Giới hạn phạm vi công thức Toán/Hóa:**
   - Hỗ trợ đầy đủ công thức nội dòng Unicode (`H₂O`, `CO₂`, `H₂SO₄`, `Fe³⁺`, `x² + y² = r²`, `A ⇌ B`, `α + β = 90°`).
   - Không thay thế công thức 2D nhiều tầng (phân số dọc, ma trận, hình vẽ cấu tạo hóa học 2D — thuộc phạm vi LaTeX / Equation Editor).

---

## 2. Danh Mục Ký Hiệu Theo 7 Nhóm Loại Input

> **Ký hiệu trạng thái:** `✅ Đã có trong POC` · `🔜 Đợt mở rộng tiếp theo` · `💡 Dự kiến tương lai`

### Nhóm 1 — Mũi Tên & Phản Ứng

| Từ khóa   | Alias   | Danh sách ký tự (ưu tiên Trang 1 trước)                               | Ứng dụng                                                                   | Trạng thái         |
| ----------- | ------- | ---------------------------------------------------------------------------- | ---------------------------------------------------------------------------- | -------------------- |
| `mui`     | `ten` | `→` `←` `↑` `↓` `⇒` `⇔` `↔` `↗` `↘` `↖` `↙` | Ghi chú, sơ đồ luồng, suy ra                                            | ✅ Đã có (7 mục) |
| `phanung` | `pu`  | `⇌` `⇄` `→` `⟶` `↑` `↓` `Δ`                             | Phương trình hóa học (thuận nghịch, bay hơi, kết tủa, nhiệt độ) | 🔜 Đợt 2           |

### Nhóm 2 — Số, Chỉ Số Trên/Dưới, Phân Số & Số La Mã

| Từ khóa   | Alias       | Danh sách ký tự (ưu tiên Trang 1 trước)                                                             | Ứng dụng                                                                       | Trạng thái |
| ----------- | ----------- | ---------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------- | ------------ |
| `tron`    | `sotron`  | `①` `②` `③` `④` `⑤` `⑥` `⑦` `⑧` `⑨` `⑩` `⑪` `⑫` `⓪`                 | Đánh số bước, chú thích tài liệu                                        | ✅ Đã có  |
| `tronden` | —          | `❶` `❷` `❸` `❹` `❺` `❻` `❼` `❽` `❾` `❿` `⓿`                               | Đánh số nổi bật (nền đen)                                                 | ✅ Đã có  |
| `vuong`   | `sovuong` | `1️⃣` `2️⃣` `3️⃣` `4️⃣` `5️⃣` `6️⃣` `7️⃣` `8️⃣` `9️⃣` `🔟` `0️⃣` | Đánh số dạng keycap ô vuông                                                | ✅ Đã có  |
| `mu`      | `tren`    | `²` `³` `¹` `⁰` `⁴` `⁵` `⁶` `⁷` `⁸` `⁹` `⁺` `⁻` `ⁿ`                 | Lũy thừa (`x²`, `m³`), điện tích ion (`Fe³⁺`, `SO₄²⁻`)       | 🔜 Đợt 2   |
| `duoi`    | —          | `₂` `₃` `₄` `₁` `₀` `₅` `₆` `₇` `₈` `₉` `₊` `₋`                        | Chỉ số công thức hóa học (`H₂O`, `H₂SO₄`), toán (`x₁`, `aₙ`) | 🔜 Đợt 2   |
| `phan`    | `phanso`  | `½` `¼` `¾` `⅓` `⅔` `⅕` `⅛` `‰`                                                    | Phân số thông dụng, phần nghìn                                             | 🔜 Đợt 2   |
| `lama`    | —          | `Ⅰ` `Ⅱ` `Ⅲ` `Ⅳ` `Ⅴ` `Ⅵ` `Ⅶ` `Ⅷ` `Ⅸ` `Ⅹ`                                      | Đánh mục La Mã                                                               | 🔜 Đợt 2   |

### Nhóm 3 — Toán Học, Tập Hợp, Logic & Hình Học

| Từ khóa  | Alias        | Danh sách ký tự (ưu tiên Trang 1 trước)                                                           | Ứng dụng                                            | Trạng thái         |
| ---------- | ------------ | -------------------------------------------------------------------------------------------------------- | ----------------------------------------------------- | -------------------- |
| `nhan`   | —           | `×` `·` `∗` `⊗`                                                                              | Phép nhân, tích vô hướng / tensor               | ✅ Đã có (2 mục) |
| `chia`   | —           | `÷` `∕`                                                                                            | Phép chia                                            | ✅ Đã có (1 mục) |
| `cong`   | `congtru`  | `±` `∓` `⊕`                                                                                     | Sai số, cộng trừ                                   | 🔜 Đợt 2           |
| `bang`   | `sosanh`   | `≈` `≠` `≤` `≥` `≡` `∝` `≪` `≫`                                                  | So sánh, xấp xỉ, tương đương                  | ✅ Đã có (5 mục) |
| `toan`   | `giaitich` | `√` `∞` `∑` `∫` `π` `∆` `∂` `∛` `∏` `∇`                                    | Căn, vô cực, tổng, tích phân, đạo hàm riêng | 🔜 Đợt 2           |
| `taphop` | —           | `∈` `∉` `⊂` `⊆` `∪` `∩` `∅` `⊃` `⊇`                                           | Tập hợp toán học                                  | 🔜 Đợt 2           |
| `logic`  | —           | `∀` `∃` `⇒` `⇔` `¬` `∧` `∨` `∴` `∵`                                           | Mệnh đề logic, chứng minh                         | 🔜 Đợt 2           |
| `hinh`   | —           | `∠` `°` `⊥` `∥` `△` `□` `◯` `′` `″` `≅` `∼`                             | Hình học (góc, vuông góc, song song, tam giác)  | 🔜 Đợt 2           |
| `hylap`  | —           | `α` `β` `γ` `δ` `θ` `λ` `μ` `π` `ρ` `σ` `φ` `ω` `Δ` `Ω` `Σ` | Ký hiệu Hy Lạp (Toán, Vật lý, Thống kê)       | 🔜 Đợt 2           |

### Nhóm 4 — Hóa Học, Vật Lý & Đơn Vị

| Từ khóa | Alias | Danh sách ký tự (ưu tiên Trang 1 trước)                                                               | Ứng dụng                                    | Trạng thái |
| --------- | ----- | ------------------------------------------------------------------------------------------------------------ | --------------------------------------------- | ------------ |
| `hoa`   | —    | `H₂O` `CO₂` `O₂` `H₂` `N₂` `NH₃` `H₂SO₄` `NaOH` `HCl` `CH₄` `CaCO₃` `NaCl` | Công thức hóa học phổ biến chốt 1 lần | 🔜 Đợt 2   |
| `ion`   | —    | `H⁺` `OH⁻` `Na⁺` `Cl⁻` `Fe²⁺` `Fe³⁺` `SO₄²⁻` `NO₃⁻` `CO₃²⁻` `Cu²⁺`     | Ion thông dụng                              | 🔜 Đợt 2   |
| `do`    | —    | `°` `℃` `℉`                                                                                         | Nhiệt độ, góc                             | ✅ Đã có  |
| `donvi` | —    | `μm` `Ω` `㎡` `㎥` `㎞` `Å` `℃` `‰`                                                     | Đơn vị đo lường kỹ thuật / vật lý   | 🔜 Đợt 2   |

### Nhóm 5 — Văn Bản, Ngoặc, Dấu Câu & Pháp Lý

| Từ khóa    | Alias             | Danh sách ký tự (ưu tiên Trang 1 trước)        | Ứng dụng                                            | Trạng thái         |
| ------------ | ----------------- | ----------------------------------------------------- | ----------------------------------------------------- | -------------------- |
| `ngoac`    | —                | `「」` `『』` `【】` `《》` `“”` `‘’` | Ngoặc trích dẫn, tiêu đề (Việt/Nhật)          | ✅ Đã có (4 mục) |
| `cham`     | `bullet`        | `•` `◦` `‣` `・` `▪` `▫`             | Gạch đầu dòng                                     | ✅ Đã có (3 mục) |
| `gach`     | —                | `—` `–` `…` `―` `～`                    | Gạch dài (em-dash), gạch ngắn (en-dash), ba chấm | 🔜 Đợt 2           |
| `tick`     | `dung`, `sai` | `✓` `✔` `✗` `✘`                           | Đánh dấu checklist dạng chữ                      | ✅ Đã có          |
| `sao`      | `chu`           | `★` `☆` `※` `✦` `✧`                    | Đánh dấu mục quan trọng, ghi chú (`※`)       | ✅ Đã có (3 mục) |
| `tien`     | —                | `₫` `¥` `$` `€` `£` `₩`              | Tiền tệ                                             | ✅ Đã có (5 mục) |
| `banquyen` | —                | `©` `®` `™` `§` `¶`                    | Pháp lý, bản quyền                                | 🔜 Đợt 2           |

### Nhóm 6 — Ký Hiệu Tiếng Nhật & Khung Kỹ Thuật (IT / Tài Liệu Song Ngữ)

| Từ khóa | Alias     | Danh sách ký tự                                                           | Ứng dụng                                | Trạng thái |
| --------- | --------- | ---------------------------------------------------------------------------- | ----------------------------------------- | ------------ |
| `nhat`  | `jp`    | `※` `〒` `〆` `々` `ヶ` `〇` `〜` `・`                      | Tài liệu kỹ thuật / mail tiếng Nhật | 💡 Đợt 3   |
| `hop`   | `khung` | `┌` `┐` `└` `┘` `─` `│` `├` `┤` `┬` `┴` `┼` | Vẽ sơ đồ ASCII trong code / Markdown  | 💡 Đợt 3   |
| `phim`  | —        | `⌘` `⌥` `⇧` `⌃` `⏎` `⌫` `⇥` `⎋`                      | Tài liệu hướng dẫn phím tắt        | 💡 Đợt 3   |

### Nhóm 7 — Icon / Emoji Công Việc, Ghi Chú & Giao Tiếp

| Từ khóa   | Alias      | Danh sách ký tự                               | Ứng dụng                       | Trạng thái           |
| ----------- | ---------- | ------------------------------------------------ | -------------------------------- | ---------------------- |
| `ok`      | `xong`   | `✅` `☑️` `✔️`                         | Trạng thái hoàn thành        | ✅ Đã có            |
| `loi`     | `khong`  | `❌` `⛔` `🚫`                             | Lỗi, từ chối, không hợp lệ | ✅ Đã có            |
| `canhbao` | `chuy`   | `⚠️` `❗` `❓` `‼️`                  | Cảnh báo, lưu ý              | ✅ Đã có            |
| `lua`     | `hot`    | `🔥` `💡` `📌` `⚡` `✨`               | Nổi bật, ý tưởng            | ✅ Đã có            |
| `ghim`    | `note`   | `📌` `📍` `📝` `🔖` `📎`               | Ghi chú, đánh dấu            | 🔜 Đợt 2             |
| `lich`    | `gio`    | `📅` `⏰` `⏳` `⌛` `🗓️`             | Lịch trình, deadline           | 🔜 Đợt 2             |
| `file`    | `thumuc` | `📄` `📁` `📂` `📋` `📊`               | Tài liệu, thư mục, báo cáo | 🔜 Đợt 2             |
| `bug`     | `sua`    | `🐛` `🔧` `🛠️` `⚙️` `🧪`           | Kỹ thuật, báo lỗi, sửa lỗi | 🔜 Đợt 2             |
| `tim`     | `thich`  | `❤️` `👍` `👎` `👏` `🙏` `🎉`      | Phản hồi, cảm ơn             | 🔜 Đợt 2             |
| `cuoi`    | `buon`   | `😄` `😂` `😊` `😅` `🤔` `😢` `😮` | Cảm xúc cơ bản               | 💡 Đợt 3             |
| `vn`      | `covn`   | `🇻🇳` `🇯🇵` `🇺🇸`                       | Cờ thường dùng               | ✅ Đã có (`🇻🇳`) |

---

## 3. Lộ Trình Mở Rộng Từ Điển Theo Đợt

| Đợt                                                         | Trọng tâm                                                                                                                                                                                                                   | Số lượng từ khóa dự kiến | Trạng thái        |
| ------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------- | ------------------- |
| **Đợt 1 (POC)**                                       | Ký hiệu nền + Số khung tròn (`tron`, `tronden`) + Số ô vuông (`vuong`)                                                                                                                                          | 20 từ khóa                    | ✅ Đã triển khai |
| **Đợt 2 (Toán – Hóa – Văn bản – Công việc)** | Bổ sung đầy đủ Nhóm 1–5 & 7 (`mu`, `duoi`, `hoa`, `ion`, `phanung`, `toan`, `taphop`, `logic`, `hinh`, `hylap`, `gach`, `banquyen`, `ghim`, `lich`, `file`, `bug`, `tim`, `co`...) | 62 từ khóa (gồm alias)       | ✅ Đã triển khai |
| **Đợt 3 (Mở rộng & Cá nhân hóa)**                | Nhóm 6 (`nhat`, `hop`, `phim`), hỗ trợ nhãn mô tả ngắn trong Popup Avalonia, và từ điển người dùng cạnh `config.json`                                                                                  | 60+ từ khóa                   | 💡 Dự kiến        |

---

## 4. Định Hướng Nâng Cấp Định Dạng JSON (v2 — Hiển Thị Nhãn Mô Tả Trên Popup Avalonia)

Hiện tại `dicts/symbols-vi.json` dùng định dạng **v1** gọn nhẹ:

```json
{
  "phanung": ["⇌", "⇄", "→", "⟶", "↑", "↓", "Δ"]
}
```

Khi mở rộng sâu cho Toán học và Hóa học (nơi nhiều ký hiệu nhìn gần giống nhau như `≤` vs `≪`, `≡` vs `≈`, `⇌` vs `⇄`), ta có thể mở rộng **tương thích ngược (v2)** cho phép kèm nhãn mô tả ngắn hiển thị bên phải trong **Avalonia Popup**:

```json
{
  "phanung": [
    { "s": "⇌", "d": "thuận nghịch" },
    { "s": "↑", "d": "bay hơi" },
    { "s": "↓", "d": "kết tủa" },
    { "s": "Δ", "d": "nhiệt độ" }
  ]
}
```

```text
 ┌──────────────────────────────┐
 │ ::phanung              7 mục │
 │ │ 1  ⇌   thuận nghịch        │
 │   2  ⇄   hai chiều           │
 │   3  →   tạo thành           │
 │   4  ⟶   mũi tên dài         │
 │   5  ↑   bay hơi             │
 │   6  ↓   kết tủa             │
 │   7  Δ   nhiệt độ            │
 ├──────────────────────────────┤
 │ ↑↓/Tab · 1-7                 │
 └──────────────────────────────┘
```

*(Phần đọc JSON trong `SymbolDictionary.fs` có thể chấp nhận đồng thời cả phần tử dạng `"string"` cũ lẫn `{ "s", "d" }` mới để không phá vỡ từ điển hiện tại.)*

---

## 5. Checklist Mỗi Khi Bổ Sung Từ Khóa Mới

1. **Tên từ khóa:** Chỉ gồm `a–z`, không dấu, không khoảng trắng, **không chứa chữ số**.
2. **Kiểm tra xung đột tiền tố:** Xem từ khóa mới có che mất từ khóa ngắn đã có không (nhớ quy tắc xếp hạng: `Exact match` luôn đứng trước `Prefix match`).
3. **Thứ tự Trang 1:** Đảm bảo 7 mục đầu tiên là 7 ký tự người dùng hay gõ nhất.
4. **Kiểm thử:** Cập nhật `SymbolDictionaryTests.fs` (và `SymbolEngineTests.fs` nếu có thay đổi số ứng viên tiền tố) rồi chạy `dotnet test tests/BambooMintKey.Core.Tests/`.
