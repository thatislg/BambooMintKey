// BambooMintKey - Vietnamese Telex Input Method Editor for Windows
// Copyright (c) 2026 Dương Gia Long and LMO contributors
// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices;
using System.Threading;
using BambooMintKey.NativeBridge.TSF;

namespace BambooMintKey.NativeBridge.Common;

/// <summary>
/// Quản lý vùng nhớ dùng chung liên tiến trình (Cross-Process Shared Memory) qua Win32 Named File Mapping.
/// Đảm bảo trạng thái gõ tiếng Việt (V/E) và cấu hình engine đồng bộ tức thì (0 microseconds)
/// giữa taskbar (ctfmon/explorer) và tất cả ứng dụng đang gõ (Notepad, Word, Browser, VS Code,...).
/// </summary>
public static unsafe class SharedMemoryManager
{
    private const string MapName = @"Local\BambooMintKey_SharedConfig_v1";
    private const string EventName = @"Local\BambooMintKey_StateChangedEvent_v1";
    private const string MutexName = @"Local\BambooMintKey_VE_State_Mutex_v1";
    // Universal SDDL cho phép Everyone (WD), ALL APPLICATION PACKAGES/AppContainer (AC) và Low Integrity (LW)
    private const string UniversalSddl = "D:(A;;GA;;;WD)(A;;GA;;;AC)(A;;GA;;;S-1-15-2-2)S:(ML;;NW;;;LW)";
    private const uint PageReadWrite = 0x04;
    private const uint FileMapWrite = 0x02;
    private const int SharedSize = 64;

