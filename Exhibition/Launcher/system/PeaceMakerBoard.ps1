# ─────────────────────────────────────────────
# 피스메이커 전시 실행기 + 안내판  ('전시 시작.bat' 이 실행함)
#
#  - PC 프로그램 1개 + 휴대폰 프로그램 4개를 테두리 없는 창으로 띄우고 자리·크기를 맞춤
#  - PC 창 제목으로 화면 상태를 읽음 (게임이 스스로 제목을 바꿈)
#      "PMX PC full"  → PC가 모니터 전체 (시작 화면·역할 안내·오프닝·용의자 선택·엔딩), 안내판 숨김
#      "PMX PC split" → 분할 화면: 위 왼쪽 PC / 위 오른쪽 조작 중인 휴대폰 / 가운데 휴대폰 3개 / 아래 안내판
#                       화면마다 금색 테두리로 경계를 나눔 (조작 중인 화면은 더 밝고 두껍게)
#  - 휴대폰 창 제목 "PMX P1 lobby" / "PMX P1 mini"
#      → 조작 중인 휴대폰이 미니게임 중이면 안내판의 직무 변경과 PC 화면을 잠금
#  - 조작 중이 아닌 휴대폰 창은 항상 눌러도 반응하지 않음 (보기만)
#  - 게임 프로그램이 꺼지면 5초 뒤 다시 켬
#  - 끝내기: PC 시작 화면 [게임 종료] / '전시 종료.bat' / 단축키 Ctrl+Shift+Q
#            → system\stop.flag 를 보면 모두 끄고 끝냄
#  - 잠깐 숨기기: 단축키 Ctrl+Shift+D (한 번 더 누르면 다시 보임)
#  - 기록: logs\launcher.txt
#  - 창 순서(앞뒤)는 상태가 바뀔 때만 맞춤. 3초마다는 자리·크기가 틀어진 창만 바로잡고 순서는 건드리지 않음
#    (예전에는 3초마다 경계 판을 맨 앞으로 올렸다가 게임 화면을 다시 올려서 화면 전체가 번쩍였음, E-24)
#  - 경계 판은 '눌러도 활성화되지 않고 클릭을 버리는 창' (E-28)
#    예전에는 비활성화(Disabled) 창이라 테두리·틈·보기만 하는 작은 화면을 누르면 클릭이 뒤의 바탕화면으로 넘어가
#    바탕화면이 튀어나오고 작은 화면들이 잠깐 사라져 보였음
#  - 안전장치: 분할 화면에서 우리 창이 아닌 창(바탕화면 등)이 앞으로 오면 바로 창 순서를 다시 맞추고 기록 (E-28)
#  - 실행기가 켜져 있는 동안 Windows 절전·화면 꺼짐을 막음 (E-25, 화면 보호기·잠금 화면은 Windows 설정에서 꺼야 함)
#
# 1920×1080 기준: 화면 사이 간격 20, PC·큰 휴대폰 930×523, 작은 휴대폰 613×345, 안내판 152
#                 (모든 게임 화면 16:9 유지, 다른 해상도는 비율대로)
# ※ PowerShell 변수는 대소문자를 구분하지 않음 ($w 와 $W 는 같은 변수) → 화면 크기는 $ScrW / $ScrH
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
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
    [DllImport("kernel32.dll")] private static extern uint SetThreadExecutionState(uint flags);

    // 창 종류 이름 (기록용, 예: Progman/WorkerW = 바탕화면)
    public static string ClassOf(IntPtr h)
    {
        var sb = new StringBuilder(128);
        GetClassNameW(h, sb, 128);
        return sb.ToString();
    }

    // 실행기가 켜져 있는 동안 절전·화면 꺼짐 막기 (E-25). 이 함수를 부른 스레드가 살아 있는 동안 유지
    public static void KeepAwake(bool on)
    {
        // ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED
        SetThreadExecutionState(on ? 0x80000003u : 0x80000000u);
    }

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);

    // 창이 이미 그 자리·크기에 있는지
    public static bool IsAt(IntPtr h, int x, int y, int w, int hh)
    {
        RECT r;
        if (!GetWindowRect(h, out r)) return false;
        return r.L == x && r.T == y && (r.R - r.L) == w && (r.B - r.T) == hh;
    }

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

    public static bool KeyDown(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }
}
'@

# 화면 배율(125% 등)이 있어도 실제 픽셀로 자리를 맞추도록
[PmxWin]::SetProcessDPIAware() | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

