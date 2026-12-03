// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
#nowarn "9"
#nowarn "3261"
namespace BambooMintKey.UI

open System
open System.Runtime.InteropServices
open System.Text
open System.Threading
open Avalonia
open Avalonia.Controls
open Avalonia.Layout
open Avalonia.Media
open Avalonia.Threading
open FSharp.NativeInterop

/// Một dòng ứng viên đọc từ SharedMemory v2 (tách bạch chữ chính, chữ đối ứng và nghĩa tiếng Việt).
[<Struct>]
type PopupRowItem = {
    PrimaryText: string
    CounterpartText: string
    VietnameseGloss: string
}

/// Dữ liệu trang ứng viên đọc từ SharedMemory Local\BambooMintKey_CandidatePopup_v2 (4096 bytes).
type CandidatePopupSnapshot = {
    Sequence: int
    Visible: bool
    AnchorLeft: int
    AnchorTop: int
    AnchorRight: int
    AnchorBottom: int
    SelectedInPage: int
    PageIndex: int
    TotalPages: int
    TotalCount: int
    /// 0 = Ký hiệu (::), 1 = Tiếng Trung Giản thể (:;), 2 = Tiếng Trung Phồn thể (:;;)
    PopupMode: int
    HeaderQuery: string
    Items: PopupRowItem array
}

module private CandidatePopupWin32 =
    [<Struct; StructLayout(LayoutKind.Sequential)>]
    type SECURITY_ATTRIBUTES =
        struct
            val mutable nLength: int
            val mutable lpSecurityDescriptor: IntPtr
            [<MarshalAs(UnmanagedType.Bool)>]
            val mutable bInheritHandle: bool
        end

    [<DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)>]
    extern [<MarshalAs(UnmanagedType.Bool)>] bool ConvertStringSecurityDescriptorToSecurityDescriptorW(
        string stringSecurityDescriptor,
        uint32 stringSdRevision,
        IntPtr& securityDescriptor,
        IntPtr securityDescriptorSize)

    [<DllImport("kernel32.dll", SetLastError = true)>]
    extern IntPtr LocalFree(IntPtr hMem)

    [<DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)>]
    extern IntPtr CreateFileMappingW(
        IntPtr hFile, IntPtr lpFileMappingAttributes, uint32 flProtect,
        uint32 dwMaximumSizeHigh, uint32 dwMaximumSizeLow, string lpName)

    [<DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)>]
    extern IntPtr OpenFileMappingW(uint32 dwDesiredAccess, [<MarshalAs(UnmanagedType.Bool)>] bool bInheritHandle, string lpName)

    [<DllImport("kernel32.dll", SetLastError = true)>]
    extern IntPtr MapViewOfFile(IntPtr hFileMappingObject, uint32 dwDesiredAccess, uint32 dwFileOffsetHigh, uint32 dwFileOffsetLow, nativeint dwNumberOfBytesToMap)

    [<DllImport("kernel32.dll", SetLastError = true)>]
    extern bool UnmapViewOfFile(IntPtr lpBaseAddress)

    [<DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)>]
    extern IntPtr CreateEventW(IntPtr lpEventAttributes, [<MarshalAs(UnmanagedType.Bool)>] bool bManualReset, [<MarshalAs(UnmanagedType.Bool)>] bool bInitialState, string lpName)

    [<DllImport("kernel32.dll", SetLastError = true)>]
    extern uint32 WaitForSingleObject(IntPtr hHandle, uint32 dwMilliseconds)

    [<DllImport("kernel32.dll", SetLastError = true)>]
    extern bool CloseHandle(IntPtr hObject)

    [<DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)>]
    extern nativeint GetWindowLongPtrW(IntPtr hWnd, int nIndex)

    [<DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)>]
    extern nativeint SetWindowLongPtrW(IntPtr hWnd, int nIndex, nativeint dwNewLong)

    let GWL_EXSTYLE = -20
    let WS_EX_TOPMOST = 0x00000008n
    let WS_EX_TOOLWINDOW = 0x00000080n
    let WS_EX_NOACTIVATE = 0x08000000n

    let PAGE_READWRITE = 0x04u
    let FILE_MAP_READ = 0x04u
    let UniversalSddl = "D:(A;;GA;;;WD)(A;;GA;;;AC)(A;;GA;;;S-1-15-2-2)S:(ML;;NW;;;LW)"

    let applyNoActivateStyle (hWnd: IntPtr) =
        if hWnd <> IntPtr.Zero then
            try
                let current = GetWindowLongPtrW(hWnd, GWL_EXSTYLE)
                let updated = current ||| WS_EX_NOACTIVATE ||| WS_EX_TOOLWINDOW ||| WS_EX_TOPMOST
                SetWindowLongPtrW(hWnd, GWL_EXSTYLE, updated) |> ignore
            with _ -> ()

