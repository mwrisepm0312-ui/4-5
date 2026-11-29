using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// ─────────────────────────────────────────────
// [전시 모드] 시작 화면 [게임 종료] → "게임을 종료 하시겠습니까?" 확인 창 (PC)
//
//  - [끝내기]  → ExhibitionPC.QuitAll() : 실행기에 종료 신호(system\stop.flag)를 남기고 PC 프로그램 종료
//               → 실행기(안내판)가 휴대폰 4개와 안내판까지 모두 끔
//  - [취소]    → 창 닫기
//  - 아이들이 실수로 눌러 전시가 꺼지지 않도록 한 번 더 확인
//  - 글자는 그림(Resources/ExhibitionUI/quit_*.png)에 들어 있어 폰트 고정과 무관
//  - 씬은 고치지 않고 코드로 만듦
// ─────────────────────────────────────────────
public class ExhibitionQuitDialog : MonoBehaviour
{
    private static ExhibitionQuitDialog current;

    public static void Show()
    {
        if (current != null) return;

        var go = new GameObject("ExhibitionQuitDialog", typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();

        current = go.AddComponent<ExhibitionQuitDialog>();
        current.Build((RectTransform)go.transform);
    }

    private void Build(RectTransform root)
    {
        // 뒤를 어둡게 + 뒤쪽 버튼을 누르지 못하게
        var dim = NewImage(root, "Dim", null, Vector2.zero, Vector2.zero);
        dim.rectTransform.anchorMin = Vector2.zero;
        dim.rectTransform.anchorMax = Vector2.one;
        dim.color = new Color(0f, 0f, 0f, 0.6f);
        dim.raycastTarget = true;

        var panel = NewImage(root, "Panel", Load("quit_panel"), new Vector2(0f, 30f), new Vector2(880f, 440f));
        var yes = NewButton(root, "QuitButton", Load("quit_yes"), new Vector2(-170f, -110f), QuitNow);
        var no = NewButton(root, "CancelButton", Load("quit_no"), new Vector2(170f, -110f), Close);

        // 톡 튀어나오기
        foreach (var t in new Transform[] { panel.transform, yes.transform, no.transform })
        {
            t.localScale = Vector3.one * 0.85f;
            t.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetLink(t.gameObject);
        }
    }

    private static Sprite Load(string name)
    {
        var sp = Resources.Load<Sprite>("ExhibitionUI/" + name);
        if (sp == null) Debug.LogWarning($"[전시 모드] 그림을 찾지 못했어요: ExhibitionUI/{name}");
        return sp;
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
        return img;
    }

    private static Image NewButton(RectTransform parent, string name, Sprite sprite, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        var img = NewImage(parent, name, sprite, pos, new Vector2(300f, 110f));
        img.raycastTarget = true;
        var btn = img.gameObject.AddComponent<Button>();
        var colors = btn.colors;
        colors.highlightedColor = new Color(1f, 0.95f, 0.85f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);
        return img;
    }

    private void QuitNow()
    {
        ExhibitionPC.QuitAll();
    }

    private void Close()
    {
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }
}