# 경계 판 전용 창 (E-28): 눌러도 활성화되지 않고(앞으로 나오지 않고) 클릭을 그 자리에서 버림
#  - 처음부터 맨 앞 층(TOPMOST)으로 만들어 바탕화면·다른 프로그램이 판 위로 올라오지 않게
#  - 보일 때도 활성화하지 않음 → 지금 조작 중인 게임 화면의 키보드·마우스 입력을 빼앗지 않음
Add-Type -ReferencedAssemblies System.Windows.Forms, System.Drawing -TypeDefinition @'
using System;
using System.Windows.Forms;

public class PmxFrameForm : Form
{
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int MA_NOACTIVATEANDEAT = 4;

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)MA_NOACTIVATEANDEAT; return; }   // 클릭을 버림
        base.WndProc(ref m);
    }
}
'@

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

# ── 화면 나누기 (모든 게임 화면 16:9 유지, 가운데 정렬) ──
$scr  = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$X0   = $scr.X; $Y0 = $scr.Y
$ScrW = $scr.Width; $ScrH = $scr.Height

$Gap      = [int][math]::Max(8, [math]::Round($ScrH * 20 / 1080))     # 화면 사이 간격
$BoardMin = [int][math]::Round($ScrH * 150 / 1080)                     # 안내판 최소 높이
$BigW   = [int][math]::Floor(($ScrW - 3 * $Gap) / 2); $BigH   = [int][math]::Round($BigW * 9 / 16)
$SmallW = [int][math]::Floor(($ScrW - 4 * $Gap) / 3); $SmallH = [int][math]::Round($SmallW * 9 / 16)
$avail  = $ScrH - 3 * $Gap - $BoardMin
if ($BigH + $SmallH -gt $avail) {   # 가로로 긴 모니터: 높이에 맞춰 줄임
    $k = $avail / ($BigH + $SmallH)
    $BigW   = [int][math]::Floor($BigW * $k);   $BigH   = [int][math]::Round($BigW * 9 / 16)
    $SmallW = [int][math]::Floor($SmallW * $k); $SmallH = [int][math]::Round($SmallW * 9 / 16)
}
$BoardH = $ScrH - (3 * $Gap + $BigH + $SmallH)
$TopX   = $X0 + [int][math]::Floor(($ScrW - (2 * $BigW + $Gap)) / 2)
$MidX   = $X0 + [int][math]::Floor(($ScrW - (3 * $SmallW + 2 * $Gap)) / 2)
$TopY   = $Y0 + $Gap
$MidY   = $Y0 + 2 * $Gap + $BigH

$RectFull  = @($X0, $Y0, $ScrW, $ScrH)
$RectPC    = @($TopX, $TopY, $BigW, $BigH)
$RectBig   = @(($TopX + $BigW + $Gap), $TopY, $BigW, $BigH)
$RectBoard = @($X0, ($Y0 + $ScrH - $BoardH), $ScrW, $BoardH)
Log ("화면 {0}x{1} / 큰 화면 {2}x{3} / 작은 화면 {4}x{5} / 간격 {6} / 안내판 {7}" -f $ScrW, $ScrH, $BigW, $BigH, $SmallW, $SmallH, $Gap, $BoardH)

function SmallRect([int]$slot) {
    return @(($MidX + $slot * ($SmallW + $Gap)), $MidY, $SmallW, $SmallH)
}

$script:active = 1        # 지금 조작하는 휴대폰 (1 현장감식관, 2 CCTV분석관, 3 목격자조사관, 4 사이버수사관)
$script:locked = $false   # 조작 중인 휴대폰이 미니게임 중인지
$script:hidden = $false   # Ctrl+Shift+D 로 잠깐 숨긴 상태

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
$SWP_NOZORDER   = 0x0004               # 앞뒤 순서는 그대로

# 자리·크기 맞추기
#   $after  : 이 창을 어디에 둘지 (TOPMOST = 맨 앞 / NOTOPMOST / 다른 창 핸들 = 그 창 바로 뒤)
#   $restack: $true 면 앞뒤 순서까지 맞춤, $false 면 자리·크기만 (이미 맞으면 아무것도 안 함 → 깜빡임 없음)
function Place([IntPtr]$h, $r, [IntPtr]$after, [bool]$restack) {
    if ($restack) {
        [PmxWin]::SetWindowPos($h, $after, $r[0], $r[1], $r[2], $r[3], $SWP_FLAGS) | Out-Null
    } elseif (-not [PmxWin]::IsAt($h, $r[0], $r[1], $r[2], $r[3])) {
        [PmxWin]::SetWindowPos($h, [IntPtr]::Zero, $r[0], $r[1], $r[2], $r[3], ($SWP_FLAGS -bor $SWP_NOZORDER)) | Out-Null
    }
}