    private static IntPtr _hMap = IntPtr.Zero;
    private static IntPtr _hEvent = IntPtr.Zero;
    private static Mutex? _stateMutex;
    private static byte* _pShared = null;
    private static bool _fallbackVietnameseMode = true;
    private static readonly Lock InitLock = new();

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        public int nLength;
        public IntPtr lpSecurityDescriptor;
        [MarshalAs(UnmanagedType.Bool)]
        public bool bInheritHandle;
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(
        string stringSecurityDescriptor,
        uint stringSdRevision,
        out IntPtr securityDescriptor,
        IntPtr securityDescriptorSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenFileMappingW(
        uint dwDesiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle,
        string lpName);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateEventW(
        IntPtr lpEventAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool bManualReset,
        [MarshalAs(UnmanagedType.Bool)] bool bInitialState,
        string lpName);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetEvent(IntPtr hEvent);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ResetEvent(IntPtr hEvent);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFileMappingW(
        IntPtr hFile,
        IntPtr lpFileMappingAttributes,
        uint flProtect,
        uint dwMaximumSizeHigh,
        uint dwMaximumSizeLow,
        string lpName);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern void* MapViewOfFile(
        IntPtr hFileMappingObject,
        uint dwDesiredAccess,
        uint dwFileOffsetHigh,
        uint dwFileOffsetLow,
        nuint dwNumberOfBytesToMap);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnmapViewOfFile(void* lpBaseAddress);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    static SharedMemoryManager()
    {
        EnsureInitialized();
    }

    /// <summary>
    /// Khởi tạo hoặc kết nối vào vùng nhớ FileMapping chung của phiên người dùng.
    /// Hỗ trợ cả ứng dụng thường, Chromium sandbox (Low Integrity) và UWP (AppContainer).
    /// </summary>
    public static void EnsureInitialized()
    {
        if (_pShared != null) return;

        lock (InitLock)
        {
            if (_pShared != null) return;

            SecurityAttributes sa = new()
            {
                nLength = Marshal.SizeOf<SecurityAttributes>(),
                bInheritHandle = false
            };

            IntPtr pSd = IntPtr.Zero;
            bool hasSd = ConvertStringSecurityDescriptorToSecurityDescriptorW(UniversalSddl, 1, out pSd, IntPtr.Zero);
            if (hasSd && pSd != IntPtr.Zero)
            {
                sa.lpSecurityDescriptor = pSd;
            }

            try
            {
                IntPtr pSaPtr = (hasSd && pSd != IntPtr.Zero) ? (IntPtr)(&sa) : IntPtr.Zero;
                _hMap = CreateFileMappingW(new IntPtr(-1), pSaPtr, PageReadWrite, 0, SharedSize, MapName);

                if (_hMap == IntPtr.Zero)
                {
                    _hMap = OpenFileMappingW(FileMapWrite, false, MapName);
                }

                if (_hMap != IntPtr.Zero)
                {
                    bool isCreator = (Marshal.GetLastWin32Error() == 0);
                    void* pView = MapViewOfFile(_hMap, FileMapWrite, 0, 0, SharedSize);
                    if (pView != null)
                    {
                        _pShared = (byte*)pView;

                        // Nếu là tiến trình đầu tiên tạo ra map, khởi tạo giá trị mặc định ban đầu
                        if (isCreator)
                        {
                            _pShared[0] = 1; // 1 = IsVietnameseMode On (V)
                            InitializeDefaultConfig(_pShared); // Khởi tạo đầy đủ cấu hình mặc định chuẩn (Issue 027)
                        }

                        // Luôn nạp và đồng bộ cấu hình người dùng từ file config.json nếu có
                        LoadInitialConfigFromDisk(_pShared);
                    }
                }

                if (_hEvent == IntPtr.Zero)
                {
                    _hEvent = CreateEventW(pSaPtr, true /* ManualReset */, false, EventName);
                }

                // Tạo hoặc mở named mutex để đồng bộ trạng thái V/E giữa các process
                if (_stateMutex == null)
                {
                    try
                    {
                        _stateMutex = new Mutex(false, MutexName);
                    }
                    catch (Exception ex)
                    {
                        DebugLog.Write($"SharedMemoryManager: Failed to create/open state mutex: {ex.Message}");
                    }
                }
            }
            finally
            {
                if (pSd != IntPtr.Zero)
                {
                    LocalFree(pSd);
                }
            }
        }
    }

    /// <summary>
    /// Khởi tạo đầy đủ các giá trị mặc định chuẩn của Engine cho vùng nhớ dùng chung.
    /// Đảm bảo kể cả trong môi trường AppContainer (như Windows Search Bar / SearchHost.exe)
    /// khi không đọc được config.json hoặc tạo vùng nhớ riêng vẫn có đầy đủ tính năng chuẩn (Issue 027).
    /// </summary>
    private static void InitializeDefaultConfig(byte* pShared)
    {
        pShared[0] = 1;  // 1 = IsVietnameseMode On (V)
        pShared[1] = 0;  // 0 = ToneStyle Modern
        pShared[3] = 1;  // 1 = AllowRepeatKeyUndo On
        pShared[4] = 0;  // 0 = AllowLeadingWAsU Off
        pShared[5] = 0;  // 0 = InputMethod Telex
        pShared[6] = 0;  // 0 = Charset Unicode
        pShared[7] = 0;  // 0 = ToggleHotkey Default Preset
        *(uint*)(pShared + 8) = 1;      // StateSequence ban đầu
        *(uint*)(pShared + 12) = 0xC0;  // HotkeyVKey (`/~)
        *(uint*)(pShared + 16) = 0x0001;// HotkeyModifiers
        pShared[20] = 1; // 1 = AllowFreeTonePlacement On
        pShared[21] = 0; // 0 = EnablePreedit Off
        pShared[22] = 1; // 1 = EnableVietnameseDictionary On
        pShared[23] = 1; // 1 = EnableEnglishBacktracking On
        pShared[25] = 1; // 1 = EnableSymbolShortcode On (Phase 13)
        pShared[26] = 1; // 1 = EnableChinesePinyin On (Phase 14)
        pShared[27] = 0; // 0 = DefaultChineseScript Simplified, 1 = Traditional
        pShared[28] = 0xA5; // Cờ đánh dấu đã khởi tạo vùng mở rộng Phase 13/14 (Trung)
        pShared[29] = 1; // 1 = EnableJapanese On (Phase 14 - Nhật)
        pShared[30] = 0; // 0 = DefaultJapaneseScript KanjiHiragana, 1 = Katakana
        pShared[31] = 0xA6; // Cờ đánh dấu đã khởi tạo vùng mở rộng tiếng Nhật
    }

    /// <summary>
    /// Cấp quyền ReadAndExecute cho ALL APPLICATION PACKAGES (S-1-15-2-1) và
    /// ALL RESTRICTED APPLICATION PACKAGES (S-1-15-2-2) trên thư mục và file cấu hình,
    /// giúp các tiến trình AppContainer (Windows Search Bar, UWP Apps) đọc được config.json.
    /// </summary>
    private static void GrantAppContainerReadAccess(string dirPath, string filePath)
    {
        try
        {
            string[] appContainerSids = ["S-1-15-2-1", "S-1-15-2-2"];
            if (Directory.Exists(dirPath))
            {
                var dirInfo = new DirectoryInfo(dirPath);
                var dirSecurity = dirInfo.GetAccessControl();
                foreach (var sidStr in appContainerSids)
                {
                    var sid = new System.Security.Principal.SecurityIdentifier(sidStr);
                    var rule = new System.Security.AccessControl.FileSystemAccessRule(
                        sid,
                        System.Security.AccessControl.FileSystemRights.ReadAndExecute,
                        System.Security.AccessControl.InheritanceFlags.ContainerInherit | System.Security.AccessControl.InheritanceFlags.ObjectInherit,
                        System.Security.AccessControl.PropagationFlags.None,
                        System.Security.AccessControl.AccessControlType.Allow);
                    dirSecurity.AddAccessRule(rule);
                }
                dirInfo.SetAccessControl(dirSecurity);
            }

            if (File.Exists(filePath))
            {
                var fileInfo = new FileInfo(filePath);
                var fileSecurity = fileInfo.GetAccessControl();
                foreach (var sidStr in appContainerSids)
                {
                    var sid = new System.Security.Principal.SecurityIdentifier(sidStr);
                    var rule = new System.Security.AccessControl.FileSystemAccessRule(
                        sid,
                        System.Security.AccessControl.FileSystemRights.ReadAndExecute,
                        System.Security.AccessControl.AccessControlType.Allow);
                    fileSecurity.AddAccessRule(rule);
                }
                fileInfo.SetAccessControl(fileSecurity);
            }
        }
        catch
        {
            // Bỏ qua nếu đang chạy bên trong AppContainer không có quyền WriteDAC
        }
    }

    private static void LoadInitialConfigFromDisk(byte* pShared)
    {
        try
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string path = Path.Combine(appData, "BambooMintKey", "config.json");
            if (!File.Exists(path))
            {
                string dir = Path.GetDirectoryName(path)!;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string defaultJson = """
                {
                  "version": 2,
                  "isVietnameseMode": true,
                  "inputMethod": 0,
                  "charset": 0,
                  "toggleHotkey": 0,
                  "hotkeyVKey": 192,
                  "hotkeyModifiers": 1,
                  "toneStyle": 0,
                  "allowRepeatKeyUndo": true,
                  "allowLeadingWAsU": false,
                  "allowFreeTonePlacement": true,
                  "enablePreedit": false,
                  "startWithWindows": true,
                  "macroEnabled": false,
                  "macros": {
                    "vn": "Việt Nam",
                    "bmk": "BambooMintKey",
                    "f#": "F-Sharp"
                  }
                }
                """;
                File.WriteAllText(path, defaultJson);
                GrantAppContainerReadAccess(dir, path);
                InitializeDefaultConfig(pShared);
                return;
            }

            GrantAppContainerReadAccess(Path.GetDirectoryName(path)!, path);
            string json = File.ReadAllText(path);

            uint ParseUint(string key, uint defaultVal)
            {
                string prefix = $"\"{key}\":";
                int idx = json.IndexOf(prefix);
                if (idx < 0) return defaultVal;
                string sub = json.Substring(idx + prefix.Length).Trim();
                int endIdx = sub.IndexOfAny([',', '\n', '\r', '}']);
                string token = endIdx >= 0 ? sub.Substring(0, endIdx).Trim() : sub;
                return uint.TryParse(token, out uint v) ? v : defaultVal;
            }

            bool ParseBool(string key, bool defaultVal)
            {
                string prefix = $"\"{key}\":";
                int idx = json.IndexOf(prefix);
                if (idx < 0) return defaultVal;
                string sub = json.Substring(idx + prefix.Length).Trim();
                if (sub.StartsWith("true", StringComparison.OrdinalIgnoreCase)) return true;
                if (sub.StartsWith("false", StringComparison.OrdinalIgnoreCase)) return false;
                return defaultVal;
            }

            pShared[0] = (byte)(ParseBool("isVietnameseMode", true) ? 1 : 0);
            pShared[1] = (byte)ParseUint("toneStyle", 0);
            pShared[3] = (byte)(ParseBool("allowRepeatKeyUndo", true) ? 1 : 0);
            pShared[4] = (byte)(ParseBool("allowLeadingWAsU", false) ? 1 : 0);
            pShared[5] = (byte)ParseUint("inputMethod", 0);
            pShared[6] = (byte)ParseUint("charset", 0);
            pShared[7] = 0; // Luôn cố định preset mặc định

            // Phím tắt mặc định cố định: `/~ dưới nút Esc (0xC0) & Hankaku/Zenkaku (JP)
            uint vKey = 0xC0;
            uint mods = 0x0001;

            *(uint*)(pShared + 12) = vKey;
            *(uint*)(pShared + 16) = mods;
            pShared[20] = (byte)(ParseBool("allowFreeTonePlacement", true) ? 1 : 0);
            pShared[21] = (byte)(ParseBool("enablePreedit", false) ? 1 : 0);
            pShared[22] = (byte)(ParseBool("enableVietnameseDictionary", true) ? 1 : 0);
            pShared[23] = (byte)(ParseBool("enableEnglishBacktracking", true) ? 1 : 0);
            pShared[25] = (byte)(ParseBool("enableSymbolShortcode", true) ? 1 : 0);
            pShared[26] = (byte)(ParseBool("enableChinesePinyin", true) ? 1 : 0);
            pShared[27] = (byte)ParseUint("defaultChineseScript", 0);
            pShared[28] = 0xA5;
            pShared[29] = (byte)(ParseBool("enableJapanese", true) ? 1 : 0);
            pShared[30] = (byte)ParseUint("defaultJapaneseScript", 0);
            pShared[31] = 0xA6;

            DebugLog.Write($"Loaded config from disk: hotkeyPreset={pShared[7]}, vKey=0x{vKey:X2}, mods=0x{mods:X4}, preedit={pShared[21]}, dict={pShared[22]}, backtrack={pShared[23]}");
        }
        catch (Exception ex)
        {
            DebugLog.Write($"LoadInitialConfigFromDisk error: {ex.Message}");
        }
    }