/// <summary>
/// Cửa sổ Avalonia hiển thị danh sách ứng viên chiều dọc (tối đa 7 mục/trang) cho cả Ký hiệu (::)
/// và Tiếng Trung Pinyin (:; / :;;), phân biệt màu sắc ngữ nghĩa giữa Giản thể, Phồn thể và Tiếng Việt.
/// Chạy hoàn toàn trong tiến trình BambooMintKey.UI (out-of-process), không cướp focus.
/// Thiết kế theo 013_03 và 014_01_Chinese_Pinyin_Engine_And_UI_Design.md.
/// </summary>
[<AllowNullLiteral>]
type CandidatePopupWindow() as this =
    inherit Window()

    // Bảng màu ngữ nghĩa riêng biệt cho Giản thể, Phồn thể, Tiếng Việt và Ký hiệu
    let simpPrimaryBrush = SolidColorBrush(Color.Parse("#0D5C3A"))     // Giản thể chính: Xanh ngọc rừng đậm
    let simpSecondaryBrush = SolidColorBrush(Color.Parse("#1B7A50"))   // Giản thể cột phụ: Xanh ngọc dịu
    let simpPillBgBrush = SolidColorBrush(Color.Parse("#E8F5EE"))      // Nền xanh mint nhạt
    let simpAccentBrush = SolidColorBrush(Color.Parse("#1B8A5A"))      // Thanh nhấn dòng chọn Giản thể / Symbol

    let tradPrimaryBrush = SolidColorBrush(Color.Parse("#9A4D0A"))     // Phồn thể chính: Nâu hổ phách đậm
    let tradSecondaryBrush = SolidColorBrush(Color.Parse("#B35E14"))   // Phồn thể cột phụ: Hổ phách ấm
    let tradPillBgBrush = SolidColorBrush(Color.Parse("#FFF6E5"))      // Nền hổ phách nhạt
    let tradSelBgBrush = SolidColorBrush(Color.Parse("#FFF8EC"))       // Nền dòng chọn khi ở chế độ Phồn thể

    let viGlossBrush = SolidColorBrush(Color.Parse("#4B5E78"))         // Nghĩa tiếng Việt: Xanh đá phiến
    let symbolTextBrush = SolidColorBrush(Color.Parse("#1F2328"))      // Ký hiệu Phase 13: Đen mực chuẩn
    let mutedIdxBrush = SolidColorBrush(Color.Parse("#656D76"))

    // Tách riêng font theo từng hệ chữ để hiển thị nét Hán tự và dấu Quốc ngữ chuẩn xác nhất
    let simpFont = FontFamily("Microsoft YaHei UI, Noto Sans CJK SC, sans-serif")
    let tradFont = FontFamily("Microsoft JhengHei UI, Noto Sans CJK TC, sans-serif")
    let viFont = FontFamily("Inter, Segoe UI, sans-serif")

    let headerQueryText = TextBlock(
        FontSize = 12.0,
        FontWeight = FontWeight.SemiBold,
        Foreground = simpPrimaryBrush,
        FontFamily = viFont,
        VerticalAlignment = VerticalAlignment.Center)

    let queryPill = Border(
        Background = simpPillBgBrush,
        CornerRadius = CornerRadius(5.0),
        Padding = Thickness(6.0, 2.0),
        HorizontalAlignment = HorizontalAlignment.Left,
        Child = headerQueryText)

    let scriptBadgeText = TextBlock(
        FontSize = 11.0,
        FontWeight = FontWeight.Bold,
        VerticalAlignment = VerticalAlignment.Center)

    let scriptBadgePill = Border(
        CornerRadius = CornerRadius(4.0),
        Padding = Thickness(5.0, 1.0),
        Margin = Thickness(6.0, 0.0, 6.0, 0.0),
        VerticalAlignment = VerticalAlignment.Center,
        IsVisible = false,
        Child = scriptBadgeText)

    let headerCountText = TextBlock(
        FontSize = 11.0,
        Foreground = SolidColorBrush(Color.Parse("#6E7781")),
        FontFamily = viFont,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Right)

    let itemsPanel = StackPanel(Orientation = Orientation.Vertical, Spacing = 2.0)

    let footerHintText = TextBlock(
        FontSize = 11.0,
        Foreground = SolidColorBrush(Color.Parse("#6E7781")),
        FontFamily = viFont,
        VerticalAlignment = VerticalAlignment.Center)

    let footerPageText = TextBlock(
        FontSize = 11.0,
        FontWeight = FontWeight.SemiBold,
        Foreground = simpAccentBrush,
        FontFamily = viFont,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Right)

    do
        this.WindowDecorations <- WindowDecorations.None
        this.CanResize <- false
        this.Topmost <- true
        this.ShowInTaskbar <- false
        this.ShowActivated <- false
        this.Focusable <- false
        this.Background <- Brushes.Transparent
        this.TransparencyLevelHint <- [ WindowTransparencyLevel.Transparent ]
        this.SizeToContent <- SizeToContent.WidthAndHeight

        // Header: [Query Pill] [Spacer] [简/繁 Badge] [Count]
        let headerGrid = Grid(Margin = Thickness(2.0, 0.0, 2.0, 4.0))
        headerGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength.Star))
        headerGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength.Auto))
        headerGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength.Auto))
        Grid.SetColumn(queryPill, 0)
        Grid.SetColumn(scriptBadgePill, 1)
        Grid.SetColumn(headerCountText, 2)
        headerGrid.Children.Add(queryPill)
        headerGrid.Children.Add(scriptBadgePill)
        headerGrid.Children.Add(headerCountText)

        // Divider
        let divider = Border(
            Height = 1.0,
            Background = SolidColorBrush(Color.Parse("#EAECEF")),
            Margin = Thickness(2.0, 4.0, 2.0, 4.0))

        // Footer
        let footerGrid = Grid(Margin = Thickness(4.0, 0.0, 4.0, 0.0))
        footerGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength.Star))
        footerGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength.Auto))
        Grid.SetColumn(footerHintText, 0)
        Grid.SetColumn(footerPageText, 1)
        footerGrid.Children.Add(footerHintText)
        footerGrid.Children.Add(footerPageText)

        let rootStack = StackPanel(Orientation = Orientation.Vertical)
        rootStack.Children.Add(headerGrid)
        rootStack.Children.Add(itemsPanel)
        rootStack.Children.Add(divider)
        rootStack.Children.Add(footerGrid)

        let card = Border(
            Margin = Thickness(8.0),
            MinWidth = 216.0,
            Padding = Thickness(8.0, 7.0),
            CornerRadius = CornerRadius(10.0),
            Background = SolidColorBrush(Color.Parse("#FCFCFD")),
            BorderBrush = SolidColorBrush(Color.Parse("#D0D7DE")),
            BorderThickness = Thickness(1.0),
            BoxShadow = BoxShadows.Parse("0 6 18 0 #28000000"),
            Child = rootStack)

        this.Content <- card

        this.Opened.Add(fun _ ->
            match this.TryGetPlatformHandle() with
            | null -> ()
            | handle -> CandidatePopupWin32.applyNoActivateStyle handle.Handle)

    let buildRow (popupMode: int) (indexInPage: int) (item: PopupRowItem) (isSelected: bool) : Control =
        let isTradMode = (popupMode = 2)
        let isZhMode = (popupMode = 1 || popupMode = 2)

        let rowAccent = if isTradMode then tradSecondaryBrush else simpAccentBrush
        let rowSelBg = if isTradMode then tradSelBgBrush else simpPillBgBrush

        let rowGrid = Grid()
        rowGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength(6.0)))
        rowGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength(20.0)))
        rowGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength.Auto))
        rowGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength.Auto))
        rowGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength.Star))

        if isSelected then
            let accentBar = Border(
                Width = 3.0,
                Height = 16.0,
                CornerRadius = CornerRadius(1.5),
                Background = rowAccent,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center)
            Grid.SetColumn(accentBar, 0)
            rowGrid.Children.Add(accentBar)

        let idxText = TextBlock(
            Text = string (indexInPage + 1),
            FontSize = 12.0,
            FontWeight = FontWeight.SemiBold,
            FontFamily = viFont,
            Foreground = (if isSelected then rowAccent :> IBrush else mutedIdxBrush :> IBrush),
            VerticalAlignment = VerticalAlignment.Center)
        Grid.SetColumn(idxText, 1)
        rowGrid.Children.Add(idxText)

        // Cột chữ chính: màu theo hệ chữ (Giản thể = Xanh ngọc đậm, Phồn thể = Nâu hổ phách đậm, Symbol = Đen mực)
        let primaryForeground =
            match popupMode with
            | 1 -> simpPrimaryBrush :> IBrush
            | 2 -> tradPrimaryBrush :> IBrush
            | _ -> symbolTextBrush :> IBrush

        let primaryFont =
            match popupMode with
            | 1 -> simpFont
            | 2 -> tradFont
            | _ -> viFont

        let symText = TextBlock(
            Text = item.PrimaryText,
            FontSize = (if isZhMode then 16.5 else 16.0),
            FontWeight = (if isZhMode then FontWeight.Medium else FontWeight.Normal),
            FontFamily = primaryFont,
            Foreground = primaryForeground,
            MinWidth = (if isZhMode then 38.0 else 0.0),
            VerticalAlignment = VerticalAlignment.Center)
        Grid.SetColumn(symText, 2)
        rowGrid.Children.Add(symText)

        // Cột chữ Hán đối ứng: màu của hệ chữ đối diện (Phồn thể ấm khi gõ Giản; Giản thể xanh dịu khi gõ Phồn)
        if not (String.IsNullOrEmpty item.CounterpartText) then
            let counterForeground =
                if popupMode = 1 then tradSecondaryBrush :> IBrush
                else simpSecondaryBrush :> IBrush
            let counterFont =
                if popupMode = 1 then tradFont else simpFont

            let counterBlock = TextBlock(
                Text = item.CounterpartText,
                FontSize = 13.5,
                FontFamily = counterFont,
                Foreground = counterForeground,
                Margin = Thickness(10.0, 0.0, 0.0, 0.0),
                VerticalAlignment = VerticalAlignment.Center)
            Grid.SetColumn(counterBlock, 3)
            rowGrid.Children.Add(counterBlock)

        // Cột nghĩa tiếng Việt: màu Xanh đá phiến tách biệt + font Quốc ngữ riêng
        if not (String.IsNullOrEmpty item.VietnameseGloss) then
            let glossBlock = TextBlock(
                Text = item.VietnameseGloss,
                FontSize = 12.5,
                FontFamily = viFont,
                Foreground = viGlossBrush,
                MaxWidth = 220.0,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = Thickness(12.0, 0.0, 0.0, 0.0),
                VerticalAlignment = VerticalAlignment.Center)
            Grid.SetColumn(glossBlock, 4)
            rowGrid.Children.Add(glossBlock)

        Border(
            CornerRadius = CornerRadius(6.0),
            Padding = Thickness(4.0, 5.0, 8.0, 5.0),
            Background = (if isSelected then rowSelBg :> IBrush else Brushes.Transparent :> IBrush),
            Child = rowGrid)

    let positionNearAnchor (snap: CandidatePopupSnapshot) =
        let scaling = if this.RenderScaling > 0.0 then this.RenderScaling else 1.0
        let baseDipWidth = if snap.PopupMode = 0 then 230.0 else 356.0
        let estWidth = int (Math.Round(baseDipWidth * scaling))
        let estHeight = int (Math.Round((84.0 + float snap.Items.Length * 32.0) * scaling))
        let gap = int (Math.Round(6.0 * scaling))

        let mutable x = snap.AnchorLeft
        let mutable y = snap.AnchorBottom + gap

        let anchorPt = PixelPoint(snap.AnchorLeft, snap.AnchorBottom)
        let screen =
            match this.Screens.ScreenFromPoint(anchorPt) with
            | null -> this.Screens.Primary
            | s -> s

        if screen <> null then
            let work = screen.WorkingArea
            if y + estHeight > work.Bottom then
                let aboveY = snap.AnchorTop - estHeight - gap
                y <- if aboveY >= work.Y then aboveY else Math.Max(work.Y, work.Bottom - estHeight)
            if x + estWidth > work.Right then
                x <- Math.Max(work.X, work.Right - estWidth)
            if x < work.X then
                x <- work.X

        this.Position <- PixelPoint(x, y)

    member this.ApplySnapshot(snap: CandidatePopupSnapshot) =
        if not snap.Visible || snap.Items.Length = 0 then
            if this.IsVisible then
                this.Hide()
        else
            headerQueryText.Text <- snap.HeaderQuery
            headerCountText.Text <- string snap.TotalCount + " mục"

            match snap.PopupMode with
            | 1 ->
                queryPill.Background <- simpPillBgBrush
                headerQueryText.Foreground <- simpPrimaryBrush
                scriptBadgePill.IsVisible <- true
                scriptBadgePill.Background <- simpPillBgBrush
                scriptBadgeText.Text <- "简"
                scriptBadgeText.FontFamily <- simpFont
                scriptBadgeText.Foreground <- simpPrimaryBrush
                footerPageText.Foreground <- simpAccentBrush
            | 2 ->
                queryPill.Background <- tradPillBgBrush
                headerQueryText.Foreground <- tradPrimaryBrush
                scriptBadgePill.IsVisible <- true
                scriptBadgePill.Background <- tradPillBgBrush
                scriptBadgeText.Text <- "繁"
                scriptBadgeText.FontFamily <- tradFont
                scriptBadgeText.Foreground <- tradPrimaryBrush
                footerPageText.Foreground <- tradSecondaryBrush
            | _ ->
                queryPill.Background <- simpPillBgBrush
                headerQueryText.Foreground <- simpAccentBrush
                scriptBadgePill.IsVisible <- false
                footerPageText.Foreground <- simpAccentBrush

            itemsPanel.Children.Clear()
            for i = 0 to snap.Items.Length - 1 do
                itemsPanel.Children.Add(buildRow snap.PopupMode i snap.Items.[i] (i = snap.SelectedInPage))

            footerHintText.Text <-
                if snap.PopupMode = 1 || snap.PopupMode = 2 then
                    if snap.TotalPages > 1 then "↑↓/Tab · 1-7 · ←→ · ;"
                    else "↑↓/Tab · 1-7 · ;"
                else
                    if snap.TotalPages > 1 then "↑↓ · ←→ · 1-7"
                    else "↑↓/Tab · 1-7"

            footerPageText.Text <-
                if snap.TotalPages > 1 then string (snap.PageIndex + 1) + "/" + string snap.TotalPages
                else ""

            positionNearAnchor snap
            if not this.IsVisible then
                this.Show()
                match this.TryGetPlatformHandle() with
                | null -> ()
                | handle -> CandidatePopupWin32.applyNoActivateStyle handle.Handle

