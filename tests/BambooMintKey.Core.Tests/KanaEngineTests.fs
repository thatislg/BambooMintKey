// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
module BambooMintKey.Core.Tests.KanaEngineTests

open Xunit
open BambooMintKey.Core.Domain
open BambooMintKey.Core.Domain.Types
open BambooMintKey.Core.Domain.EngineConfig
open BambooMintKey.Core.Engine

let private runInputs (config: EngineConfig) (inputs: KeyInput list) =
    let mutable state = WordState.Empty
    let mutable lastAction = EngineAction.PassThrough
    for input in inputs do
        let nextState, action = TelexEngine.processKey state input config
        state <- nextState
        lastAction <- action
    state, lastAction

let private chars (s: string) =
    s.ToCharArray() |> Array.toList |> List.map KeyInput.Char

[<Fact>]
let ``KanjiHiragana trigger :'nihongo commits 日本語 and resumes Vietnamese Telex immediately`` () =
    let cfg = EngineConfig.Default

    let s1, a1 =
        runInputs cfg ([ KeyInput.WordBreak ':'; KeyInput.WordBreak '\'' ] @ chars "nihongo")
    match a1 with
    | EngineAction.UpdateComposition text ->
        Assert.StartsWith(":'にほんご 日本語", text)
    | _ -> Assert.Fail("Expected UpdateComposition for :'nihongo")

    let pageOpt = SymbolEngine.tryGetCandidatePage s1
    Assert.True(pageOpt.IsSome)
    Assert.Equal(CandidatePopupMode.JapaneseHiragana, pageOpt.Value.Mode)
    Assert.Equal(":'にほんご", pageOpt.Value.HeaderQuery)
    Assert.Equal("日本語", pageOpt.Value.Entries[0].PrimaryText)
    Assert.Equal("にほんご", pageOpt.Value.Entries[0].CounterpartText)
    Assert.Contains("nhật", pageOpt.Value.Entries[0].VietnameseGloss.ToLowerInvariant())

    // Bấm Space chốt "日本語"
    let s2, a2 = TelexEngine.processKey s1 (KeyInput.WordBreak ' ') cfg
    Assert.Equal(EngineAction.Commit "日本語", a2)
    Assert.Equal(SymbolModeState.Idle, s2.SymbolState)
    Assert.True(s2.CanStartSymbolTrigger)

    // Gõ tiếp tiếng Việt "tiếng" ngay sau khi chốt chữ Nhật
    let mutable stVn = s2
    let mutable actVn = EngineAction.PassThrough
    for inp in [ KeyInput.WordBreak ' ' ] @ chars "tieengs" do
        let nx, ac = TelexEngine.processKey stVn inp cfg
        stVn <- nx
        actVn <- ac
    Assert.Equal(EngineAction.UpdateComposition "tiếng", actVn)

    // Hỗ trợ cả Hepburn ":'konnichiwa" chốt thẳng ra "こんにちは" chuẩn chính tả trợ từ は
    let sKon, _ = runInputs cfg ([ KeyInput.WordBreak ':'; KeyInput.WordBreak '\'' ] @ chars "konnichiwa")
    let _, aKon = TelexEngine.processKey sKon (KeyInput.WordBreak ' ') cfg
    Assert.Equal(EngineAction.Commit "こんにちは", aKon)

[<Fact>]
let ``Double apostrophe :''ko-hi- activates Katakana mode and commits コーヒー`` () =
    let cfg = EngineConfig.Default
    let inputs =
        [ KeyInput.WordBreak ':'; KeyInput.WordBreak '\''; KeyInput.WordBreak '\'' ]
        @ chars "ko"
        @ [ KeyInput.WordBreak '-' ]
        @ chars "hi"
        @ [ KeyInput.WordBreak '-' ]

    let s1, _ = runInputs cfg inputs
    let pageOpt = SymbolEngine.tryGetCandidatePage s1
    Assert.True(pageOpt.IsSome)
    Assert.Equal(CandidatePopupMode.JapaneseKatakana, pageOpt.Value.Mode)
    Assert.Equal(":''こーひー", pageOpt.Value.HeaderQuery)
    Assert.Equal("コーヒー", pageOpt.Value.Entries[0].PrimaryText)
    Assert.Contains("cà phê", pageOpt.Value.Entries[0].VietnameseGloss.ToLowerInvariant())

    let s2, a2 = TelexEngine.processKey s1 (KeyInput.WordBreak ' ') cfg
    Assert.Equal(EngineAction.Commit "コーヒー", a2)
    Assert.Equal(SymbolModeState.Idle, s2.SymbolState)