# ── 경계 배경 판 (분할 화면 뒤에 깔리는 남색 판 + 화면마다 금색 테두리) ──
function RoundRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $gp = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $gp.AddArc($x, $y, $d, $d, 180, 90)
    $gp.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $gp.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $gp.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $gp.CloseFigure()
    return $gp
}

function Make-FrameImage {
    $bmp = New-Object System.Drawing.Bitmap($ScrW, $ScrH)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $topH = [math]::Max(1, $ScrH - $BoardH)
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.Point(0, 0)), (New-Object System.Drawing.Point(0, $topH)),
        [System.Drawing.Color]::FromArgb(26, 40, 92), [System.Drawing.Color]::FromArgb(16, 26, 64))
    $g.FillRectangle($bg, 0, 0, $ScrW, $ScrH)
    $s = $ScrH / 1080.0
    $gold   = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(232, 184, 58))
    $gold2  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 214, 102))
    $glow   = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(90, 255, 224, 130))
    $inner  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(10, 16, 40))
    $slots = @(@($RectPC, $false), @($RectBig, $true), @((SmallRect 0), $false), @((SmallRect 1), $false), @((SmallRect 2), $false))
    foreach ($item in $slots) {
        $r = $item[0]; $big = $item[1]
        $x = $r[0] - $X0; $y = $r[1] - $Y0; $w = $r[2]; $h = $r[3]
        $t = [math]::Max(3, [math]::Round(6 * $s)); $rad = [math]::Max(4, 12 * $s)
        if ($big) {
            # 조작 중인 휴대폰 자리: 더 두껍고 밝은 테두리 + 은은한 빛
            $t = [math]::Max(4, [math]::Round(8 * $s))
            $e = [math]::Round(5 * $s)
            $g.FillPath($glow, (RoundRectPath ($x - $t - $e) ($y - $t - $e) ($w + 2 * ($t + $e)) ($h + 2 * ($t + $e)) ($rad + $e)))
            $g.FillPath($gold2, (RoundRectPath ($x - $t) ($y - $t) ($w + 2 * $t) ($h + 2 * $t) $rad))
        } else {
            $g.FillPath($gold, (RoundRectPath ($x - $t) ($y - $t) ($w + 2 * $t) ($h + 2 * $t) $rad))
        }
        $g.FillRectangle($inner, $x - 2, $y - 2, $w + 4, $h + 4)
    }
    $g.Dispose()
    return $bmp
}

$frame = New-Object PmxFrameForm      # E-28: 일반 Form + Enabled=false 대신 (위 PmxFrameForm 참고)
$frame.Text            = 'PMX Frame'
$frame.FormBorderStyle = 'None'
$frame.StartPosition   = 'Manual'
$frame.ShowInTaskbar   = $false
$frame.BackColor       = [System.Drawing.Color]::FromArgb(16, 26, 64)
$frame.Bounds          = New-Object System.Drawing.Rectangle($RectFull[0], $RectFull[1], $RectFull[2], $RectFull[3])
$frame.BackgroundImage = Make-FrameImage
$frame.BackgroundImageLayout = 'None'
# 비활성화(Enabled=false)하지 않음: 비활성화된 창을 누르면 클릭이 뒤의 바탕화면으로 넘어갔음 (E-28)

# ── 안내판 ──
$Keys = @('forensic', 'cctv', 'witness', 'cyber')
function Img([string]$name) { [System.Drawing.Image]::FromFile((Join-Path $BoardDir $name)) }
$imgTitle       = Img 'title.png'
$imgTitleLocked = Img 'title_locked.png'
$imgs = @{}
foreach ($k in $Keys) { foreach ($st in @('normal', 'active', 'locked')) { $imgs["${k}_$st"] = Img "job_${k}_$st.png" } }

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

# 안내판 내용은 1920×180 그림을 비율 그대로 줄여 가운데에 (얼굴 동그라미가 찌그러지지 않게)
$bs = [math]::Min($BoardH / 180.0, $ScrW / 1920.0)
$bx = ($ScrW - 1920 * $bs) / 2
$by = ($BoardH - 180 * $bs) / 2

