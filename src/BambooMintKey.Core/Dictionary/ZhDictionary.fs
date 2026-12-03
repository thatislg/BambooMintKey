// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
#nowarn "3261"
namespace BambooMintKey.Core.Dictionary

open System

/// Kiểu tương thích cho các module và bài test tiếng Trung hiện có.
type ZhDictStore = CjkDictStore

[<Struct>]
type RawZhEntry = {
    Simplified: string
    Traditional: string
    VietnameseGloss: string
    Weight: uint16
    SyllableCount: int
}

/// <summary>
/// Dịch vụ tra cứu từ điển tiếng Trung BMKZ v1 thông qua CjkDictStore dùng chung.
/// An toàn 100% với NativeAOT (không dùng reflection hay hàm định dạng chuỗi động của F#).
/// </summary>
module ZhDictionary =

    let private syncLock = obj ()
    let private additionalRoots = ResizeArray<string>()
    let mutable private customFilePath : string option = None
    let mutable private cachedStore : CjkDictStore option = None
    let mutable private lastFailedProbeTick : int64 = -10000L

    let private toRawZh (e: RawCjkEntry) : RawZhEntry =
        {
            Simplified = e.PrimarySurface
            Traditional = e.SecondarySurface
            VietnameseGloss = e.GlossPayload
            Weight = e.Weight
            SyllableCount = e.UnitCount
        }

    let registerAdditionalRootDir (dirPath: string) : unit =
        if not (String.IsNullOrWhiteSpace dirPath) then
            lock syncLock (fun () ->
                let exists =
                    additionalRoots
                    |> Seq.exists (fun p -> String.Equals(p, dirPath, StringComparison.OrdinalIgnoreCase))
                if not exists then
                    additionalRoots.Add(dirPath)
                    cachedStore <- None
                    lastFailedProbeTick <- -10000L)

    let setCustomDictPath (filePathOpt: string option) : unit =
        lock syncLock (fun () ->
            customFilePath <- filePathOpt
            cachedStore <- None
            lastFailedProbeTick <- -10000L)

    let resolveDictFilePath () : string option =
        let roots = lock syncLock (fun () -> additionalRoots.ToArray())
        CjkDictQuery.resolveSubDictPath customFilePath "BMK_ZH_DICT_PATH" roots "zh" "zh-pinyin.bin"

    let getDefaultStore () : CjkDictStore option =
        match cachedStore with
        | Some _ as ok -> ok
        | None ->
            let now = Environment.TickCount64
            if now - lastFailedProbeTick < 2000L then
                None
            else
                lock syncLock (fun () ->
                    match cachedStore with
                    | Some _ as ok -> ok
                    | None ->
                        let nowInner = Environment.TickCount64
                        if nowInner - lastFailedProbeTick < 2000L then
                            None
                        else
                            let loaded =
                                match resolveDictFilePath () with
                                | Some path -> CjkDictStore.TryOpenMemoryMapped(CjkDictStore.MagicBmkz, path)
                                | None -> None
                            match loaded with
                            | Some _ -> cachedStore <- loaded
                            | None -> lastFailedProbeTick <- nowInner
                            loaded)

    let getExactKeyMaxWeight (store: CjkDictStore) (pinyinKey: string) : uint16 =
        CjkDictQuery.getExactKeyMaxWeight store pinyinKey

    let lookupExactIn (store: CjkDictStore) (pinyinKey: string) (maxItems: int) : RawZhEntry array =
        CjkDictQuery.lookupExactIn store pinyinKey maxItems
        |> Array.map toRawZh

    let lookupPrefixIn
        (store: CjkDictStore)
        (prefixKey: string)
        (exactSyllableCountOpt: int option)
        (excludeExactOpt: string option)
        (maxKeysToScan: int)
        (maxItems: int)
        : RawZhEntry array =
        CjkDictQuery.lookupPrefixWithKeyIn store prefixKey exactSyllableCountOpt excludeExactOpt maxKeysToScan maxItems
        |> Array.map (fun (_, e) -> toRawZh e)
