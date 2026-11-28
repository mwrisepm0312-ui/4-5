# ─────────────────────────────────────────────
# 피스메이커 전시 실행기 + 안내판  ('전시 시작.bat' 이 실행함)
#
#  - PC 프로그램 1개 + 휴대폰 프로그램 4개를 테두리 없는 창으로 띄우고 자리·크기를 맞춤
#  - PC 창 제목으로 화면 상태를 읽음 (게임이 스스로 제목을 바꿈)
#      "PMX PC full"  → PC가 모니터 전체 (역할 안내·오프닝·용의자 선택·엔딩), 안내판 숨김
#      "PMX PC split" → 분할 화면: 위 왼쪽 PC / 위 오른쪽 조작 중인 휴대폰 / 가운데 휴대폰 3개 / 아래 안내판
#  - 휴대폰 창 제목 "PMX P1 lobby" / "PMX P1 mini"
#      → 조작 중인 휴대폰이 미니게임 중이면 안내판의 직무 변경과 PC 화면을 잠금
#  - 조작 중이 아닌 휴대폰 창은 항상 눌러도 반응하지 않음 (보기만)
#  - 게임 프로그램이 꺼지면 5초 뒤 다시 켬
#  - '전시 종료.bat' 이 system\stop.flag 를 만들면 모두 끄고 끝냄
#  - 기록: logs\launcher.txt
#
# 1920×1080 기준 (다른 해상도는 비율대로): 위 540 / 가운데 360 / 안내판 180
# ─────────────────────────────────────────────
$ErrorActionPreference = 'Continue'

$Sys      = $PSScriptRoot
$Root     = Split-Path -Parent $Sys
$PcExe    = Join-Path $Root 'PC\PeaceMaker_PC.exe'
$PhoneExe = Join-Path $Root 'Phone\PeaceMaker_Phone.exe'
$Logs     = Join-Path $Root 'logs'
$BoardDir = Join-Path $Sys 'board'
$PidFile  = Join-Path $Sys 'board.pid'
$StopFlag = Join-Path $Sys 'stop.flag'
New-Item -ItemType Directory -Force -Path $Logs | Out-Null
$LogFile  = Join-Path $Logs 'launcher.txt'

function Log([string]$m) {
    try { Add-Content -Path $LogFile -Value ('{0:HH:mm:ss} {1}' -f (Get-Date), $m) -Encoding UTF8 } catch {}
}

# ── Windows 창 다루기 ──
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class PmxWin
{
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool EnableWindow(IntPtr h, bool enable);

    // 제목이 "PMX " 로 시작하는 창 (제목 → 창)
    public static Dictionary<string, IntPtr> FindAll()
    {
        var found = new Dictionary<string, IntPtr>();
        EnumProc cb = delegate (IntPtr h, IntPtr l)
        {
            var sb = new StringBuilder(64);
            GetWindowTextW(h, sb, 64);
            string t = sb.ToString();
            if (t.StartsWith("PMX ")) found[t] = h;
            return true;
        };
        EnumWindows(cb, IntPtr.Zero);
        GC.KeepAlive(cb);
        return found;
    }
}
'@

# 화면 배율(125% 등)이 있어도 실제 픽셀로 자리를 맞추도록
[PmxWin]::SetProcessDPIAware() | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

Set-Content -Path $PidFile -Value $PID
Remove-Item $StopFlag -ErrorAction SilentlyContinue
Log '===== 전시 시작 ====='

if (-not (Test-Path $PcExe) -or -not (Test-Path $PhoneExe)) {
    [System.Windows.Forms.MessageBox]::Show(
        "PC\PeaceMaker_PC.exe 또는 Phone\PeaceMaker_Phone.exe 가 없어요.`n`nPC·모바일 두 프로젝트에서 'PeaceMaker → 전시용 빌드' 메뉴를 실행해 주세요.",
        '피스메이커 전시') | Out-Null
    Remove-Item $PidFile -ErrorAction SilentlyContinue
    exit
}

# ── 화면 나누기 ──
$scr    = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$X0     = $scr.X; $Y0 = $scr.Y
$ScrW   = $scr.Width; $ScrH = $scr.Height   # ※ PowerShell은 대소문자를 구분하지 않아 $w·$h 와 겹치지 않게 이름을 길게
$TopH   = [int][math]::Round($ScrH * 540 / 1080)
$MidH   = [int][math]::Round($ScrH * 360 / 1080)
$BoardH = $ScrH - $TopH - $MidH
$HalfW  = [int][math]::Floor($ScrW / 2)
$ThirdW = [int][math]::Floor($ScrW / 3)

$RectFull  = @($X0, $Y0, $ScrW, $ScrH)
$RectPC    = @($X0, $Y0, $HalfW, $TopH)
$RectBig   = @(($X0 + $HalfW), $Y0, ($ScrW - $HalfW), $TopH)
$RectBoard = @($X0, ($Y0 + $TopH + $MidH), $ScrW, $BoardH)
Log ("화면 {0}x{1} / 위 {2} 가운데 {3} 안내판 {4}" -f $ScrW, $ScrH, $TopH, $MidH, $BoardH)

