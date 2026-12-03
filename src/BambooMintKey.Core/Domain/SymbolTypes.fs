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

/// Chế độ chữ tiếng Nhật đầu ra cho Phase 14 (:' / :'').
[<Struct; RequireQualifiedAccess>]
type JaScript =
    | KanjiHiragana
    | Katakana
    member this.Flip() =
        match this with
        | KanjiHiragana -> Katakana
        | Katakana -> KanjiHiragana

/// Chế độ hiển thị của cửa sổ Candidate Popup (truyền qua SharedMemory v2).
[<RequireQualifiedAccess>]
type CandidatePopupMode =
    | Symbol = 0
    | ChineseSimplified = 1
    | ChineseTraditional = 2
    | JapaneseHiragana = 3
    | JapaneseKatakana = 4

/// Một mục ứng viên giàu ngữ nghĩa hiển thị trên Popup (dùng chung cho Ký hiệu, Tiếng Trung và Tiếng Nhật).
[<Struct>]
type CandidateItem = {
    /// Chuỗi chính sẽ được commit khi chọn (ký hiệu, chữ Hán, hoặc Kanji/Hiragana/Katakana).
    PrimaryText: string
    /// Chữ Hán đối ứng (tiếng Trung) hoặc cách đọc Hiragana (tiếng Nhật); "" nếu không cần hiển thị.
    CounterpartText: string
    /// Nghĩa tiếng Việt rút gọn (với tiếng Nhật có thể mang tiền tố "<han_viet>\u001F<gloss_vi>").
    VietnameseGloss: string
}

/// Một mục trong từ điển ký hiệu: từ khóa đã chuẩn hóa ánh xạ sang danh sách ký tự Unicode.
type SymbolEntry = {
    Keyword: string
    Symbols: string array
}

/// Phiên tra cứu ký hiệu đang hoạt động sau chuỗi kích hoạt "::".
type SymbolSession = {
    RawQuery: string
    NormalizedQuery: string
    Candidates: string array
    SelectedIndex: int
}

/// Một ứng viên CJK đã xếp hạng trong phiên Pinyin hoặc Kana.
type ZhCandidate = {
    PrimaryText: string
    CounterpartText: string
    VietnameseGloss: string
    MatchedSyllables: int
    ConsumedRawLength: int
}

/// Phiên gõ tiếng Trung bằng Pinyin đang hoạt động sau ":;" hoặc ":;;".
type ZhSession = {
    TriggerPrefix: string
    Script: ZhScript
    RawQuery: string
    SegmentedDisplay: string
    Candidates: ZhCandidate array
    SelectedIndex: int
}

/// Phiên gõ tiếng Nhật bằng Romaji đang hoạt động sau ":'" hoặc ":''".
type JaSession = {
    TriggerPrefix: string
    Script: JaScript
    RawRomaji: string
    DisplayKana: string
    LookupKana: string
    Candidates: ZhCandidate array
    SelectedIndex: int
}

/// Trang ứng viên hiện tại (tối đa 7 mục/trang) phục vụ cửa sổ popup chọn chiều dọc.
type CandidatePage = {
    Items: string array
    Entries: CandidateItem array
    Mode: CandidatePopupMode
    HeaderQuery: string
    SelectedInPage: int
    PageIndex: int
    TotalPages: int
    TotalCount: int
    RawQuery: string
}

/// Máy trạng thái hợp nhất của chế độ gõ ký hiệu ("::"), tiếng Trung (":;") và tiếng Nhật (":'").
[<RequireQualifiedAccess>]
type SymbolModeState =
    | Idle
    | PendingColon
    | TriggerReady
    | Collecting of SymbolSession
    | ZhTriggerReady of script: ZhScript * triggerPrefix: string
    | ZhCollecting of ZhSession
    | JaTriggerReady of script: JaScript * triggerPrefix: string
    | JaCollecting of JaSession
