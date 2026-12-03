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

/// Bản ghi thô đọc từ zh-pinyin.bin.
[<Struct>]
type RawZhEntry = {
    Simplified: string
    /// Rỗng "" nếu giống hệt Simplified.
    Traditional: string
    VietnameseGloss: string
    Weight: uint16
    SyllableCount: int
}

/// Đại diện cho một kho dữ liệu nhị phân BMKZ v1 (từ MemoryMappedFile hoặc từ mảng byte trong bộ nhớ).
[<AllowNullLiteral>]
type ZhDictStore private (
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

    member _.KeyGroupCount = keyGroupCount
    member _.EntryCount = entryCount

    member _.GetSpan() : ReadOnlySpan<byte> =
        if pinnedArray <> null then
            ReadOnlySpan<byte>(pinnedArray, 0, fileLength)
        else
            ReadOnlySpan<byte>(basePtr.ToPointer(), fileLength)

    member _.KeyIndexOffset = keyIndexOffset
    member _.EntryTableOffset = entryTableOffset
    member _.StringPoolOffset = stringPoolOffset

    interface IDisposable with
        member _.Dispose() =
            if accessor <> null then
                try accessor.SafeMemoryMappedViewHandle.ReleasePointer() with _ -> ()
                try accessor.Dispose() with _ -> ()
            if mmf <> null then
                try mmf.Dispose() with _ -> ()

    static member internal TryParseHeader(span: ReadOnlySpan<byte>) : Result<int * int * int * int * int, string> =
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

            if magic <> 0x5A4B4D42u || version <> 1us then
                Error "Invalid BMKZ magic or version"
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

    static member FromBytes(rawBytes: byte array) : ZhDictStore option =
        if isNull rawBytes then None
        else
            match ZhDictStore.TryParseHeader(ReadOnlySpan<byte>(rawBytes)) with
            | Error _ -> None
            | Ok (keyGroups, entries, keyOff, entOff, poolOff) ->
                Some (new ZhDictStore(null, null, rawBytes, 0n, rawBytes.Length, keyGroups, entries, keyOff, entOff, poolOff))

    static member TryOpenMemoryMapped(filePath: string) : ZhDictStore option =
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
                    match ZhDictStore.TryParseHeader(span) with
                    | Ok (keyGroups, entries, keyOff, entOff, poolOff) ->
                        Some (new ZhDictStore(mmf, accessor, null, rawPtr, fileLen, keyGroups, entries, keyOff, entOff, poolOff))
                    | Error _ ->
                        accessor.SafeMemoryMappedViewHandle.ReleasePointer()
                        accessor.Dispose()
                        mmf.Dispose()
                        None
        with _ ->
            None

/// <summary>
/// Dịch vụ tra cứu từ điển tiếng Trung BMKZ v1 bằng Memory-Mapped File (nạp lười, zero-GC-heap).
/// An toàn 100% với NativeAOT (không dùng reflection hay hàm định dạng chuỗi động của F#).
/// Thiết kế theo 014_02_Chinese_Pinyin_Dictionary_And_Binary_Format_Design.md.
/// </summary>
module ZhDictionary =

    let private syncLock = obj ()
    let private additionalRoots = ResizeArray<string>()
    let mutable private customFilePath : string option = None
    let mutable private cachedDefaultStore : ZhDictStore option option = None

    /// Đăng ký thêm thư mục gốc để tìm dicts/zh/zh-pinyin.bin (dùng cho NativeBridge đăng ký thư mục chứa BambooMintKey.dll).
    let registerAdditionalRootDir (dirPath: string) : unit =
        if not (String.IsNullOrWhiteSpace dirPath) then
            lock syncLock (fun () ->
                let exists =
                    additionalRoots
                    |> Seq.exists (fun p -> String.Equals(p, dirPath, StringComparison.OrdinalIgnoreCase))
                if not exists then
                    additionalRoots.Add(dirPath)
                    cachedDefaultStore <- None)

    /// Đặt đường dẫn file zh-pinyin.bin tùy chỉnh (phục vụ kiểm thử hoặc cấu hình đặc biệt).
    let setCustomDictPath (filePathOpt: string option) : unit =
        lock syncLock (fun () ->
            customFilePath <- filePathOpt
            cachedDefaultStore <- None)

    /// Dò tìm đường dẫn zh-pinyin.bin theo thứ tự ưu tiên đa nền tảng (Windows MSIX/AppContainer, Setup.exe, Dev, Linux, macOS).
    let resolveDictFilePath () : string option =
        let candidates = ResizeArray<string>()

        match customFilePath with
        | Some p when not (String.IsNullOrWhiteSpace p) -> candidates.Add(p)
        | _ -> ()

        try
            let envPath = Environment.GetEnvironmentVariable("BMK_ZH_DICT_PATH")
            if not (String.IsNullOrWhiteSpace envPath) then
                candidates.Add(envPath)
        with _ -> ()

        let rootsSnapshot =
            lock syncLock (fun () -> additionalRoots.ToArray())

        for root in rootsSnapshot do
            candidates.Add(Path.Combine(root, "dicts", "zh", "zh-pinyin.bin"))
            candidates.Add(Path.Combine(root, "zh-pinyin.bin"))
            try
                let parent1 = Directory.GetParent(root)
                if parent1 <> null then
                    candidates.Add(Path.Combine(parent1.FullName, "dicts", "zh", "zh-pinyin.bin"))
                    let parent2 = parent1.Parent
                    if parent2 <> null then
                        candidates.Add(Path.Combine(parent2.FullName, "dicts", "zh", "zh-pinyin.bin"))
            with _ -> ()

        // Dò ngược tối đa 5 cấp từ AppContext.BaseDirectory (hỗ trợ Unit Test, DevHarness và bản cài đặt cạnh exe)
        try
            let mutable cur = DirectoryInfo(AppContext.BaseDirectory)
            let mutable depth = 0
            while cur <> null && depth < 6 do
                candidates.Add(Path.Combine(cur.FullName, "dicts", "zh", "zh-pinyin.bin"))
                cur <- cur.Parent
                depth <- depth + 1
        with _ -> ()

        // Thư mục dữ liệu chung theo từng hệ điều hành
        try
            if RuntimeInformation.IsOSPlatform(OSPlatform.Windows) then
                let commonAppData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
                if not (String.IsNullOrWhiteSpace commonAppData) then
                    candidates.Add(Path.Combine(commonAppData, "BambooMintKey", "dicts", "zh", "zh-pinyin.bin"))
                let localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                if not (String.IsNullOrWhiteSpace localAppData) then
                    candidates.Add(Path.Combine(localAppData, "BambooMintKey", "dicts", "zh", "zh-pinyin.bin"))
            elif RuntimeInformation.IsOSPlatform(OSPlatform.OSX) then
                candidates.Add("/Library/Input Methods/BambooMintKey.app/Contents/Resources/dicts/zh/zh-pinyin.bin")
            else
                candidates.Add("/usr/share/bamboomintkey/dicts/zh/zh-pinyin.bin")
                candidates.Add("/usr/local/share/bamboomintkey/dicts/zh/zh-pinyin.bin")
                let home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
                if not (String.IsNullOrWhiteSpace home) then
                    candidates.Add(Path.Combine(home, ".local", "share", "bamboomintkey", "dicts", "zh", "zh-pinyin.bin"))
        with _ -> ()

        candidates |> Seq.tryFind (fun p -> try File.Exists(p) with _ -> false)

    /// Lấy kho từ điển mặc định (nạp lười đúng 1 lần khi thực sự gọi).
    let getDefaultStore () : ZhDictStore option =
        match cachedDefaultStore with
        | Some storeOpt -> storeOpt
        | None ->
            lock syncLock (fun () ->
                match cachedDefaultStore with
                | Some storeOpt -> storeOpt
                | None ->
                    let loaded =
                        match resolveDictFilePath () with
                        | Some path -> ZhDictStore.TryOpenMemoryMapped(path)
                        | None -> None
                    cachedDefaultStore <- Some loaded
                    loaded)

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

    let private readEntryAt (span: ReadOnlySpan<byte>) (entryTableOff: int) (poolOff: int) (entryIdx: int) (sylCount: int) : RawZhEntry =
        let recPos = entryTableOff + (entryIdx <<< 4)
        let simpOff = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(recPos, 4))
        let tradOff = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(recPos + 4, 4))
        let glossOff = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(recPos + 8, 4))
        let weight = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(recPos + 12, 2))
        {
            Simplified = readLengthPrefixedUtf8 span poolOff simpOff
            Traditional = readLengthPrefixedUtf8 span poolOff tradOff
            VietnameseGloss = readLengthPrefixedUtf8 span poolOff glossOff
            Weight = weight
            SyllableCount = sylCount
        }

    [<Struct>]
    type private KeyRecord = {
        KeyStrOff: int
        FirstEntryIdx: int
        EntryCount: int
        KeyLen: int
        SylCount: int
    }

    let private getKeyRecordAt (span: ReadOnlySpan<byte>) (keyIndexOff: int) (groupIdx: int) : KeyRecord =
        let pos = keyIndexOff + groupIdx * 12
        {
            KeyStrOff = int (BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(pos, 4)))
            FirstEntryIdx = int (BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(pos + 4, 4)))
            EntryCount = int (BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(pos + 8, 2)))
            KeyLen = int span[pos + 10]
            SylCount = int span[pos + 11]
        }

    /// Tìm vị trí khóa đầu tiên >= targetBytes (O(log G)).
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

    /// Trả về trọng số lớn nhất của một khóa khớp chính xác (0us nếu không tồn tại).
    /// Dùng để xếp hạng nhanh các cách tách âm tiết nhập nhằng ("chang'an" vs "chan'gan").
    let getExactKeyMaxWeight (store: ZhDictStore) (pinyinKey: string) : uint16 =
        if isNull store || String.IsNullOrEmpty pinyinKey || store.KeyGroupCount = 0 then
            0us
        else
            let span = store.GetSpan()
            let targetBytes = Encoding.ASCII.GetBytes(pinyinKey)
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

    /// Tra cứu chính xác một khóa Pinyin (vd "xue'xi"), trả về tối đa maxItems mục đã sắp sẵn theo Weight giảm dần.
    let lookupExactIn (store: ZhDictStore) (pinyinKey: string) (maxItems: int) : RawZhEntry array =
        if isNull store || String.IsNullOrEmpty pinyinKey || maxItems <= 0 || store.KeyGroupCount = 0 then
            [||]
        else
            let span = store.GetSpan()
            let targetBytes = Encoding.ASCII.GetBytes(pinyinKey)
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
                    let res = Array.zeroCreate<RawZhEntry> take
                    for i = 0 to take - 1 do
                        res[i] <- readEntryAt span store.EntryTableOffset store.StringPoolOffset (kr.FirstEntryIdx + i) kr.SylCount
                    res

    /// Tra cứu tiền tố khóa Pinyin (vd "xue'x" với exactSyllableCountOpt = Some 2, hoặc "xue'xi'" với None),
    /// loại trừ khóa chính xác excludeExactOpt nếu có, sắp theo Weight giảm dần.
    let lookupPrefixIn
        (store: ZhDictStore)
        (prefixKey: string)
        (exactSyllableCountOpt: int option)
        (excludeExactOpt: string option)
        (maxKeysToScan: int)
        (maxItems: int)
        : RawZhEntry array =
        if isNull store || String.IsNullOrEmpty prefixKey || maxItems <= 0 || store.KeyGroupCount = 0 then
            [||]
        else
            let span = store.GetSpan()
            let prefixBytes = Encoding.ASCII.GetBytes(prefixKey)
            let excludeBytes =
                match excludeExactOpt with
                | Some ex when not (String.IsNullOrEmpty ex) -> Encoding.ASCII.GetBytes(ex)
                | _ -> [||]

            let startIdx = lowerBound span store.KeyIndexOffset store.StringPoolOffset store.KeyGroupCount (ReadOnlySpan<byte>(prefixBytes))
            let collected = ResizeArray<RawZhEntry>()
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
                    let sylOk =
                        match exactSyllableCountOpt with
                        | Some expected -> kr.SylCount = expected
                        | None -> true
                    let notExcluded =
                        excludeBytes.Length = 0 || not (keySpan.SequenceEqual(ReadOnlySpan<byte>(excludeBytes)))

                    if sylOk && notExcluded && kr.EntryCount > 0 then
                        // Chỉ cần lấy tối đa 6 mục hàng đầu của mỗi khóa tiền tố để gom nhanh
                        let perKeyTake = min 6 kr.EntryCount
                        for i = 0 to perKeyTake - 1 do
                            collected.Add(readEntryAt span store.EntryTableOffset store.StringPoolOffset (kr.FirstEntryIdx + i) kr.SylCount)
                    gIdx <- gIdx + 1

            if collected.Count = 0 then
                [||]
            else
                let arr = collected.ToArray()
                Array.Sort(arr, Comparison<RawZhEntry>(fun a b -> compare b.Weight a.Weight))
                let take = min maxItems arr.Length
                if take = arr.Length then arr else Array.sub arr 0 take
