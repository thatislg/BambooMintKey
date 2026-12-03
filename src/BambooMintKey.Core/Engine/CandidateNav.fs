// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
namespace BambooMintKey.Core.Engine

/// <summary>
/// Hàm tính toán chỉ số điều hướng và phân trang ứng viên (7 mục/trang) dùng chung cho
/// SymbolEngine (::), PinyinEngine (:;) và KanaEngine (:').
/// An toàn 100% với NativeAOT.
/// </summary>
module CandidateNav =

    let PageSize = 7

    let nextItem (currentIdx: int) (totalCount: int) : int =
        if totalCount <= 0 then 0 else (currentIdx + 1) % totalCount

    let prevItem (currentIdx: int) (totalCount: int) : int =
        if totalCount <= 0 then 0 else (currentIdx - 1 + totalCount) % totalCount

    let nextPage (currentIdx: int) (totalCount: int) : int =
        if totalCount <= 0 then 0
        else
            let totalPages = (totalCount + PageSize - 1) / PageSize
            if totalPages > 1 then
                let nextP = ((currentIdx / PageSize) + 1) % totalPages
                nextP * PageSize
            else
                nextItem currentIdx totalCount

    let prevPage (currentIdx: int) (totalCount: int) : int =
        if totalCount <= 0 then 0
        else
            let totalPages = (totalCount + PageSize - 1) / PageSize
            if totalPages > 1 then
                let prevP = ((currentIdx / PageSize) - 1 + totalPages) % totalPages
                prevP * PageSize
            else
                prevItem currentIdx totalCount

    let tryResolvePageDigit (currentIdx: int) (totalCount: int) (digitChar: char) : int option =
        if totalCount <= 0 || digitChar < '1' || digitChar > '7' then
            None
        else
            let pageStart = (currentIdx / PageSize) * PageSize
            let targetIdx = pageStart + (int digitChar - int '1')
            if targetIdx < totalCount then Some targetIdx else None
