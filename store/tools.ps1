# Hàm dùng chung cho test-msix.ps1 và pictures.ps1: tìm nút, bấm chuột, chụp màn hình.
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type -Namespace Win -Name Api -MemberDefinition @"
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern System.IntPtr FindWindow(string c, System.IntPtr t);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(System.IntPtr h);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, int d, System.IntPtr e);
"@
$script:failed = 0
function Check($ok, $what) { if ($ok) { Write-Host "OK   $what" } else { Write-Host "FAIL $what"; $script:failed++ } }
function WaitFor($seconds, [scriptblock]$test) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while ($clock.Elapsed.TotalSeconds -lt $seconds) { $r = & $test; if ($r) { return $r }; Start-Sleep -Milliseconds 300 }
}
function NativeVisible { [Win.Api]::IsWindowVisible([Win.Api]::FindWindow("Shell_TrayWnd", [IntPtr]::Zero)) }
function Shot($name) {
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $image = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    $g = [System.Drawing.Graphics]::FromImage($image)
    $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $image.Save("$shots\$name.png"); $g.Dispose(); $image.Dispose()
}
# Tìm phần tử trong mọi cửa sổ của app, theo loại và tên.
function Find($type, $like) {
    foreach ($app in @(Get-Process TaskbarDao -ErrorAction Ignore)) {
        $own = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::ProcessIdProperty), $app.Id
        $kind = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::ControlTypeProperty), ([Windows.Automation.ControlType]::$type)
        foreach ($w in [Windows.Automation.AutomationElement]::RootElement.FindAll("Children", $own)) {
            foreach ($e in $w.FindAll("Subtree", $kind)) { if ($e.Current.Name -like $like) { return $e } }
        }
    }
}
function Press($e) { $e.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function LeftClick($e) {
    $r = $e.Current.BoundingRectangle
    [Win.Api]::SetCursorPos($r.X + $r.Width / 2, $r.Y + $r.Height / 2) | Out-Null; Start-Sleep -Milliseconds 300
    [Win.Api]::mouse_event(2, 0, 0, 0, 0); [Win.Api]::mouse_event(4, 0, 0, 0, 0); Start-Sleep -Milliseconds 800
}
function RightClick($e) {
    $r = $e.Current.BoundingRectangle
    [Win.Api]::SetCursorPos($r.X + $r.Width / 2, $r.Y + $r.Height / 2) | Out-Null; Start-Sleep -Milliseconds 300
    [Win.Api]::mouse_event(8, 0, 0, 0, 0); [Win.Api]::mouse_event(16, 0, 0, 0, 0); Start-Sleep -Milliseconds 800
}
function Open { Start-Process "shell:AppsFolder\$family!App" }
function Bar { WaitFor 20 { Find Button "Start" } }
