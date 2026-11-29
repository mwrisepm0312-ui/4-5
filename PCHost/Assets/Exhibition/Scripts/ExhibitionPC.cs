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
//  - 검거 엔딩 마지막 문구: 전시에는 실제 휴대폰이 없어서 '휴대폰을 반납해 주세요' 대신 '다음 수사팀을 기다릴게요!'
//      씬은 고치지 않고, 씬이 열린 직후(StoryStepManager.Start 전)에 문구만 바꿈
//      '릴'이 새 글자라 PC 프로젝트에서 폰트 고정 메뉴를 다시 실행해야 함 (폰트 고정이 Assets/Exhibition 문자열도 모음)
//
// 전시 모드가 아니면 아무것도 만들지 않음 → 원래 게임은 그대로
// ─────────────────────────────────────────────
public static class ExhibitionPC
{
    public const string SplitScene = "PC_LobbyScene";

    // 검거 엔딩 문구 바꾸기 (졸업용 원래 문구 → 전시용 문구)
    private const string EndingScene = "ArrestScene";
    private const string PhoneReturnText = "휴대폰을 반납해 주세요.";
    private const string NextTeamText = "다음 수사팀을 기다릴게요!";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!ExhibitionMode.IsOn) return;
        var go = new GameObject("ExhibitionPC");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<ExhibitionPCRuntime>();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // 씬의 Awake·OnEnable 뒤, Start 전에 불림 → StoryStepManager가 문구를 보여 주기 전에 바꿀 수 있음
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != EndingScene) return;

        var story = Object.FindFirstObjectByType<StoryStepManager>();
        if (story == null || story.storyLines == null) return;

        for (int i = 0; i < story.storyLines.Length; i++)
        {
            string line = story.storyLines[i];
            if (line != null && line.Contains(PhoneReturnText))
                story.storyLines[i] = line.Replace(PhoneReturnText, NextTeamText);
        }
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
