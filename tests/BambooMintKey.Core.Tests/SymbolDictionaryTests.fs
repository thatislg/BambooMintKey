// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
module BambooMintKey.Core.Tests.SymbolDictionaryTests

open Xunit
open BambooMintKey.Core.Dictionary

[<Fact>]
let ``Default embedded dictionary loads Wave 2 entries and enforces lowercase ASCII keywords`` () =
    let entries = SymbolDictionary.getDefaultEntries ()
    Assert.True(entries.Length >= 55)
    // Quy tắc 1 (013_04): Mọi từ khóa chỉ gồm chữ cái thường a-z, không chứa chữ số (tránh đụng phím 1-7)
    for e in entries do
        Assert.False(System.String.IsNullOrEmpty e.Keyword)
        Assert.True(e.Keyword |> Seq.forall (fun c -> c >= 'a' && c <= 'z'),
            sprintf "Invalid keyword '%s' — must be lowercase a-z only" e.Keyword)
    Assert.Contains(entries, fun e -> e.Keyword = "mui" && e.Symbols[0] = "→")
    Assert.Contains(entries, fun e -> e.Keyword = "vn" && e.Symbols[0] = "🇻🇳")
    Assert.Contains(entries, fun e -> e.Keyword = "canhbao" && e.Symbols[0] = "⚠️")
    Assert.Contains(entries, fun e -> e.Keyword = "tron" && e.Symbols[0] = "①")
    Assert.Contains(entries, fun e -> e.Keyword = "tronden" && e.Symbols[0] = "❶")
    Assert.Contains(entries, fun e -> e.Keyword = "vuong" && e.Symbols[0] = "1️⃣")
    // Đợt 2: Toán học & Hóa học & Chỉ số trên/dưới
    Assert.Contains(entries, fun e -> e.Keyword = "mu" && e.Symbols[0] = "²")
    Assert.Contains(entries, fun e -> e.Keyword = "duoi" && e.Symbols[0] = "₂")
    Assert.Contains(entries, fun e -> e.Keyword = "hoa" && e.Symbols[0] = "H₂O")
    Assert.Contains(entries, fun e -> e.Keyword = "ion" && e.Symbols[0] = "H⁺")
    Assert.Contains(entries, fun e -> e.Keyword = "phanung" && e.Symbols[0] = "⇌")
    Assert.Contains(entries, fun e -> e.Keyword = "toan" && e.Symbols[0] = "√")
    Assert.Contains(entries, fun e -> e.Keyword = "hylap" && e.Symbols[0] = "α")

[<Theory>]
[<InlineData("mui", "mui")>]
[<InlineData("MŨI", "mui")>]
[<InlineData("Mũi", "mui")>]
[<InlineData("cảnh báo", "canhbao")>]
[<InlineData("độ", "do")>]
[<InlineData("ĐỘ C", "doc")>]
let ``normalizeKeyword strips diacritics, spaces, and lowercases`` (input: string) (expected: string) =
    Assert.Equal(expected, SymbolDictionary.normalizeKeyword input)

[<Fact>]
let ``lookup ranks exact match before prefix match and deduplicates`` () =
    let customEntries =
        SymbolDictionary.parseJson """
        {
          "m":   ["★"],
          "mui": ["→", "★", "←"],
          "mu":  ["⇒"]
        }
        """
    let results = SymbolDictionary.lookupIn customEntries "m"
    Assert.Equal<string array>([| "★"; "⇒"; "→"; "←" |], results)

[<Fact>]
let ``lookup supports accent-insensitive and prefix queries`` () =
    let exact = SymbolDictionary.lookup "MŨI"
    Assert.Equal("→", exact[0])
    Assert.Equal(11, exact.Length)

    let prefix = SymbolDictionary.lookup "ca"
    Assert.Contains("⚠️", prefix)