    /// <summary>
    /// Thay (hoặc thêm) giá trị boolean cho một khóa JSON top-level; trả về chuỗi JSON mới.
    /// Giữ nguyên các khóa khác (vd macros) bằng cách chỉ sửa đúng khóa cần đổi.
    /// </summary>
    private static string SetBoolKey(string json, string key, bool value)
    {
        string token = $"\"{key}\"";
        string val = value ? "true" : "false";
        int keyPos = json.IndexOf(token, StringComparison.Ordinal);

        if (keyPos < 0)
        {
            int close = json.LastIndexOf('}');
            if (close < 0)
            {
                return "{\n  \"" + key + "\": " + val + "\n}";
            }
            string prefix = json.Substring(0, close).TrimEnd();
            if (!prefix.EndsWith("{") && !prefix.EndsWith(","))
            {
                prefix += ",";
            }
            return prefix + "\n  \"" + key + "\": " + val + json.Substring(close);
        }

        int colon = json.IndexOf(':', keyPos + token.Length);
        if (colon < 0) return json;
        int vStart = colon + 1;
        while (vStart < json.Length && (json[vStart] == ' ' || json[vStart] == '\t' || json[vStart] == '\r' || json[vStart] == '\n'))
        {
            vStart++;
        }
        if (vStart >= json.Length) return json;

        int len = 0;
        if (json.AsSpan(vStart).StartsWith("true")) len = 4;
        else if (json.AsSpan(vStart).StartsWith("false")) len = 5;
        else return json; // Không phải boolean -> giữ nguyên.

        return json.Substring(0, vStart) + val + json.Substring(vStart + len);
    }

