# Cài thử gói Store trên máy ảo GitHub Actions: ký bằng chứng chỉ tạm, cài, dùng thử, gỡ.
$ErrorActionPreference = "Stop"
if (-not $env:GITHUB_ACTIONS) { throw "Script này cài chứng chỉ tạm vào Windows, chỉ chạy trên máy ảo GitHub Actions." }
$root = Split-Path $PSScriptRoot
$shots = New-Item -ItemType Directory -Force "$root\dist\screenshots"
. "$PSScriptRoot\tools.ps1"
$identity = Get-Content "$PSScriptRoot\identity.json" -Raw | ConvertFrom-Json
$signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\signtool.exe" | Select-Object -Last 1
$package = "$root\dist\test-signed.msix"
Copy-Item "$root\dist\TaskbarDao-Store.msix" $package
$cert = New-SelfSignedCertificate -Type Custom -Subject $identity.publisher -KeyUsage DigitalSignature -CertStoreLocation Cert:\CurrentUser\My -TextExtension "2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}"
Export-Certificate -Cert $cert -FilePath "$root\dist\test.cer" | Out-Null
Import-Certificate -FilePath "$root\dist\test.cer" -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
& $signtool sign /fd SHA256 /sha1 $cert.Thumbprint $package | Out-Null
if ($LASTEXITCODE) { throw "không ký thử được gói" }
if ($PSVersionTable.PSEdition -eq "Core") { Import-Module Appx -UseWindowsPowerShell -WarningAction Ignore }
Add-AppxPackage $package
$installed = Get-AppxPackage $identity.name
$family = $installed.PackageFamilyName
$data = "$env:LOCALAPPDATA\Packages\$family\LocalState\TaskbarDao"
Check ($null -ne $installed) "cài gói"
Check (NativeVisible) "taskbar gốc đang hiện trước khi thử"

# 1. Lần đầu phải hỏi; chưa đồng ý thì không được đụng tới taskbar gốc
Open
$no = WaitFor 20 { Find Button "*No*" }
Check ($null -ne $no) "lần đầu có hỏi"; Shot "1-hoi"
Check (NativeVisible) "đang hỏi thì taskbar gốc vẫn hiện"
if ($no) { Press $no }
Check (WaitFor 10 { -not (Get-Process TaskbarDao -ErrorAction Ignore) }) "chọn No thì app thoát"
Check (NativeVisible) "chọn No thì taskbar gốc còn nguyên"

Open
$yes = WaitFor 20 { Find Button "*Yes*" }
Check ($null -ne $yes) "lần sau hỏi lại"
if ($yes) { Press $yes }
Check ($null -ne (Bar)) "chọn Yes thì thanh hiện"
Start-Sleep 4; Shot "2-thanh"
Check (-not (NativeVisible)) "taskbar gốc đã ẩn"
Check (Test-Path "$data\config.json") "cài đặt nằm trong thư mục riêng của gói"
Check ($null -eq (Find Button "Update app")) "bản Store không có nút cập nhật"
Check ($null -ne (Find Button "C:*")) "có nút ổ C:"

# 2. Tự khởi động cùng Windows
$state = "HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData\$family\TaskbarDao"
RightClick (Find Button "Start")
$item = WaitFor 5 { Find MenuItem "Start with Windows" }
Shot "3-menu"
if ($item) { LeftClick $item } # lệnh Toggle của UI Automation chỉ đổi dấu tích, không tạo cú bấm
Check ($item -and (WaitFor 5 { (Get-ItemProperty $state -ErrorAction Ignore).State -eq 2 })) "bật được tự chạy cùng Windows"
Shot "3b-da-bat"
$item = Find MenuItem "Start with Windows"
if ($item) { LeftClick $item }
Check ($item -and (WaitFor 5 { (Get-ItemProperty $state -ErrorAction Ignore).State -ne 2 })) "tắt được tự chạy cùng Windows"
[System.Windows.Forms.SendKeys]::SendWait("{ESC}"); Start-Sleep 1

# 3. Dọn rác: file cũ phải mất, file mới phải còn
$old = "$env:LOCALAPPDATA\Temp\taskbardao-cu.txt"; $new = "$env:LOCALAPPDATA\Temp\taskbardao-moi.txt"
Set-Content $old "cu"; Set-Content $new "moi"
$f = Get-Item $old; $f.CreationTime = $f.LastWriteTime = (Get-Date).AddDays(-3)
Press (Find Button "Clean up*")
$delete = WaitFor 20 { Find MenuItem "Permanently delete*" }
Check ($null -ne $delete) "menu dọn rác hiện"
if ($delete) { Press $delete }
Check (WaitFor 15 { -not (Test-Path $old) }) "xóa được file cũ trong TEMP"
Check (Test-Path $new) "file mới trong TEMP còn nguyên"
[System.Windows.Forms.SendKeys]::SendWait("{ESC}"); Start-Sleep 1

# 4. Thoát bình thường
RightClick (Find Button "Start")
$exit = WaitFor 5 { Find MenuItem "Exit*" }
if ($exit) { Press $exit }
Check (WaitFor 10 { -not (Get-Process TaskbarDao -ErrorAction Ignore) }) "thoát từ menu"
Check (WaitFor 5 { NativeVisible }) "thoát thì taskbar gốc hiện lại"

# 5. App bị tắt ngang: tiến trình canh gác trả lại taskbar
Open
Check ($null -ne (Bar)) "mở lại không hỏi nữa"
Start-Sleep 2
Get-Process TaskbarDao | Sort-Object StartTime | Select-Object -First 1 | Stop-Process -Force
Check (WaitFor 10 { NativeVisible }) "app bị tắt ngang thì taskbar gốc hiện lại"
Check (WaitFor 5 { -not (Test-Path "$data\taskbar-state.txt") }) "trạng thái tạm đã dọn"

# 6. Gỡ trong lúc đang chạy
Open
Check ($null -ne (Bar)) "mở lại trước khi gỡ"
Start-Sleep 2
$installed | Remove-AppxPackage
Check ($null -eq (Get-AppxPackage $identity.name)) "gỡ gói"
Check (WaitFor 10 { NativeVisible }) "gỡ lúc đang chạy thì taskbar gốc hiện lại"
Shot "4-da-go"

Write-Host "Hỏng: $script:failed"
if ($script:failed) { exit 1 }
