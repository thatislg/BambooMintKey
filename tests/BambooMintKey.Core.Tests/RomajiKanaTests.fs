// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
module BambooMintKey.Core.Tests.RomajiKanaTests

open Xunit
open BambooMintKey.Core.Dictionary

[<Fact>]
let ``Hepburn, Kunrei-shiki, and Wapuro romaji variants produce identical Hiragana`` () =
    let pairs = [
        ("shi", "し"); ("si", "し")
        ("tsu", "つ"); ("tu", "つ")
        ("chi", "ち"); ("ti", "ち")
        ("fu", "ふ"); ("hu", "ふ")
        ("ji", "じ"); ("zi", "じ")
        ("sha", "しゃ"); ("sya", "しゃ")
        ("shu", "しゅ"); ("syu", "しゅ")
        ("sho", "しょ"); ("syo", "しょ")
        ("cha", "ちゃ"); ("tya", "ちゃ"); ("cya", "ちゃ")
        ("ja", "じゃ"); ("jya", "じゃ"); ("zya", "じゃ")
        ("xya", "ゃ"); ("lya", "ゃ")
        ("xtu", "っ"); ("ltu", "っ")
    ]
    for (romaji, expected) in pairs do
        let res = RomajiKana.convert romaji
        Assert.True(res.IsValidCandidate, "Expected valid candidate for " + romaji)
        Assert.Equal(expected, res.LookupHiragana)
        Assert.Equal("", res.PendingRomaji)

[<Fact>]
let ``Sokuon gemination, tch cluster, and prolonged sound mark convert accurately`` () =
    let matcha = RomajiKana.convert "matcha"
    Assert.Equal("まっちゃ", matcha.LookupHiragana)

    let kitte = RomajiKana.convert "kitte"
    Assert.Equal("きって", kitte.LookupHiragana)

    let gakko = RomajiKana.convert "gakkou"
    Assert.Equal("がっこう", gakko.LookupHiragana)

    let kohi = RomajiKana.convert "ko-hi-"
    Assert.Equal("こーひー", kohi.LookupHiragana)
    Assert.Equal("コーヒー", RomajiKana.hiraganaToKatakana kohi.LookupHiragana)

[<Fact>]
let ``Smart nasal n handles trailing n, n', konnichiwa (2n), konnnichiwa (3n), and minna`` () =
    // kani vs kan'i
    Assert.Equal("かに", (RomajiKana.convert "kani").LookupHiragana)
    Assert.Equal("かんい", (RomajiKana.convert "kan'i").LookupHiragana)

    // Hỗ trợ đồng thời cả thói quen gõ 2 chữ n ("konnichiha" / "konnichiwa") lẫn 3 chữ n ("konnnichiha" / "konnnichiwa")
    Assert.Equal("こんにちは", (RomajiKana.convert "konnichiha").LookupHiragana)
    Assert.Equal("こんにちは", (RomajiKana.convert "konnnichiha").LookupHiragana)
    Assert.Equal("こんにちわ", (RomajiKana.convert "konnichiwa").LookupHiragana)
    Assert.Equal("こんにちわ", (RomajiKana.convert "konnnichiwa").LookupHiragana)
    Assert.Equal("みんな", (RomajiKana.convert "minna").LookupHiragana)
    Assert.Equal("しんぶん", (RomajiKana.convert "shinbun").LookupHiragana)

    // Chữ 'n' lẻ ở cuối từ: DisplayText giữ "にほn" để ghép tiếp "na"/"ni", nhưng LookupHiragana tự thành "にほん"
    let nihon = RomajiKana.convert "nihon"
    Assert.True(nihon.IsValidCandidate)
    Assert.Equal("にほ", nihon.ConvertedHiragana)
    Assert.Equal("n", nihon.PendingRomaji)
    Assert.Equal("にほn", nihon.DisplayText)
    Assert.Equal("にほん", nihon.LookupHiragana)

    // Gõ tiếp 'g' rồi 'o' -> "にほんご"
    let nihongo = RomajiKana.convert "nihongo"
    Assert.Equal("にほんご", nihongo.DisplayText)
    Assert.Equal("にほんご", nihongo.LookupHiragana)
    Assert.Equal("", nihongo.PendingRomaji)

[<Fact>]
let ``Invalid consonant clusters fail gracefully without crashing`` () =
    let inv = RomajiKana.convert "xyzq"
    Assert.False(inv.IsValidCandidate)
    Assert.Equal("", inv.LookupHiragana)
    Assert.Equal("xyzq", inv.DisplayText)
