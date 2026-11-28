using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;


public class MobileJobSelect : MonoBehaviour
{
    public static MobileJobSelect Instance;

    // ──────────────────────────────────────
    // 상태 텍스트
    // ──────────────────────────────────────
    [Header("상태 텍스트")]
    public TextMeshProUGUI statusText;

    // ──────────────────────────────────────
    // 2인용 JobGrid
    // ──────────────────────────────────────
    [Header("2인용")]
    public GameObject jobGrid2;
    public Button jobCard2_1;
    public Button jobCard2_2;

    // ──────────────────────────────────────
    // 3인용 JobGrid
    // ──────────────────────────────────────
    [Header("3인용")]
    public GameObject jobGrid3;
    public Button jobCard3_1;
    public Button jobCard3_2;
    public Button jobCard3_3;

    // ──────────────────────────────────────
    // 4인용 JobGrid
    // ──────────────────────────────────────
    [Header("4인용")]
    public GameObject jobGrid4;
    public Button jobCard4_1;
    public Button jobCard4_2;
    public Button jobCard4_3;
    public Button jobCard4_4;

    // ──────────────────────────────────────
    // 팝업
    // ──────────────────────────────────────
    [Header("직업 팝업")]
    public GameObject jobPopup;
    public RawImage popupJobImage;
    public TextMeshProUGUI popupJobName;
    public TextMeshProUGUI popupJobDesc;
    public Button selectButton;
    public Button closeButton; 

    // ──────────────────────────────────────
    // 직업 데이터
    // ──────────────────────────────────────
    private string selectedJob = "";
    private string pendingJob = "";
    private bool isLocked = true;

    private string[] jobs2 = { "수사관1", "수사관2" };
    private string[] jobs3 = { "수사관1", "수사관2", "수사관3" };
    private string[] jobs4 = { "현장감식관", "CCTV분석관", "목격자조사관", "사이버수사관" };

    // 2인: 수사관1 = 현장·CCTV 카드, 수사관2 = 목격자·사이버 카드 (NFCManager 허용 규칙과 같게)
    private string[] desc2 = {
        "현장 지문과 CCTV 영상을 분석해요",
        "목격자 진술과 디지털 증거를 분석해요"
    };
    // 3인: 각자 카드 1장 + 사이버 카드는 모두 함께 사용
    private string[] desc3 = {
        "현장 지문과 디지털 증거를 분석해요",
        "CCTV 영상과 디지털 증거를 분석해요",
        "목격자 진술과 디지털 증거를 분석해요"
    };
    private string[] desc4 = {
        "지문을 채취해 AFIS로 주인을 찾아요",   // 한 줄(600px)에 들어가도록 줄임
        "CCTV로 용의자의 동선을 추적해요",
        "목격자 진술에서 모순을 찾아요",
        "지워진 파일을 복원해 증거를 찾아요"
    };

    private string[] images2 = { "Jobs/수사관1_2인", "Jobs/수사관2_2인" };   // 2인용 그림: 현장+CCTV / 목격자+사이버
    private string[] images3 = { "Jobs/수사관1", "Jobs/수사관2", "Jobs/수사관3" };
    private string[] images4 = { "Jobs/현장감식관", "Jobs/CCTV분석관", "Jobs/목격자조사관", "Jobs/사이버수사관" };

    void Awake()
    {
        if (Instance == null) Instance = this;
    }

    // 씬을 떠나면 비워 둠 (다른 씬에서 사라진 화면을 건드리지 않도록)
    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // 인원 수에 맞는 카드 묶음만 보이게 (씬을 다시 불러오지 않고 바꿀 때도 사용)
    public void ApplyMaxPlayers(int maxPlayers)
    {
        jobGrid2.SetActive(maxPlayers == 2);
        jobGrid3.SetActive(maxPlayers == 3);
        jobGrid4.SetActive(maxPlayers == 4);
    }

    void Start()
    {
        jobPopup.SetActive(false);
        statusText.text = "PC 화면에서 오프닝이 진행 중이에요.\n잠시만 기다려 주세요!";

        ApplyMaxPlayers(DataManager.Instance.MaxPlayers);

        jobCard2_1.onClick.AddListener(() => OnJobCardClicked(jobs2[0], desc2[0], images2[0]));
        jobCard2_2.onClick.AddListener(() => OnJobCardClicked(jobs2[1], desc2[1], images2[1]));

        jobCard3_1.onClick.AddListener(() => OnJobCardClicked(jobs3[0], desc3[0], images3[0]));
        jobCard3_2.onClick.AddListener(() => OnJobCardClicked(jobs3[1], desc3[1], images3[1]));
        jobCard3_3.onClick.AddListener(() => OnJobCardClicked(jobs3[2], desc3[2], images3[2]));

        jobCard4_1.onClick.AddListener(() => OnJobCardClicked(jobs4[0], desc4[0], images4[0]));
        jobCard4_2.onClick.AddListener(() => OnJobCardClicked(jobs4[1], desc4[1], images4[1]));
        jobCard4_3.onClick.AddListener(() => OnJobCardClicked(jobs4[2], desc4[2], images4[2]));
        jobCard4_4.onClick.AddListener(() => OnJobCardClicked(jobs4[3], desc4[3], images4[3]));

        selectButton.onClick.AddListener(OnSelectClicked);

        closeButton.onClick.AddListener(() =>
        {
            jobPopup.SetActive(false);
            pendingJob = "";
        });

        StartCoroutine(RequestStatusWhenReady());
    }

