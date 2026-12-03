// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
module BambooMintKey.Core.Tests.PinyinEngineTests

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
let ``Simplified trigger :;xuexi commits 学习 and resumes Vietnamese Telex immediately`` () =
    let cfg = EngineConfig.Default

    let s1, a1 =
        runInputs cfg ([ KeyInput.WordBreak ':'; KeyInput.WordBreak ';' ] @ chars "xuexi")
    match a1 with
    | EngineAction.UpdateComposition text ->
        Assert.StartsWith(":;xue'xi 学习", text)
    | _ -> Assert.Fail("Expected UpdateComposition for :;xuexi")

    let pageOpt = SymbolEngine.tryGetCandidatePage s1
    Assert.True(pageOpt.IsSome)
    Assert.Equal(CandidatePopupMode.ChineseSimplified, pageOpt.Value.Mode)
    Assert.Equal(":;xue'xi", pageOpt.Value.HeaderQuery)
    Assert.Equal("学习", pageOpt.Value.Entries[0].PrimaryText)
    Assert.Equal("學習", pageOpt.Value.Entries[0].CounterpartText)
    Assert.Contains("học", pageOpt.Value.Entries[0].VietnameseGloss.ToLowerInvariant())

    // Bấm Space chốt "学习"
    let s2, a2 = TelexEngine.processKey s1 (KeyInput.WordBreak ' ') cfg
    Assert.Equal(EngineAction.Commit "学习", a2)
    Assert.Equal(SymbolModeState.Idle, s2.SymbolState)
    Assert.True(s2.CanStartSymbolTrigger)

    // Gõ tiếp tiếng Việt "tiếng" ngay sau khi chốt chữ Hán
    let mutable stVn = s2
    let mutable actVn = EngineAction.PassThrough
    for inp in [ KeyInput.WordBreak ' ' ] @ chars "tieengs" do
        let nx, ac = TelexEngine.processKey stVn inp cfg
        stVn <- nx
        actVn <- ac
    Assert.Equal(EngineAction.UpdateComposition "tiếng", actVn)

[<Fact>]
let ``Double semicolon :;;xuexi activates Traditional mode and commits 學習`` () =
    let cfg = EngineConfig.Default

    let s1, _ =
        runInputs cfg ([ KeyInput.WordBreak ':'; KeyInput.WordBreak ';'; KeyInput.WordBreak ';' ] @ chars "xuexi")
    let pageOpt = SymbolEngine.tryGetCandidatePage s1
    Assert.True(pageOpt.IsSome)
    Assert.Equal(CandidatePopupMode.ChineseTraditional, pageOpt.Value.Mode)
    Assert.Equal(":;;xue'xi", pageOpt.Value.HeaderQuery)
    Assert.Equal("學習", pageOpt.Value.Entries[0].PrimaryText)
    Assert.Equal("学习", pageOpt.Value.Entries[0].CounterpartText)

    let s2, a2 = TelexEngine.processKey s1 (KeyInput.Char '1') cfg
    Assert.Equal(EngineAction.Commit "學習", a2)
    Assert.Equal(SymbolModeState.Idle, s2.SymbolState)

[<Fact>]
let ``Semicolon key flips Simplified and Traditional live inside open session and separates 1-to-many variants`` () =
    let cfg = EngineConfig.Default

    // ":;fa" ở Giản thể gộp "发" thành 1 dòng duy nhất kèm cột đối ứng "發 / 髮"
    let sSimp, _ = runInputs cfg ([ KeyInput.WordBreak ':'; KeyInput.WordBreak ';' ] @ chars "fa")
    let pageSimp = (SymbolEngine.tryGetCandidatePage sSimp).Value
    Assert.Equal(CandidatePopupMode.ChineseSimplified, pageSimp.Mode)
    let faSimpEntries = pageSimp.Entries |> Array.filter (fun e -> e.PrimaryText = "发")
    Assert.Single(faSimpEntries) |> ignore
    Assert.Contains("發", faSimpEntries[0].CounterpartText)
    Assert.Contains("髮", faSimpEntries[0].CounterpartText)

    // Bấm ';' ngay trong phiên -> lật sang Phồn thể, tách riêng "發" và "髮" với nghĩa tiếng Việt riêng
    let sTrad, _ = TelexEngine.processKey sSimp (KeyInput.WordBreak ';') cfg
    let pageTrad = (SymbolEngine.tryGetCandidatePage sTrad).Value
    Assert.Equal(CandidatePopupMode.ChineseTraditional, pageTrad.Mode)
    let allTradTexts =
        match sTrad.SymbolState with
        | SymbolModeState.ZhCollecting zh -> zh.Candidates |> Array.map (fun c -> c.PrimaryText)
        | _ -> [||]
    Assert.Contains("發", allTradTexts)
    Assert.Contains("髮", allTradTexts)

