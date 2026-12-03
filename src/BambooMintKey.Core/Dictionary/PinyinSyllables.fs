// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
namespace BambooMintKey.Core.Dictionary

open System
open System.Collections.Frozen
open System.Collections.Generic
open System.Text

/// Một âm tiết đã tách trong một phương án phân tích chuỗi Pinyin.
[<Struct>]
type SyllableToken = {
    Text: string
    RawStart: int
    RawEnd: int
    /// true = âm tiết chuẩn hoàn chỉnh; false = tiền tố âm tiết đang gõ dở (chỉ hợp lệ ở cuối chuỗi).
    IsComplete: bool
}

/// Một phương án tách chuỗi Pinyin hợp lệ (vd "fangan" -> ["fang"; "an"] hoặc ["fan"; "gan"]).
type SegmentationPath = {
    Tokens: SyllableToken array
    /// Điểm phạt cấu trúc (càng nhỏ càng ưu tiên):
    /// +100 cho mỗi âm tiết, +30 nếu âm tiết cuối là tiền tố chưa hoàn chỉnh.
    StructuralPenalty: int
}

/// <summary>
/// Bảng ~413 âm tiết Hán ngữ Bính âm không thanh điệu và thuật toán tách âm tiết quy hoạch động (DAG).
/// An toàn 100% với NativeAOT (không dùng reflection hay hàm định dạng chuỗi động của F#).
/// Thiết kế theo 014_01_Chinese_Pinyin_Engine_And_UI_Design.md.
/// </summary>
module PinyinSyllables =

    /// Độ dài tối đa của chuỗi Pinyin gõ trong một phiên ngắn (:;...).
    let MaxQueryLength = 40

    /// Số lượng phương án tách âm tiết tối đa giữ lại để tra từ điển song song.
    let MaxPaths = 4

    let private syllableList = [|
        "a"; "ai"; "an"; "ang"; "ao"
        "ba"; "bai"; "ban"; "bang"; "bao"; "bei"; "ben"; "beng"; "bi"; "bian"; "biao"; "bie"; "bin"; "bing"; "bo"; "bu"
        "ca"; "cai"; "can"; "cang"; "cao"; "ce"; "cen"; "ceng"; "cha"; "chai"; "chan"; "chang"; "chao"; "che"; "chen"
        "cheng"; "chi"; "chong"; "chou"; "chu"; "chua"; "chuai"; "chuan"; "chuang"; "chui"; "chun"; "chuo"; "ci"; "cong"
        "cou"; "cu"; "cuan"; "cui"; "cun"; "cuo"
        "da"; "dai"; "dan"; "dang"; "dao"; "de"; "dei"; "den"; "deng"; "di"; "dia"; "dian"; "diao"; "die"; "ding"; "diu"
        "dong"; "dou"; "du"; "duan"; "dui"; "dun"; "duo"
        "e"; "ei"; "en"; "eng"; "er"
        "fa"; "fan"; "fang"; "fei"; "fen"; "feng"; "fiao"; "fo"; "fou"; "fu"
        "ga"; "gai"; "gan"; "gang"; "gao"; "ge"; "gei"; "gen"; "geng"; "gong"; "gou"; "gu"; "gua"; "guai"; "guan"
        "guang"; "gui"; "gun"; "guo"
        "ha"; "hai"; "han"; "hang"; "hao"; "he"; "hei"; "hen"; "heng"; "hong"; "hou"; "hu"; "hua"; "huai"; "huan"
        "huang"; "hui"; "hun"; "huo"
        "ji"; "jia"; "jian"; "jiang"; "jiao"; "jie"; "jin"; "jing"; "jiong"; "jiu"; "ju"; "juan"; "jue"; "jun"
        "ka"; "kai"; "kan"; "kang"; "kao"; "ke"; "kei"; "ken"; "keng"; "kong"; "kou"; "ku"; "kua"; "kuai"; "kuan"
        "kuang"; "kui"; "kun"; "kuo"
        "la"; "lai"; "lan"; "lang"; "lao"; "le"; "lei"; "leng"; "li"; "lia"; "lian"; "liang"; "liao"; "lie"; "lin"
        "ling"; "liu"; "lo"; "long"; "lou"; "lu"; "luan"; "lun"; "luo"; "lv"; "lve"
        "m"; "ma"; "mai"; "man"; "mang"; "mao"; "me"; "mei"; "men"; "meng"; "mi"; "mian"; "miao"; "mie"; "min"; "ming"
        "miu"; "mo"; "mou"; "mu"
        "n"; "na"; "nai"; "nan"; "nang"; "nao"; "ne"; "nei"; "nen"; "neng"; "ng"; "ni"; "nian"; "niang"; "niao"; "nie"
        "nin"; "ning"; "niu"; "nong"; "nou"; "nu"; "nuan"; "nuo"; "nv"; "nve"
        "o"; "ou"
        "pa"; "pai"; "pan"; "pang"; "pao"; "pei"; "pen"; "peng"; "pi"; "pian"; "piao"; "pie"; "pin"; "ping"; "po"; "pou"
        "pu"
        "qi"; "qia"; "qian"; "qiang"; "qiao"; "qie"; "qin"; "qing"; "qiong"; "qiu"; "qu"; "quan"; "que"; "qun"
        "ran"; "rang"; "rao"; "re"; "ren"; "reng"; "ri"; "rong"; "rou"; "ru"; "rua"; "ruan"; "rui"; "run"; "ruo"
        "sa"; "sai"; "san"; "sang"; "sao"; "se"; "sen"; "seng"; "sha"; "shai"; "shan"; "shang"; "shao"; "she"; "shei"
        "shen"; "sheng"; "shi"; "shou"; "shu"; "shua"; "shuai"; "shuan"; "shuang"; "shui"; "shun"; "shuo"; "si"; "song"
        "sou"; "su"; "suan"; "sui"; "sun"; "suo"
        "ta"; "tai"; "tan"; "tang"; "tao"; "te"; "tei"; "teng"; "ti"; "tian"; "tiao"; "tie"; "ting"; "tong"; "tou"; "tu"
        "tuan"; "tui"; "tun"; "tuo"
        "wa"; "wai"; "wan"; "wang"; "wei"; "wen"; "weng"; "wo"; "wu"
        "xi"; "xia"; "xian"; "xiang"; "xiao"; "xie"; "xin"; "xing"; "xiong"; "xiu"; "xu"; "xuan"; "xue"; "xun"
        "ya"; "yan"; "yang"; "yao"; "ye"; "yi"; "yin"; "ying"; "yo"; "yong"; "you"; "yu"; "yuan"; "yue"; "yun"
        "za"; "zai"; "zan"; "zang"; "zao"; "ze"; "zei"; "zen"; "zeng"; "zha"; "zhai"; "zhan"; "zhang"; "zhao"; "zhe"
        "zhei"; "zhen"; "zheng"; "zhi"; "zhong"; "zhou"; "zhu"; "zhua"; "zhuai"; "zhuan"; "zhuang"; "zhui"; "zhun"
        "zhuo"; "zi"; "zong"; "zou"; "zu"; "zuan"; "zui"; "zun"; "zuo"
    |]

    let private validSyllableSet =
        lazy (syllableList.ToFrozenSet(StringComparer.Ordinal))

    let private validPrefixSet =
        lazy (
            let hs = HashSet<string>(StringComparer.Ordinal)
            for s in syllableList do
                for len = 1 to s.Length do
                    hs.Add(s.Substring(0, len)) |> ignore
            hs.ToFrozenSet(StringComparer.Ordinal)
        )

    /// Kiểm tra ký tự có phải chữ cái Latinh ASCII a-z / A-Z hay không.
    let isAsciiLetter (c: char) : bool =
        (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')

    /// Kiểm tra chuỗi chữ thường đã chuẩn hóa có phải một âm tiết Pinyin hoàn chỉnh hay không.
    let isValidSyllable (s: string) : bool =
        validSyllableSet.Value.Contains(s)

    /// Kiểm tra chuỗi chữ thường có phải tiền tố của ít nhất một âm tiết Pinyin hay không.
    let isValidPrefix (s: string) : bool =
        validPrefixSet.Value.Contains(s)

    /// Chuẩn hóa chuỗi Pinyin thô:
    /// - Chuyển chữ hoa thành chữ thường ASCII.
    /// - Chuyển 'v' ngay sau 'j', 'q', 'x', 'y' thành 'u' (vd "xve" -> "xue", "jv" -> "ju"),
    ///   nhưng giữ nguyên 'v' sau 'n', 'l' ("nv", "lv", "nve", "lve").
    /// Trả về None nếu chuỗi rỗng, quá dài, chứa ký tự lạ, bắt đầu bằng '\'' hoặc có "''" liền nhau.
    let tryNormalizeInput (rawQuery: string) : string option =
        if String.IsNullOrEmpty rawQuery || rawQuery.Length > MaxQueryLength then
            None
        elif rawQuery[0] = '\'' then
            None
        else
            let sb = StringBuilder(rawQuery.Length)
            let mutable valid = true
            let mutable prevChar = '\000'
            let mutable i = 0
            while valid && i < rawQuery.Length do
                let c = rawQuery[i]
                if c = '\'' then
                    if prevChar = '\'' then
                        valid <- false
                    else
                        sb.Append('\'') |> ignore
                        prevChar <- '\''
                elif isAsciiLetter c then
                    let lower = Char.ToLowerInvariant c
                    let normalized =
                        if lower = 'v' && (prevChar = 'j' || prevChar = 'q' || prevChar = 'x' || prevChar = 'y') then
                            'u'
                        else
                            lower
                    sb.Append(normalized) |> ignore
                    prevChar <- normalized
                else
                    valid <- false
                i <- i + 1

            if valid then Some (sb.ToString()) else None

    /// Ghép các âm tiết của một SegmentationPath thành khóa tra từ điển (vd "xue'xi").
    let formatKey (path: SegmentationPath) : string =
        if path.Tokens.Length = 0 then ""
        elif path.Tokens.Length = 1 then path.Tokens[0].Text
        else
            let sb = StringBuilder(24)
            for i = 0 to path.Tokens.Length - 1 do
                if i > 0 then sb.Append('\'') |> ignore
                sb.Append(path.Tokens[i].Text) |> ignore
            sb.ToString()

    /// Phân tích một đoạn con không chứa dấu '\'' thành danh sách các chuỗi token hợp lệ.
    /// isFinalChunk = true cho phép âm tiết cuối của đoạn này là tiền tố đang gõ dở.
    let private segmentChunk (chunk: string) (rawOffset: int) (isFinalChunk: bool) : (SyllableToken list * int) list =
        let n = chunk.Length
        // dp[pos] lưu tối đa (MaxPaths * 2) đường đi tốt nhất từ vị trí pos tới n
        let dp = Array.create<(SyllableToken list * int) list> (n + 1) []
        dp[n] <- [ ([], 0) ]

        for pos = n - 1 downto 0 do
            let maxLen = min 6 (n - pos)
            let candidates = ResizeArray<SyllableToken list * int>()
            for len = maxLen downto 1 do
                let sub = chunk.Substring(pos, len)
                let nextPos = pos + len
                if not dp[nextPos].IsEmpty then
                    // Các âm cảm thán mũi đơn ("m", "n", "ng") chỉ hợp lệ khi đứng độc lập cả đoạn,
                    // không bao giờ dùng để cắt vụn âm tiết chuẩn (tránh "an" bị tách thừa thành "a'n").
                    let isStandaloneOnlyNasal = (sub = "m" || sub = "n" || sub = "ng") && n > sub.Length
                    let isComp = (not isStandaloneOnlyNasal) && isValidSyllable sub
                    let allowIncomplete = isFinalChunk && nextPos = n && not isComp && (not isStandaloneOnlyNasal) && isValidPrefix sub
                    if isComp || allowIncomplete then
                        let tok = {
                            Text = sub
                            RawStart = rawOffset + pos
                            RawEnd = rawOffset + nextPos
                            IsComplete = isComp
                        }
                        let stepPenalty = if isComp then 100 else 130
                        for (tailTokens, tailPen) in dp[nextPos] do
                            candidates.Add((tok :: tailTokens, stepPenalty + tailPen))

            if candidates.Count > 0 then
                let sorted =
                    candidates.ToArray()
                    |> Array.sortBy snd
                let keepCount = min (MaxPaths * 2) sorted.Length
                dp[pos] <- Array.sub sorted 0 keepCount |> Array.toList

        dp[0]

    /// Tách chuỗi Pinyin người dùng gõ thành tối đa MaxPaths phương án hợp lệ nhất.
    /// Trả về mảng rỗng nếu chuỗi không thể tách thành âm tiết Pinyin hợp lệ.
    let segment (rawQuery: string) : SegmentationPath array =
        match tryNormalizeInput rawQuery with
        | None -> [||]
        | Some norm ->
            let hasTrailingApostrophe = norm[norm.Length - 1] = '\''
            let trimmedNorm =
                if hasTrailingApostrophe then norm.Substring(0, norm.Length - 1)
                else norm

            if String.IsNullOrEmpty trimmedNorm then
                [||]
            else
                let parts = trimmedNorm.Split('\'')
                let mutable combinedPaths : (SyllableToken list * int) list = [ ([], 0) ]
                let mutable rawCursor = 0
                let mutable impossible = false
                let mutable partIdx = 0

                while not impossible && partIdx < parts.Length do
                    let part = parts[partIdx]
                    // Nếu người dùng đã gõ dấu '\'' ở cuối (vd "xi'"), đoạn "xi" phải là âm tiết hoàn chỉnh
                    let isFinal = (partIdx = parts.Length - 1) && (not hasTrailingApostrophe)
                    let chunkPaths = segmentChunk part rawCursor isFinal
                    if chunkPaths.IsEmpty then
                        impossible <- true
                    else
                        let nextCombined = ResizeArray<SyllableToken list * int>()
                        for (prefixTokens, prefixPen) in combinedPaths do
                            for (cTokens, cPen) in chunkPaths do
                                nextCombined.Add((prefixTokens @ cTokens, prefixPen + cPen))
                        let sorted = nextCombined.ToArray() |> Array.sortBy snd
                        let keep = min MaxPaths sorted.Length
                        combinedPaths <- Array.sub sorted 0 keep |> Array.toList
                    rawCursor <- rawCursor + part.Length + 1
                    partIdx <- partIdx + 1

                if impossible || combinedPaths.IsEmpty then
                    [||]
                else
                    combinedPaths
                    |> List.truncate MaxPaths
                    |> List.map (fun (toks, pen) ->
                        let arr = Array.ofList toks
                        // Nếu có dấu '\'' ở cuối chuỗi gốc, tính cả dấu '\'' đó vào ConsumedRawLength của token cuối
                        if hasTrailingApostrophe && arr.Length > 0 then
                            let last = arr[arr.Length - 1]
                            arr[arr.Length - 1] <- { last with RawEnd = norm.Length }
                        { Tokens = arr; StructuralPenalty = pen })
                    |> Array.ofList
