<!--
  BambooMintKey - Vietnamese Telex Input Method Editor for Windows
  Copyright (c) 2026 Dương Gia Long and LMO contributors
  SPDX-License-Identifier: MIT
-->

# Issue 030: Bản MSIX không giữ được bộ gõ sau Sign out / Sign in (bản EXE thì giữ được)

**Trạng thái:** ⏸️ Tạm dừng — dùng cách xử lý không cần code (Mục 7), theo dõi thêm
**Ngày:** 02/12/2026
**Liên quan:** Issue 029, `013_02_..._SessionRestore_Design.md` (Phần B)

---

## 1. Hiện tượng

- Trước khi Sign out đang dùng BambooMintKey → Sign in lại thì Windows đang ở `ENG`.
- Bản Inno Setup (EXE): không gặp. Bản MSIX: vẫn gặp dù đã sửa nhiều lần (029, SessionRestoreManager).

## 2. Vì sao các lần sửa trước chưa trúng

| Lần sửa | Xử lý được gì | Vì sao không giải quyết Sign out / Sign in |
|---|---|---|
| Issue 029 (SECUREMODE, COMLESS, LPAC, DllCanUnloadNow) | TIP không bị từ chối ở ngữ cảnh secure/COMLESS/LPAC | Không đổi **vị trí DLL** — khác biệt lớn nhất giữa EXE và MSIX vẫn còn |
| `SessionRestoreManager` | Chỉ nghe `WTS_SESSION_LOCK` / `WTS_SESSION_UNLOCK` | Sign out là **kết thúc phiên**: tiến trình UI bị kill, cờ `wasBambooActiveBeforeLock` (chỉ nằm trong RAM) mất. Sign in là phiên mới, không có sự kiện UNLOCK → code khôi phục **không bao giờ chạy**. Đây là workaround cho triệu chứng, không chạm nguyên nhân |

## 3. Khác biệt EXE vs MSIX tìm thấy trong code

### 3.1 (Nghi vấn chính) DLL nằm ở thư mục user ghi được

