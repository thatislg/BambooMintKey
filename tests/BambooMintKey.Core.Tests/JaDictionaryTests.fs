// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
module BambooMintKey.Core.Tests.JaDictionaryTests

open System
open System.Buffers.Binary
open System.IO
open System.Text
open Xunit
open BambooMintKey.Core.Dictionary

/// Trình đóng gói mẫu BMKJ v1 thu nhỏ ngay trong RAM (khóa UTF-8 sắp xếp byte-lexicographical).
let buildSampleBmkjBytes (groups: (string * (string * uint16 * uint16 * string) list) list) : byte array =
    let sorted =
        groups
        |> List.sortWith (fun (a, _) (b, _) ->
            let ba = Encoding.UTF8.GetBytes(a)
            let bb = Encoding.UTF8.GetBytes(b)
            ReadOnlySpan<byte>(ba).SequenceCompareTo(ReadOnlySpan<byte>(bb)))

    let pool = ResizeArray<byte>()

    let addRawUtf8 (s: string) =
        let b = Encoding.UTF8.GetBytes(s)
        let off = pool.Count
        pool.AddRange(b)
        (uint32 off, byte b.Length)

    let addLenPrefixedUtf8 (s: string) =
        if String.IsNullOrEmpty s then 0xFFFFFFFFu
        else
            let b = Encoding.UTF8.GetBytes(s)
            let off = pool.Count
            pool.Add(byte b.Length)
            pool.AddRange(b)
            uint32 off

    let keyBuf = ResizeArray<byte>()
    let entryBuf = ResizeArray<byte>()
    let mutable entryCursor = 0u

    let writeU32 (buf: ResizeArray<byte>) (v: uint32) =
        let tmp = Array.zeroCreate<byte> 4
        BinaryPrimitives.WriteUInt32LittleEndian(Span<byte>(tmp), v)
        buf.AddRange(tmp)

    let writeU16 (buf: ResizeArray<byte>) (v: uint16) =
        let tmp = Array.zeroCreate<byte> 2
        BinaryPrimitives.WriteUInt16LittleEndian(Span<byte>(tmp), v)
        buf.AddRange(tmp)

    for (hiraKey, entries) in sorted do
        let keyOff, keyLen = addRawUtf8 hiraKey
        let moraCnt = byte (min 255 hiraKey.Length)
        writeU32 keyBuf keyOff
        writeU32 keyBuf entryCursor
        writeU16 keyBuf (uint16 entries.Length)
        keyBuf.Add(keyLen)
        keyBuf.Add(moraCnt)

        for (surface, weight, posFlags, glossPayload) in entries do
            writeU32 entryBuf (addLenPrefixedUtf8 surface)
            writeU32 entryBuf 0xFFFFFFFFu
            writeU32 entryBuf (addLenPrefixedUtf8 glossPayload)
            writeU16 entryBuf weight
            writeU16 entryBuf posFlags
            entryCursor <- entryCursor + 1u

    let headerSize = 32u
    let keyIdxOff = headerSize
    let entTabOff = keyIdxOff + uint32 keyBuf.Count
    let poolOff = entTabOff + uint32 entryBuf.Count
    let totalBytes = poolOff + uint32 pool.Count

    let out = ResizeArray<byte>(int totalBytes)
    writeU32 out CjkDictStore.MagicBmkj // "BMKJ"
    writeU16 out 1us                    // Version = 1
    writeU16 out 0us                    // Flags = 0
    writeU32 out (uint32 sorted.Length)
    writeU32 out entryCursor
    writeU32 out keyIdxOff
    writeU32 out entTabOff
    writeU32 out poolOff
    writeU32 out totalBytes

    out.AddRange(keyBuf)
    out.AddRange(entryBuf)
    out.AddRange(pool)
    out.ToArray()

