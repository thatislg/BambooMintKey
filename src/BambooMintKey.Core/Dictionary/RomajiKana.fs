// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
namespace BambooMintKey.Core.Dictionary

open System
open System.Collections.Frozen
open System.Collections.Generic
open System.Text

/// Kết quả chuyển đổi một chuỗi Romaji sang Kana (Tầng 1).
[<Struct>]
type KanaConversion = {
    /// Phần đã chuyển hoàn chỉnh sang Hiragana (vd với "nihon" -> "にほ").
    ConvertedHiragana: string
    /// Phần đuôi Romaji đang chờ phím tiếp theo (vd với "nihon" -> "n", "kya" ở "ky" -> "ky").
    PendingRomaji: string
    /// Chuỗi hiển thị trong ô soạn thảo / header popup (vd "にほn", "にほんご").
    DisplayText: string
    /// Khóa Hiragana hoàn chỉnh dùng để tra từ điển & chốt chữ (tự đổi "n" lẻ ở cuối thành "ん": "nihon" -> "にほん").
    LookupHiragana: string
    /// true nếu chuỗi có ít nhất 1 Kana hợp lệ và không chứa phụ âm rác không thể ghép (vd "xyzq").
    IsValidCandidate: bool
}

/// <summary>
/// Bộ chuyển đổi Romaji sang Hiragana / Katakana hỗ trợ đồng thời Hepburn, Kunrei-shiki và Wapuro Romaji (~310 quy tắc).
/// An toàn 100% với NativeAOT (không dùng reflection hay hàm định dạng chuỗi động của F#).
/// Thiết kế theo 014_04_Japanese_Kana_Engine_And_UI_Design.md.
/// </summary>
module RomajiKana =

    let MaxRomajiLength = 40

    let private romajiPairs : (string * string) array = [|
        // Nguyên âm đơn
        ("a", "あ"); ("i", "い"); ("u", "う"); ("e", "え"); ("o", "お")
        ("yi", "い"); ("wu", "う"); ("whu", "う")

        // Hàng K / G
        ("ka", "か"); ("ki", "き"); ("ku", "く"); ("ke", "け"); ("ko", "こ")
        ("ca", "か"); ("cu", "く"); ("co", "こ"); ("qu", "く")
        ("kya", "きゃ"); ("kyi", "きぃ"); ("kyu", "きゅ"); ("kye", "きぇ"); ("kyo", "きょ")
        ("kwa", "くぁ"); ("kwi", "くぃ"); ("kwu", "くぅ"); ("kwe", "くぇ"); ("kwo", "くぉ")
        ("ga", "が"); ("gi", "ぎ"); ("gu", "ぐ"); ("ge", "げ"); ("go", "ご")
        ("gya", "ぎゃ"); ("gyi", "ぎぃ"); ("gyu", "ぎゅ"); ("gye", "ぎぇ"); ("gyo", "ぎょ")
        ("gwa", "ぐぁ"); ("gwi", "ぐぃ"); ("gwu", "ぐぅ"); ("gwe", "ぐぇ"); ("gwo", "ぐぉ")

        // Hàng S / Z / J
        ("sa", "さ"); ("si", "し"); ("shi", "し"); ("ci", "し"); ("su", "す"); ("se", "せ"); ("ce", "せ"); ("so", "そ")
        ("sha", "しゃ"); ("sya", "しゃ"); ("shi", "し"); ("syi", "しぃ")
        ("shu", "しゅ"); ("syu", "しゅ"); ("she", "しぇ"); ("sye", "しぇ"); ("sho", "しょ"); ("syo", "しょ")
        ("swa", "すぁ"); ("swi", "すぃ"); ("swu", "すぅ"); ("swe", "すぇ"); ("swo", "すぉ")
        ("za", "ざ"); ("zi", "じ"); ("ji", "じ"); ("zu", "ず"); ("ze", "ぜ"); ("zo", "ぞ")
        ("ja", "じゃ"); ("jya", "じゃ"); ("zya", "じゃ")
        ("jyi", "じぃ"); ("zyi", "じぃ")
        ("ju", "じゅ"); ("jyu", "じゅ"); ("zyu", "じゅ")
        ("je", "じぇ"); ("jye", "じぇ"); ("zye", "じぇ")
        ("jo", "じょ"); ("jyo", "じょ"); ("zyo", "じょ")

        // Hàng T / D / CH / TS
        ("ta", "た"); ("ti", "ち"); ("chi", "ち"); ("tu", "つ"); ("tsu", "つ"); ("te", "て"); ("to", "と")
        ("cha", "ちゃ"); ("tya", "ちゃ"); ("cya", "ちゃ")
        ("cyi", "ちぃ"); ("tyi", "ちぃ")
        ("chu", "ちゅ"); ("tyu", "ちゅ"); ("cyu", "ちゅ")
        ("che", "ちぇ"); ("tye", "ちぇ"); ("cye", "ちぇ")
        ("cho", "ちょ"); ("tyo", "ちょ"); ("cyo", "ちょ")
        ("tsa", "つぁ"); ("tsi", "つぃ"); ("tse", "つぇ"); ("tso", "つぉ")
        ("tha", "てゃ"); ("thi", "てぃ"); ("thu", "てゅ"); ("the", "てぇ"); ("tho", "てょ")
        ("twa", "とぁ"); ("twi", "とぃ"); ("twu", "とぅ"); ("twe", "とぇ"); ("two", "とぉ")
        ("da", "だ"); ("di", "ぢ"); ("du", "づ"); ("dzu", "づ"); ("de", "で"); ("do", "ど")
        ("dya", "ぢゃ"); ("dyi", "ぢぃ"); ("dyu", "ぢゅ"); ("dye", "ぢぇ"); ("dyo", "ぢょ")
        ("dha", "でゃ"); ("dhi", "でぃ"); ("dhu", "でゅ"); ("dhe", "でぇ"); ("dho", "でょ")
        ("dwa", "どぁ"); ("dwi", "どぃ"); ("dwu", "どぅ"); ("dwe", "どぇ"); ("dwo", "どぉ")

        // Hàng N (riêng "nn" xử lý ngữ cảnh trong convert để hỗ trợ đồng thời cả "konnichiwa" lẫn "konnnichiwa")
        ("na", "な"); ("ni", "に"); ("nu", "ぬ"); ("ne", "ね"); ("no", "の")
        ("nya", "にゃ"); ("nyi", "にぃ"); ("nyu", "にゅ"); ("nye", "にぇ"); ("nyo", "にょ")
        ("n'", "ん"); ("xn", "ん")

        // Hàng H / B / P / F
        ("ha", "は"); ("hi", "ひ"); ("hu", "ふ"); ("fu", "ふ"); ("he", "へ"); ("ho", "ほ")
        ("hya", "ひゃ"); ("hyi", "ひぃ"); ("hyu", "ひゅ"); ("hye", "ひぇ"); ("hyo", "ひょ")
        ("fa", "ふぁ"); ("fi", "ふぃ"); ("fe", "ふぇ"); ("fo", "ふぉ")
        ("fya", "ふゃ"); ("fyu", "ふゅ"); ("fyo", "ふょ")
        ("ba", "ば"); ("bi", "び"); ("bu", "ぶ"); ("be", "べ"); ("bo", "ぼ")
        ("bya", "びゃ"); ("byi", "びぃ"); ("byu", "びゅ"); ("bye", "びぇ"); ("byo", "びょ")
        ("pa", "ぱ"); ("pi", "ぴ"); ("pu", "ぷ"); ("pe", "ぺ"); ("po", "ぽ")
        ("pya", "ぴゃ"); ("pyi", "ぴぃ"); ("pyu", "ぴゅ"); ("pye", "ぴぇ"); ("pyo", "ぴょ")

        // Hàng M
        ("ma", "ま"); ("mi", "み"); ("mu", "む"); ("me", "め"); ("mo", "も")
        ("mya", "みゃ"); ("myi", "みぃ"); ("myu", "みゅ"); ("mye", "みぇ"); ("myo", "みょ")

        // Hàng Y
        ("ya", "や"); ("yu", "ゆ"); ("ye", "いぇ"); ("yo", "よ")

        // Hàng R
        ("ra", "ら"); ("ri", "り"); ("ru", "る"); ("re", "れ"); ("ro", "ろ")
        ("rya", "りゃ"); ("ryi", "りぃ"); ("ryu", "りゅ"); ("rye", "りぇ"); ("ryo", "りょ")

        // Hàng W / V / Q
        ("wa", "わ"); ("wi", "うぃ"); ("we", "うぇ"); ("wo", "を")
        ("wha", "うぁ"); ("whi", "うぃ"); ("whe", "うぇ"); ("who", "うぉ")
        ("va", "ゔぁ"); ("vi", "ゔぃ"); ("vu", "ゔ"); ("ve", "ゔぇ"); ("vo", "ゔぉ")
        ("vya", "ゔゃ"); ("vyi", "ゔぃ"); ("vyu", "ゔゅ"); ("vye", "ゔぇ"); ("vyo", "ゔょ")
        ("qa", "くぁ"); ("qi", "くぃ"); ("qe", "くぇ"); ("qo", "くぉ")

        // Kana nhỏ (x... / l...)
        ("xa", "ぁ"); ("la", "ぁ"); ("xi", "ぃ"); ("li", "ぃ"); ("xu", "ぅ"); ("lu", "ぅ")
        ("xe", "ぇ"); ("le", "ぇ"); ("xo", "ぉ"); ("lo", "ぉ")
        ("xya", "ゃ"); ("lya", "ゃ"); ("xyu", "ゅ"); ("lyu", "ゅ"); ("xyo", "ょ"); ("lyo", "ょ")
        ("xtu", "っ"); ("ltu", "っ"); ("xtsu", "っ"); ("ltsu", "っ")
        ("xwa", "ゎ"); ("lwa", "ゎ"); ("xka", "ヵ"); ("lka", "ヵ"); ("xke", "ヶ"); ("lke", "ヶ")
        ("wyi", "ゐ"); ("wye", "ゑ")
    |]

    let private romajiMap =
        lazy (
            let dict = Dictionary<string, string>(StringComparer.Ordinal)
            for (k, v) in romajiPairs do
                dict[k] <- v
            dict.ToFrozenDictionary(StringComparer.Ordinal)
        )

    let private validPrefixes =
        lazy (
            let hs = HashSet<string>(StringComparer.Ordinal)
            for (k, _) in romajiPairs do
                for len = 1 to k.Length - 1 do
                    hs.Add(k.Substring(0, len)) |> ignore
            hs.Add("tch") |> ignore
            hs.Add("tc") |> ignore
            hs.ToFrozenSet(StringComparer.Ordinal)
        )

    let isAsciiLetter (c: char) : bool =
        (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')

    let private isVowel (c: char) : bool =
        c = 'a' || c = 'i' || c = 'u' || c = 'e' || c = 'o'

    let private canDoubleForSokuon (c: char) : bool =
        c >= 'a' && c <= 'z' && (not (isVowel c)) && c <> 'n'

    /// Chuyển chuỗi Hiragana sang Katakana (giữ nguyên dấu trường âm 'ー' và ký tự khác).
    let hiraganaToKatakana (text: string) : string =
        if String.IsNullOrEmpty text then ""
        else
            let sb = StringBuilder(text.Length)
            for c in text do
                let cp = int c
                if cp >= 0x3041 && cp <= 0x3096 then
                    sb.Append(char (cp + 0x60)) |> ignore
                elif cp = 0x309D then
                    sb.Append('\u30FD') |> ignore
                elif cp = 0x309E then
                    sb.Append('\u30FE') |> ignore
                else
                    sb.Append(c) |> ignore
            sb.ToString()

    /// Kiểm tra chuỗi chỉ gồm toàn ký tự Hiragana/Katakana/trường âm (không chứa Kanji).
    let isPureKana (text: string) : bool =
        if String.IsNullOrEmpty text then false
        else
            let mutable allKana = true
            let mutable i = 0
            while allKana && i < text.Length do
                let cp = int text[i]
                let ok =
                    (cp >= 0x3041 && cp <= 0x3096) ||
                    (cp >= 0x30A1 && cp <= 0x30FC) ||
                    cp = 0x309D || cp = 0x309E
                if not ok then allKana <- false
                i <- i + 1
            allKana

    /// Chuyển đổi chuỗi Romaji người dùng đã gõ sang KanaConversion.
    let convert (rawRomaji: string) : KanaConversion =
        if String.IsNullOrEmpty rawRomaji || rawRomaji.Length > MaxRomajiLength then
            {
                ConvertedHiragana = ""
                PendingRomaji = rawRomaji
                DisplayText = rawRomaji
                LookupHiragana = ""
                IsValidCandidate = false
            }
        else
            let map = romajiMap.Value
            let prefs = validPrefixes.Value
            let lower = rawRomaji.ToLowerInvariant()
            let len = lower.Length
            let hiraSb = StringBuilder(len)
            let mutable pos = 0
            let mutable invalidSeen = false
            let mutable pending = ""

            while not invalidSeen && pos < len do
                let ch = lower[pos]
                if ch = '-' then
                    hiraSb.Append('ー') |> ignore
                    pos <- pos + 1
                elif ch = '\'' then
                    // Dấu nháy đơn lẻ (ngoài "n'") được bỏ qua nhẹ nhàng như ranh giới âm tiết
                    pos <- pos + 1
                elif not (ch >= 'a' && ch <= 'z') then
                    invalidSeen <- true
                else
                    // 1. Thử khớp dài nhất từ 4 -> 1 ký tự trong bảng romajiMap
                    let maxTry = min 4 (len - pos)
                    let mutable matchedLen = 0
                    let mutable matchedKana = ""
                    let mutable tryLen = maxTry
                    while matchedLen = 0 && tryLen >= 1 do
                        let sub = lower.Substring(pos, tryLen)
                        match map.TryGetValue(sub) with
                        | true, kana ->
                            matchedLen <- tryLen
                            matchedKana <- kana
                        | false, _ -> ()
                        tryLen <- tryLen - 1

                    if matchedLen > 0 then
                        hiraSb.Append(matchedKana) |> ignore
                        pos <- pos + matchedLen
                    // 2. Xử lý thông minh "nn":
                    //    - "konnichiwa" / "minna" (nn + nguyên âm/y): tiêu thụ 1 chữ 'n' thành 'ん', nhường 'n' thứ 2 ghép thành "ni"/"na"
                    //    - "konnnichiwa" (3 chữ n kiểu MS IME) hoặc "nihonn" (cuối từ): tiêu thụ cả 2 chữ "nn" thành 'ん'
                    elif ch = 'n' && pos + 1 < len && lower[pos + 1] = 'n' then
                        hiraSb.Append('ん') |> ignore
                        if pos + 2 < len && (isVowel lower[pos + 2] || lower[pos + 2] = 'y') then
                            pos <- pos + 1
                        else
                            pos <- pos + 2
                    // 3. Xử lý cụm đặc biệt "tch" -> 'っ' + tiếp tục từ "ch" (vd "matcha" -> "まっちゃ")
                    elif pos + 2 < len && lower[pos] = 't' && lower[pos + 1] = 'c' && lower[pos + 2] = 'h' then
                        hiraSb.Append('っ') |> ignore
                        pos <- pos + 1
                    // 3. Xử lý phụ âm đôi liên tiếp -> 'っ' (Sokuon, vd "kitte" -> "きって")
                    elif pos + 1 < len && canDoubleForSokuon ch && lower[pos + 1] = ch then
                        if pos + 1 = len - 1 then
                            // Mới gõ "kk" ở cuối chuỗi -> giữ trong pending hoặc chuyển 'っ' + 'k'
                            hiraSb.Append('っ') |> ignore
                            pos <- pos + 1
                        else
                            hiraSb.Append('っ') |> ignore
                            pos <- pos + 1
                    // 4. Xử lý âm mũi 'n' trước phụ âm khác (không phải nguyên âm, không phải 'y', không phải 'n')
                    elif ch = 'n' && pos + 1 < len && (not (isVowel lower[pos + 1])) && lower[pos + 1] <> 'y' && lower[pos + 1] <> 'n' && lower[pos + 1] <> '\'' then
                        hiraSb.Append('ん') |> ignore
                        pos <- pos + 1
                    else
                        // 5. Nếu nằm ở cuối chuỗi và là tiền tố hợp lệ đang gõ dở (vd "n", "k", "sh", "ch", "ts", "ky"...)
                        let rem = lower.Substring(pos)
                        if prefs.Contains(rem) || rem = "n" then
                            pending <- rem
                            pos <- len
                        else
                            invalidSeen <- true

            if invalidSeen then
                {
                    ConvertedHiragana = ""
                    PendingRomaji = rawRomaji
                    DisplayText = rawRomaji
                    LookupHiragana = ""
                    IsValidCandidate = false
                }
            else
                let converted = hiraSb.ToString()
                let lookupHira =
                    if pending = "n" then converted + "ん"
                    else converted
                let hasKana = lookupHira.Length > 0
                {
                    ConvertedHiragana = converted
                    PendingRomaji = pending
                    DisplayText = converted + pending
                    LookupHiragana = lookupHira
                    IsValidCandidate = hasKana
                }
