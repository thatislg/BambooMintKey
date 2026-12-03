// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
#nowarn "9"
#nowarn "3261"
namespace BambooMintKey.Core.Dictionary

open System
open System.Buffers.Binary
open System.Collections.Generic
open System.IO
open System.IO.MemoryMappedFiles
open System.Runtime.InteropServices
open System.Text

/// Bản ghi từ vựng thô dùng chung cho kho nhị phân BMKZ (tiếng Trung) và BMKJ (tiếng Nhật).
[<Struct>]
type RawCjkEntry = {
    /// Chữ Giản thể (BMKZ) hoặc Bề mặt từ tiếng Nhật (BMKJ).
    PrimarySurface: string
    /// Chữ Phồn thể nếu khác Giản thể (BMKZ), hoặc "" (BMKJ).
    SecondarySurface: string
    /// Nghĩa tiếng Việt (với BMKJ có dạng "<han_viet>\u001F<gloss_vi>" nếu có âm Hán Việt).
    GlossPayload: string
    Weight: uint16
    /// Bitmask từ loại / thuộc tính (0 với BMKZ; cờ động từ/Katakana với BMKJ).
    PosFlags: uint16
    /// Số âm tiết Pinyin (BMKZ) hoặc độ dài Kana/mora (BMKJ).
    UnitCount: int
}

/// Trình quản lý kho dữ liệu nhị phân Memory-Mapped dùng chung cho BMKZ (0x5A4B4D42) và BMKJ (0x4A4B4D42).
/// Không dùng reflection hay hàm định dạng chuỗi động của F#, an toàn 100% với NativeAOT.
[<AllowNullLiteral>]
type CjkDictStore private (
    mmf: MemoryMappedFile,
    accessor: MemoryMappedViewAccessor,
    pinnedArray: byte array,
    basePtr: nativeint,
    fileLength: int,
    keyGroupCount: int,
    entryCount: int,
    keyIndexOffset: int,
    entryTableOffset: int,
    stringPoolOffset: int) =

    static member MagicBmkz = 0x5A4B4D42u // "BMKZ"
    static member MagicBmkj = 0x4A4B4D42u // "BMKJ"

    member _.KeyGroupCount = keyGroupCount
    member _.EntryCount = entryCount
    member _.KeyIndexOffset = keyIndexOffset
    member _.EntryTableOffset = entryTableOffset
    member _.StringPoolOffset = stringPoolOffset

    member _.GetSpan() : ReadOnlySpan<byte> =
        if pinnedArray <> null then
            ReadOnlySpan<byte>(pinnedArray, 0, fileLength)
        else
            ReadOnlySpan<byte>(basePtr.ToPointer(), fileLength)

    interface IDisposable with
        member _.Dispose() =
            if accessor <> null then
                try accessor.SafeMemoryMappedViewHandle.ReleasePointer() with _ -> ()
                try accessor.Dispose() with _ -> ()
            if mmf <> null then
                try mmf.Dispose() with _ -> ()

    static member internal TryParseHeader(expectedMagic: uint32, span: ReadOnlySpan<byte>) : Result<int * int * int * int * int, string> =
        if span.Length < 32 then
            Error "File too small"
        else
            let magic = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(0, 4))
            let version = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(4, 2))
            let keyGroups = int (BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(8, 4)))
            let entries = int (BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(12, 4)))
            let keyOff = int (BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(16, 4)))
            let entOff = int (BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(20, 4)))
            let poolOff = int (BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(24, 4)))
            let totalBytes = int (BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(28, 4)))

            if magic <> expectedMagic || version <> 1us then
                Error "Invalid magic or version"
            elif totalBytes <> span.Length then
                Error "TotalFileBytes mismatch"
            elif keyGroups < 0 || entries < 0 || keyOff < 32 then
                Error "Negative count or invalid key offset"
            elif int64 keyOff + int64 keyGroups * 12L > int64 entOff then
                Error "KeyIndex overlaps EntryTable"
            elif int64 entOff + int64 entries * 16L > int64 poolOff then
                Error "EntryTable overlaps StringPool"
            elif poolOff > span.Length then
                Error "StringPool out of bounds"
            else
                Ok (keyGroups, entries, keyOff, entOff, poolOff)

    static member FromBytesWithMagic(expectedMagic: uint32, rawBytes: byte array) : CjkDictStore option =
        if isNull rawBytes then None
        else
            match CjkDictStore.TryParseHeader(expectedMagic, ReadOnlySpan<byte>(rawBytes)) with
            | Error _ -> None
            | Ok (keyGroups, entries, keyOff, entOff, poolOff) ->
                Some (new CjkDictStore(null, null, rawBytes, 0n, rawBytes.Length, keyGroups, entries, keyOff, entOff, poolOff))

    static member FromBytes(rawBytes: byte array) : CjkDictStore option =
        CjkDictStore.FromBytesWithMagic(CjkDictStore.MagicBmkz, rawBytes)

    static member TryOpenMemoryMapped(expectedMagic: uint32, filePath: string) : CjkDictStore option =
        try
            if String.IsNullOrWhiteSpace filePath || not (File.Exists filePath) then
                None
            else
                let fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read ||| FileShare.Delete)
                let len64 = fs.Length
                if len64 < 32L || len64 > int64 Int32.MaxValue then
                    fs.Dispose()
                    None
                else
                    let fileLen = int len64
                    let mmf = MemoryMappedFile.CreateFromFile(fs, null, 0L, MemoryMappedFileAccess.Read, HandleInheritability.None, false)
                    let accessor = mmf.CreateViewAccessor(0L, len64, MemoryMappedFileAccess.Read)
                    let mutable ptr : byte nativeptr = NativeInterop.NativePtr.ofNativeInt 0n
                    accessor.SafeMemoryMappedViewHandle.AcquirePointer(&ptr)
                    let rawPtr = NativeInterop.NativePtr.toNativeInt ptr
                    let span = ReadOnlySpan<byte>(rawPtr.ToPointer(), fileLen)
                    match CjkDictStore.TryParseHeader(expectedMagic, span) with
                    | Ok (keyGroups, entries, keyOff, entOff, poolOff) ->
                        Some (new CjkDictStore(mmf, accessor, null, rawPtr, fileLen, keyGroups, entries, keyOff, entOff, poolOff))
                    | Error _ ->
                        accessor.SafeMemoryMappedViewHandle.ReleasePointer()
                        accessor.Dispose()
                        mmf.Dispose()
                        None
        with _ ->
            None

