// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
namespace BambooMintKey.Core.Domain

/// Chế độ chữ Hán đầu ra cho Phase 14 (:; / :;;).
[<Struct; RequireQualifiedAccess>]
type ZhScript =
    | Simplified
    | Traditional
    member this.Flip() =
        match this with
        | Simplified -> Traditional
        | Traditional -> Simplified

/// Chế độ hiển thị của cửa sổ Candidate Popup (truyền qua SharedMemory v2).
[<RequireQualifiedAccess>]
type CandidatePopupMode =
    | Symbol = 0
    | ChineseSimplified = 1
    | ChineseTraditional = 2

/// Một mục ứng viên giàu ngữ nghĩa hiển thị trên Popup (dùng chung cho Phase 13 và Phase 14).
[<Struct>]
type CandidateItem = {
    /// Chuỗi chính sẽ được commit khi chọn (ký hiệu, chữ Giản thể hoặc chữ Phồn thể).
    PrimaryText: string
    /// Chữ Hán đối ứng (Phồn thể khi đang gõ Giản thể, Giản thể khi đang gõ Phồn thể; "" nếu giống nhau hoặc ở chế độ Ký hiệu).
    CounterpartText: string
    /// Nghĩa tiếng Việt rút gọn hoặc nhãn mô tả ký hiệu.
    VietnameseGloss: string
}

/// Một mục trong từ điển ký hiệu: từ khóa đã chuẩn hóa (không dấu, chữ thường, không khoảng trắng)
/// ánh xạ sang danh sách ký tự Unicode theo thứ tự ưu tiên.
type SymbolEntry = {
    Keyword: string
    Symbols: string array
}

/// Phiên tra cứu ký hiệu đang hoạt động sau chuỗi kích hoạt "::".
type SymbolSession = {
    /// Chuỗi người dùng thực gõ sau "::" (giữ nguyên hoa/thường để Esc trả về đúng nguyên văn).
    RawQuery: string
    /// Chuỗi từ khóa đã chuẩn hóa không dấu, chữ thường.
    NormalizedQuery: string
    /// Danh sách ký tự ứng viên khớp hiện tại.
    Candidates: string array
    /// Chỉ số ứng viên đang được chọn trong Candidates (0-based).
    SelectedIndex: int
}

/// Một ứng viên chữ Hán đã xếp hạng trong phiên Pinyin.
type ZhCandidate = {
    PrimaryText: string
    CounterpartText: string
    VietnameseGloss: string
    /// Số âm tiết khớp tính từ đầu truy vấn (phục vụ chốt từng phần ở bước mở rộng).
    MatchedSyllables: int
    /// Độ dài ký tự trong RawQuery tương ứng với phần đã khớp.
    ConsumedRawLength: int
}

/// Phiên gõ tiếng Trung bằng Pinyin đang hoạt động sau ":;" hoặc ":;;".
type ZhSession = {
    /// Tiền tố kích hoạt thực tế người dùng đã gõ (":;" hoặc ":;;") để Esc trả lại đúng nguyên văn.
    TriggerPrefix: string
    /// Chế độ chữ hiện tại (Simplified hoặc Traditional; có thể đảo trực tiếp bằng phím ';').
    Script: ZhScript
    /// Chuỗi người dùng thực gõ sau tiền tố (chữ cái ASCII và dấu nháy đơn ').
    RawQuery: string
    /// Chuỗi Pinyin đã tách âm tiết tốt nhất để hiển thị (vd "xue'xi"); rỗng nếu không hợp lệ.
    SegmentedDisplay: string
    /// Danh sách ứng viên đã chiếu theo Script và xếp hạng.
    Candidates: ZhCandidate array
    /// Chỉ số ứng viên đang được chọn trong Candidates (0-based).
    SelectedIndex: int
}

/// Trang ứng viên hiện tại (tối đa 7 mục/trang) phục vụ cửa sổ popup chọn chiều dọc.
type CandidatePage = {
    /// Mảng chuỗi chính (tương thích ngược với các caller/test Phase 13).
    Items: string array
    /// Mảng mục ứng viên đầy đủ 3 trường (PrimaryText, CounterpartText, VietnameseGloss).
    Entries: CandidateItem array
    /// Chế độ hiển thị popup (0 = Symbol, 1 = Giản thể, 2 = Phồn thể).
    Mode: CandidatePopupMode
    /// Chuỗi hiển thị trên header popup & TSF composition gọn (vd "::mui", ":;xue'xi", ":;;xue'xi").
    HeaderQuery: string
    SelectedInPage: int
    PageIndex: int
    TotalPages: int
    TotalCount: int
    RawQuery: string
}

/// Máy trạng thái hợp nhất của chế độ gõ ký hiệu ("::") và tiếng Trung Pinyin (":;" / ":;;").
[<RequireQualifiedAccess>]
type SymbolModeState =
    /// Không ở trong chế độ lệnh ':'.
    | Idle
    /// Đã nhận 1 dấu ':' hợp lệ ở đầu từ, chờ phím tiếp theo kiểm tra ':' (ký hiệu) hoặc ';' (tiếng Trung).
    | PendingColon
    /// Đã nhận đủ "::", chờ chữ cái đầu tiên của từ khóa ký hiệu.
    | TriggerReady
    /// Đang thu thập từ khóa ký hiệu và hiển thị ứng viên.
    | Collecting of SymbolSession
    /// Đã nhận ":;" hoặc ":;;", chờ chữ cái Pinyin đầu tiên (hoặc ';' để đảo chế độ).
    | ZhTriggerReady of script: ZhScript * triggerPrefix: string
    /// Đang thu thập chuỗi Pinyin và hiển thị ứng viên chữ Hán.
    | ZhCollecting of ZhSession