    /// <summary>
    /// Thay (hoặc thêm) giá trị số nguyên cho một khóa JSON top-level; trả về chuỗi JSON mới.
    /// </summary>
    private static string SetIntKey(string json, string key, int value)
    {
        string token = $"\"{key}\"";
        string val = value.ToString();
        int keyPos = json.IndexOf(token, StringComparison.Ordinal);

        if (keyPos < 0)
        {
            int close = json.LastIndexOf('}');
            if (close < 0)
            {
                return "{\n  \"" + key + "\": " + val + "\n}";
            }
            string prefix = json.Substring(0, close).TrimEnd();
            if (!prefix.EndsWith("{") && !prefix.EndsWith(","))
            {
                prefix += ",";
            }
            return prefix + "\n  \"" + key + "\": " + val + json.Substring(close);
        }

        int colon = json.IndexOf(':', keyPos + token.Length);
        if (colon < 0) return json;
        int vStart = colon + 1;
        while (vStart < json.Length && (json[vStart] == ' ' || json[vStart] == '\t' || json[vStart] == '\r' || json[vStart] == '\n'))
        {
            vStart++;
        }
        if (vStart >= json.Length) return json;

        int end = vStart;
        while (end < json.Length && json[end] >= '0' && json[end] <= '9')
        {
            end++;
        }
        if (end == vStart) return json; // Không phải số -> giữ nguyên.

        return json.Substring(0, vStart) + val + json.Substring(end);
    }

