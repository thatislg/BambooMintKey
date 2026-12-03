// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
module BambooMintKey.Core.Domain.EngineConfig

open BambooMintKey.Core.Domain
open BambooMintKey.Core.Domain.Types

// Cấu hình hoạt động của Engine Telex + Symbol + Chinese Pinyin
type EngineConfig = {
    // Bật/tắt chế độ gõ tiếng Việt (True: V, False: E)
    IsEnabled: bool
    // Cho phép gõ lặp dấu để khôi phục ký tự thô (ví dụ: 'ss' -> 's', 'aa' -> 'a')
    AllowRepeatKeyUndo: bool
    // Cho phép phím 'w' đứng đầu từ biến thành 'ư' (True: w -> ư, False: w -> w)
    AllowLeadingWAsU: bool
    // Quy chuẩn đặt vị trí dấu thanh (Mới: hòa, xòe / Cũ: hoá, xoè)
    ToneStyle: TonePlacementStyle
    // Cho phép bỏ dấu tự do ở bất kỳ vị trí nào trong từ (Ví dụ: phari -> phải, hoacs -> hoác)
    AllowFreeTonePlacement: bool
    // Bật/tắt thẩm định âm tiết tiếng Việt On-the-fly qua từ điển (FrozenSet). Mặc định: true.
    EnableVietnameseDictionary: bool
    // Bật/tắt tự động hoàn tác từ tiếng Anh On-the-fly (English Backtracking). Mặc định: true.
    EnableEnglishBacktracking: bool
    // Bật/tắt chế độ gõ ký hiệu & icon bằng chuỗi kích hoạt "::" (Phase 13). Mặc định: true.
    EnableSymbolShortcode: bool
    // Bật/tắt chế độ gõ chữ Hán bằng Pinyin ":;" / ":;;" (Phase 14). Mặc định: true.
    EnableChinesePinyin: bool
    // Chế độ chữ Hán mặc định khi gõ ":;" (Simplified hoặc Traditional). Mặc định: Simplified.
    DefaultChineseScript: ZhScript
    // Số lượng ứng viên chữ Hán tối đa cho mỗi truy vấn. Mặc định: 63 (9 trang × 7).
    MaxChineseCandidates: int
}
with
    // Cấu hình mặc định của BambooMintKey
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
    }