function NewPic($img, $x, $y, $w, $h) {
    $p = New-Object System.Windows.Forms.PictureBox
    $p.SizeMode = 'StretchImage'
    $p.Image    = $img
    $p.Bounds   = New-Object System.Drawing.Rectangle([int]($bx + $x * $bs), [int]($by + $y * $bs), [int][math]::Ceiling($w * $bs), [int][math]::Ceiling($h * $bs))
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
$form.Add_FormClosing({ if (-not $script:stopping) { $_.Cancel = $true } })    # Alt+F4로 안내판만 꺼지지 않게
$frame.Add_FormClosing({ if (-not $script:stopping) { $_.Cancel = $true } })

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
    $timer.Stop(); $keyTimer.Stop()
    foreach ($p in $script:procs.Values) { try { if (-not $p.HasExited) { $p.Kill() } } catch {} }
    Remove-Item $StopFlag, $PidFile -ErrorAction SilentlyContinue
    [PmxWin]::KeepAwake($false)
    $form.Close(); $frame.Close()
    $ctx.ExitThread()
}

# ── 잠깐 숨기기 / 다시 보이기 (Ctrl+Shift+D) ──
function Toggle-Hidden {
    $script:hidden = -not $script:hidden
    $wins = [PmxWin]::FindAll()
    if ($script:hidden) {
        Log '단축키: 잠깐 숨기기'
        foreach ($h in $wins.Values) { [PmxWin]::ShowWindow($h, 0) | Out-Null }          # SW_HIDE
        $form.Hide(); $frame.Hide()
    } else {
        Log '단축키: 다시 보이기'
        # 게임 창만 다시 보이게 (E-27). 경계 판·안내판은 아래 Tick 이 지금 화면 상태에 맞게 보이거나 숨김
        foreach ($t in $wins.Keys) {
            if ($t -match '^PMX (PC|P[1-4]) ') { [PmxWin]::ShowWindow($wins[$t], 4) | Out-Null }   # SW_SHOWNOACTIVATE
        }
        $script:lastSig = ''
        Tick
    }
}

# ── 0.3초마다: 프로그램 확인 → 창 상태 읽기 → 자리·잠금 맞추기 ──
$script:lastSig = ''
$script:tickCount = 0
$script:lastFg = [IntPtr]::Zero
function Tick {
    if ($script:stopping) { return }
    if (Test-Path $StopFlag) { Log '종료 신호 (system\stop.flag)'; Stop-All; return }

    # 꺼진 프로그램 다시 켜기 (5초 간격)
    foreach ($k in @('PC', 'P1', 'P2', 'P3', 'P4')) {
        $p = $script:procs[$k]
        if ($p -eq $null -or $p.HasExited) {
            if (((Get-Date) - $script:lastStart[$k]).TotalSeconds -gt 5) { Log "$k 꺼짐 → 다시 켜기"; Start-Game $k }
        }
    }
    if ($script:hidden) { return }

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

    # 바뀐 것이 있을 때: 앞뒤 순서까지 다시 맞춤
    # 3초마다: 자리·크기가 틀어진 창만 바로잡음 (순서는 그대로 → 깜빡이지 않음)
    $script:tickCount++
    $sig = "$mode|$($script:active)|$($script:locked)|$($ph.Count)|$pc|" + (($ph.Keys | Sort-Object | ForEach-Object { $ph[$_] }) -join ',')
    if ($sig -ne $script:lastSig) {
        $short = (($sig -split '\|')[0..4]) -join '|'
        Log "상태 $short"
        $script:lastSig = $sig
        $script:tickCount = 0
        Apply $mode $pc $ph $true
    } elseif ($script:tickCount -ge 10) {
        $script:tickCount = 0
        Apply $mode $pc $ph $false
    }
    if ($mode -eq 'split') { Update-Board }

    # 안전장치 (E-28): 분할 화면에서 우리 창이 아닌 창(바탕화면 등)이 맨 앞이 되면 한 번 창 순서를 다시 맞춤
    #   맨 앞 창이 '바뀔 때만' 확인 → 같은 창이 계속 앞에 있어도 반복해서 다시 맞추지 않음 (깜빡임 없음)
    $fg = [PmxWin]::GetForegroundWindow()
    if ($fg -ne $script:lastFg) {
        $script:lastFg = $fg
        if ($mode -eq 'split' -and $fg -ne [IntPtr]::Zero) {
            $ours = @($form.Handle, $frame.Handle)
            if ($pc -ne [IntPtr]::Zero) { $ours += $pc }
            $ours += @($ph.Values)
            if ($ours -notcontains $fg) {
                Log ("다른 창이 앞으로 나옴 ({0}) → 화면 다시 맞춤" -f [PmxWin]::ClassOf($fg))
                Apply $mode $pc $ph $true
            }
        }
    }
}

