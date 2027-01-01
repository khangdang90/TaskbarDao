# Chụp ảnh cho trang Store trên máy ảo, chạy sau test-msix.ps1 (dùng lại gói đã ký thử).
$ErrorActionPreference = "Stop"
if (-not $env:GITHUB_ACTIONS) { throw "Script này đổi hình nền và độ phân giải, chỉ chạy trên máy ảo GitHub Actions." }
$root = Split-Path $PSScriptRoot
$shots = New-Item -ItemType Directory -Force "$root\dist\pictures"
. "$PSScriptRoot\tools.ps1"
Add-Type -Namespace Win -Name Desk -MemberDefinition @"
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint p, string v, uint f);
"@

# Store cần ảnh tối thiểu 1366x768. Cỡ nhỏ thì thanh và chữ trông to, dễ đọc.
foreach ($size in @(1366, 768), @(1600, 900), @(1920, 1080)) {
    try { Set-DisplayResolution -Width $size[0] -Height $size[1] -Force } catch { Write-Host "không đặt được $size : $_" }
    Start-Sleep 2
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    if ($b.Width -ge 1366 -and $b.Height -ge 768) { break }
}
Write-Host "Màn hình $($b.Width)x$($b.Height)"
Check ($b.Width -ge 1366 -and $b.Height -ge 768) "đủ cỡ ảnh cho Store"

# Hình nền tự vẽ, có họa tiết để thấy mặt kính bẻ cong
$w = $b.Width; $h = $b.Height
$image = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($image); $g.SmoothingMode = "AntiAlias"
$area = New-Object System.Drawing.Rectangle 0, 0, $w, $h
$g.FillRectangle((New-Object System.Drawing.Drawing2D.LinearGradientBrush $area, ([System.Drawing.Color]::FromArgb(16, 42, 82)), ([System.Drawing.Color]::FromArgb(18, 140, 150)), 60), $area)
foreach ($i in 0..8) {
    $points = foreach ($x in 0..24) { New-Object System.Drawing.PointF ($x * $w / 24), ($h * (0.35 + $i * 0.08) + [Math]::Sin($x / 3.2 + $i * 0.7) * $h * 0.07) }
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(70, 120 + $i * 14, 225, 235)), (6 + $i * 2)
    $g.DrawCurve($pen, [System.Drawing.PointF[]]$points)
}
$g.Dispose(); $paper = "$root\dist\nen.png"; $image.Save($paper); $image.Dispose()
[Win.Desk]::SystemParametersInfo(20, 0, $paper, 3) | Out-Null

if ($PSVersionTable.PSEdition -eq "Core") { Import-Module Appx -UseWindowsPowerShell -WarningAction Ignore }
Add-AppxPackage "$root\dist\test-signed.msix"
$installed = Get-AppxPackage (Get-Content "$PSScriptRoot\identity.json" -Raw | ConvertFrom-Json).name
$family = $installed.PackageFamilyName
$data = New-Item -ItemType Directory -Force "$env:LOCALAPPDATA\Packages\$family\LocalState\TaskbarDao"

(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 1
Start-Process notepad; Start-Process mspaint -ErrorAction Ignore; Start-Process explorer "C:\Windows\Web"; Start-Sleep 5
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 1

$apps = @(
    @{ Name = "Notepad"; Path = "C:\Windows\System32\notepad.exe"; Arguments = "" },
    @{ Name = "File Explorer"; Path = "C:\Windows\explorer.exe"; Arguments = "" },
    @{ Name = "PowerShell"; Path = "C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe"; Arguments = "" })
foreach ($lang in "en", "vi") {
    $en = $lang -eq "en"
    @{ Language = $lang; ReplaceAccepted = $true; Groups = @(@{ Name = "Công việc"; Apps = $apps }, @{ Name = "Học"; Apps = @() }, @{ Name = "Giải trí"; Apps = @() }) } |
        ConvertTo-Json -Depth 5 | Set-Content "$data\config.json" -Encoding utf8
    Open
    Check ($null -ne (Bar)) "mở thanh ($lang)"
    Start-Sleep 5
    [Win.Api]::SetCursorPos($w / 2, $h / 3) | Out-Null
    Shot "$lang-1-bar"
    function Menu($button, $name) {
        Press (Find Button $button); Start-Sleep 2
        [Win.Api]::SetCursorPos($w / 2, $h / 3) | Out-Null; Start-Sleep -Milliseconds 500
        Shot "$lang-$name"
        [System.Windows.Forms.SendKeys]::SendWait("{ESC}"); Start-Sleep 1
    }
    Menu $(if ($en) { "Work" } else { "Công việc" }) "2-group"
    Menu $(if ($en) { "Local date*" } else { "Ngày giờ*" }) "3-clock"
    Menu $(if ($en) { "Clean up*" } else { "Dọn rác*" }) "4-clean"
    RightClick (Find Button "Start")
    Shot "$lang-5-menu"
    Press (Find MenuItem $(if ($en) { "Exit*" } else { "Thoát*" }))
    Check (WaitFor 10 { -not (Get-Process TaskbarDao -ErrorAction Ignore) }) "đóng thanh ($lang)"
}
$installed | Remove-AppxPackage
if ($script:failed) { exit 1 }