function SmallRect([int]$slot) {
    $x = $X0 + $slot * $ThirdW
    $w = $ThirdW
    if ($slot -eq 2) { $w = $ScrW - 2 * $ThirdW }
    return @($x, ($Y0 + $TopH), $w, $MidH)
}

$script:active = 1        # 지금 조작하는 휴대폰 (1 현장감식관, 2 CCTV분석관, 3 목격자조사관, 4 사이버수사관)
$script:locked = $false   # 조작 중인 휴대폰이 미니게임 중인지

function Get-PhoneRect([int]$n) {
    if ($n -eq $script:active) { return $RectBig }
    $slot = 0
    foreach ($m in 1..4) {
        if ($m -eq $script:active) { continue }
        if ($m -eq $n) { return (SmallRect $slot) }
        $slot++
    }
}

# ── 게임 프로그램 켜기 ──
$script:procs     = @{}
$script:lastStart = @{}

function Start-Game([string]$key) {
    if ($key -eq 'PC') {
        $exe = $PcExe; $r = $RectFull; $extra = @()
    } else {
        $n = [int]$key.Substring(1)
        $exe = $PhoneExe; $r = Get-PhoneRect $n; $extra = @('-player', "$n")
    }
    $log = Join-Path $Logs ($key.ToLower() + '.txt')
    $argList = @('-popupwindow', '-screen-fullscreen', '0',
                 '-screen-width', "$($r[2])", '-screen-height', "$($r[3])",
                 '-logFile', ('"' + $log + '"')) + $extra
    try {
        $p = Start-Process -FilePath $exe -ArgumentList $argList -WorkingDirectory (Split-Path $exe) -PassThru
        $script:procs[$key] = $p
        Log "켜기 $key (pid $($p.Id))"
    } catch {
        Log "켜기 실패 $key : $_"
    }
    $script:lastStart[$key] = Get-Date
}

# ── 창 자리 맞추기 ──
$HWND_TOPMOST   = [IntPtr](-1)
$HWND_NOTOPMOST = [IntPtr](-2)
$SWP_FLAGS      = 0x0010 -bor 0x0040   # 창을 활성화하지 않음 + 보이기

function Place([IntPtr]$h, $r, [bool]$top) {
    $after = $HWND_NOTOPMOST
    if ($top) { $after = $HWND_TOPMOST }
    [PmxWin]::SetWindowPos($h, $after, $r[0], $r[1], $r[2], $r[3], $SWP_FLAGS) | Out-Null
}

# ── 안내판 ──
$Keys = @('forensic', 'cctv', 'witness', 'cyber')
function Img([string]$name) { [System.Drawing.Image]::FromFile((Join-Path $BoardDir $name)) }
$imgTitle       = Img 'title.png'
$imgTitleLocked = Img 'title_locked.png'
$imgs = @{}
foreach ($k in $Keys) { foreach ($s in @('normal', 'active', 'locked')) { $imgs["${k}_$s"] = Img "job_${k}_$s.png" } }

$form = New-Object System.Windows.Forms.Form
$form.Text            = 'PMX Board'
$form.FormBorderStyle = 'None'
$form.StartPosition   = 'Manual'
$form.ShowInTaskbar   = $false
$form.TopMost         = $true
$form.BackColor       = [System.Drawing.Color]::FromArgb(24, 39, 90)
$form.Bounds          = New-Object System.Drawing.Rectangle($RectBoard[0], $RectBoard[1], $RectBoard[2], $RectBoard[3])
$form.BackgroundImage = Img 'board_bg.png'
$form.BackgroundImageLayout = 'Stretch'
$sx = $ScrW / 1920.0
$sy = $BoardH / 180.0

function NewPic($img, $x, $y, $w, $h) {
    $p = New-Object System.Windows.Forms.PictureBox
    $p.SizeMode = 'StretchImage'
    $p.Image    = $img
    $p.Bounds   = New-Object System.Drawing.Rectangle([int]($x * $sx), [int]($y * $sy), [int][math]::Ceiling($w * $sx), [int][math]::Ceiling($h * $sy))
    $form.Controls.Add($p)
    return $p
}

$titlePic = NewPic $imgTitle 0 9 300 171
$btns = @()
for ($i = 0; $i -lt 4; $i++) {
    $b = NewPic $imgs["$($Keys[$i])_normal"] (312 + $i * 406) 26 390 144
    $b.Tag = $i + 1
    $b.Add_Click({ Select-Phone ([int]$this.Tag) })
    $btns += $b
}

$script:stopping = $false
$form.Add_FormClosing({ if (-not $script:stopping) { $_.Cancel = $true } })   # Alt+F4로 안내판만 꺼지지 않게