[<Fact>]
let ``Semicolon key flips KanjiHiragana and Katakana live inside open Japanese session`` () =
    let cfg = EngineConfig.Default

    let sHira, _ = runInputs cfg ([ KeyInput.WordBreak ':'; KeyInput.WordBreak '\'' ] @ chars "nihongo")
    let pageHira = (SymbolEngine.tryGetCandidatePage sHira).Value
    Assert.Equal(CandidatePopupMode.JapaneseHiragana, pageHira.Mode)
    Assert.Equal("日本語", pageHira.Entries[0].PrimaryText)

    // Bấm ';' lật tức thì sang Katakana (ア) -> ニホンゴ đứng số 1
    let sKata, _ = TelexEngine.processKey sHira (KeyInput.WordBreak ';') cfg
    let pageKata = (SymbolEngine.tryGetCandidatePage sKata).Value
    Assert.Equal(CandidatePopupMode.JapaneseKatakana, pageKata.Mode)
    Assert.Equal("ニホンゴ", pageKata.Entries[0].PrimaryText)

    // Bấm ';' lần nữa lật về KanjiHiragana (あ) -> 日本語 đứng số 1
    let sHira2, _ = TelexEngine.processKey sKata (KeyInput.WordBreak ';') cfg
    let pageHira2 = (SymbolEngine.tryGetCandidatePage sHira2).Value
    Assert.Equal(CandidatePopupMode.JapaneseHiragana, pageHira2.Mode)
    Assert.Equal("日本語", pageHira2.Entries[0].PrimaryText)

[<Fact>]
let ``Dictionary-less fallback still converts Romaji to pure Hiragana and Katakana`` () =
    let sessionHira = KanaEngine.buildSessionWithStore None ":'" JaScript.KanjiHiragana "nihongo" 10
    Assert.Equal(2, sessionHira.Candidates.Length)
    Assert.Equal("にほんご", sessionHira.Candidates[0].PrimaryText)
    Assert.Equal("ニホンゴ", sessionHira.Candidates[1].PrimaryText)

    let sessionKata = KanaEngine.buildSessionWithStore None ":''" JaScript.Katakana "nihongo" 10
    Assert.Equal(2, sessionKata.Candidates.Length)
    Assert.Equal("ニホンゴ", sessionKata.Candidates[0].PrimaryText)
    Assert.Equal("にほんご", sessionKata.Candidates[1].PrimaryText)

[<Fact>]
let ``Escape, Backspace, unmatched clusters, mid-word boundaries, and EnableJapanese gate behave safely`` () =
    let cfg = EngineConfig.Default

    // Escape trả lại nguyên văn ":'NihonGo"
    let sEsc0, _ = runInputs cfg ([ KeyInput.WordBreak ':'; KeyInput.WordBreak '\'' ] @ chars "NihonGo")
    let sEsc1, aEsc = TelexEngine.processKey sEsc0 KeyInput.Escape cfg
    Assert.Equal(EngineAction.Commit ":'NihonGo", aEsc)
    Assert.Equal(SymbolModeState.Idle, sEsc1.SymbolState)

    // Backspace lùi ":''a" -> ":''" -> ":'" -> ":" -> ""
    let sB0, _ = runInputs cfg [ KeyInput.WordBreak ':'; KeyInput.WordBreak '\''; KeyInput.WordBreak '\''; KeyInput.Char 'a' ]
    let sB1, aB1 = TelexEngine.processKey sB0 KeyInput.Backspace cfg
    Assert.Equal(EngineAction.UpdateComposition ":''", aB1)
    let sB2, aB2 = TelexEngine.processKey sB1 KeyInput.Backspace cfg
    Assert.Equal(EngineAction.UpdateComposition ":'", aB2)
    let sB3, aB3 = TelexEngine.processKey sB2 KeyInput.Backspace cfg
    Assert.Equal(EngineAction.UpdateComposition ":", aB3)
    let sB4, aB4 = TelexEngine.processKey sB3 KeyInput.Backspace cfg
    Assert.Equal(EngineAction.UpdateComposition "", aB4)
    Assert.Equal(SymbolModeState.Idle, sB4.SymbolState)

    // Chuỗi không ghép được Kana ":'xyzq" + Space -> chốt nguyên văn ":'xyzq "
    let sInv, aInv0 = runInputs cfg ([ KeyInput.WordBreak ':'; KeyInput.WordBreak '\'' ] @ chars "xyzq")
    Assert.Equal(EngineAction.UpdateComposition ":'xyzq", aInv0)
    Assert.True((SymbolEngine.tryGetCandidatePage sInv).IsNone)
    let _, aInv1 = TelexEngine.processKey sInv (KeyInput.WordBreak ' ') cfg
    Assert.Equal(EngineAction.Commit ":'xyzq ", aInv1)

    // Không kích hoạt ở giữa từ ("a:'b")
    let sMid, aMid = runInputs cfg [ KeyInput.Char 'a'; KeyInput.WordBreak ':' ]
    Assert.Equal(EngineAction.Commit "a:", aMid)
    Assert.False(sMid.CanStartSymbolTrigger)
    let sMid2, aMid2 = TelexEngine.processKey sMid (KeyInput.WordBreak '\'') cfg
    Assert.Equal(EngineAction.PassThrough, aMid2)
    Assert.Equal(SymbolModeState.Idle, sMid2.SymbolState)

    // Tắt EnableJapanese -> ":'" chốt bình thường, không mở bộ gõ tiếng Nhật
    let cfgNoJa = { EngineConfig.Default with EnableJapanese = false }
    let sDis, aDis = runInputs cfgNoJa [ KeyInput.WordBreak ':'; KeyInput.WordBreak '\'' ]
    Assert.Equal(EngineAction.Commit ":'", aDis)
    Assert.Equal(SymbolModeState.Idle, sDis.SymbolState)
