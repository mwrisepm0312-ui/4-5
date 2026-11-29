using DG.Tweening;
using FishNet;
using FishNet.Connection;
using FishNet.Transporting.Tugboat;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class WaitingSceneUI : MonoBehaviour
{
    [Header("UI")]
    public TextMeshProUGUI ipText;
    public TextMeshProUGUI connectedText;
    public TextMeshProUGUI statusText;

    private int connectedCount = 0;
    private int maxPlayers = 0;

    void Start()
    {
        ipText.text = $"IP: {GetLocalIP()}";

        var tugboat = InstanceFinder.NetworkManager.GetComponent<Tugboat>();
        if (tugboat != null)
            maxPlayers = tugboat.GetMaximumClients() - 1;

        if (InstanceFinder.ServerManager != null)
        {
            connectedCount = Mathf.Max(0, InstanceFinder.ServerManager.Clients.Count - 1);
            InstanceFinder.ServerManager.OnRemoteConnectionState += OnClientConnected;
        }

        UpdateUI();

        // [전시 모드] 역할 안내 화면을 덮고, [수사 시작!]을 눌러야 오프닝 시작 (Assets/Exhibition)
        if (ExhibitionMode.IsOn)
            ExhibitionRoleIntro.Show(() => StartCoroutine(LoadOpening()));
    }

    void OnClientConnected(NetworkConnection conn,
        FishNet.Transporting.RemoteConnectionStateArgs args)
    {
        if (conn.ClientId == 0) return;

        if (args.ConnectionState == FishNet.Transporting.RemoteConnectionState.Started)
        {
            connectedCount++;
            UpdateUI();
            DOTween.Restart("countPunch");

            StartCoroutine(LoadJobSelectScene(conn));

            if (connectedCount >= maxPlayers && !ExhibitionMode.IsOn)   // [전시 모드]는 역할 안내의 [수사 시작!]으로
                StartCoroutine(LoadOpening());
        }
        else if (args.ConnectionState == FishNet.Transporting.RemoteConnectionState.Stopped)
        {
            connectedCount = Mathf.Max(0, connectedCount - 1);
            UpdateUI();

            var gm = FindFirstObjectByType<GameManager>();
            gm?.OnClientDisconnected(conn.ClientId);
        }
    }

    IEnumerator LoadJobSelectScene(NetworkConnection conn)
    {
        yield return new WaitForSeconds(0.5f);
        var gm = FindFirstObjectByType<GameManager>();
        gm?.SetMaxPlayersAndLoadSceneForConnServerRpc(maxPlayers, conn.ClientId);
    }

    IEnumerator LoadOpening()
    {
        DOTween.Pause("statusFade");        // ← Fade Loop 멈추기
        statusText.DOFade(1f, 0.2f);        // ← 알파 원복
        statusText.text = "모두 연결됐어요! 곧 시작해요";
        yield return new WaitForSeconds(1.0f);

        var gm2 = FindFirstObjectByType<GameManager>();
        gm2?.LoadJobSelectSceneServerRpc();

        SceneTransition.Load("OpeningScene");
    }

    void UpdateUI()
    {
        connectedText.text = $"연결된 휴대폰  {connectedCount} / {maxPlayers}";
        statusText.text = connectedCount < maxPlayers
            ? "휴대폰에서 [연결]을 눌러 주세요"
            : "모두 연결됐어요!";
    }

    string GetLocalIP()
    {
        // 192.168 / 10 / 172.16~31 공유기 주소를 모두 찾음
        return LanAddress.GetLocalIP() ?? "IP 없음";
    }

    void OnDestroy()
    {
        DOTween.Kill("statusFade");  // ← 추가
        DOTween.Kill("countPunch");  // ← 추가

        if (InstanceFinder.ServerManager != null)
            InstanceFinder.ServerManager.OnRemoteConnectionState -= OnClientConnected;
    }
}