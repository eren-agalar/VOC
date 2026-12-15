# Windows, PowerShell 7. Test gerçek fare girdisi gönderir. Çalışırken fareyi oynatmayın.
param(
    [Parameter(Mandatory)][string]$Exe,
    [string]$Video,
    [switch]$Compact,
    [switch]$Maximized
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,WindowsBase
if (!('VocMouse' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class VocMouse {
    public struct Point { public int X, Y; }
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point pt);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    public static int HitTest(IntPtr hwnd, int x, int y) =>
        (int)SendMessage(hwnd, 0x84, IntPtr.Zero, (IntPtr)((x & 0xffff) | (y << 16)));
    public static void Click(IntPtr hwnd, int x, int y) {
        if (!GetCursorPos(out var pt) || pt.X != x || pt.Y != y || WindowFromPoint(pt) != hwnd)
            throw new InvalidOperationException($"Pencere {hwnd} ({x},{y}), fare {WindowFromPoint(pt)} ({pt.X},{pt.Y})");
        mouse_event(2, 0, 0, 0, UIntPtr.Zero);
        mouse_event(4, 0, 0, 0, UIntPtr.Zero);
    }
}
'@
}
function Invoke-VocClick([Windows.Automation.AutomationElement]$Element) {
    $rect = $Element.Current.BoundingRectangle
    $x = [int]($rect.Left + $rect.Width / 2)
    $y = [int]($rect.Top + $rect.Height / 2)
    if (![VocMouse]::SetCursorPos($x, $y)) { throw 'Fare konumlandırılamadı.' }
    Start-Sleep -Milliseconds 80
    $hit = [VocMouse]::HitTest($hwnd, $x, $y)
    [VocMouse]::Click($hwnd, $x, $y)
    Start-Sleep -Milliseconds 300
    return $hit
}

$start = [Diagnostics.ProcessStartInfo]::new((Resolve-Path -LiteralPath $Exe).Path)
$start.UseShellExecute = $false
$start.Environment['VOC_DATA_DIR'] = Join-Path ([IO.Path]::GetTempPath()) ('voc-click-' + [guid]::NewGuid())
$start.Environment['VOC_NO_UPDATE'] = '1'
$start.Environment['VOC_TOPMOST'] = '1'
$steps = @('wait 0.3')
if ($Compact) { $steps += 'width 900' }
if ($Video) { $steps += 'inside ' + (Resolve-Path -LiteralPath $Video).Path }
$start.Environment['VOC_TEST_STEPS'] = $steps -join ';'
$before = [VocMouse+Point]::new()
$null = [VocMouse]::GetCursorPos([ref]$before)
$app = [Diagnostics.Process]::Start($start)
try {
    if (!$app.WaitForInputIdle(15000)) { throw 'Pencere açılmadı.' }
    Start-Sleep -Milliseconds 1600
    $app.Refresh()
    $hwnd = $app.MainWindowHandle
    $root = [Windows.Automation.AutomationElement]::FromHandle($hwnd)
    $window = $root.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern)
    if ($Maximized) {
        $window.SetWindowVisualState('Maximized')
        Start-Sleep -Milliseconds 450
    }
    $scope = [Windows.Automation.TreeScope]::Descendants
    $type = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::RadioButton)
    $tabs = @{}
    foreach ($button in $root.FindAll($scope, $type)) {
        if (!$button.Current.IsOffscreen) { $tabs[$button.Current.Name] = $button }
    }
    if ($tabs.Count -ne 8) { throw "Üst menüde $($tabs.Count) düğme bulundu." }
    $last = $tabs['Son İzlenenler'].Current.BoundingRectangle
    $tools = $tabs['Listeler'].Current.BoundingRectangle
    $gapX = [int](($last.Right + $tools.Left) / 2)
    $gapY = [int]($last.Top + $last.Height / 2)
    if ([VocMouse]::HitTest($hwnd, $gapX, $gapY) -ne 2) { throw 'Boş alandan pencere taşınamıyor.' }
    Write-Verbose 'Üst şeritte boş alan sürüklenebilir.'
    $failed = @()
    foreach ($name in 'Ayarlar','Listeler','Canlı TV','Filmler','Diziler','Favoriler','Son İzlenenler','Oynatıcı') {
        $button = $tabs[$name]
        $hit = Invoke-VocClick $button
        $selected = $button.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected
        "$name WM_NCHITTEST=$hit selected=$selected"
        if (!$selected -or $hit -ne 1) { $failed += $name }
        if ($name -eq 'Ayarlar' -and $selected) {
            $listId = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty, 'Sections')
            $list = $root.FindFirst($scope, $listId)
            $itemType = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::ListItem)
            $items = $list.FindAll($scope, $itemType)
            if ($items.Count -lt 2) { throw 'Ayarlar içeriği açılmadı.' }
            foreach ($i in 1,0) {
                $null = Invoke-VocClick $items[$i]
                if (!$items[$i].GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected) {
                    throw 'Ayarlar bölümü değişmedi.'
                }
            }
            'Ayarlar > Video > Arayüz OK'
        }
    }
    if ($failed.Count) { throw "Tıklama başarısız. $($failed -join ', ')" }
    if (!$Compact -and !$Maximized -and !$Video) {
        foreach ($expected in 'Maximized','Normal','Minimized') {
            $id = if ($expected -eq 'Minimized') { 'TitleBarMinimizeButton' } else { 'TitleBarMaximizeButton' }
            $condition = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
            $null = Invoke-VocClick $root.FindFirst($scope, $condition)
            if ($window.Current.WindowVisualState -ne $expected) { throw "$id pencere durumunu değiştirmedi." }
            "$id > $expected OK"
        }
        $window.SetWindowVisualState('Normal')
        Start-Sleep -Milliseconds 400
        $close = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty, 'TitleBarCloseButton')
        $null = Invoke-VocClick $root.FindFirst($scope, $close)
        if (!$app.WaitForExit(5000) -or $app.ExitCode -ne 0) { throw 'Kapat düğmesi başarısız.' }
        'TitleBarCloseButton OK'
    }
} finally {
    $null = [VocMouse]::SetCursorPos($before.X, $before.Y)
    if (!$app.HasExited) {
        $null = $app.CloseMainWindow()
        if (!$app.WaitForExit(4000)) { $app.Kill() }
    }
    $app.Dispose()
}