    /// <summary>
    /// Ghi ngược cấu hình engine hiện tại (từ shared memory) vào config.json để giữ xuyên phiên.
    /// Dùng khi người dùng đổi tùy chọn qua menu taskbar / phím tắt (không qua Settings GUI).
    /// </summary>
    public static void SaveConfigToDisk()
    {
        EnsureInitialized();
        if (_pShared == null) return;

        try
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, "BambooMintKey");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "config.json");

            string json = File.Exists(path) ? File.ReadAllText(path) : "{}";

            json = SetBoolKey(json, "isVietnameseMode", IsVietnameseMode);
            json = SetBoolKey(json, "allowRepeatKeyUndo", AllowRepeatKeyUndo);
            json = SetBoolKey(json, "allowLeadingWAsU", AllowLeadingWAsU);
            json = SetBoolKey(json, "allowFreeTonePlacement", AllowFreeTonePlacement);
            json = SetBoolKey(json, "enableVietnameseDictionary", EnableVietnameseDictionary);
            json = SetBoolKey(json, "enableEnglishBacktracking", EnableEnglishBacktracking);
            json = SetIntKey(json, "toneStyle", ToneStyle);
            json = SetIntKey(json, "inputMethod", InputMethod);
            json = SetIntKey(json, "charset", Charset);

            // Ghi nguyên tử (tmp + rename) để tránh đọc phải file ghi dở.
            string tmp = path + ".tmp." + Guid.NewGuid().ToString("N");
            File.WriteAllText(tmp, json);
            File.Move(tmp, path, true);
            GrantAppContainerReadAccess(dir, path);
        }
        catch (Exception ex)
        {
            DebugLog.Write($"SaveConfigToDisk error: {ex.Message}");
        }
    }

    /// <summary>Handle của Win32 Event đồng bộ trạng thái V/E.</summary>
    public static IntPtr StateChangedEventHandle
    {
        get
        {
            EnsureInitialized();
            return _hEvent;
        }
    }

    /// <summary>Số đếm phiên bản trạng thái (Sequence Number) để các tiến trình phát hiện thay đổi.</summary>
    public static uint StateSequence
    {
        get
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                return *(uint*)(_pShared + 8);
            }
            return 0;
        }
    }

    /// <summary>Phát tín hiệu cho tất cả tiến trình khác biết cấu hình đã thay đổi.</summary>
    public static void SignalStateChanged()
    {
        if (_pShared != null)
        {
            System.Threading.Interlocked.Increment(ref *(int*)(_pShared + 8));
        }
        if (_hEvent != IntPtr.Zero)
        {
            // Đánh thức TẤT CẢ các tiến trình đang chờ đợi (Manual-Reset Broadcast)
            SetEvent(_hEvent);
            ResetEvent(_hEvent);
        }
    }

    /// <summary>Con trỏ handle của sự kiện StateChangedEvent để các tiến trình chờ lắng nghe.</summary>
    public static IntPtr EventHandle
    {
        get
        {
            EnsureInitialized();
            return _hEvent;
        }
    }

    /// <summary>
    /// Cờ báo BambooMintKey đang được kích hoạt ở cửa sổ tiền cảnh.
    /// true = BambooMintKey đang được chọn, false = chuyển sang bộ gõ khác (Google Japanese, US English...).
    /// Dùng để Tray Icon tự động Ẩn/Hiện tương tự macOS StatusBar.
    /// </summary>
    public static bool IsBambooMintKeyActive
    {
        get
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                return _pShared[24] != 0;
            }
            return false;
        }
        set
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                byte val = (byte)(value ? 1 : 0);
                if (_pShared[24] != val)
                {
                    _pShared[24] = val;
                    SignalStateChanged();
                }
            }
        }
    }

    /// <summary>
    /// Trạng thái bật/tắt gõ tiếng Việt đồng bộ xuyên suốt mọi tiến trình người dùng.
    /// true = V (Tiếng Việt), false = E (Tiếng Anh).
    /// </summary>
    public static bool IsVietnameseMode
    {
        get
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                return _pShared[0] != 0;
            }
            return _fallbackVietnameseMode;
        }
        set => AtomicSetVietnameseMode(value);
    }

    /// <summary>
    /// Đảo trạng thái V/E một cách atomic giữa các process.
    /// Nếu mutex không khả dụng, fallback về toggle không atomic.
    /// </summary>
    public static bool AtomicToggleVietnameseMode()
    {
        EnsureInitialized();

        bool? acquired = null;
        try
        {
            acquired = _stateMutex?.WaitOne(TimeSpan.FromMilliseconds(500));
        }
        catch (AbandonedMutexException)
        {
            // Mutex bị abandon bởi process khác crash; ta vẫn có quyền sở hữu
            acquired = true;
        }

        try
        {
            if (acquired == true)
            {
                // Trong critical section: đọc, tính, ghi, signal
                if (_pShared != null)
                {
                    byte current = _pShared[0];
                    byte next = (byte)(current == 0 ? 1 : 0);
                    _pShared[0] = next;
                    SignalStateChanged();
                    SaveConfigToDisk();
                    return next != 0;
                }
            }
            else
            {
                DebugLog.Write("SharedMemoryManager.AtomicToggleVietnameseMode: could not acquire mutex, falling back to non-atomic toggle");
            }

            // Mutex unavailable hoặc _pShared null: fallback
            _fallbackVietnameseMode = !_fallbackVietnameseMode;
            return _fallbackVietnameseMode;
        }
        finally
        {
            if (acquired == true)
            {
                try { _stateMutex?.ReleaseMutex(); }
                catch (Exception ex) { DebugLog.Write($"SharedMemoryManager.AtomicToggleVietnameseMode: ReleaseMutex failed: {ex.Message}"); }
            }
        }
    }

    /// <summary>
    /// Đặt trạng thái V/E một cách atomic giữa các process.
    /// </summary>
    public static bool AtomicSetVietnameseMode(bool value)
    {
        EnsureInitialized();

        bool? acquired = null;
        try
        {
            acquired = _stateMutex?.WaitOne(TimeSpan.FromMilliseconds(500));
        }
        catch (AbandonedMutexException)
        {
            acquired = true;
        }

        try
        {
            if (acquired == true)
            {
                if (_pShared != null)
                {
                    byte next = (byte)(value ? 1 : 0);
                    _pShared[0] = next;
                    SignalStateChanged();
                    SaveConfigToDisk();
                    return value;
                }
            }
            else
            {
                DebugLog.Write("SharedMemoryManager.AtomicSetVietnameseMode: could not acquire mutex, falling back to non-atomic set");
            }

            _fallbackVietnameseMode = value;
            return value;
        }
        finally
        {
            if (acquired == true)
            {
                try { _stateMutex?.ReleaseMutex(); }
                catch (Exception ex) { DebugLog.Write($"SharedMemoryManager.AtomicSetVietnameseMode: ReleaseMutex failed: {ex.Message}"); }
            }
        }
    }

    /// <summary>
    /// Đảo trạng thái V/E và trả về giá trị mới.
    /// </summary>
    public static bool ToggleVietnameseMode()
    {
        return AtomicToggleVietnameseMode();
    }

    /// <summary>
    /// Quy chuẩn đặt vị trí dấu thanh (0 = Mới: òa, xòe, thủy / 1 = Cũ: oà, xoè, thuỷ).
    /// </summary>
    public static byte ToneStyle
    {
        get
        {
            EnsureInitialized();
            return _pShared != null ? _pShared[1] : (byte)0;
        }
        set
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                _pShared[1] = value;
                SignalStateChanged();
            }
        }
    }

    /// <summary>
    /// Cho phép gõ lặp dấu để khôi phục ký tự thô (ví dụ: 'ss' -> 's', 'aa' -> 'a').
    /// </summary>
    public static bool AllowRepeatKeyUndo
    {
        get
        {
            EnsureInitialized();
            return _pShared != null ? (_pShared[3] != 0) : true;
        }
        set
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                _pShared[3] = (byte)(value ? 1 : 0);
                SignalStateChanged();
            }
        }
    }

    /// <summary>
    /// Cho phép phím 'w' biến thành 'ư' ở mọi vị trí (đầu từ hoặc sau phụ âm đầu hợp lệ: tw -> tư) (True: w -> ư, False: w -> w).
    /// </summary>
    public static bool AllowLeadingWAsU
    {
        get
        {
            EnsureInitialized();
            return _pShared != null ? (_pShared[4] != 0) : false;
        }
        set
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                _pShared[4] = (byte)(value ? 1 : 0);
                SignalStateChanged();
            }
        }
    }

    /// <summary>
    /// Cho phép bỏ dấu tự do ở bất kỳ vị trí nào trong từ (Mặc định: true).
    /// </summary>
    public static bool AllowFreeTonePlacement
    {
        get
        {
            EnsureInitialized();
            return _pShared != null ? (_pShared[20] != 0) : true;
        }
        set
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                _pShared[20] = (byte)(value ? 1 : 0);
                SignalStateChanged();
            }
        }
    }

    /// <summary>
    /// Kiểu gõ hiện tại (0: Telex, 1: VNI, 2: Simple Telex).
    /// </summary>
    public static byte InputMethod
    {
        get
        {
            EnsureInitialized();
            return _pShared != null ? _pShared[5] : (byte)0;
        }
        set
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                _pShared[5] = value;
                SignalStateChanged();
            }
        }
    }

    /// <summary>
    /// Bảng mã đầu ra (0: Unicode dựng sẵn, 1: Unicode tổ hợp, 2: TCVN3).
    /// </summary>
    public static byte Charset
    {
        get
        {
            EnsureInitialized();
            return _pShared != null ? _pShared[6] : (byte)0;
        }
        set
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                _pShared[6] = value;
                SignalStateChanged();
            }
        }
    }

    /// <summary>
    /// Phím tắt chuyển đổi chế độ V/E (0: Ctrl+Shift, 1: Alt+Z, 2: Ctrl+Space, 3: Không dùng).
    /// </summary>
    public static byte ToggleHotkey
    {
        get
        {
            EnsureInitialized();
            return _pShared != null ? _pShared[7] : (byte)0;
        }
        set
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                _pShared[7] = value;
                SignalStateChanged();
            }
        }
    }

    /// <summary>
    /// Virtual Key Code của phím tắt chuyển đổi V/E tự chọn (ví dụ: 0x10 cho Shift, 0x5A cho 'Z', 0x20 cho Space).
    /// </summary>
    public static uint HotkeyVKey
    {
        get
        {
            EnsureInitialized();
            return _pShared != null ? *(uint*)(_pShared + 12) : 0x10;
        }
        set
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                *(uint*)(_pShared + 12) = value;
                SignalStateChanged();
            }
        }
    }

    /// <summary>
    /// TSF Modifiers của phím tắt chuyển đổi V/E tự chọn (ví dụ: Control | OnKeyUp = 0x0202, Alt = 0x0001, Control = 0x0002).
    /// </summary>
    public static uint HotkeyModifiers
    {
        get
        {
            EnsureInitialized();
            return _pShared != null ? *(uint*)(_pShared + 16) : 0x0202;
        }
        set
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                *(uint*)(_pShared + 16) = value;
                SignalStateChanged();
            }
        }
    }

    /// <summary>
    /// Bật/tắt gạch chân composition preedit (True = có gạch chân, False = ẩn gạch chân stealth như Notepad++).
    /// Mặc định: false (ẩn gạch chân).
    /// </summary>
    public static bool EnablePreedit
    {
        get
        {
            EnsureInitialized();
            return _pShared != null ? (_pShared[21] != 0) : false;
        }
        set
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                _pShared[21] = (byte)(value ? 1 : 0);
                SignalStateChanged();
            }
        }
    }

    /// <summary>
    /// Thẩm định âm tiết qua từ điển (sửa lỗi đặt dấu tiếng Việt). Mặc định: true.
    /// </summary>
    public static bool EnableVietnameseDictionary
    {
        get
        {
            EnsureInitialized();
            return _pShared != null ? (_pShared[22] != 0) : true;
        }
        set
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                _pShared[22] = (byte)(value ? 1 : 0);
                SignalStateChanged();
            }
        }
    }

    /// <summary>
    /// Tự động nhận diện từ tiếng Anh qua từ điển (20.000 từ). Mặc định: true.
    /// </summary>
    public static bool EnableEnglishBacktracking
    {
        get
        {
            EnsureInitialized();
            return _pShared != null ? (_pShared[23] != 0) : true;
        }
        set
        {
            EnsureInitialized();
            if (_pShared != null)
            {
                _pShared[23] = (byte)(value ? 1 : 0);
                SignalStateChanged();
            }
        }
    }

    private static void EnsureShortcodeDefaultsInitialized()
    {
        if (_pShared == null) return;
        if (_pShared[28] != 0xA5)
        {
            _pShared[25] = 1;
            _pShared[26] = 1;
            _pShared[27] = 0;
            _pShared[28] = 0xA5;
        }
        if (_pShared[31] != 0xA6)
        {
            _pShared[29] = 1;
            _pShared[30] = 0;
            _pShared[31] = 0xA6;
        }
    }

    /// <summary>Bật/tắt chế độ gõ ký hiệu "::" (Phase 13). Mặc định: true.</summary>
    public static bool EnableSymbolShortcode
    {
        get
        {
            EnsureInitialized();
            EnsureShortcodeDefaultsInitialized();
            return _pShared != null ? (_pShared[25] != 0) : true;
        }
        set
        {
            EnsureInitialized();
            EnsureShortcodeDefaultsInitialized();
            if (_pShared != null)
            {
                _pShared[25] = (byte)(value ? 1 : 0);
                SignalStateChanged();
            }
        }
    }

    /// <summary>Bật/tắt chế độ gõ chữ Hán bằng Pinyin ":;" (Phase 14). Mặc định: true.</summary>
    public static bool EnableChinesePinyin
    {
        get
        {
            EnsureInitialized();
            EnsureShortcodeDefaultsInitialized();
            return _pShared != null ? (_pShared[26] != 0) : true;
        }
        set
        {
            EnsureInitialized();
            EnsureShortcodeDefaultsInitialized();
            if (_pShared != null)
            {
                _pShared[26] = (byte)(value ? 1 : 0);
                SignalStateChanged();
            }
        }
    }

    /// <summary>Chế độ chữ Hán mặc định khi gõ ":;" (0 = Simplified, 1 = Traditional).</summary>
    public static byte DefaultChineseScript
    {
        get
        {
            EnsureInitialized();
            EnsureShortcodeDefaultsInitialized();
            return _pShared != null ? _pShared[27] : (byte)0;
        }
        set
        {
            EnsureInitialized();
            EnsureShortcodeDefaultsInitialized();
            if (_pShared != null)
            {
                _pShared[27] = value;
                SignalStateChanged();
            }
        }
    }

    /// <summary>Bật/tắt chế độ gõ tiếng Nhật bằng Romaji ":'" / ":''" (Phase 14). Mặc định: true.</summary>
    public static bool EnableJapanese
    {
        get
        {
            EnsureInitialized();
            EnsureShortcodeDefaultsInitialized();
            return _pShared != null ? (_pShared[29] != 0) : true;
        }
        set
        {
            EnsureInitialized();
            EnsureShortcodeDefaultsInitialized();
            if (_pShared != null)
            {
                _pShared[29] = (byte)(value ? 1 : 0);
                SignalStateChanged();
            }
        }
    }

    /// <summary>Chế độ chữ tiếng Nhật mặc định khi gõ ":'" (0 = KanjiHiragana, 1 = Katakana).</summary>
    public static byte DefaultJapaneseScript
    {
        get
        {
            EnsureInitialized();
            EnsureShortcodeDefaultsInitialized();
            return _pShared != null ? _pShared[30] : (byte)0;
        }
        set
        {
            EnsureInitialized();
            EnsureShortcodeDefaultsInitialized();
            if (_pShared != null)
            {
                _pShared[30] = value;
                SignalStateChanged();
            }
        }
    }
}
