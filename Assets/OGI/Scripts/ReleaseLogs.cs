using UnityEngine;

/// <summary>Son oyuncu build'inde Debug.Log yazılmasın (130+ log takılma yapıyordu). Development Build'de açık kalır.</summary>
static class ReleaseLogs
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init() => Debug.unityLogger.filterLogType = Debug.isDebugBuild ? LogType.Log : LogType.Error;
}
