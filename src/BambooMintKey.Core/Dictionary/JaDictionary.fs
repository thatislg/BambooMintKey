// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
#nowarn "3261"
namespace BambooMintKey.Core.Dictionary

open System

/// <summary>
/// Dịch vụ tra cứu từ điển tiếng Nhật BMKJ v1 (dicts/ja/ja-kana.bin) qua CjkDictStore dùng chung.
/// An toàn 100% với NativeAOT (không dùng reflection hay hàm định dạng chuỗi động của F#).
/// Thiết kế theo 014_05_Japanese_Dictionary_And_Vietnamese_Gloss_Design.md.
/// </summary>
module JaDictionary =

    /// Cờ đánh dấu bề mặt từ là Katakana (bit 13 trong PosFlags).
    let PosFlagKatakana = 8192us

    let private syncLock = obj ()
    let private additionalRoots = ResizeArray<string>()
    let mutable private customFilePath : string option = None
    let mutable private cachedStore : CjkDictStore option = None
    let mutable private lastFailedProbeTick : int64 = -10000L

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
        CjkDictQuery.resolveSubDictPath customFilePath "BMK_JA_DICT_PATH" roots "ja" "ja-kana.bin"

    /// Không khóa cứng trạng thái None vĩnh viễn: nếu ứng dụng chủ nạp DLL trước khi TsfBootstrapper
    /// kịp chép ja-kana.bin sang ProgramData, hệ thống tự thử nạp lại nhẹ nhàng sau mỗi 2 giây cho tới khi thấy tệp.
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
                                | Some path -> CjkDictStore.TryOpenMemoryMapped(CjkDictStore.MagicBmkj, path)
                                | None -> None
                            match loaded with
                            | Some _ -> cachedStore <- loaded
                            | None -> lastFailedProbeTick <- nowInner
                            loaded)

    let lookupExactIn (store: CjkDictStore) (hiraganaKey: string) (maxItems: int) : RawCjkEntry array =
        CjkDictQuery.lookupExactIn store hiraganaKey maxItems

    let lookupPrefixWithReadingIn
        (store: CjkDictStore)
        (hiraganaPrefix: string)
        (excludeExactOpt: string option)
        (maxKeysToScan: int)
        (maxItems: int)
        : (string * RawCjkEntry) array =
        CjkDictQuery.lookupPrefixWithKeyIn store hiraganaPrefix None excludeExactOpt maxKeysToScan maxItems