[<Fact>]
let ``In-memory BMKJ store validates magic and supports UTF-8 Hiragana exact and prefix lookups`` () =
    Assert.True((CjkDictStore.FromBytesWithMagic(CjkDictStore.MagicBmkj, [| 1uy; 2uy; 3uy |])).IsNone)

    let bytes =
        buildSampleBmkjBytes [
            ("こーひー", [ ("コーヒー", 60000us, JaDictionary.PosFlagKatakana, "cà phê") ])
            ("にほん", [ ("日本", 62000us, 1us, "nhật bản\u001FNhật Bản") ])
            ("にほんご", [ ("日本語", 63000us, 1us, "nhật bản ngữ\u001Ftiếng Nhật") ])
            ("にほんじん", [ ("日本人", 61000us, 1us, "nhật bản nhân\u001Fngười Nhật") ])
        ]

    // BMKZ magic không được mở nhầm tệp BMKJ
    Assert.True((CjkDictStore.FromBytesWithMagic(CjkDictStore.MagicBmkz, bytes)).IsNone)

    let storeOpt = CjkDictStore.FromBytesWithMagic(CjkDictStore.MagicBmkj, bytes)
    Assert.True(storeOpt.IsSome)
    let store = storeOpt.Value

    let exact = JaDictionary.lookupExactIn store "にほんご" 10
    Assert.Single(exact) |> ignore
    Assert.Equal("日本語", exact[0].PrimarySurface)
    Assert.Equal("nhật bản ngữ\u001Ftiếng Nhật", exact[0].GlossPayload)

    let pref = JaDictionary.lookupPrefixWithReadingIn store "にほん" (Some "にほん") 32 10
    Assert.Equal(2, pref.Length)
    Assert.Equal("日本語", (snd pref[0]).PrimarySurface)
    Assert.Equal("にほんご", fst pref[0])
    Assert.Equal("日本人", (snd pref[1]).PrimarySurface)

[<Fact>]
let ``Real memory-mapped ja-kana.bin loads cleanly and validates Sino-Vietnamese and kana-priority rules`` () =
    let resolved = JaDictionary.resolveDictFilePath ()
    Assert.True(resolved.IsSome, "dicts/ja/ja-kana.bin should exist in workspace")
    Assert.True(File.Exists(resolved.Value))

    let storeOpt = JaDictionary.getDefaultStore ()
    Assert.True(storeOpt.IsSome, "Memory-mapped ja-kana.bin must open successfully")
    let store = storeOpt.Value
    Assert.True(store.EntryCount >= 100000)

    // 1. にほんご -> 日本語 đứng đầu kèm nghĩa tiếng Nhật
    let nihongo = JaDictionary.lookupExactIn store "にほんご" 5
    Assert.NotEmpty(nihongo)
    Assert.Equal("日本語", nihongo[0].PrimarySurface)
    Assert.Contains("nhật", nihongo[0].GlossPayload.ToLowerInvariant())

    // 2. べんきょう -> 勉強 đứng đầu kèm âm Hán Việt "miễn cường" và nghĩa "học" (tránh bẫy chữ Hán "miễn cưỡng")
    let benkyou = JaDictionary.lookupExactIn store "べんきょう" 5
    Assert.NotEmpty(benkyou)
    Assert.Equal("勉強", benkyou[0].PrimarySurface)
    Assert.Contains("miễn cường", benkyou[0].GlossPayload.ToLowerInvariant())
    Assert.Contains("học", benkyou[0].GlossPayload.ToLowerInvariant())

    // 3. ありがとう -> ありがとう (uk) phải xếp trên Kanji cổ 有難う
    let arigatou = JaDictionary.lookupExactIn store "ありがとう" 10
    Assert.NotEmpty(arigatou)
    Assert.Equal("ありがとう", arigatou[0].PrimarySurface)

    // 4. こーひー -> コーヒー có cờ Katakana và nghĩa "cà phê"
    let kohi = JaDictionary.lookupExactIn store "こーひー" 5
    Assert.NotEmpty(kohi)
    Assert.Equal("コーヒー", kohi[0].PrimarySurface)
    Assert.NotEqual(0us, kohi[0].PosFlags &&& JaDictionary.PosFlagKatakana)
    Assert.Contains("cà phê", kohi[0].GlossPayload.ToLowerInvariant())