| | EXE (Inno Setup) | MSIX |
|---|---|---|
| Vị trí DLL | `C:\Program Files\BambooMintKey\` | `C:\ProgramData\BambooMintKey\` (do `TsfBootstrapper` copy ra) |
| Ai ghi được | Chỉ Administrators/SYSTEM | Thư mục do user thường tạo trong ProgramData → `CREATOR OWNER` = user có Full, `Users` có quyền tạo/ghi |
| Bước copy | Chạy elevated trong installer | Chạy **không elevated** (`copyDllSafe`), chỉ `regsvr32` mới elevated |

Ở lúc đăng nhập, `LogonUI` / Winlogon / các tiến trình SYSTEM và elevated cũng nạp TSF. Một COM DLL mà user thường thay được là đường leo thang quyền (đổi DLL → được nạp vào tiến trình admin/SYSTEM), nên Windows có lý do để không nạp TIP ở các ngữ cảnh đó → fallback về ngôn ngữ đầu (`en-US`), và phiên desktop giữ luôn `ENG`.

Tài liệu 013_02 đã nêu đúng nguyên nhân này, nhưng chọn workaround (khôi phục sau unlock) vì lo bootstrapper không có quyền ghi đè DLL. Thực tế bootstrapper **đã bật UAC** cho `regsvr32`, nên có thể gộp copy + ACL + regsvr32 vào cùng một bước elevated (vẫn 1 lần UAC).

> ⚠️ Ngoài chuyện bộ gõ, đây còn là **lỗ hổng bảo mật**: bất kỳ tiến trình nào của user cũng có thể thay `BambooMintKey.dll`, và DLL đó sẽ được nạp vào mọi app (kể cả app chạy quyền admin). Cần sửa trước khi phát hành rộng.

### 3.2 Không có xử lý nào cho Sign in

- Sign in: Windows chọn input method theo `InputMethodOverride` (Override for default input method), nếu trống thì lấy bàn phím mặc định của ngôn ngữ đầu danh sách (`en-US` trên máy này, theo Issue 029).
- UI được mở bằng `StartupTask` (MSIX), không có logic khôi phục lúc khởi động.

### 3.3 MSIX ảo hóa AppData và HKCU của tiến trình UI

`BambooMintKey.UI.exe` chạy trong package nên:

- `%APPDATA%\BambooMintKey\config.json` do **UI** ghi (tray click, Settings) bị chuyển hướng sang `%LOCALAPPDATA%\Packages\LMO-LAB.BambooMintKey_*\LocalCache\Roaming\BambooMintKey\config.json`.
- `BambooMintKey.dll` chạy trong Notepad/Chrome… (không thuộc package) đọc/ghi file **thật** ở `%APPDATA%`.
- → **Hai file config khác nhau**. Sau Sign out, shared memory mất; instance DLL đầu tiên nạp từ file thật → trạng thái V/E hoặc tùy chọn đổi qua tray/Settings có thể "quay về cũ". Bản EXE không bị vì không có ảo hóa.
- Tương tự, `HKCU\...\Run` do `setStartWithWindows` ghi bị ảo hóa → `TrayUiLauncher` (ưu tiên 3) không đọc được.

### 3.4 `TrayUiLauncher` không tìm được UI bản MSIX

DLL ở `C:\ProgramData\BambooMintKey` không có `BambooMintKey.UI.exe` bên cạnh; Program Files không có; Run key bị ảo hóa; còn lại đường dẫn dev cứng `D:\Kojin\BambooMintKey\publish\ui\...`. Nếu `StartupTask` bị tắt hoặc chưa kích hoạt thì UI (và SessionRestore) không chạy, DLL cũng không "hồi sinh" được UI. Đường dẫn dev cứng còn có thể khởi chạy một bản build cũ khi test trên máy dev.

## 4. Xác minh nhanh trước khi sửa code (khoảng 5 phút)

Mục đích: tách riêng giả thuyết 3.1. Chạy PowerShell **Administrator**:

```powershell
$d = "C:\ProgramData\BambooMintKey"
icacls $d                                   # lưu lại ACL hiện tại để so sánh
icacls $d /inheritance:r /grant:r "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" "*S-1-5-32-545:(OI)(CI)RX" "*S-1-15-2-1:(OI)(CI)RX" "*S-1-15-2-2:(OI)(CI)RX" /T
icacls $d                                   # chỉ còn SYSTEM/Admins = F, Users/AppPackages = RX
Get-WinUserLanguageList | ft LanguageTag, InputMethodTips
Get-ItemProperty "HKCU:\Control Panel\International\User Profile" -Name InputMethodOverride -ErrorAction SilentlyContinue
```

Sau đó: chọn BambooMintKey → Sign out → Sign in.

- **Giữ được BambooMintKey** → xác nhận 3.1, làm Mục 5.1.
- **Vẫn về ENG** → 3.1 không phải (hoặc không phải nguyên nhân duy nhất); kiểm tra `InputMethodOverride` và thứ tự ngôn ngữ (3.2), bật `BAMBOOMINTKEY_DEBUG=1` (biến môi trường user) để xem `BambooMintKey_Runtime.log` trong `%TEMP%` có `ActivateEx` lúc sign in không.

(Muốn so sánh công bằng: trên bản EXE kiểm tra `InputMethodOverride` và thứ tự ngôn ngữ có giống máy hiện tại không.)

## 5. Thiết kế sửa đề xuất

### 5.1 Chuyển DLL sang thư mục được bảo vệ (sửa nguyên nhân gốc)

- Đích: `C:\Program Files\BambooMintKey\` (giống bản EXE).
- `TsfBootstrapper.ensureRegistered`: thay `copyDllSafe` (không elevated) + `regsvr32 runas` bằng **một** tiến trình elevated duy nhất thực hiện: copy x64/x86 (rename-and-replace nếu bị lock) → `icacls` (SYSTEM/Admins F; Users, S-1-15-2-1, S-1-15-2-2 RX; tắt kế thừa) → `regsvr32 /s`. Vẫn 1 lần UAC.
- `isAlreadyRegistered`: so sánh với đường dẫn mới; thêm kiểm tra thư mục đích **không** cho Users ghi.
- Di chuyển: khi phát hiện `InprocServer32` còn trỏ `C:\ProgramData\BambooMintKey`, đăng ký lại sang đường dẫn mới và xóa thư mục cũ (trong cùng bước elevated).
- Sau khi 5.1 chạy đúng, đánh giá lại xem `SessionRestoreManager` còn cần không (nếu nguyên nhân đúng là 3.1 thì unlock cũng sẽ tự giữ được).

### 5.2 Config dùng chung giữa UI (MSIX) và DLL

Chọn một trong hai:
- (a) Manifest: tắt ảo hóa ghi file/registry (`desktop6:FileSystemWriteVirtualization` / `RegistryWriteVirtualization` = disabled, kèm capability `rescap:unvirtualizedResources`) → UI và DLL dùng chung `%APPDATA%\BambooMintKey\config.json` thật. Nếu phát hành qua Store cần giải trình capability này.
- (b) Chuyển nơi lưu config ra ngoài vùng bị ảo hóa mà cả hai bên đều đọc/ghi được, và cho UI chỉ ghi qua DLL/shared memory.

### 5.3 Khởi động UI đúng cách trong MSIX

- `TrayUiLauncher`: khi chạy bản MSIX, mở UI qua `explorer.exe shell:AppsFolder\<PackageFamilyName>!App` (hoặc app execution alias) thay vì tìm `.exe`; bỏ đường dẫn dev cứng `D:\Kojin\...`.
- Ẩn/ánh xạ tùy chọn "Khởi động cùng Windows" sang `StartupTask` API khi chạy trong package (Run key bị ảo hóa nên vô tác dụng).

### 5.4 (Chỉ khi 5.1 chưa đủ) Khôi phục sau Sign in

- Lưu "lần cuối đang dùng BambooMintKey" ra file thật (sau khi đã xử lý 5.2) ở `WTS_SESSION_LOGOFF` / khi đổi profile; lúc UI khởi động (StartupTask) gọi `ActivateProfile` nếu cờ bật.
- Hoặc hướng dẫn người dùng đặt "Override for default input method" = BambooMintKey (không cần code).

## 6. Thứ tự đề xuất

1. Mục 4 (xác minh) → 2. 5.1 → 3. 5.2 → 4. 5.3 → 5. Chỉ làm 5.4 nếu vẫn còn lỗi.

## 7. Quyết định tạm thời (02/12/2026)

- Giữ phát hành bằng MSIX (không quay lại EXE vì khâu phát hành phức tạp).
- Xử lý tạm không cần code: đưa **Tiếng Việt** lên đầu danh sách ngôn ngữ Windows (hoặc đặt *Override for default input method* = BambooMintKey) để sau Sign in mặc định là BambooMintKey.
- Theo dõi vài ngày. Nếu có tác dụng phụ hoặc vẫn muốn giữ đúng bộ gõ lần cuối (kể cả ENG/JP) → viết thiết kế "Khôi phục bộ gõ lần cuối" (`GetActiveProfile` lúc đổi bộ gõ, `ActivateProfile` lúc UI khởi động), trước đó điều tra vì sao khôi phục sau Unlock hiện chưa chạy ổn định.
- Chưa làm 5.1 (chuyển DLL) cho mục đích sửa lỗi bộ gõ; vẫn **cần làm trước khi phát hành rộng** vì lý do bảo mật (Mục 3.1).