/// <summary>
/// Quản lý vòng đời lắng nghe SharedMemory Local\BambooMintKey_CandidatePopup_v2 (4096 bytes)
/// và cập nhật CandidatePopupWindow (Avalonia) tức thì khi NativeBridge phát sự kiện.
/// </summary>
[<AllowNullLiteral>]
type CandidatePopupHost() =
    let mapName = @"Local\BambooMintKey_CandidatePopup_v2"
    let eventName = @"Local\BambooMintKey_CandidatePopupEvent_v2"
    let sharedSize = 4096
    let payloadOffset = 56

    let mutable isRunning = false
    let mutable popupWindow: CandidatePopupWindow = null
    let mutable lastSequence = 0

    let parseRowLine (line: string) : PopupRowItem =
        let tab1 = line.IndexOf('\t')
        if tab1 < 0 then
            { PrimaryText = line; CounterpartText = ""; VietnameseGloss = "" }
        else
            let primary = line.Substring(0, tab1)
            let rest = line.Substring(tab1 + 1)
            let tab2 = rest.IndexOf('\t')
            if tab2 < 0 then
                { PrimaryText = primary; CounterpartText = rest; VietnameseGloss = "" }
            else
                {
                    PrimaryText = primary
                    CounterpartText = rest.Substring(0, tab2)
                    VietnameseGloss = rest.Substring(tab2 + 1)
                }

    let readSnapshot (pView: IntPtr) : CandidatePopupSnapshot option =
        try
            let seq = NativePtr.read (NativePtr.ofNativeInt<int> pView)
            if seq = lastSequence then None
            else
                lastSequence <- seq
                let visible = NativePtr.read (NativePtr.ofNativeInt<int> (pView + 4n)) <> 0
                let left = NativePtr.read (NativePtr.ofNativeInt<int> (pView + 8n))
                let top = NativePtr.read (NativePtr.ofNativeInt<int> (pView + 12n))
                let right = NativePtr.read (NativePtr.ofNativeInt<int> (pView + 16n))
                let bottom = NativePtr.read (NativePtr.ofNativeInt<int> (pView + 20n))
                let selInPage = NativePtr.read (NativePtr.ofNativeInt<int> (pView + 24n))
                let pageIdx = NativePtr.read (NativePtr.ofNativeInt<int> (pView + 28n))
                let totalPages = max 1 (NativePtr.read (NativePtr.ofNativeInt<int> (pView + 32n)))
                let totalCount = NativePtr.read (NativePtr.ofNativeInt<int> (pView + 36n))
                let itemCount = NativePtr.read (NativePtr.ofNativeInt<int> (pView + 40n))
                let popupMode = NativePtr.read (NativePtr.ofNativeInt<int> (pView + 48n))
                let payloadLen = NativePtr.read (NativePtr.ofNativeInt<int> (pView + 52n))

                let clampedLen = max 0 (min payloadLen (sharedSize - payloadOffset))
                let headerQuery, items =
                    if visible && clampedLen > 0 then
                        let buf = Array.zeroCreate<byte> clampedLen
                        Marshal.Copy(pView + nativeint payloadOffset, buf, 0, clampedLen)
                        let text = Encoding.UTF8.GetString(buf)
                        let parts = text.Split('\n')
                        let q = if parts.Length > 0 then parts.[0] else ""
                        let count = min (max 0 itemCount) (max 0 (parts.Length - 1))
                        let arr =
                            if count > 0 then
                                Array.init count (fun idx -> parseRowLine parts.[idx + 1])
                            else
                                [||]
                        q, arr
                    else
                        "", [||]

                Some {
                    Sequence = seq
                    Visible = visible
                    AnchorLeft = left
                    AnchorTop = top
                    AnchorRight = right
                    AnchorBottom = bottom
                    SelectedInPage = selInPage
                    PageIndex = pageIdx
                    TotalPages = totalPages
                    TotalCount = totalCount
                    PopupMode = popupMode
                    HeaderQuery = headerQuery
                    Items = items
                }
        with _ -> None

    member _.Start() =
        if isRunning then ()
        else
            isRunning <- true
            let t = Thread(fun () ->
                let mutable sa = CandidatePopupWin32.SECURITY_ATTRIBUTES()
                sa.nLength <- Marshal.SizeOf<CandidatePopupWin32.SECURITY_ATTRIBUTES>()
                sa.bInheritHandle <- false
                let mutable pSd = IntPtr.Zero
                let hasSd = CandidatePopupWin32.ConvertStringSecurityDescriptorToSecurityDescriptorW(CandidatePopupWin32.UniversalSddl, 1u, &pSd, IntPtr.Zero)
                if hasSd && pSd <> IntPtr.Zero then
                    sa.lpSecurityDescriptor <- pSd

                let pSa = Marshal.AllocHGlobal(Marshal.SizeOf<CandidatePopupWin32.SECURITY_ATTRIBUTES>())
                Marshal.StructureToPtr(sa, pSa, false)

                let mutable hMap = IntPtr.Zero
                let mutable pView = IntPtr.Zero
                let mutable hEvent = IntPtr.Zero

                try
                    let secPtr = if hasSd && pSd <> IntPtr.Zero then pSa else IntPtr.Zero
                    hMap <- CandidatePopupWin32.CreateFileMappingW(nativeint -1, secPtr, CandidatePopupWin32.PAGE_READWRITE, 0u, uint32 sharedSize, mapName)
                    if hMap = IntPtr.Zero then
                        hMap <- CandidatePopupWin32.OpenFileMappingW(CandidatePopupWin32.FILE_MAP_READ, false, mapName)
                    if hMap <> IntPtr.Zero then
                        pView <- CandidatePopupWin32.MapViewOfFile(hMap, CandidatePopupWin32.FILE_MAP_READ, 0u, 0u, nativeint sharedSize)

                    hEvent <- CandidatePopupWin32.CreateEventW(secPtr, false, false, eventName)

                    while isRunning do
                        try
                            if hEvent <> IntPtr.Zero then
                                CandidatePopupWin32.WaitForSingleObject(hEvent, 500u) |> ignore
                            else
                                Thread.Sleep(100)

                            if isRunning && pView <> IntPtr.Zero then
                                match readSnapshot pView with
                                | Some snap ->
                                    Dispatcher.UIThread.Post(Action(fun () ->
                                        try
                                            if popupWindow = null then
                                                popupWindow <- CandidatePopupWindow()
                                            popupWindow.ApplySnapshot(snap)
                                        with _ -> ()))
                                | None -> ()
                        with _ -> Thread.Sleep(200)
                finally
                    if pView <> IntPtr.Zero then CandidatePopupWin32.UnmapViewOfFile(pView) |> ignore
                    if hMap <> IntPtr.Zero then CandidatePopupWin32.CloseHandle(hMap) |> ignore
                    if hEvent <> IntPtr.Zero then CandidatePopupWin32.CloseHandle(hEvent) |> ignore
                    Marshal.FreeHGlobal(pSa)
                    if pSd <> IntPtr.Zero then CandidatePopupWin32.LocalFree(pSd) |> ignore
            )
            t.IsBackground <- true
            t.Name <- "BambooMintKey_CandidatePopupWatcher"
            t.Start()

    member _.Stop() =
        isRunning <- false
        Dispatcher.UIThread.Post(Action(fun () ->
            try
                if popupWindow <> null then
                    popupWindow.Close()
                    popupWindow <- null
            with _ -> ()))