function Apply($mode, [IntPtr]$pc, $ph, [bool]$restack) {
    if ($mode -eq 'full') {
        # PC가 모니터 전체. 휴대폰은 뒤에서 분할 자리에 대기 (누를 수 없음), 경계 판·안내판 숨김
        if ($form.Visible) { $form.Hide() }
        if ($frame.Visible) { $frame.Hide() }
        foreach ($n in 1..4) {
            if ($ph.ContainsKey($n)) { Place $ph[$n] (Get-PhoneRect $n) $HWND_NOTOPMOST $restack; [PmxWin]::EnableWindow($ph[$n], $false) | Out-Null }
        }
        if ($pc -ne [IntPtr]::Zero) { Place $pc $RectFull $HWND_TOPMOST $restack; [PmxWin]::EnableWindow($pc, $true) | Out-Null }
    } else {
        # 분할 화면. 앞뒤 순서: 안내판·게임 화면들(맨 앞) > 경계 판(그 바로 뒤)
        # 게임 화면을 먼저 맨 앞에 올리고, 경계 판은 가장 아래 게임 화면 '바로 뒤'에 끼워 넣음
        # → 경계 판이 게임 화면보다 앞에 오는 순간이 없음 (예전처럼 번쩍이지 않음)
        if (-not $frame.Visible) { $frame.Show(); $restack = $true }
        if (-not $form.Visible) { $form.Show(); $restack = $true }
        $lowest = [IntPtr]::Zero    # 가장 먼저 맨 앞에 올린 게임 화면 = 게임 화면 중 가장 아래
        # 조작 중인 휴대폰만 누를 수 있음. 미니게임 중이면 PC도 잠금
        if ($pc -ne [IntPtr]::Zero) {
            Place $pc $RectPC $HWND_TOPMOST $restack; [PmxWin]::EnableWindow($pc, (-not $script:locked)) | Out-Null
            $lowest = $pc
        }
        foreach ($n in 1..4) {
            if ($ph.ContainsKey($n)) {
                Place $ph[$n] (Get-PhoneRect $n) $HWND_TOPMOST $restack; [PmxWin]::EnableWindow($ph[$n], ($n -eq $script:active)) | Out-Null
                if ($lowest -eq [IntPtr]::Zero) { $lowest = $ph[$n] }
            }
        }
        Place $form.Handle $RectBoard $HWND_TOPMOST $restack
        $behind = $HWND_TOPMOST
        if ($lowest -ne [IntPtr]::Zero) { $behind = $lowest }
        Place $frame.Handle $RectFull $behind $restack
    }
}

# ── 비상 단축키 (0.08초마다 키보드 확인, 어느 창을 보고 있어도 동작) ──
#    Ctrl+Shift+Q : 모두 끄기     Ctrl+Shift+D : 잠깐 숨기기 / 다시 보이기
$script:qDown = $false; $script:dDown = $false
$keyTimer = New-Object System.Windows.Forms.Timer
$keyTimer.Interval = 80
$keyTimer.Add_Tick({
    try {
        $mod = [PmxWin]::KeyDown(0x11) -and [PmxWin]::KeyDown(0x10)   # Ctrl + Shift
        $q = $mod -and [PmxWin]::KeyDown(0x51)
        $d = $mod -and [PmxWin]::KeyDown(0x44)
        if ($q -and -not $script:qDown) { Log '단축키: 모두 끄기'; Stop-All }
        if ($d -and -not $script:dDown) { Toggle-Hidden }
        $script:qDown = $q; $script:dDown = $d
    } catch { Log "단축키 오류: $_" }
})

# ── 시작 ──
Start-Game 'PC'
Start-Sleep -Seconds 2
foreach ($n in 1..4) { Start-Game "P$n"; Start-Sleep -Milliseconds 800 }

[PmxWin]::KeepAwake($true)     # E-25: 실행기가 켜져 있는 동안 절전·화면 꺼짐 막기 (끝낼 때 풀림)

$timer = New-Object System.Windows.Forms.Timer
$timer.Interval = 300
$timer.Add_Tick({ try { Tick } catch { Log "오류: $_" } })
$timer.Start()
$keyTimer.Start()
[System.Windows.Forms.Application]::Run($ctx)
