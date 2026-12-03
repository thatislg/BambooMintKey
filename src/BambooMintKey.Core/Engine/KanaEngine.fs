// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
namespace BambooMintKey.Core.Engine

open System
open System.Collections.Generic
open BambooMintKey.Core.Domain
open BambooMintKey.Core.Domain.Types
open BambooMintKey.Core.Domain.EngineConfig
open BambooMintKey.Core.Dictionary

/// <summary>
/// Máy trạng thái thuần (pure) cho chế độ gõ tiếng Nhật bằng Romaji ":'" / ":''" (Phase 14).
/// Chuyển đổi 2 tầng: Romaji -> Hiragana/Katakana (luôn chạy kể cả không có từ điển) -> Kanji + Âm Hán Việt + Nghĩa Việt.
/// An toàn 100% với NativeAOT (không dùng reflection hay hàm định dạng chuỗi động của F#).
/// Thiết kế theo 014_04_Japanese_Kana_Engine_And_UI_Design.md.
/// </summary>
module KanaEngine =

    let PageSize = CandidateNav.PageSize

    let private isLineBreakChar (c: char) : bool = c = '\n' || c = '\r'

    let private isTriggerBoundaryChar (c: char) : bool =
        Char.IsWhiteSpace c || c = '(' || c = '[' || c = '{' || c = '"' || c = '\''

    let private emptyWithBoundary (canStart: bool) : WordState =
        { WordState.Empty with CanStartSymbolTrigger = canStart }

    let private withSymbolState (symbolState: SymbolModeState) (displayText: string) : WordState =
        { WordState.Empty with
            TransformedText = displayText
            SymbolState = symbolState
            CanStartSymbolTrigger = false }

    /// Chuỗi hiển thị ở header popup và TSF composition gọn khi có UI host (vd ":'にほんご" hoặc ":'にほn").
    let getHeaderQuery (session: JaSession) : string =
        let body =
            if String.IsNullOrEmpty session.DisplayKana then session.RawRomaji
            else session.DisplayKana
        session.TriggerPrefix + body

    /// Chuỗi Inline Preview fallback khi BambooMintKey.UI không chạy.
    let formatPreview (session: JaSession) : string =
        match session.Candidates.Length with
        | 0 -> session.TriggerPrefix + session.RawRomaji
        | 1 -> getHeaderQuery session + " " + session.Candidates[0].PrimaryText
        | n ->
            getHeaderQuery session + " " + session.Candidates[session.SelectedIndex].PrimaryText
            + " (" + string (session.SelectedIndex + 1) + "/" + string n + ")"

    /// Xếp hạng ứng viên tiếng Nhật cho cả chế độ KanjiHiragana (:' / あ) và Katakana (:'' / ア).
    let private buildCandidates
        (storeOpt: CjkDictStore option)
        (script: JaScript)
        (conv: KanaConversion)
        (rawLen: int)
        (maxCandidates: int)
        : ZhCandidate array =
        if not conv.IsValidCandidate || String.IsNullOrEmpty conv.LookupHiragana || maxCandidates <= 0 then
            [||]
        else
            let hira = conv.LookupHiragana
            let kata = RomajiKana.hiraganaToKatakana hira
            let canLookupDict = (conv.PendingRomaji = "" || conv.PendingRomaji = "n")

            // Hỗ trợ người dùng gõ phiên âm Hepburn thông dụng "konnichiwa" / "konbanwa" (thay vì "konnichiha" / "konbanha")
            // vẫn gợi ý chính xác "こんにちは" / "こんばんは" ngay ở vị trí số 1.
            let dictLookupKey =
                if hira = "こんにちわ" then "こんにちは"
                elif hira = "こんばんわ" then "こんばんは"
                else hira

            let exactEntries =
                match storeOpt with
                | Some store when canLookupDict -> JaDictionary.lookupExactIn store dictLookupKey maxCandidates
                | _ -> [||]

            let prefixEntries =
                match storeOpt with
                | Some store when canLookupDict && dictLookupKey.Length >= 2 ->
                    JaDictionary.lookupPrefixWithReadingIn store dictLookupKey (Some dictLookupKey) 64 10
                | _ -> [||]

            // Tìm nghĩa tiếng Việt của mục trùng bề mặt Hiragana / Katakana (nếu có trong từ điển, vd コーヒー -> cà phê)
            let findMatchingGloss (targetSurface: string) : string =
                match exactEntries |> Array.tryFind (fun e -> e.PrimarySurface = targetSurface && not (String.IsNullOrEmpty e.GlossPayload)) with
                | Some found -> found.GlossPayload
                | None -> ""

            let seen = HashSet<string>(StringComparer.Ordinal)
            let results = ResizeArray<ZhCandidate>(min maxCandidates (exactEntries.Length + prefixEntries.Length + 2))

            let addCandidate (surface: string) (readingIfKanji: string) (glossPayload: string) =
                if results.Count < maxCandidates && not (String.IsNullOrEmpty surface) && seen.Add(surface) then
                    let counterpart =
                        if RomajiKana.isPureKana surface then ""
                        else readingIfKanji
                    results.Add({
                        PrimaryText = surface
                        CounterpartText = counterpart
                        VietnameseGloss = glossPayload
                        MatchedSyllables = hira.Length
                        ConsumedRawLength = rawLen
                    })

            match script with
            | JaScript.KanjiHiragana ->
                // 1. Tối đa 4 ứng viên khớp chính xác đầu tiên theo trọng số (ví dụ 日本語, ありがとう...)
                let topDirectCount = min 4 exactEntries.Length
                for i = 0 to topDirectCount - 1 do
                    let e = exactEntries[i]
                    addCandidate e.PrimarySurface hira e.GlossPayload

                // 2. Luôn đảm bảo Hiragana & Katakana nguyên văn xuất hiện ngay trên Trang 1
                //    (nếu còn đuôi phụ âm lẻ khác 'n', nối tạm đuôi đó vào Kana để không mất ký tự đang gõ)
                let tailPending = if conv.PendingRomaji = "n" then "" else conv.PendingRomaji
                let fullHira = hira + tailPending
                let fullKata = kata + tailPending
                addCandidate fullHira "" (if tailPending = "" then findMatchingGloss fullHira else "")
                addCandidate fullKata "" (if tailPending = "" then findMatchingGloss fullKata else "")

                // 3. Phần còn lại của khớp chính xác
                for i = topDirectCount to exactEntries.Length - 1 do
                    let e = exactEntries[i]
                    addCandidate e.PrimarySurface hira e.GlossPayload

                // 4. Gợi ý mở rộng cụm từ dài hơn (vd gõ :'nihon gợi ý thêm 日本語, 日本人)
                for (fullReading, e) in prefixEntries do
                    addCandidate e.PrimarySurface fullReading e.GlossPayload

            | JaScript.Katakana ->
                let tailPending = if conv.PendingRomaji = "n" then "" else conv.PendingRomaji
                let fullKata = kata + tailPending
                let fullHira = hira + tailPending

                // 1. Katakana nguyên văn đứng số 1 (kế thừa luôn nghĩa tiếng Việt nếu có trong từ điển)
                addCandidate fullKata "" (if tailPending = "" then findMatchingGloss fullKata else "")

                // 2. Các từ Katakana khớp chính xác / tiền tố trong từ điển (vd コーヒー店)
                for e in exactEntries do
                    if (e.PosFlags &&& JaDictionary.PosFlagKatakana) <> 0us then
                        addCandidate e.PrimarySurface hira e.GlossPayload
                for (fullReading, e) in prefixEntries do
                    if (e.PosFlags &&& JaDictionary.PosFlagKatakana) <> 0us then
                        addCandidate e.PrimarySurface fullReading e.GlossPayload

                // 3. Hiragana nguyên văn + các ứng viên Kanji còn lại
                addCandidate fullHira "" (if tailPending = "" then findMatchingGloss fullHira else "")
                for e in exactEntries do
                    addCandidate e.PrimarySurface hira e.GlossPayload

            results.ToArray()

    /// Dựng phiên JaSession với kho từ điển tùy chọn (cho phép truyền None hoặc in-memory store trong unit test).
    let buildSessionWithStore
        (storeOpt: CjkDictStore option)
        (triggerPrefix: string)
        (script: JaScript)
        (rawRomaji: string)
        (maxCandidates: int)
        : JaSession =
        let conv = RomajiKana.convert rawRomaji
        let candidates = buildCandidates storeOpt script conv rawRomaji.Length maxCandidates
        {
            TriggerPrefix = triggerPrefix
            Script = script
            RawRomaji = rawRomaji
            DisplayKana = if conv.IsValidCandidate then conv.DisplayText else ""
            LookupKana = conv.LookupHiragana
            Candidates = candidates
            SelectedIndex = 0
        }

    let tryGetCandidatePage (session: JaSession) : CandidatePage option =
        if session.Candidates.Length = 0 then
            None
        else
            let total = session.Candidates.Length
            let totalPages = (total + PageSize - 1) / PageSize
            let pageIdx = session.SelectedIndex / PageSize
            let pageStart = pageIdx * PageSize
            let pageCount = min PageSize (total - pageStart)
            let items = Array.zeroCreate<string> pageCount
            let entries = Array.zeroCreate<CandidateItem> pageCount
            for i = 0 to pageCount - 1 do
                let c = session.Candidates[pageStart + i]
                items[i] <- c.PrimaryText
                entries[i] <- {
                    PrimaryText = c.PrimaryText
                    CounterpartText = c.CounterpartText
                    VietnameseGloss = c.VietnameseGloss
                }

            let mode =
                match session.Script with
                | JaScript.KanjiHiragana -> CandidatePopupMode.JapaneseHiragana
                | JaScript.Katakana -> CandidatePopupMode.JapaneseKatakana

            Some {
                Items = items
                Entries = entries
                Mode = mode
                HeaderQuery = getHeaderQuery session
                SelectedInPage = session.SelectedIndex - pageStart
                PageIndex = pageIdx
                TotalPages = totalPages
                TotalCount = total
                RawQuery = session.RawRomaji
            }

    /// Bắt đầu trạng thái JaTriggerReady (mặc định ":'") khi đang ở PendingColon và nhận ký tự kích hoạt tiếng Nhật.
    let enterTriggerReady (config: EngineConfig) : WordState * EngineAction =
        let pfx = ":" + string config.JapaneseTriggerChar
        let st = SymbolModeState.JaTriggerReady(config.DefaultJapaneseScript, pfx)
        (withSymbolState st pfx, EngineAction.UpdateComposition pfx)

    /// Xử lý một phím trong nhánh JaTriggerReady hoặc JaCollecting.
    let processKeyWithStore
        (storeOpt: CjkDictStore option)
        (state: WordState)
        (input: KeyInput)
        (config: EngineConfig)
        : WordState * EngineAction =
        let trigCh = config.JapaneseTriggerChar
        let basePfx = ":" + string trigCh
        let altPfx = ":" + string trigCh + string trigCh

        match state.SymbolState with
        | SymbolModeState.JaTriggerReady (script, triggerPrefix) ->
            match input with
            | KeyInput.WordBreak c when c = trigCh ->
                if triggerPrefix = basePfx then
                    let flipped = script.Flip()
                    let nextState = SymbolModeState.JaTriggerReady(flipped, altPfx)
                    (withSymbolState nextState altPfx, EngineAction.UpdateComposition altPfx)
                else
                    // Gõ đến ":'''" -> thoát an toàn nguyên văn
                    (emptyWithBoundary false, EngineAction.Commit (triggerPrefix + string trigCh))

            | KeyInput.Char c when RomajiKana.isAsciiLetter c ->
                let session = buildSessionWithStore storeOpt triggerPrefix script (string c) config.MaxJapaneseCandidates
                let preview = formatPreview session
                (withSymbolState (SymbolModeState.JaCollecting session) preview, EngineAction.UpdateComposition preview)

            | KeyInput.Char c ->
                (emptyWithBoundary false, EngineAction.Commit (triggerPrefix + string c))

            | KeyInput.Backspace ->
                if triggerPrefix = altPfx then
                    let defState = SymbolModeState.JaTriggerReady(config.DefaultJapaneseScript, basePfx)
                    (withSymbolState defState basePfx, EngineAction.UpdateComposition basePfx)
                else
                    (withSymbolState SymbolModeState.PendingColon ":", EngineAction.UpdateComposition ":")

            | KeyInput.Escape ->
                (emptyWithBoundary false, EngineAction.Commit triggerPrefix)

            | KeyInput.Tab _ ->
                (emptyWithBoundary true, EngineAction.Commit (triggerPrefix + "\t"))

            | KeyInput.WordBreak c ->
                let committed = if isLineBreakChar c then triggerPrefix else triggerPrefix + string c
                (emptyWithBoundary (isTriggerBoundaryChar c), EngineAction.Commit committed)

            | KeyInput.ArrowUp
            | KeyInput.ArrowDown
            | KeyInput.ArrowLeft
            | KeyInput.ArrowRight
            | KeyInput.NonCharacter ->
                (emptyWithBoundary true, EngineAction.Commit triggerPrefix)

        | SymbolModeState.JaCollecting session ->
            let moveSelection (nextIdx: int) =
                let nextSession = { session with SelectedIndex = nextIdx }
                let preview = formatPreview nextSession
                (withSymbolState (SymbolModeState.JaCollecting nextSession) preview, EngineAction.UpdateComposition preview)

            match input with
            | KeyInput.Char c when c >= '1' && c <= '7' && session.Candidates.Length > 0 ->
                match CandidateNav.tryResolvePageDigit session.SelectedIndex session.Candidates.Length c with
                | Some targetIdx ->
                    (emptyWithBoundary true, EngineAction.Commit session.Candidates[targetIdx].PrimaryText)
                | None ->
                    (state, EngineAction.UpdateComposition (formatPreview session))

            | KeyInput.Char c when RomajiKana.isAsciiLetter c ->
                if session.RawRomaji.Length >= RomajiKana.MaxRomajiLength then
                    (state, EngineAction.UpdateComposition (formatPreview session))
                else
                    let nextSession =
                        buildSessionWithStore storeOpt session.TriggerPrefix session.Script (session.RawRomaji + string c) config.MaxJapaneseCandidates
                    let preview = formatPreview nextSession
                    (withSymbolState (SymbolModeState.JaCollecting nextSession) preview, EngineAction.UpdateComposition preview)

            // Trong phiên tiếng Nhật: '-' là trường âm 'ー' (ko-hi- -> こーひー), '\'' dùng để chốt âm mũi n' (kan'i -> かんい)
            | KeyInput.WordBreak '-' when session.RawRomaji.Length > 0 ->
                if session.RawRomaji.Length >= RomajiKana.MaxRomajiLength then
                    (state, EngineAction.UpdateComposition (formatPreview session))
                else
                    let nextSession =
                        buildSessionWithStore storeOpt session.TriggerPrefix session.Script (session.RawRomaji + "-") config.MaxJapaneseCandidates
                    let preview = formatPreview nextSession
                    (withSymbolState (SymbolModeState.JaCollecting nextSession) preview, EngineAction.UpdateComposition preview)

            | KeyInput.WordBreak '\'' when session.RawRomaji.Length > 0 && not (session.RawRomaji.EndsWith("'", StringComparison.Ordinal)) ->
                if session.RawRomaji.Length >= RomajiKana.MaxRomajiLength then
                    (state, EngineAction.UpdateComposition (formatPreview session))
                else
                    let nextSession =
                        buildSessionWithStore storeOpt session.TriggerPrefix session.Script (session.RawRomaji + "'") config.MaxJapaneseCandidates
                    let preview = formatPreview nextSession
                    (withSymbolState (SymbolModeState.JaCollecting nextSession) preview, EngineAction.UpdateComposition preview)

            | KeyInput.WordBreak ';' when session.Candidates.Length > 0 ->
                // Phím ';' lật tức thì giữa Kanji+Hiragana (あ) và Katakana (ア)
                let flippedScript = session.Script.Flip()
                let flippedSession =
                    buildSessionWithStore storeOpt session.TriggerPrefix flippedScript session.RawRomaji config.MaxJapaneseCandidates
                let preview = formatPreview flippedSession
                (withSymbolState (SymbolModeState.JaCollecting flippedSession) preview, EngineAction.UpdateComposition preview)

            | KeyInput.Char c ->
                (emptyWithBoundary false, EngineAction.Commit (session.TriggerPrefix + session.RawRomaji + string c))

            | KeyInput.Backspace ->
                if session.RawRomaji.Length <= 1 then
                    let readyState = SymbolModeState.JaTriggerReady(session.Script, session.TriggerPrefix)
                    (withSymbolState readyState session.TriggerPrefix, EngineAction.UpdateComposition session.TriggerPrefix)
                else
                    let trimmed = session.RawRomaji.Substring(0, session.RawRomaji.Length - 1)
                    let nextSession =
                        buildSessionWithStore storeOpt session.TriggerPrefix session.Script trimmed config.MaxJapaneseCandidates
                    let preview = formatPreview nextSession
                    (withSymbolState (SymbolModeState.JaCollecting nextSession) preview, EngineAction.UpdateComposition preview)

            | KeyInput.Tab isShift ->
                let n = session.Candidates.Length
                if n > 0 then
                    let nextIdx = if isShift then CandidateNav.prevItem session.SelectedIndex n else CandidateNav.nextItem session.SelectedIndex n
                    moveSelection nextIdx
                else
                    (emptyWithBoundary true, EngineAction.Commit (session.TriggerPrefix + session.RawRomaji + "\t"))

            | KeyInput.ArrowDown ->
                let n = session.Candidates.Length
                if n > 0 then moveSelection (CandidateNav.nextItem session.SelectedIndex n)
                else (emptyWithBoundary true, EngineAction.Commit (session.TriggerPrefix + session.RawRomaji))

            | KeyInput.ArrowUp ->
                let n = session.Candidates.Length
                if n > 0 then moveSelection (CandidateNav.prevItem session.SelectedIndex n)
                else (emptyWithBoundary true, EngineAction.Commit (session.TriggerPrefix + session.RawRomaji))

            | KeyInput.ArrowRight ->
                let n = session.Candidates.Length
                if n > 0 then moveSelection (CandidateNav.nextPage session.SelectedIndex n)
                else (emptyWithBoundary true, EngineAction.Commit (session.TriggerPrefix + session.RawRomaji))

            | KeyInput.ArrowLeft ->
                let n = session.Candidates.Length
                if n > 0 then moveSelection (CandidateNav.prevPage session.SelectedIndex n)
                else (emptyWithBoundary true, EngineAction.Commit (session.TriggerPrefix + session.RawRomaji))

            | KeyInput.WordBreak c ->
                if (c = ' ' || isLineBreakChar c) && session.Candidates.Length > 0 then
                    let chosen = session.Candidates[session.SelectedIndex].PrimaryText
                    (emptyWithBoundary true, EngineAction.Commit chosen)
                else
                    let committed =
                        if isLineBreakChar c then session.TriggerPrefix + session.RawRomaji
                        else session.TriggerPrefix + session.RawRomaji + string c
                    (emptyWithBoundary (isTriggerBoundaryChar c), EngineAction.Commit committed)

            | KeyInput.Escape ->
                (emptyWithBoundary false, EngineAction.Commit (session.TriggerPrefix + session.RawRomaji))

            | KeyInput.NonCharacter ->
                (emptyWithBoundary true, EngineAction.Commit (session.TriggerPrefix + session.RawRomaji))

        | _ ->
            (state, EngineAction.PassThrough)

    let processKey (state: WordState) (input: KeyInput) (config: EngineConfig) : WordState * EngineAction =
        processKeyWithStore (JaDictionary.getDefaultStore ()) state input config
