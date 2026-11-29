using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// ─────────────────────────────────────────────
// 전시용 빌드 (Windows)
//
// 메뉴: PeaceMaker → 전시용 빌드 (Windows)
//  - 졸업용과 이름부터 다른 프로그램을 만듦
//      PC 프로젝트     → PeaceMaker_Exhibition/PC/PeaceMaker_PC.exe       ('피스메이커 전시 PC')
//      모바일 프로젝트 → PeaceMaker_Exhibition/Phone/PeaceMaker_Phone.exe ('피스메이커 전시 휴대폰')
//    → Windows가 기억하는 창 크기·로그(Player.log)가 졸업용과 섞이지 않음 (E-6·E-7)
//  - EXHIBITION_BUILD 표시를 이 빌드에만 붙임 (프로젝트 설정은 바꾸지 않음)
//    → 이 메뉴로 만든 프로그램만 전시 모드로 동작. 졸업용 빌드는 절대 전시 모드가 안 됨
//  - 빌드 폴더는 저장소 밖 (4-5 폴더와 같은 곳에 PeaceMaker_Exhibition) → GitHub에 올라가지 않음
//  - 빌드가 끝나면 저장소의 Exhibition/Launcher(실행기·안내판·사용 안내)를 빌드 폴더에 복사
//  - 앱 이름(productName)은 빌드하는 동안만 바꾸고 끝나면 '피스메이커'로 되돌림
//
// ※ 이 파일은 PC·모바일 두 프로젝트에서 같음
// ─────────────────────────────────────────────
public static class PeaceMakerExhibitionBuild
{
    private const string MenuPath = "PeaceMaker/전시용 빌드 (Windows)";

#if MOBILE_CLIENT
    private const string SubFolder = "Phone";
    private const string ExeName = "PeaceMaker_Phone.exe";
    private const string ProductName = "피스메이커 전시 휴대폰";
    private const string Who = "휴대폰";
#else
    private const string SubFolder = "PC";
    private const string ExeName = "PeaceMaker_PC.exe";
    private const string ProductName = "피스메이커 전시 PC";
    private const string Who = "PC";
#endif

    // 저장소(4-5) 폴더와 같은 곳에 PeaceMaker_Exhibition
    private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
    private static string OutRoot => Path.GetFullPath(Path.Combine(RepoRoot, "..", "PeaceMaker_Exhibition"));
    private static string LauncherSrc => Path.Combine(RepoRoot, "Exhibition", "Launcher");

    [MenuItem(MenuPath, false, 201)]
    private static void Build()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
        {
            EditorUtility.DisplayDialog("전시용 빌드",
                $"지금 빌드 대상이 {EditorUserBuildSettings.activeBuildTarget}이에요.\n\n" +
                "File → Build Profiles 에서 Windows 로 바꾼 뒤 다시 실행해 주세요.\n\n" +
                "(모바일 프로젝트는 전시용 빌드가 끝나면 안드로이드 앱을 만들기 전에 꼭 Android 로 되돌려 주세요)",
                "확인");
            return;
        }

        string outDir = Path.Combine(OutRoot, SubFolder);
        if (!EditorUtility.DisplayDialog("전시용 빌드",
                $"전시용 {Who} 프로그램을 만들어요.\n\n" +
                $"빌드 폴더: {outDir}\n프로그램: {ExeName}\n\n" +
                "· 졸업용 프로그램과 이름이 달라 서로 섞이지 않아요\n" +
                "· 빌드 폴더는 GitHub에 올라가지 않아요\n" +
                "· PC·모바일 두 프로젝트에서 각각 이 메뉴를 실행해야 전시 준비가 끝나요",
                "빌드", "취소"))
            return;

        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            EditorUtility.DisplayDialog("전시용 빌드", "Build Settings 에 켜진 씬이 없어요.", "확인");
            return;
        }

        string oldProduct = PlayerSettings.productName;
        BuildReport report = null;
        try
        {
            PlayerSettings.productName = ProductName;
            Directory.CreateDirectory(outDir);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(outDir, ExeName),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                extraScriptingDefines = new[] { "EXHIBITION_BUILD" },
                options = BuildOptions.None,
            };
            report = BuildPipeline.BuildPlayer(options);
        }
        finally
        {
            // 앱 이름은 반드시 되돌림 (안드로이드 앱·졸업용 PC 이름이 바뀌지 않게)
            PlayerSettings.productName = oldProduct;
            AssetDatabase.SaveAssets();
        }

        if (report == null || report.summary.result != BuildResult.Succeeded)
        {
            string why = report == null ? "알 수 없음" : report.summary.result.ToString();
            EditorUtility.DisplayDialog("전시용 빌드", $"빌드하지 못했어요 ({why}).\nConsole 창의 빨간 오류를 확인해 주세요.", "확인");
            return;
        }

        bool copied = CopyLauncher();
        Debug.Log($"[전시용 빌드] 완료: {Path.Combine(outDir, ExeName)}");
        EditorUtility.DisplayDialog("전시용 빌드",
            $"전시용 {Who} 프로그램을 만들었어요.\n\n{outDir}\n\n" +
            (copied ? "실행기(전시 시작.bat)도 빌드 폴더에 넣었어요.\n" : "※ 실행기 폴더(Exhibition/Launcher)를 찾지 못해 복사하지 못했어요.\n") +
            "PC·휴대폰 두 프로그램이 모두 있어야 '전시 시작.bat'으로 실행할 수 있어요.",
            "확인");
        EditorUtility.RevealInFinder(Path.Combine(OutRoot, "전시 시작.bat"));
    }

    // 저장소의 Exhibition/Launcher 안의 파일·폴더를 빌드 폴더(PeaceMaker_Exhibition)에 덮어쓰기
    private static bool CopyLauncher()
    {
        if (!Directory.Exists(LauncherSrc)) return false;
        foreach (string file in Directory.GetFiles(LauncherSrc, "*", SearchOption.AllDirectories))
        {
            string rel = file.Substring(LauncherSrc.Length).TrimStart('\\', '/');
            string dst = Path.Combine(OutRoot, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(file, dst, true);
        }
        return true;
    }
}