[<Fact>]
let ``Ambiguous pinyin fangan and changan surface expected words and apostrophe forces xi'an`` () =
    let cfg = EngineConfig.Default

    // ":;fangan" -> hiện cả "方案" (fang'an) và "反感" (fan'gan)
    let sFangan, _ = runInputs cfg ([ KeyInput.WordBreak ':'; KeyInput.WordBreak ';' ] @ chars "fangan")
    let fanganTexts =
        match sFangan.SymbolState with
        | SymbolModeState.ZhCollecting zh -> zh.Candidates |> Array.map (fun c -> c.PrimaryText)
        | _ -> [||]
    Assert.Contains("方案", fanganTexts)
    Assert.Contains("反感", fanganTexts)

    // ":;changan" -> "长安" đứng ngay đầu dù greedy mù sẽ tách nhầm thành "chan'gan"
    let sChangan, _ = runInputs cfg ([ KeyInput.WordBreak ':'; KeyInput.WordBreak ';' ] @ chars "changan")
    let changanPage = (SymbolEngine.tryGetCandidatePage sChangan).Value
    Assert.Equal("长安", changanPage.Entries[0].PrimaryText)

    // ":;xi'an" -> "西安"
    let sXiAn, _ =
        runInputs cfg ([ KeyInput.WordBreak ':'; KeyInput.WordBreak ';' ] @ chars "xi" @ [ KeyInput.WordBreak '\'' ] @ chars "an")
    let _, aXiAn = TelexEngine.processKey sXiAn (KeyInput.WordBreak ' ') cfg
    Assert.Equal(EngineAction.Commit "西安", aXiAn)

[<Fact>]
let ``Escape, Backspace, unmatched pinyin, and mid-word boundaries exit safely`` () =
    let cfg = EngineConfig.Default

    // Escape trả lại đúng nguyên văn ":;XueXi"
    let sEsc0, _ = runInputs cfg ([ KeyInput.WordBreak ':'; KeyInput.WordBreak ';' ] @ chars "XueXi")
    let sEsc1, aEsc = TelexEngine.processKey sEsc0 KeyInput.Escape cfg
    Assert.Equal(EngineAction.Commit ":;XueXi", aEsc)
    Assert.Equal(SymbolModeState.Idle, sEsc1.SymbolState)

    // Backspace lùi ":;;a" -> ":;;" -> ":;" -> ":" -> ""
    let sB0, _ = runInputs cfg [ KeyInput.WordBreak ':'; KeyInput.WordBreak ';'; KeyInput.WordBreak ';'; KeyInput.Char 'a' ]
    let sB1, aB1 = TelexEngine.processKey sB0 KeyInput.Backspace cfg
    Assert.Equal(EngineAction.UpdateComposition ":;;", aB1)
    let sB2, aB2 = TelexEngine.processKey sB1 KeyInput.Backspace cfg
    Assert.Equal(EngineAction.UpdateComposition ":;", aB2)
    let sB3, aB3 = TelexEngine.processKey sB2 KeyInput.Backspace cfg
    Assert.Equal(EngineAction.UpdateComposition ":", aB3)
    let sB4, aB4 = TelexEngine.processKey sB3 KeyInput.Backspace cfg
    Assert.Equal(EngineAction.UpdateComposition "", aB4)
    Assert.Equal(SymbolModeState.Idle, sB4.SymbolState)

    // Chuỗi không phải Pinyin ":;abcxyz" + Space -> chốt nguyên văn ":;abcxyz "
    let sInv, aInv0 = runInputs cfg ([ KeyInput.WordBreak ':'; KeyInput.WordBreak ';' ] @ chars "abcxyz")
    Assert.Equal(EngineAction.UpdateComposition ":;abcxyz", aInv0)
    Assert.True((SymbolEngine.tryGetCandidatePage sInv).IsNone)
    let _, aInv1 = TelexEngine.processKey sInv (KeyInput.WordBreak ' ') cfg
    Assert.Equal(EngineAction.Commit ":;abcxyz ", aInv1)

    // Không kích hoạt ở giữa từ ("a:;b")
    let sMid, aMid = runInputs cfg [ KeyInput.Char 'a'; KeyInput.WordBreak ':' ]
    Assert.Equal(EngineAction.Commit "a:", aMid)
    Assert.False(sMid.CanStartSymbolTrigger)
    let sMid2, aMid2 = TelexEngine.processKey sMid (KeyInput.WordBreak ';') cfg
    Assert.Equal(EngineAction.PassThrough, aMid2)
    Assert.Equal(SymbolModeState.Idle, sMid2.SymbolState)

    // Tắt EnableChinesePinyin -> ":;" chốt bình thường, trong khi "::" vẫn chạy
    let cfgNoZh = { EngineConfig.Default with EnableChinesePinyin = false }
    let sDis, aDis = runInputs cfgNoZh [ KeyInput.WordBreak ':'; KeyInput.WordBreak ';' ]
    Assert.Equal(EngineAction.Commit ":;", aDis)
    Assert.Equal(SymbolModeState.Idle, sDis.SymbolState)
