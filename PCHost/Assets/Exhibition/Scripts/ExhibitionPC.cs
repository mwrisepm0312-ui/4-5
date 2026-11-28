using System.IO;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using UnityEngine;
using UnityEngine.SceneManagement;

// ─────────────────────────────────────────────
// [전시 모드] PC 프로그램 쪽 (PC 프로젝트 전용)
//
//  - 서버를 이 PC 안(127.0.0.1)에서만 열기 (E-5)
//  - 창 제목으로 실행기에 상태 알리기
//      수사 중(PC_LobbyScene)  → "PMX PC split" : 분할 화면 (PC 왼쪽 위 + 휴대폰 4대 + 안내판)
//      그 밖의 화면            → "PMX PC full"  : PC가 모니터 전체 (역할 안내·오프닝·용의자 선택·엔딩)
//  - 실행기가 창 크기를 바꾸면 해상도 따라가기
//  - 시작 화면 [게임 종료] → 확인 → 실행기에 종료 신호를 남기고 끝냄 (휴대폰·안내판도 같이 꺼짐)
//
// 전시 모드가 아니면 아무것도 만들지 않음 → 원래 게임은 그대로
// ─────────────────────────────────────────────
public static class ExhibitionPC
{
    public const string SplitScene = "PC_LobbyScene";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!ExhibitionMode.IsOn) return;
        var go = new GameObject("ExhibitionPC");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<ExhibitionPCRuntime>();
    }

    // [게임 종료] 확인 뒤: 실행기(안내판)에 종료 신호를 남기고 PC 프로그램을 끝냄
    // 빌드 폴더 구조: PeaceMaker_Exhibition\PC\PeaceMaker_PC_Data (= Application.dataPath)
    //                 PeaceMaker_Exhibition\system\stop.flag  ← 실행기가 0.3초마다 확인 → 모두 끔
    public static void QuitAll()
    {
        try
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string sys = Path.Combine(root, "system");
            if (Directory.Exists(sys))
                File.WriteAllText(Path.Combine(sys, "stop.flag"), "quit");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[전시 모드] 종료 신호를 남기지 못했어요: " + e.Message);
        }

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // 전시장 다른 기기가 들어오지 못하게, 방화벽 허용 창이 뜨지 않게 (방화벽은 실제 PC에서 확인 필요)
    public static void BindLocalOnly(Tugboat tugboat)
    {
        if (tugboat == null) return;
        tugboat.SetServerBindAddress(ExhibitionMode.ServerAddress, IPAddressType.IPv4);
        tugboat.SetServerBindAddress("::1", IPAddressType.IPv6);
        Debug.Log("[전시 모드] 서버를 이 PC 안(127.0.0.1)에서만 열어요");
    }
}

public class ExhibitionPCRuntime : MonoBehaviour
{
    private float timer;

    void Update()
    {
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;
        timer = 0.25f;

        bool split = SceneManager.GetActiveScene().name == ExhibitionPC.SplitScene;
        ExhibitionWindow.SetTitle(split ? "PMX PC split" : "PMX PC full");
        ExhibitionWindow.FollowWindowSize();
    }
}
