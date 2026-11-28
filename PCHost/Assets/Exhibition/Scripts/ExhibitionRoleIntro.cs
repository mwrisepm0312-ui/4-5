using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// ─────────────────────────────────────────────
// [전시 모드] 역할 안내 화면 (PC, 대기 화면 위에 덮어서 보여 줌)
//
//  - 실행기가 PC 창을 모니터 전체로 띄운 상태에서 보임
//  - "오늘의 수사팀" + 직업 카드 4장 (현장감식관·CCTV분석관·목격자조사관·사이버수사관)
//    카드마다 휴대폰 연결 상태: "연결하는 중..." → "✓ 연결됐어요"
//  - 4대가 모두 연결되면 [수사 시작!] 버튼이 켜지고, 누르면 오프닝 시작
//    (졸업용은 다 연결되면 바로 오프닝 → 전시용은 방문자가 역할을 읽을 시간을 줌)
//  - 몇 번 휴대폰이 연결됐는지는 GameManager.ExhibitionPlayerNumbers (휴대폰이 알려 줌)
//  - 글자는 모두 그림(Resources/ExhibitionUI)에 들어 있어 폰트 고정과 무관
//  - 씬은 고치지 않고 코드로 만듦. 씬이 바뀌면 함께 사라짐
//
// 1920×1080 기준 배치 (미리 보기 그림과 같음)
// ─────────────────────────────────────────────
public class ExhibitionRoleIntro : MonoBehaviour
{
    private static readonly string[] Keys = { "forensic", "cctv", "witness", "cyber" };
    private static readonly float[] CardX = { -660f, -220f, 220f, 660f };
    private const float CardY = -10f;
    private const float ChipY = -245f;
    private const float ButtonY = -400f;   // 카드 아래 27 / 안내 글 위 19 / 화면 끝 27 간격 (11/29 검토 후 조정)
    private const float TipY = -497f;

    private Action onStart;
    private readonly Image[] chips = new Image[4];
    private Image buttonImage;
    private Button button;
    private Image tipImage;
    private Sprite chipOn, chipWait, btnOn, btnOff, tipReady, tipWait;
    private bool ready = false;
    private bool started = false;
    private float pollTimer = 0f;

    public static ExhibitionRoleIntro Show(Action onStart)
    {
        var go = new GameObject("ExhibitionRoleIntro", typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;   // 대기 화면 글자·전환 효과보다 위
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();

        var intro = go.AddComponent<ExhibitionRoleIntro>();
        intro.onStart = onStart;
        intro.Build((RectTransform)go.transform);
        return intro;
    }

    private static Sprite Load(string name)
    {
        var sp = Resources.Load<Sprite>("ExhibitionUI/" + name);
        if (sp == null) Debug.LogWarning($"[전시 모드] 그림을 찾지 못했어요: ExhibitionUI/{name}");
        return sp;
    }

    private void Build(RectTransform root)
    {
        chipOn = Load("chip_on"); chipWait = Load("chip_wait");
        btnOn = Load("btn_start_on"); btnOff = Load("btn_start_off");
        tipReady = Load("tip_ready"); tipWait = Load("tip_wait");

        // 배경 (무대 + 남색 + 제목·안내 글자가 들어간 그림). 16:9가 아니면 늘어나지 않고 양옆/위아래만 잘림
        var bg = NewImage(root, "Background", Load("intro_bg"), Vector2.zero, Vector2.zero);
        bg.rectTransform.anchorMin = Vector2.zero;
        bg.rectTransform.anchorMax = Vector2.one;
        bg.rectTransform.sizeDelta = Vector2.zero;
        var fit = bg.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = 16f / 9f;
        bg.raycastTarget = true;   // 뒤쪽 대기 화면을 누르지 못하게

        for (int i = 0; i < 4; i++)
        {
            // 카드 그림 440×640 (그림자 여백 포함, 카드 자체는 400×600)
            var card = NewImage(root, "Role_" + Keys[i], Load("role_" + Keys[i]), new Vector2(CardX[i], CardY), new Vector2(440, 640));
            chips[i] = NewImage(root, "Chip_" + Keys[i], chipWait, new Vector2(CardX[i], ChipY), new Vector2(320, 70));

            // 나타날 때 차례로 톡 튀어나오기
            card.transform.localScale = Vector3.one * 0.85f;
            card.transform.DOScale(1f, 0.45f).SetEase(Ease.OutBack).SetDelay(0.1f + i * 0.08f).SetLink(card.gameObject);
        }

        buttonImage = NewImage(root, "StartButton", btnOff, new Vector2(0, ButtonY), new Vector2(500, 125));   // 그림 560×140과 같은 비율
        buttonImage.raycastTarget = true;
        button = buttonImage.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(OnStartClicked);

        tipImage = NewImage(root, "Tip", tipWait, new Vector2(0, TipY), new Vector2(1500, 60));

        Refresh();
    }

    private static Image NewImage(RectTransform parent, string name, Sprite sprite, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        if (sprite == null) img.color = new Color(0, 0, 0, 0);
        return img;
    }

    void Update()
    {
        pollTimer -= Time.unscaledDeltaTime;
        if (pollTimer <= 0f)
        {
            pollTimer = 0.25f;
            Refresh();
        }

        // 기다리는 카드의 칩은 숨 쉬듯 깜빡, 준비되면 버튼이 살짝 커졌다 작아짐
        float t = Time.unscaledTime;
        for (int i = 0; i < 4; i++)
        {
            if (chips[i] != null && chips[i].sprite == chipWait)
                chips[i].color = new Color(1, 1, 1, 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(t * 2.2f)));
        }
        if (buttonImage != null && !started)   // 누른 뒤에는 눌림 효과가 끝까지 보이게
        {
            float s = ready ? 1f + 0.04f * Mathf.Sin(t * 4f) : 1f;
            buttonImage.transform.localScale = new Vector3(s, s, 1f);
        }
    }

    private void Refresh()
    {
        var connected = new HashSet<int>();
        var gm = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();
        if (gm != null)
            foreach (int n in gm.ExhibitionPlayerNumbers.Values) connected.Add(n);

        for (int i = 0; i < 4; i++)
        {
            bool ok = connected.Contains(i + 1);
            chips[i].sprite = ok ? chipOn : chipWait;
            if (ok) chips[i].color = Color.white;
        }

        bool allIn = connected.Contains(1) && connected.Contains(2) && connected.Contains(3) && connected.Contains(4);
#if UNITY_EDITOR
        // 에디터 테스트에서는 휴대폰 1대만으로도 시작할 수 있게 (4대를 띄우기 어려우므로)
        if (!allIn && connected.Count > 0) allIn = true;
#endif
        ready = allIn;
        if (started) return;
        button.interactable = ready;
        buttonImage.sprite = ready ? btnOn : btnOff;
        tipImage.sprite = ready ? tipReady : tipWait;
    }

    private void OnStartClicked()
    {
        if (!ready || started) return;
        started = true;
        button.interactable = false;
        buttonImage.transform.DOPunchScale(Vector3.one * 0.08f, 0.3f, 6, 0.8f).SetLink(buttonImage.gameObject);
        onStart?.Invoke();
    }
}
