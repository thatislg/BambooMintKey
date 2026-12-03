// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
module BambooMintKey.Core.Domain.EngineConfig

open BambooMintKey.Core.Domain
open BambooMintKey.Core.Domain.Types

// Cấu hình hoạt động của Engine Telex + Symbol + Chinese Pinyin + Japanese Kana/Kanji
type EngineConfig = {
    IsEnabled: bool
    AllowRepeatKeyUndo: bool
    AllowLeadingWAsU: bool
    ToneStyle: TonePlacementStyle
    AllowFreeTonePlacement: bool
    EnableVietnameseDictionary: bool
    EnableEnglishBacktracking: bool
    // Bật/tắt hệ thống shortcode bắt đầu bằng ':' (Phase 13/14). Mặc định: true.
    EnableSymbolShortcode: bool
    // Bật/tắt chế độ gõ chữ Hán bằng Pinyin ":;" / ":;;" (Phase 14). Mặc định: true.
    EnableChinesePinyin: bool
    DefaultChineseScript: ZhScript
    MaxChineseCandidates: int
    // Bật/tắt chế độ gõ tiếng Nhật bằng Romaji ":'" / ":''" (Phase 14). Mặc định: true.
    EnableJapanese: bool
    JapaneseTriggerChar: char
    DefaultJapaneseScript: JaScript
    MaxJapaneseCandidates: int
}
with
    static member Default = {
        IsEnabled = true
        AllowRepeatKeyUndo = true
        AllowLeadingWAsU = false
        ToneStyle = TonePlacementStyle.Modern
        AllowFreeTonePlacement = true
        EnableVietnameseDictionary = true
        EnableEnglishBacktracking = true
        EnableSymbolShortcode = true
        EnableChinesePinyin = true
        DefaultChineseScript = ZhScript.Simplified
        MaxChineseCandidates = 63
        EnableJapanese = true
        JapaneseTriggerChar = '\''
        DefaultJapaneseScript = JaScript.KanjiHiragana
        MaxJapaneseCandidates = 63
    }
