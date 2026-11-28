using FishNet.Transporting.Tugboat;
using UnityEngine;

public class NetworkSetup : MonoBehaviour
{
    void Awake()
    {
        var tugboat = GetComponent<Tugboat>();
        if (tugboat != null)
        {
            // 휴대폰이 20초 동안 응답이 없을 때 끊음 (5초는 잠깐 끊김에도 쫓겨나서 늘림)
            tugboat.SetTimeout(20, true);

            // [전시 모드] 같은 PC 안의 휴대폰 창만 연결 (Assets/Exhibition/Scripts/ExhibitionPC.cs)
            if (ExhibitionMode.IsOn) ExhibitionPC.BindLocalOnly(tugboat);
        }
    }
}