module CjkDictQuery =

    [<Struct>]
    type private KeyRecord = {
        KeyStrOff: int
        FirstEntryIdx: int
        EntryCount: int
        KeyLen: int
        UnitCount: int
    }

    let private getKeyRecordAt (span: ReadOnlySpan<byte>) (keyIndexOff: int) (groupIdx: int) : KeyRecord =
        let pos = keyIndexOff + groupIdx * 12
        {
            KeyStrOff = int (BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(pos, 4)))
            FirstEntryIdx = int (BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(pos + 4, 4)))
            EntryCount = int (BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(pos + 8, 2)))
            KeyLen = int span[pos + 10]
            UnitCount = int span[pos + 11]
        }

    let private readLengthPrefixedUtf8 (span: ReadOnlySpan<byte>) (poolOffset: int) (relOffset: uint32) : string =
        if relOffset = 0xFFFFFFFFu then
            ""
        else
            let pos = poolOffset + int relOffset
            if pos < 0 || pos >= span.Length then
                ""
            else
                let byteLen = int span[pos]
                if byteLen = 0 || pos + 1 + byteLen > span.Length then
                    ""
                else
                    Encoding.UTF8.GetString(span.Slice(pos + 1, byteLen))

    let private readEntryAt (span: ReadOnlySpan<byte>) (entryTableOff: int) (poolOff: int) (entryIdx: int) (unitCount: int) : RawCjkEntry =
        let recPos = entryTableOff + (entryIdx <<< 4)
        let pOff = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(recPos, 4))
        let sOff = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(recPos + 4, 4))
        let gOff = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(recPos + 8, 4))
        let weight = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(recPos + 12, 2))
        let posFlags = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(recPos + 14, 2))
        {
            PrimarySurface = readLengthPrefixedUtf8 span poolOff pOff
            SecondarySurface = readLengthPrefixedUtf8 span poolOff sOff
            GlossPayload = readLengthPrefixedUtf8 span poolOff gOff
            Weight = weight
            PosFlags = posFlags
            UnitCount = unitCount
        }

    let private lowerBound (span: ReadOnlySpan<byte>) (keyIndexOff: int) (poolOff: int) (groupCount: int) (targetBytes: ReadOnlySpan<byte>) : int =
        let mutable lo = 0
        let mutable hi = groupCount
        while lo < hi do
            let mid = lo + ((hi - lo) >>> 1)
            let kr = getKeyRecordAt span keyIndexOff mid
            let keySpan = span.Slice(poolOff + kr.KeyStrOff, kr.KeyLen)
            let cmp = keySpan.SequenceCompareTo(targetBytes)
            if cmp < 0 then
                lo <- mid + 1
            else
                hi <- mid
        lo

    let getExactKeyMaxWeight (store: CjkDictStore) (utf8Key: string) : uint16 =
        if isNull store || String.IsNullOrEmpty utf8Key || store.KeyGroupCount = 0 then
            0us
        else
            let span = store.GetSpan()
            let targetBytes = Encoding.UTF8.GetBytes(utf8Key)
            let idx = lowerBound span store.KeyIndexOffset store.StringPoolOffset store.KeyGroupCount (ReadOnlySpan<byte>(targetBytes))
            if idx >= store.KeyGroupCount then
                0us
            else
                let kr = getKeyRecordAt span store.KeyIndexOffset idx
                let keySpan = span.Slice(store.StringPoolOffset + kr.KeyStrOff, kr.KeyLen)
                if kr.EntryCount > 0 && keySpan.SequenceEqual(ReadOnlySpan<byte>(targetBytes)) then
                    let recPos = store.EntryTableOffset + (kr.FirstEntryIdx <<< 4)
                    BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(recPos + 12, 2))
                else
                    0us

    let lookupExactIn (store: CjkDictStore) (utf8Key: string) (maxItems: int) : RawCjkEntry array =
        if isNull store || String.IsNullOrEmpty utf8Key || maxItems <= 0 || store.KeyGroupCount = 0 then
            [||]
        else
            let span = store.GetSpan()
            let targetBytes = Encoding.UTF8.GetBytes(utf8Key)
            let idx = lowerBound span store.KeyIndexOffset store.StringPoolOffset store.KeyGroupCount (ReadOnlySpan<byte>(targetBytes))
            if idx >= store.KeyGroupCount then
                [||]
            else
                let kr = getKeyRecordAt span store.KeyIndexOffset idx
                let keySpan = span.Slice(store.StringPoolOffset + kr.KeyStrOff, kr.KeyLen)
                if not (keySpan.SequenceEqual(ReadOnlySpan<byte>(targetBytes))) || kr.EntryCount = 0 then
                    [||]
                else
                    let take = min maxItems kr.EntryCount
                    let res = Array.zeroCreate<RawCjkEntry> take
                    for i = 0 to take - 1 do
                        res[i] <- readEntryAt span store.EntryTableOffset store.StringPoolOffset (kr.FirstEntryIdx + i) kr.UnitCount
                    res

    /// Tìm tiền tố và trả kèm khóa thực tế của mỗi kết quả (hữu ích cho tiếng Nhật khi cần hiện cách đọc của từ dài hơn).
    let lookupPrefixWithKeyIn
        (store: CjkDictStore)
        (prefixUtf8Key: string)
        (exactUnitCountOpt: int option)
        (excludeExactOpt: string option)
        (maxKeysToScan: int)
        (maxItems: int)
        : (string * RawCjkEntry) array =
        if isNull store || String.IsNullOrEmpty prefixUtf8Key || maxItems <= 0 || store.KeyGroupCount = 0 then
            [||]
        else
            let span = store.GetSpan()
            let prefixBytes = Encoding.UTF8.GetBytes(prefixUtf8Key)
            let excludeBytes =
                match excludeExactOpt with
                | Some ex when not (String.IsNullOrEmpty ex) -> Encoding.UTF8.GetBytes(ex)
                | _ -> [||]

            let startIdx = lowerBound span store.KeyIndexOffset store.StringPoolOffset store.KeyGroupCount (ReadOnlySpan<byte>(prefixBytes))
            let collected = ResizeArray<string * RawCjkEntry>()
            let mutable gIdx = startIdx
            let mutable scannedKeys = 0
            let mutable stillMatching = true

            while stillMatching && gIdx < store.KeyGroupCount && scannedKeys < maxKeysToScan do
                let kr = getKeyRecordAt span store.KeyIndexOffset gIdx
                let keySpan = span.Slice(store.StringPoolOffset + kr.KeyStrOff, kr.KeyLen)
                if not (keySpan.StartsWith(ReadOnlySpan<byte>(prefixBytes))) then
                    stillMatching <- false
                else
                    scannedKeys <- scannedKeys + 1
                    let unitOk =
                        match exactUnitCountOpt with
                        | Some expected -> kr.UnitCount = expected
                        | None -> true
                    let notExcluded =
                        excludeBytes.Length = 0 || not (keySpan.SequenceEqual(ReadOnlySpan<byte>(excludeBytes)))

                    if unitOk && notExcluded && kr.EntryCount > 0 then
                        let fullKeyStr = Encoding.UTF8.GetString(keySpan)
                        let perKeyTake = min 6 kr.EntryCount
                        for i = 0 to perKeyTake - 1 do
                            let entry = readEntryAt span store.EntryTableOffset store.StringPoolOffset (kr.FirstEntryIdx + i) kr.UnitCount
                            collected.Add((fullKeyStr, entry))
                    gIdx <- gIdx + 1

            if collected.Count = 0 then
                [||]
            else
                let arr = collected.ToArray()
                Array.Sort(arr, Comparison<string * RawCjkEntry>(fun (_, a) (_, b) -> compare b.Weight a.Weight))
                let take = min maxItems arr.Length
                if take = arr.Length then arr else Array.sub arr 0 take

    /// Dò tìm đường dẫn tệp từ điển tách rời đa nền tảng (hỗ trợ cả dicts/<subFolder>/... lẫn dicts/<subFolder>_dict/... trong gói MSIX).
    let resolveSubDictPath
        (customPathOpt: string option)
        (envVarName: string)
        (additionalRoots: string array)
        (subFolder: string)
        (fileName: string)
        : string option =
        let candidates = ResizeArray<string>()
        let altSubFolder = subFolder + "_dict"

        let addRootDictCandidates (baseDir: string) =
            candidates.Add(Path.Combine(baseDir, "dicts", subFolder, fileName))
            candidates.Add(Path.Combine(baseDir, "dicts", altSubFolder, fileName))

        match customPathOpt with
        | Some p when not (String.IsNullOrWhiteSpace p) -> candidates.Add(p)
        | _ -> ()

        try
            let envPath = Environment.GetEnvironmentVariable(envVarName)
            if not (String.IsNullOrWhiteSpace envPath) then
                candidates.Add(envPath)
        with _ -> ()

        for root in additionalRoots do
            addRootDictCandidates root
            candidates.Add(Path.Combine(root, fileName))
            try
                let parent1 = Directory.GetParent(root)
                if parent1 <> null then
                    addRootDictCandidates parent1.FullName
                    let parent2 = parent1.Parent
                    if parent2 <> null then
                        addRootDictCandidates parent2.FullName
            with _ -> ()

        try
            let mutable cur = DirectoryInfo(AppContext.BaseDirectory)
            let mutable depth = 0
            while cur <> null && depth < 6 do
                addRootDictCandidates cur.FullName
                cur <- cur.Parent
                depth <- depth + 1
        with _ -> ()

        try
            if RuntimeInformation.IsOSPlatform(OSPlatform.Windows) then
                let commonAppData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
                if not (String.IsNullOrWhiteSpace commonAppData) then
                    addRootDictCandidates (Path.Combine(commonAppData, "BambooMintKey"))
                let localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                if not (String.IsNullOrWhiteSpace localAppData) then
                    addRootDictCandidates (Path.Combine(localAppData, "BambooMintKey"))
            elif RuntimeInformation.IsOSPlatform(OSPlatform.OSX) then
                candidates.Add("/Library/Input Methods/BambooMintKey.app/Contents/Resources/dicts/" + subFolder + "/" + fileName)
            else
                candidates.Add("/usr/share/bamboomintkey/dicts/" + subFolder + "/" + fileName)
                candidates.Add("/usr/local/share/bamboomintkey/dicts/" + subFolder + "/" + fileName)
                let home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
                if not (String.IsNullOrWhiteSpace home) then
                    candidates.Add(Path.Combine(home, ".local", "share", "bamboomintkey", "dicts", subFolder, fileName))
        with _ -> ()

        candidates |> Seq.tryFind (fun p -> try File.Exists(p) with _ -> false)
