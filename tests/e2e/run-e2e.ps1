# End-to-end test for Sawab Swap on a real Windows desktop (GitHub Actions runner).
# Types wrong-layout text into Notepad, presses the hotkey, and checks the result.
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [string]$OutDir = "test-results"
)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $OutDir | Out-Null
$OutDir = (Resolve-Path $OutDir).Path
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class W {
  [DllImport("user32.dll")] public static extern IntPtr LoadKeyboardLayout(string id, uint flags);
  [DllImport("user32.dll")] public static extern int GetKeyboardLayoutList(int n, IntPtr[] l);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
}
"@

function Shot([string]$name) {
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $bmp.Save((Join-Path $OutDir "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
}
function Key([byte]$vk, [bool]$up) { [W]::keybd_event($vk, 0, $(if ($up) { 2 } else { 0 }), [UIntPtr]::Zero) }
function Hotkey([byte]$vk = 0x20) {
    Key 0x11 $false; Key 0x12 $false; Key $vk $false
    Start-Sleep -Milliseconds 80
    Key $vk $true; Key 0x12 $true; Key 0x11 $true
}
function Set-Shortcut([int]$i) {
    # Note: New-Item -Force would wipe the existing key (and the app's other settings).
    if (-not (Test-Path HKCU:\Software\Sawab)) { New-Item -Path HKCU:\Software\Sawab | Out-Null }
    Set-ItemProperty -Path HKCU:\Software\Sawab -Name ShortcutIndex -Value $i -Type DWord
}
function Restart-App([string[]]$extra = @()) {
    try { Stop-Process -Id $script:app.Id -Force; Start-Sleep -Seconds 1 } catch {}
    if ($extra.Count -gt 0) { $script:app = Start-Process -FilePath $Exe -ArgumentList $extra -PassThru }
    else { $script:app = Start-Process -FilePath $Exe -PassThru }
    Start-Sleep -Seconds 4
}
function Focus-Notepad { [W]::SetForegroundWindow($script:np.MainWindowHandle) | Out-Null; Start-Sleep -Milliseconds 300 }
function Put-Text([string]$t) {
    Focus-Notepad
    [System.Windows.Forms.SendKeys]::SendWait("^a{DEL}")
    [System.Windows.Forms.Clipboard]::SetText($t)
    [System.Windows.Forms.SendKeys]::SendWait("^v")
    Start-Sleep -Milliseconds 300
}
function Read-Text {
    Focus-Notepad
    [System.Windows.Forms.Clipboard]::Clear()
    [System.Windows.Forms.SendKeys]::SendWait("^a^c")
    Start-Sleep -Milliseconds 400
    $t = [System.Windows.Forms.Clipboard]::GetText()
    [System.Windows.Forms.SendKeys]::SendWait("{END}")
    return $t.Trim()
}

# 1. Install the Arabic (101) layout next to US English, as a user would.
try {
    $list = Get-WinUserLanguageList
    if (-not ($list.LanguageTag -contains 'ar-SA')) { $list.Add('ar-SA'); Set-WinUserLanguageList $list -Force }
} catch { Write-Host "Language list: $_" }
[W]::LoadKeyboardLayout("00000401", 0) | Out-Null
[W]::LoadKeyboardLayout("00000409", 1) | Out-Null
$n = [W]::GetKeyboardLayoutList(0, $null); $arr = New-Object IntPtr[] $n; [W]::GetKeyboardLayoutList($n, $arr) | Out-Null
$layouts = ($arr | ForEach-Object { '{0:X8}' -f ($_.ToInt64() -band 0xFFFFFFFF) }) -join ', '
Write-Host "Installed layouts: $layouts"

# 2. Start Sawab Swap and Notepad.
$script:app = Start-Process -FilePath $Exe -PassThru
Start-Sleep -Seconds 4
$script:np = Start-Process notepad -PassThru
$np.WaitForInputIdle(10000) | Out-Null
Start-Sleep -Seconds 2
Shot "00-started"

$cases = @(
    @{ Name = "01-en-to-ar";      Input = "hgsghl ugd;l"; Expected = "السلام عليكم"; Select = $true },
    @{ Name = "02-ar-to-en";      Input = "اثممخ صخقمي";  Expected = "hello world";  Select = $true },
    @{ Name = "03-no-selection";  Input = "lvpfh";        Expected = "مرحبا";   Select = $false },
    @{ Name = "04-shift-letters"; Input = "Hkh hgl'gf";   Expected = "أنا المطلب";   Select = $true },
    # Alternative shortcuts chosen from the tray menu (saved in the registry, then the app restarts).
    @{ Name = "05-shortcut-enter";     Input = "hgsghl ugd;l"; Expected = "السلام عليكم"; Select = $true; Shortcut = 1; Vk = 0x0D },
    @{ Name = "06-shortcut-backspace"; Input = "اثممخ صخقمي";  Expected = "hello world";  Select = $true; Shortcut = 2; Vk = 0x08 }
)

$results = @()
foreach ($c in $cases) {
    $vk = 0x20
    if ($c.ContainsKey('Shortcut')) { Set-Shortcut $c.Shortcut; Restart-App; $vk = $c.Vk }
    Put-Text $c.Input
    Focus-Notepad
    if ($c.Select) { [System.Windows.Forms.SendKeys]::SendWait("^a") } else { [System.Windows.Forms.SendKeys]::SendWait("{END}") }
    Start-Sleep -Milliseconds 300
    Hotkey $vk
    Start-Sleep -Milliseconds 2500
    Shot $c.Name
    $got = Read-Text
    $ok = ($got -eq $c.Expected)
    Write-Host ("{0}  {1}: '{2}' -> '{3}' (expected '{4}')" -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $c.Name, $c.Input, $got, $c.Expected)
    $results += [pscustomobject]@{ case = $c.Name; input = $c.Input; got = $got; expected = $c.Expected; pass = $ok }
}

# Screenshot: the tray menu with the "الاختصار" submenu open.
Set-Shortcut 0
Restart-App @('--show-menu')
Start-Sleep -Seconds 2
Shot "07-tray-menu"
[System.Windows.Forms.SendKeys]::SendWait("{ESC}{ESC}")

# Conflict: another program already owns Ctrl + Alt + Space -> Sawab must warn the user.
try { Stop-Process -Id $script:app.Id -Force; Start-Sleep -Seconds 1 } catch {}
$blocker = @'
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class H { [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint m, uint vk); }
"@
[H]::RegisterHotKey([IntPtr]::Zero, 1, 0x4003, 0x20) | Out-Null
Start-Sleep -Seconds 60
'@
$enc = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($blocker))
$block = Start-Process powershell -ArgumentList @('-NoProfile', '-EncodedCommand', $enc) -WindowStyle Hidden -PassThru
Start-Sleep -Seconds 6
$script:app = Start-Process -FilePath $Exe -PassThru
Start-Sleep -Seconds 3
Shot "08-shortcut-in-use"
try { Stop-Process -Id $block.Id -Force } catch {}

$md = @("# Sawab Swap — Windows end-to-end test", "", "Layouts: $layouts", "", "| Case | Input | Result | Expected | Pass |", "|---|---|---|---|---|")
$md += $results | ForEach-Object { "| $($_.case) | $($_.input) | $($_.got) | $($_.expected) | $(if ($_.pass) { '✅' } else { '❌' }) |" }
$md += "", "![start](00-started.png)", ""
$md += $cases | ForEach-Object { "### $($_.Name)`n![$($_.Name)]($($_.Name).png)`n" }
$md += "### 07-tray-menu`n![menu](07-tray-menu.png)`n", "### 08-shortcut-in-use`n![in use](08-shortcut-in-use.png)`n"
[IO.File]::WriteAllLines((Join-Path $OutDir "README.md"), $md, (New-Object Text.UTF8Encoding $false))
$results | ConvertTo-Json | Set-Content (Join-Path $OutDir "results.json") -Encoding UTF8

try { Stop-Process -Id $script:app.Id -Force } catch {}
try { Stop-Process -Id $np.Id -Force } catch {}
if ($results | Where-Object { -not $_.pass }) { Write-Host "Some end-to-end checks failed."; exit 1 }
Write-Host "All end-to-end checks passed."
