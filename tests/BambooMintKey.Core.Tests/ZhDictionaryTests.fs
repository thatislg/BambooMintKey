// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
module BambooMintKey.Core.Tests.ZhDictionaryTests

open System
open System.Buffers.Binary
open System.IO
open System.Text
open Xunit
open BambooMintKey.Core.Dictionary

/// Trình đóng gói mẫu BMKZ v1 thu nhỏ ngay trong RAM để kiểm thử đơn vị độc lập.
let buildSampleBmkzBytes (groups: (string * (string * string * uint16 * string) list) list) : byte array =
    let sorted = groups |> List.sortBy fst
    let pool = ResizeArray<byte>()

    let addRawAscii (s: string) =
        let b = Encoding.ASCII.GetBytes(s)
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

    for (pyKey, entries) in sorted do
        let keyOff, keyLen = addRawAscii pyKey
        let sylCnt = byte ((pyKey.Split('\'').Length))
        writeU32 keyBuf keyOff
        writeU32 keyBuf entryCursor
        writeU16 keyBuf (uint16 entries.Length)
        keyBuf.Add(keyLen)
        keyBuf.Add(sylCnt)

        for (simp, trad, weight, gloss) in entries do
            writeU32 entryBuf (addLenPrefixedUtf8 simp)
            writeU32 entryBuf (addLenPrefixedUtf8 trad)
            writeU32 entryBuf (addLenPrefixedUtf8 gloss)
            writeU16 entryBuf weight
            writeU16 entryBuf 0us
            entryCursor <- entryCursor + 1u

    let headerSize = 32u
    let keyIdxOff = headerSize
    let entTabOff = keyIdxOff + uint32 keyBuf.Count
    let poolOff = entTabOff + uint32 entryBuf.Count
    let totalBytes = poolOff + uint32 pool.Count

    let out = ResizeArray<byte>(int totalBytes)
    writeU32 out 0x5A4B4D42u // "BMKZ"
    writeU16 out 1us         // Version = 1
    writeU16 out 0us         // Flags = 0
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
let ``In-memory BMKZ store validates header and supports exact and prefix lookups`` () =
    Assert.True((ZhDictStore.FromBytes [| 1uy; 2uy; 3uy |]).IsNone)

    let bytes =
        buildSampleBmkzBytes [
            ("fa", [ ("发", "發", 56000us, "phát; gửi đi"); ("发", "髮", 44000us, "tóc") ])
            ("xue'xi", [ ("学习", "學習", 62000us, "học tập; học") ])
            ("xue'xiao", [ ("学校", "學校", 60000us, "trường học") ])
        ]

    let storeOpt = ZhDictStore.FromBytes bytes
    Assert.True(storeOpt.IsSome)
    let store = storeOpt.Value

    let exact = ZhDictionary.lookupExactIn store "xue'xi" 10
    Assert.Single(exact) |> ignore
    Assert.Equal("学习", exact[0].Simplified)
    Assert.Equal("學習", exact[0].Traditional)
    Assert.Equal("học tập; học", exact[0].VietnameseGloss)

    let pref = ZhDictionary.lookupPrefixIn store "xue'x" (Some 2) None 32 10
    Assert.Equal(2, pref.Length)
    Assert.Equal("学习", pref[0].Simplified)
    Assert.Equal("学校", pref[1].Simplified)

[<Fact>]
let ``Real memory-mapped zh-pinyin.bin loads cleanly and ranks common words at top`` () =
    let resolved = ZhDictionary.resolveDictFilePath ()
    Assert.True(resolved.IsSome, "dicts/zh/zh-pinyin.bin should exist in workspace")
    Assert.True(File.Exists(resolved.Value))

    let storeOpt = ZhDictionary.getDefaultStore ()
    Assert.True(storeOpt.IsSome, "Memory-mapped zh-pinyin.bin must open successfully")
    let store = storeOpt.Value
    Assert.True(store.EntryCount >= 80000)

    let de = ZhDictionary.lookupExactIn store "de" 5
    Assert.NotEmpty(de)
    Assert.Equal("的", de[0].Simplified)

    let xx = ZhDictionary.lookupExactIn store "xue'xi" 5
    Assert.NotEmpty(xx)
    Assert.Equal("学习", xx[0].Simplified)
    Assert.Equal("學習", xx[0].Traditional)
    Assert.Contains("học", xx[0].VietnameseGloss.ToLowerInvariant())
