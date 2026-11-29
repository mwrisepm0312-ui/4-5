using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// ─────────────────────────────────────────────
// [전시 모드] 휴대폰 창 쪽 (모바일 프로젝트 전용)
//
//  - 휴대폰 창 4개가 동시에 떠 있으므로
//      · 마우스로 고르지 않은 창도 멈추지 않게 (멈추면 15초 뒤 연결이 끊김)
//      · PC 한 대가 창 5개를 그리므로 30fps
//  - 직업 자동 선택: 휴대폰1 현장감식관 / 2 CCTV분석관 / 3 목격자조사관 / 4 사이버수사관 (4인 고정)
//  - 창 제목으로 실행기에 상태 알리기: "PMX P1 lobby" / "PMX P1 mini"(미니게임 중 → 안내판의 직무 변경 잠금)
//  - 작은 창(조작 중이 아닌 휴대폰, 모니터 폭의 40% 미만)일 때만 오른쪽 위에 직업 이름표 (그림: Resources/ExhibitionUI/tag_*.png)
//  - 실행기가 창 크기를 바꾸면 해상도 따라가기
//
// 전시 모드가 아니면 아무것도 하지 않음 → 원래 게임은 그대로
// ─────────────────────────────────────────────
public static class ExhibitionPhone
{
    // 휴대폰 창 번호 순서 = 직업 순서 (MobileJobSelect의 4인 직업 이름과 글자까지 같아야 함)
    public static readonly string[] Jobs = { "현장감식관", "CCTV분석관", "목격자조사관", "사이버수사관" };
    public static readonly string[] Keys = { "forensic", "cctv", "witness", "cyber" };
    public static readonly string[] MiniGameScenes = { "ForensicScene", "CCTVScene", "WitnessScene", "CyberScene" };

    // 1~4 (에디터 테스트처럼 번호가 없으면 1)
    public static int Number => Mathf.Clamp(ExhibitionMode.PlayerNumber, 1, 4);

    private static bool started = false;

    // MobileSession.Init 에서 부름 (전시 모드일 때만)
    public static void Init()
    {
        if (started) return;
        started = true;

        Application.runInBackground = true;
        Application.targetFrameRate = 30;

        var go = new GameObject("ExhibitionPhone");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<ExhibitionPhoneRuntime>();
    }

    // 오프닝이 끝나 직업 선택이 열리면 내 번호의 직업을 바로 고름 (MobileJobSelect.UnlockJobSelect 에서 부름)
    public static void AutoPickJob()
    {
        var gm = Object.FindFirstObjectByType<GameManager>();
        if (gm == null)
        {
            Debug.LogWarning("[전시 모드] GameManager가 없어 직업을 자동으로 고르지 못했어요.");
            return;
        }
        string job = Jobs[Number - 1];
        Debug.Log($"[전시 모드] 휴대폰 {Number} → {job} 자동 선택");
        gm.SelectJobServerRpc(job);
    }

    // 직업이 아직 예전 연결에 잡혀 있으면 (서버가 끊김을 알아차리기 전) 3초 뒤 다시 시도
    public static void RetryPickLater()
    {
        if (ExhibitionPhoneRuntime.Instance != null)
            ExhibitionPhoneRuntime.Instance.RetryPick(3f);
    }
}

public class ExhibitionPhoneRuntime : MonoBehaviour
{
    // 모니터 폭의 40%보다 좁으면 '작은 창'(조작 중이 아님) → 이름표 보이기
    // (1920 모니터: 큰 창 930 = 48%, 작은 창 613 = 32%. 다른 해상도도 비율이 같음)
    private const float SmallRatio = 0.4f;

    public static ExhibitionPhoneRuntime Instance { get; private set; }

    private float timer;
    private GameObject jobTag;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        BuildTag();
    }

    public void RetryPick(float delay)
    {
        CancelInvoke(nameof(RetryPickNow));
        Invoke(nameof(RetryPickNow), delay);
    }

    private void RetryPickNow()
    {
        // 그사이 로비로 갔으면(직업이 정해졌으면) 하지 않음
        if (MobileJobSelect.Instance != null) ExhibitionPhone.AutoPickJob();
    }

    void Update()
    {
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;
        timer = 0.25f;

        string scene = SceneManager.GetActiveScene().name;
        bool mini = System.Array.IndexOf(ExhibitionPhone.MiniGameScenes, scene) >= 0;
        ExhibitionWindow.SetTitle($"PMX P{ExhibitionPhone.Number} {(mini ? "mini" : "lobby")}");
        ExhibitionWindow.FollowWindowSize();

        if (jobTag != null)
        {
            bool small = Screen.width < Screen.currentResolution.width * SmallRatio;
            if (jobTag.activeSelf != small) jobTag.SetActive(small);
        }
    }

    // 오른쪽 위 직업 이름표 (모든 씬 위에 보이도록 따로 Canvas, 누르는 것을 막지 않음)
    private void BuildTag()
    {
        var sprite = Resources.Load<Sprite>("ExhibitionUI/tag_" + ExhibitionPhone.Keys[ExhibitionPhone.Number - 1]);
        if (sprite == null) return;

        var canvasGo = new GameObject("ExhibitionTagCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        jobTag = new GameObject("JobTag", typeof(RectTransform));
        var rt = (RectTransform)jobTag.transform;
        rt.SetParent(canvasGo.transform, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-28f, -26f);
        rt.sizeDelta = new Vector2(420f, 100f);
        var img = jobTag.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        jobTag.SetActive(false);
    }
}
