// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
namespace BambooMintKey.Core.Engine

open System
open System.Collections.Generic
open System.Text
open BambooMintKey.Core.Domain
open BambooMintKey.Core.Domain.Types
open BambooMintKey.Core.Domain.EngineConfig
open BambooMintKey.Core.Dictionary

/// <summary>
/// Máy trạng thái thuần (pure) cho chế độ gõ chữ Hán bằng Pinyin ":;" / ":;;" (Phase 14).
/// Hỗ trợ tách âm tiết DAG, xếp hạng 3 tầng, ánh xạ Giản/Phồn kèm nghĩa tiếng Việt,
/// và phím ';' lật nhanh Giản ↔ Phồn ngay trong phiên đang mở.
/// Tuyệt đối không dùng hàm định dạng chuỗi động của F# để an toàn 100% với NativeAOT.
/// Thiết kế theo 014_01_Chinese_Pinyin_Engine_And_UI_Design.md.
/// </summary>
module PinyinEngine =

    let PageSize = 7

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

    /// Chuỗi hiển thị ở header popup và TSF composition gọn khi có UI host (vd ":;xue'xi").
    let getHeaderQuery (session: ZhSession) : string =
        let body =
            if String.IsNullOrEmpty session.SegmentedDisplay then session.RawQuery
            else session.SegmentedDisplay
        session.TriggerPrefix + body

    /// Chuỗi Inline Preview fallback khi BambooMintKey.UI không chạy:
    /// - 0 ứng viên: ":;abcxyz"
    /// - 1 ứng viên: ":;ni'hao 你好"
    /// - >1 ứng viên: ":;xue'xi 学习 (1/9)"
    let formatPreview (session: ZhSession) : string =
        match session.Candidates.Length with
        | 0 -> session.TriggerPrefix + session.RawQuery
        | 1 -> getHeaderQuery session + " " + session.Candidates[0].PrimaryText
        | n ->
            getHeaderQuery session + " " + session.Candidates[session.SelectedIndex].PrimaryText
            + " (" + string (session.SelectedIndex + 1) + "/" + string n + ")"

    let private trimGlossClause (gloss: string) : string =
        if String.IsNullOrEmpty gloss then ""
        else
            let semiIdx = gloss.IndexOf(';')
            if semiIdx > 0 then gloss.Substring(0, semiIdx).Trim()
            else gloss.Trim()

    let private truncateVietnamese (text: string) (maxChars: int) : string =
        if String.IsNullOrEmpty text || text.Length <= maxChars then
            text
        else
            let cut = text.Substring(0, maxChars - 1)
            let lastSpace = cut.LastIndexOf(' ')
            if lastSpace >= 10 then
                cut.Substring(0, lastSpace).TrimEnd(' ', ';', ',', '/') + "…"
            else
                cut + "…"

    [<Struct>]
    type private RankedRawItem = {
        Entry: RawZhEntry
        MatchedSyllables: int
        ConsumedRawLength: int
        Tier: int
    }

    /// Chiếu danh sách bản ghi thô sang chế độ Script (Simplified gộp trùng chữ Giản; Traditional giữ riêng từng biến thể Phồn).
    let private projectByScript (script: ZhScript) (maxCandidates: int) (rawItems: ResizeArray<RankedRawItem>) : ZhCandidate array =
        if rawItems.Count = 0 || maxCandidates <= 0 then
            [||]
        else
            match script with
            | ZhScript.Simplified ->
                // Gom nhóm theo Simp trong cùng Tier để gộp các cặp 1-nhiều (vd 发 -> 發 / 髮)
                let indexBySimp = Dictionary<string, int>(StringComparer.Ordinal)
                let tradVariants = ResizeArray<ResizeArray<string>>()
                let glossVariants = ResizeArray<ResizeArray<string>>()
                let baseMeta = ResizeArray<string * int * int>()

                for item in rawItems do
                    let simp = item.Entry.Simplified
                    let trad =
                        if String.IsNullOrEmpty item.Entry.Traditional then simp
                        else item.Entry.Traditional
                    let gloss = item.Entry.VietnameseGloss

                    match indexBySimp.TryGetValue(simp) with
                    | true, existingIdx ->
                        let tList = tradVariants[existingIdx]
                        if trad <> simp && tList.Count < 2 && not (tList.Contains(trad)) then
                            tList.Add(trad)
                        let gList = glossVariants[existingIdx]
                        if not (String.IsNullOrEmpty gloss) && gList.Count < 2 then
                            let shortClause = trimGlossClause gloss
                            if not (String.IsNullOrEmpty shortClause) && not (gList.Contains(shortClause)) then
                                gList.Add(shortClause)
                    | false, _ ->
                        if baseMeta.Count < maxCandidates then
                            let newIdx = baseMeta.Count
                            indexBySimp[simp] <- newIdx
                            baseMeta.Add((simp, item.MatchedSyllables, item.ConsumedRawLength))

                            let tList = ResizeArray<string>(2)
                            if trad <> simp then tList.Add(trad)
                            tradVariants.Add(tList)

                            let gList = ResizeArray<string>(2)
                            if not (String.IsNullOrEmpty gloss) then
                                gList.Add(gloss)
                            glossVariants.Add(gList)

                let outArr = Array.zeroCreate<ZhCandidate> baseMeta.Count
                for i = 0 to baseMeta.Count - 1 do
                    let (simp, matchedSyls, consumedLen) = baseMeta[i]
                    let tList = tradVariants[i]
                    let counterpart =
                        if tList.Count = 0 then ""
                        elif tList.Count = 1 then tList[0]
                        else tList[0] + " / " + tList[1]

                    let gList = glossVariants[i]
                    let mergedGloss =
                        if gList.Count = 0 then ""
                        elif gList.Count = 1 then truncateVietnamese gList[0] 38
                        else truncateVietnamese (trimGlossClause gList[0] + " / " + gList[1]) 38

                    outArr[i] <- {
                        PrimaryText = simp
                        CounterpartText = counterpart
                        VietnameseGloss = mergedGloss
                        MatchedSyllables = matchedSyls
                        ConsumedRawLength = consumedLen
                    }
                outArr

            | ZhScript.Traditional ->
                let seenTrad = HashSet<string>(StringComparer.Ordinal)
                let results = ResizeArray<ZhCandidate>(min maxCandidates rawItems.Count)

                for item in rawItems do
                    if results.Count < maxCandidates then
                        let simp = item.Entry.Simplified
                        let trad =
                            if String.IsNullOrEmpty item.Entry.Traditional then simp
                            else item.Entry.Traditional
                        if seenTrad.Add(trad) then
                            let counterpart = if trad = simp then "" else simp
                            results.Add({
                                PrimaryText = trad
                                CounterpartText = counterpart
                                VietnameseGloss = truncateVietnamese item.Entry.VietnameseGloss 38
                                MatchedSyllables = item.MatchedSyllables
                                ConsumedRawLength = item.ConsumedRawLength
                            })

                results.ToArray()

    /// Dựng phiên ZhSession từ kho từ điển cụ thể (cho phép truyền store in-memory trong unit test).
    let buildSessionWithStore
        (storeOpt: ZhDictStore option)
        (triggerPrefix: string)
        (script: ZhScript)
        (rawQuery: string)
        (maxCandidates: int)
        : ZhSession =
        let rawPaths = PinyinSyllables.segment rawQuery
        if rawPaths.Length = 0 then
            {
                TriggerPrefix = triggerPrefix
                Script = script
                RawQuery = rawQuery
                SegmentedDisplay = ""
                Candidates = [||]
                SelectedIndex = 0
            }
        else
            match storeOpt with
            | None ->
                let fallbackSeg = PinyinSyllables.formatKey rawPaths[0]
                {
                    TriggerPrefix = triggerPrefix
                    Script = script
                    RawQuery = rawQuery
                    SegmentedDisplay = fallbackSeg
                    Candidates = [||]
                    SelectedIndex = 0
                }
            | Some store ->
                // Xếp hạng lại các phương án tách có cùng điểm phạt cấu trúc theo trọng số khớp thực tế trong từ điển
                // (giúp "changan" ưu tiên "chang'an" [长安] lên trên "chan'gan", và "fangan" hiện cả "方案" lẫn "反感")
                let orderedPaths =
                    rawPaths
                    |> Array.mapi (fun origIdx p ->
                        let key = PinyinSyllables.formatKey p
                        let exactW =
                            if p.Tokens.Length > 0 && p.Tokens[p.Tokens.Length - 1].IsComplete then
                                int (ZhDictionary.getExactKeyMaxWeight store key)
                            else
                                0
                        (p, key, exactW, origIdx))
                    |> Array.sortWith (fun (_, _, wA, idxA) (_, _, wB, idxB) ->
                        let pA = rawPaths[idxA].StructuralPenalty
                        let pB = rawPaths[idxB].StructuralPenalty
                        let penCmp = compare pA pB
                        if penCmp <> 0 then penCmp
                        else
                            let wCmp = compare wB wA
                            if wCmp <> 0 then wCmp else compare idxA idxB)

                let bestPath, _, _, _ = orderedPaths[0]
                let segmentedDisplay = PinyinSyllables.formatKey bestPath
                let rawItems = ResizeArray<RankedRawItem>(maxCandidates * 2)

                // Tầng 1a: Khớp chính xác toàn chuỗi trên tất cả các cách tách hợp lệ (gộp rồi sắp theo Weight giảm dần)
                let tier1Exact = ResizeArray<RankedRawItem>()
                for (path, key, _, _) in orderedPaths do
                    let tokCnt = path.Tokens.Length
                    if tokCnt > 0 && path.Tokens[tokCnt - 1].IsComplete then
                        let consumed = path.Tokens[tokCnt - 1].RawEnd
                        let matches = ZhDictionary.lookupExactIn store key maxCandidates
                        for m in matches do
                            tier1Exact.Add({
                                Entry = m
                                MatchedSyllables = tokCnt
                                ConsumedRawLength = consumed
                                Tier = 1
                            })

                if tier1Exact.Count > 1 && orderedPaths.Length > 1 then
                    let arr = tier1Exact.ToArray()
                    Array.Sort(arr, Comparison<RankedRawItem>(fun a b -> compare b.Entry.Weight a.Entry.Weight))
                    rawItems.AddRange(arr)
                else
                    rawItems.AddRange(tier1Exact)

                // Tầng 1b: Khớp tiền tố cùng số âm tiết khi âm tiết cuối đang gõ dở (vd "xue'x" -> 学习, 学校)
                // hoặc khi chuỗi >= 2 âm tiết mà âm cuối có thể mở rộng thêm (vd "jin'ti" -> 今天)
                for (path, key, _, _) in orderedPaths do
                    let tokCnt = path.Tokens.Length
                    if tokCnt > 0 then
                        let lastTok = path.Tokens[tokCnt - 1]
                        if not lastTok.IsComplete || tokCnt >= 2 then
                            let excludeOpt = if lastTok.IsComplete then Some key else None
                            let prefixLimit = if lastTok.IsComplete then 16 else maxCandidates
                            let prefMatches =
                                ZhDictionary.lookupPrefixIn store key (Some tokCnt) excludeOpt 256 prefixLimit
                            for m in prefMatches do
                                rawItems.Add({
                                    Entry = m
                                    MatchedSyllables = tokCnt
                                    ConsumedRawLength = rawQuery.Length
                                    Tier = 2
                                })

                // Tầng 2: Cụm từ dài hơn mở rộng thêm âm tiết (gợi ý trước, tối đa 6 mục)
                let bestTokCnt = bestPath.Tokens.Length
                if bestTokCnt > 0 && bestPath.Tokens[bestTokCnt - 1].IsComplete && rawItems.Count < maxCandidates then
                    let bestKey = PinyinSyllables.formatKey bestPath
                    let longerPrefix = bestKey + "'"
                    let longerMatches = ZhDictionary.lookupPrefixIn store longerPrefix None None 96 6
                    for m in longerMatches do
                        rawItems.Add({
                            Entry = m
                            MatchedSyllables = bestTokCnt
                            ConsumedRawLength = rawQuery.Length
                            Tier = 3
                        })

                // Tầng 3: Ứng viên chữ đơn của âm tiết đầu tiên khi truy vấn có >= 2 âm tiết
                if bestTokCnt >= 2 && bestPath.Tokens[0].IsComplete && rawItems.Count < maxCandidates then
                    let firstTok = bestPath.Tokens[0]
                    let singleMatches = ZhDictionary.lookupExactIn store firstTok.Text 14
                    for m in singleMatches do
                        rawItems.Add({
                            Entry = m
                            MatchedSyllables = 1
                            ConsumedRawLength = firstTok.RawEnd
                            Tier = 4
                        })

                let projected = projectByScript script maxCandidates rawItems
                {
                    TriggerPrefix = triggerPrefix
                    Script = script
                    RawQuery = rawQuery
                    SegmentedDisplay = segmentedDisplay
                    Candidates = projected
                    SelectedIndex = 0
                }

    /// Dựng phiên ZhSession với kho từ điển mặc định.
    let buildSession (config: EngineConfig) (triggerPrefix: string) (script: ZhScript) (rawQuery: string) : ZhSession =
        buildSessionWithStore (ZhDictionary.getDefaultStore ()) triggerPrefix script rawQuery config.MaxChineseCandidates

    /// Tạo trang CandidatePage (tối đa 7 mục/trang) cho phiên tiếng Trung hiện tại.
    let tryGetCandidatePage (session: ZhSession) : CandidatePage option =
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
                | ZhScript.Simplified -> CandidatePopupMode.ChineseSimplified
                | ZhScript.Traditional -> CandidatePopupMode.ChineseTraditional

            Some {
                Items = items
                Entries = entries
                Mode = mode
                HeaderQuery = getHeaderQuery session
                SelectedInPage = session.SelectedIndex - pageStart
                PageIndex = pageIdx
                TotalPages = totalPages
                TotalCount = total
                RawQuery = session.RawQuery
            }

    /// Bắt đầu trạng thái ZhTriggerReady ":;" khi đang ở PendingColon và nhận ';'.
    let enterTriggerReady (config: EngineConfig) : WordState * EngineAction =
        let st = SymbolModeState.ZhTriggerReady(config.DefaultChineseScript, ":;")
        (withSymbolState st ":;", EngineAction.UpdateComposition ":;")

    /// Xử lý một phím trong nhánh ZhTriggerReady hoặc ZhCollecting (cho phép truyền store tùy chọn để test).
    let processKeyWithStore
        (storeOpt: ZhDictStore option)
        (state: WordState)
        (input: KeyInput)
        (config: EngineConfig)
        : WordState * EngineAction =
        match state.SymbolState with
        | SymbolModeState.ZhTriggerReady (script, triggerPrefix) ->
            match input with
            | KeyInput.WordBreak ';' ->
                if triggerPrefix = ":;" then
                    let flipped = script.Flip()
                    let nextState = SymbolModeState.ZhTriggerReady(flipped, ":;;")
                    (withSymbolState nextState ":;;", EngineAction.UpdateComposition ":;;")
                else
                    // Gõ đến ":;;;" -> thoát an toàn nguyên văn
                    (emptyWithBoundary false, EngineAction.Commit (triggerPrefix + ";"))

            | KeyInput.Char c when PinyinSyllables.isAsciiLetter c ->
                let session = buildSessionWithStore storeOpt triggerPrefix script (string c) config.MaxChineseCandidates
                let preview = formatPreview session
                (withSymbolState (SymbolModeState.ZhCollecting session) preview, EngineAction.UpdateComposition preview)

            | KeyInput.Char c ->
                (emptyWithBoundary false, EngineAction.Commit (triggerPrefix + string c))

            | KeyInput.Backspace ->
                if triggerPrefix = ":;;" then
                    let defState = SymbolModeState.ZhTriggerReady(config.DefaultChineseScript, ":;")
                    (withSymbolState defState ":;", EngineAction.UpdateComposition ":;")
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

        | SymbolModeState.ZhCollecting session ->
            let moveSelection (nextIdx: int) =
                let nextSession = { session with SelectedIndex = nextIdx }
                let preview = formatPreview nextSession
                (withSymbolState (SymbolModeState.ZhCollecting nextSession) preview, EngineAction.UpdateComposition preview)

            match input with
            | KeyInput.Char c when c >= '1' && c <= '7' && session.Candidates.Length > 0 ->
                let pageStart = (session.SelectedIndex / PageSize) * PageSize
                let targetIdx = pageStart + (int c - int '1')
                if targetIdx < session.Candidates.Length then
                    (emptyWithBoundary true, EngineAction.Commit session.Candidates[targetIdx].PrimaryText)
                else
                    (state, EngineAction.UpdateComposition (formatPreview session))

            | KeyInput.Char c when PinyinSyllables.isAsciiLetter c ->
                if session.RawQuery.Length >= PinyinSyllables.MaxQueryLength then
                    (state, EngineAction.UpdateComposition (formatPreview session))
                else
                    let nextSession =
                        buildSessionWithStore storeOpt session.TriggerPrefix session.Script (session.RawQuery + string c) config.MaxChineseCandidates
                    let preview = formatPreview nextSession
                    (withSymbolState (SymbolModeState.ZhCollecting nextSession) preview, EngineAction.UpdateComposition preview)

            | KeyInput.WordBreak '\'' when session.RawQuery.Length > 0 && not (session.RawQuery.EndsWith("'", StringComparison.Ordinal)) ->
                if session.RawQuery.Length >= PinyinSyllables.MaxQueryLength then
                    (state, EngineAction.UpdateComposition (formatPreview session))
                else
                    let nextSession =
                        buildSessionWithStore storeOpt session.TriggerPrefix session.Script (session.RawQuery + "'") config.MaxChineseCandidates
                    let preview = formatPreview nextSession
                    (withSymbolState (SymbolModeState.ZhCollecting nextSession) preview, EngineAction.UpdateComposition preview)

            | KeyInput.WordBreak ';' when session.Candidates.Length > 0 ->
                // Phím ';' lật tức thì toàn bộ danh sách Giản ↔ Phồn ngay trong phiên đang mở
                let flippedScript = session.Script.Flip()
                let flippedSession =
                    buildSessionWithStore storeOpt session.TriggerPrefix flippedScript session.RawQuery config.MaxChineseCandidates
                let preview = formatPreview flippedSession
                (withSymbolState (SymbolModeState.ZhCollecting flippedSession) preview, EngineAction.UpdateComposition preview)

            | KeyInput.Char c ->
                (emptyWithBoundary false, EngineAction.Commit (session.TriggerPrefix + session.RawQuery + string c))

            | KeyInput.Backspace ->
                if session.RawQuery.Length <= 1 then
                    let readyState = SymbolModeState.ZhTriggerReady(session.Script, session.TriggerPrefix)
                    (withSymbolState readyState session.TriggerPrefix, EngineAction.UpdateComposition session.TriggerPrefix)
                else
                    let trimmed = session.RawQuery.Substring(0, session.RawQuery.Length - 1)
                    let nextSession =
                        buildSessionWithStore storeOpt session.TriggerPrefix session.Script trimmed config.MaxChineseCandidates
                    let preview = formatPreview nextSession
                    (withSymbolState (SymbolModeState.ZhCollecting nextSession) preview, EngineAction.UpdateComposition preview)

            | KeyInput.Tab isShift ->
                let n = session.Candidates.Length
                if n > 0 then
                    let nextIdx =
                        if isShift then (session.SelectedIndex - 1 + n) % n
                        else (session.SelectedIndex + 1) % n
                    moveSelection nextIdx
                else
                    (emptyWithBoundary true, EngineAction.Commit (session.TriggerPrefix + session.RawQuery + "\t"))

            | KeyInput.ArrowDown ->
                let n = session.Candidates.Length
                if n > 0 then moveSelection ((session.SelectedIndex + 1) % n)
                else (emptyWithBoundary true, EngineAction.Commit (session.TriggerPrefix + session.RawQuery))

            | KeyInput.ArrowUp ->
                let n = session.Candidates.Length
                if n > 0 then moveSelection ((session.SelectedIndex - 1 + n) % n)
                else (emptyWithBoundary true, EngineAction.Commit (session.TriggerPrefix + session.RawQuery))

            | KeyInput.ArrowRight ->
                let n = session.Candidates.Length
                if n > 0 then
                    let totalPages = (n + PageSize - 1) / PageSize
                    if totalPages > 1 then
                        let nextPage = ((session.SelectedIndex / PageSize) + 1) % totalPages
                        moveSelection (nextPage * PageSize)
                    else
                        moveSelection ((session.SelectedIndex + 1) % n)
                else
                    (emptyWithBoundary true, EngineAction.Commit (session.TriggerPrefix + session.RawQuery))

            | KeyInput.ArrowLeft ->
                let n = session.Candidates.Length
                if n > 0 then
                    let totalPages = (n + PageSize - 1) / PageSize
                    if totalPages > 1 then
                        let prevPage = ((session.SelectedIndex / PageSize) - 1 + totalPages) % totalPages
                        moveSelection (prevPage * PageSize)
                    else
                        moveSelection ((session.SelectedIndex - 1 + n) % n)
                else
                    (emptyWithBoundary true, EngineAction.Commit (session.TriggerPrefix + session.RawQuery))

            | KeyInput.WordBreak c ->
                if (c = ' ' || isLineBreakChar c) && session.Candidates.Length > 0 then
                    let chosen = session.Candidates[session.SelectedIndex].PrimaryText
                    (emptyWithBoundary true, EngineAction.Commit chosen)
                else
                    let committed =
                        if isLineBreakChar c then session.TriggerPrefix + session.RawQuery
                        else session.TriggerPrefix + session.RawQuery + string c
                    (emptyWithBoundary (isTriggerBoundaryChar c), EngineAction.Commit committed)

            | KeyInput.Escape ->
                (emptyWithBoundary false, EngineAction.Commit (session.TriggerPrefix + session.RawQuery))

            | KeyInput.NonCharacter ->
                (emptyWithBoundary true, EngineAction.Commit (session.TriggerPrefix + session.RawQuery))

        | _ ->
            (state, EngineAction.PassThrough)

    /// Xử lý một phím với kho từ điển mặc định.
    let processKey (state: WordState) (input: KeyInput) (config: EngineConfig) : WordState * EngineAction =
        processKeyWithStore (ZhDictionary.getDefaultStore ()) state input config
