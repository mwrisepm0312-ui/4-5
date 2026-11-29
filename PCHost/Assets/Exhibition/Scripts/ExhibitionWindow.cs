using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

// ─────────────────────────────────────────────
// [전시 모드] 내 프로그램 창(Windows) 다루기
//
//  - 창 제목으로 실행기(안내판)에 지금 상태를 알림
//      PC     : "PMX PC full"  (모니터 전체) / "PMX PC split"  (수사 중, 분할 화면)
//      휴대폰 : "PMX P1 lobby" (로비 등)     / "PMX P1 mini"   (미니게임 중 → 직무 변경 잠금)
//    (창 테두리가 없어 제목은 화면에 보이지 않음. 실행기만 읽음)
//  - 실행기가 창 크기를 바꾸면 게임 화면 해상도도 따라가게 함
//
// 전시용 Windows 프로그램에서만 동작 (에디터·안드로이드에서는 아무것도 하지 않음)
// ※ 이 파일은 PC·모바일 두 프로젝트에서 같음
// ─────────────────────────────────────────────
public static class ExhibitionWindow
{
    // 지금 창 제목을 이 값으로 맞춤 (같으면 아무것도 안 함)
    public static void SetTitle(string title)
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        if (title == lastTitle) return;
        IntPtr h = Handle;
        if (h == IntPtr.Zero) return;
        if (SetWindowTextW(h, title)) lastTitle = title;
#endif
    }

    // 실행기가 창 크기를 바꿨는데 게임 해상도가 그대로면 맞춰 줌
    public static void FollowWindowSize()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        IntPtr h = Handle;
        if (h == IntPtr.Zero || !GetClientRect(h, out RECT r)) return;
        int w = r.Right - r.Left, ht = r.Bottom - r.Top;
        if (w < 160 || ht < 90) return;   // 최소화 등
        if (Mathf.Abs(w - Screen.width) > 2 || Mathf.Abs(ht - Screen.height) > 2)
            Screen.SetResolution(w, ht, FullScreenMode.Windowed);
#endif
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    private static string lastTitle = null;
    private static IntPtr hwnd = IntPtr.Zero;
    private static uint searchPid;
    private static IntPtr found;

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    private static readonly EnumWindowsProc enumProc = OnEnumWindow;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetWindowTextW(IntPtr hWnd, string text);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);

    // 이 프로그램의 Unity 창 찾기
    private static IntPtr Handle
    {
        get
        {
            if (hwnd != IntPtr.Zero && IsWindow(hwnd)) return hwnd;
            searchPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            found = IntPtr.Zero;
            EnumWindows(enumProc, IntPtr.Zero);
            hwnd = found;
            return hwnd;
        }
    }

    [AOT.MonoPInvokeCallback(typeof(EnumWindowsProc))]
    private static bool OnEnumWindow(IntPtr h, IntPtr lParam)
    {
        GetWindowThreadProcessId(h, out uint pid);
        if (pid != searchPid) return true;
        var sb = new StringBuilder(64);
        GetClassNameW(h, sb, sb.Capacity);
        if (sb.ToString() != "UnityWndClass") return true;
        found = h;
        return false;   // 찾았으면 그만
    }
#endif
}