$script:boardKey = ''
function Update-Board {
    $key = "$($script:active)|$($script:locked)"
    if ($key -eq $script:boardKey) { return }
    $script:boardKey = $key
    if ($script:locked) { $titlePic.Image = $imgTitleLocked } else { $titlePic.Image = $imgTitle }
    for ($i = 0; $i -lt 4; $i++) {
        $n = $i + 1
        $st = 'normal'
        if ($n -eq $script:active) { $st = 'active' } elseif ($script:locked) { $st = 'locked' }
        $btns[$i].Image = $imgs["$($Keys[$i])_$st"]
        if ($st -eq 'normal') { $btns[$i].Cursor = [System.Windows.Forms.Cursors]::Hand }
        else { $btns[$i].Cursor = [System.Windows.Forms.Cursors]::Default }
    }
}

function Select-Phone([int]$n) {
    if ($script:locked -or $n -eq $script:active) { return }
    Log "직무 변경 → 휴대폰 $n"
    $script:active = $n
    $script:lastSig = ''
    Tick
}

# ── 끝내기 ──
$ctx = New-Object System.Windows.Forms.ApplicationContext
function Stop-All {
    if ($script:stopping) { return }
    $script:stopping = $true
    Log '===== 전시 종료 ====='
    $timer.Stop()
    foreach ($p in $script:procs.Values) { try { if (-not $p.HasExited) { $p.Kill() } } catch {} }
    Remove-Item $StopFlag, $PidFile -ErrorAction SilentlyContinue
    $form.Close()
    $ctx.ExitThread()
}

# ── 0.3초마다: 프로그램 확인 → 창 상태 읽기 → 자리·잠금 맞추기 ──
$script:lastSig = ''
$script:tickCount = 0
function Tick {
    if ($script:stopping) { return }
    if (Test-Path $StopFlag) { Stop-All; return }

    # 꺼진 프로그램 다시 켜기 (5초 간격)
    foreach ($k in @('PC', 'P1', 'P2', 'P3', 'P4')) {
        $p = $script:procs[$k]
        if ($p -eq $null -or $p.HasExited) {
            if (((Get-Date) - $script:lastStart[$k]).TotalSeconds -gt 5) { Log "$k 꺼짐 → 다시 켜기"; Start-Game $k }
        }
    }

    $wins = [PmxWin]::FindAll()
    $pc = [IntPtr]::Zero; $pcState = 'full'
    $ph = @{}; $phState = @{}
    foreach ($t in $wins.Keys) {
        if ($t -match '^PMX PC (\w+)$') { $pc = $wins[$t]; $pcState = $Matches[1] }
        elseif ($t -match '^PMX P([1-4]) (\w+)$') { $n = [int]$Matches[1]; $ph[$n] = $wins[$t]; $phState[$n] = $Matches[2] }
    }

    $mode = 'full'
    if ($pcState -eq 'split') { $mode = 'split' }
    $script:locked = ($mode -eq 'split') -and ($phState[$script:active] -eq 'mini')

    # 바뀐 것이 있을 때 + 3초마다 한 번 다시 맞춤 (누가 창을 움직여도 돌아오게)
    $script:tickCount++
    $sig = "$mode|$($script:active)|$($script:locked)|$($ph.Count)|$pc"
    if ($sig -ne $script:lastSig -or $script:tickCount -ge 10) {
        if ($sig -ne $script:lastSig) { Log "상태 $sig" }
        $script:lastSig = $sig
        $script:tickCount = 0
        Apply $mode $pc $ph
    }
    if ($mode -eq 'split') { Update-Board }
}

function Apply($mode, [IntPtr]$pc, $ph) {
    if ($mode -eq 'full') {
        # PC가 모니터 전체. 휴대폰은 뒤에서 분할 자리에 대기 (누를 수 없음), 안내판 숨김
        if ($form.Visible) { $form.Hide() }
        foreach ($n in 1..4) {
            if ($ph.ContainsKey($n)) { Place $ph[$n] (Get-PhoneRect $n) $false; [PmxWin]::EnableWindow($ph[$n], $false) | Out-Null }
        }
        if ($pc -ne [IntPtr]::Zero) { Place $pc $RectFull $true; [PmxWin]::EnableWindow($pc, $true) | Out-Null }
    } else {
        # 분할 화면. 조작 중인 휴대폰만 누를 수 있음. 미니게임 중이면 PC도 잠금
        if ($pc -ne [IntPtr]::Zero) { Place $pc $RectPC $true; [PmxWin]::EnableWindow($pc, (-not $script:locked)) | Out-Null }
        foreach ($n in 1..4) {
            if ($ph.ContainsKey($n)) { Place $ph[$n] (Get-PhoneRect $n) $true; [PmxWin]::EnableWindow($ph[$n], ($n -eq $script:active)) | Out-Null }
        }
        if (-not $form.Visible) { $form.Show() }
        $form.TopMost = $true
        $form.Bounds = New-Object System.Drawing.Rectangle($RectBoard[0], $RectBoard[1], $RectBoard[2], $RectBoard[3])
    }
}

# ── 시작 ──
Start-Game 'PC'
Start-Sleep -Seconds 2
foreach ($n in 1..4) { Start-Game "P$n"; Start-Sleep -Milliseconds 800 }

$timer = New-Object System.Windows.Forms.Timer
$timer.Interval = 300
$timer.Add_Tick({ try { Tick } catch { Log "오류: $_" } })
$timer.Start()
[System.Windows.Forms.Application]::Run($ctx)