    // 다시 연결한 직후에는 GameManager가 아직 준비 중일 수 있어서, 준비될 때까지 기다렸다가 상태를 요청 (M-64)
    System.Collections.IEnumerator RequestStatusWhenReady()
    {
        float waited = 0f;
        while (waited < 10f)
        {
            var gm = FindFirstObjectByType<GameManager>();
            if (gm != null && gm.IsClientInitialized)
            {
                gm.RequestJobStatusServerRpc();
                yield break;
            }
            waited += 0.25f;
            yield return new WaitForSeconds(0.25f);
        }
        Debug.LogWarning("[JobSelect] GameManager 준비를 기다리다 시간이 지남");
    }

    void OnJobCardClicked(string jobName, string desc, string imagePath)
    {
        if (isLocked)
        {
            statusText.text = "PC 화면에서 오프닝이 진행 중이에요.\n잠시만 기다려 주세요!";
            return;
        }

        if (selectedJob != "") return;

        pendingJob = jobName;

        popupJobName.text = jobName;
        popupJobDesc.text = desc;

        Texture2D tex = Resources.Load<Texture2D>(imagePath);
        if (tex != null && popupJobImage != null)
            popupJobImage.texture = tex;

        jobPopup.SetActive(true);
    }

    void OnSelectClicked()
    {
        if (pendingJob == "") return;

        jobPopup.SetActive(false);
        statusText.text = $"{pendingJob} 선택 중...";

        var gm = FindFirstObjectByType<GameManager>();
        if (gm != null)
            gm.SelectJobServerRpc(pendingJob);
        else
            statusText.text = "연결이 끊겼어요. 다시 시도해 주세요.";
    }

    public void UnlockJobSelect()
    {
        if (!isLocked) return;   // 이미 열렸으면 카드 애니메이션을 다시 틀지 않음
        isLocked = false;

        // [전시 모드] 휴대폰 번호대로 직업 자동 선택 (Assets/Exhibition/Scripts/ExhibitionPhone.cs)
        if (ExhibitionMode.IsOn) { ExhibitionPhone.AutoPickJob(); return; }
        statusText.text = "직업을 하나 골라 주세요!";
        DOTween.Restart("cardDrop");
    }

    public void OnJobConfirmed(string jobName)
    {
        selectedJob = jobName;
        statusText.text = $"{jobName} 선택 완료!";
        DataManager.Instance.SelectedJob = jobName;
        SceneTransition.Load("Mobile_LobbyScene");
    }

    public void OnJobRejected(string jobName)
    {
        // [전시 모드] 다시 연결했을 때 예전 연결이 아직 직업을 잡고 있으면 잠시 뒤 다시 고름
        if (ExhibitionMode.IsOn) { ExhibitionPhone.RetryPickLater(); return; }

        jobPopup.SetActive(false);
        pendingJob = "";
        // 안내는 화면 아래 말풍선으로 (가운데 글자는 카드와 가까워서)
        statusText.text = "직업을 하나 골라 주세요!";
        MobileSession.ShowToast($"{jobName}은(는) 이미 선택됐어요.\n다른 직업을 골라 주세요.");
    }

    public void OnJobStatusUpdated(string jobName, bool isTaken)
    {
        int max = DataManager.Instance.MaxPlayers;
        Button btn = null;

        if (max == 2)
        {
            if (jobName == jobs2[0]) btn = jobCard2_1;
            else if (jobName == jobs2[1]) btn = jobCard2_2;
        }
        else if (max == 3)
        {
            if (jobName == jobs3[0]) btn = jobCard3_1;
            else if (jobName == jobs3[1]) btn = jobCard3_2;
            else if (jobName == jobs3[2]) btn = jobCard3_3;
        }
        else
        {
            if (jobName == jobs4[0]) btn = jobCard4_1;
            else if (jobName == jobs4[1]) btn = jobCard4_2;
            else if (jobName == jobs4[2]) btn = jobCard4_3;
            else if (jobName == jobs4[3]) btn = jobCard4_4;
        }

        if (btn != null)
            btn.interactable = !isTaken;
    }
}