// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
module BambooMintKey.Core.Tests.PinyinSyllablesTests

open Xunit
open BambooMintKey.Core.Dictionary

[<Fact>]
let ``Segments standard multi-syllable pinyin accurately`` () =
    let paths = PinyinSyllables.segment "xuexiao"
    Assert.NotEmpty(paths)
    Assert.Equal("xue'xiao", PinyinSyllables.formatKey paths[0])
    Assert.True(paths[0].Tokens |> Array.forall (fun t -> t.IsComplete))

    let longPaths = PinyinSyllables.segment "zhonghuarenmingongheguo"
    Assert.NotEmpty(longPaths)
    Assert.Equal("zhong'hua'ren'min'gong'he'guo", PinyinSyllables.formatKey longPaths[0])

[<Fact>]
let ``Preserves multiple DAG paths for ambiguous boundaries like xian, fangan, and changan`` () =
    let xianKeys = PinyinSyllables.segment "xian" |> Array.map PinyinSyllables.formatKey
    Assert.Equal("xian", xianKeys[0]) // 1 âm tiết ưu tiên hơn 2 âm tiết
    Assert.Contains("xi'an", xianKeys)

    // Dấu nháy đơn tường minh ép ranh giới "xi'an"
    let forcedXiAn = PinyinSyllables.segment "xi'an" |> Array.map PinyinSyllables.formatKey
    Assert.Equal<string array>([| "xi'an" |], forcedXiAn)

    // "fangan" phải giữ được cả "fang'an" (方案) và "fan'gan" (反感)
    let fanganKeys = PinyinSyllables.segment "fangan" |> Array.map PinyinSyllables.formatKey
    Assert.Contains("fang'an", fanganKeys)
    Assert.Contains("fan'gan", fanganKeys)

    // "changan" phải giữ được "chang'an" (长安) thay vì bị greedy mù nuốt mất chữ 'g'
    let changanKeys = PinyinSyllables.segment "changan" |> Array.map PinyinSyllables.formatKey
    Assert.Contains("chang'an", changanKeys)

[<Fact>]
let ``Normalizes v after n/l and j/q/x/y properly`` () =
    let nver = PinyinSyllables.segment "nver" |> Array.map PinyinSyllables.formatKey
    Assert.Contains("nv'er", nver)

    let lve = PinyinSyllables.segment "lve" |> Array.map PinyinSyllables.formatKey
    Assert.Equal("lve", lve[0])

    // Người học gõ "xve" / "jv" -> tự chuẩn hóa về "xue" / "ju"
    let xve = PinyinSyllables.segment "xveXi" |> Array.map PinyinSyllables.formatKey
    Assert.Equal("xue'xi", xve[0])

    let jv = PinyinSyllables.segment "jv" |> Array.map PinyinSyllables.formatKey
    Assert.Equal("ju", jv[0])

[<Fact>]
let ``Supports incomplete trailing syllable prefixes while rejecting invalid sequences`` () =
    let xuex = PinyinSyllables.segment "xuex"
    Assert.NotEmpty(xuex)
    Assert.Equal("xue'x", PinyinSyllables.formatKey xuex[0])
    Assert.True(xuex[0].Tokens[0].IsComplete)
    Assert.False(xuex[0].Tokens[1].IsComplete)

    let shizh = PinyinSyllables.segment "shizh"
    Assert.NotEmpty(shizh)
    Assert.Equal("shi'zh", PinyinSyllables.formatKey shizh[0])

    Assert.Empty(PinyinSyllables.segment "abcxyz")
    Assert.Empty(PinyinSyllables.segment "vvv")
    Assert.Empty(PinyinSyllables.segment "'xian")
    Assert.Empty(PinyinSyllables.segment "xi''an")
