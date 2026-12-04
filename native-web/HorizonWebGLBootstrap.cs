using UnityEngine;
using UnityEngine.SceneManagement;

public static class HorizonWebGLBootstrap
{
    private static bool registered;

#if UNITY_WEBGL && !UNITY_EDITOR
    private delegate void SaveSyncCallback(int success);

    private static readonly System.Collections.Generic.Queue<System.Action> SaveOperations =
        new System.Collections.Generic.Queue<System.Action>();
    private static readonly SaveSyncCallback SyncCompleted = OnSaveSyncCompleted;
    private static System.Action<bool> finishSave;

    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern void Horizon_SyncSaveSlots(SaveSyncCallback callback);

    public static void PersistSaveSlot(System.Func<bool> change, System.Action<bool> callback)
    {
        SaveOperations.Enqueue(() =>
        {
            finishSave = callback ?? (_ => { });
            try
            {
                if (change())
                {
                    Horizon_SyncSaveSlots(SyncCompleted);
                    return;
                }
            }
            catch (System.Exception error)
            {
                Debug.LogException(error);
            }
            OnSaveSyncCompleted(0);
        });
        if (finishSave == null) SaveOperations.Dequeue()();
    }

    [AOT.MonoPInvokeCallback(typeof(SaveSyncCallback))]
    private static void OnSaveSyncCompleted(int success)
    {
        CoreLoop.InvokeNext(() =>
        {
            var callback = finishSave;
            try
            {
                callback(success != 0);
            }
            finally
            {
                finishSave = null;
                if (SaveOperations.Count > 0) SaveOperations.Dequeue()();
            }
        });
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        EnsurePlayMakerUnity2D();
        if (!registered)
        {
            registered = true;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsurePlayMakerUnity2D();
        Debug.Log("HORIZON_SCENE_LOADED=" + scene.name + " mode=" + mode);
    }

    public static void EnsurePlayMakerUnity2D()
    {
        if (PlayMakerUnity2d.isAvailable()) return;

        var name = PlayMakerUnity2d.PlayMakerUnity2dProxyName;
        var prefab = Resources.Load<GameObject>(name);
        if (prefab == null ||
            prefab.GetComponent<PlayMakerUnity2d>() == null ||
            prefab.GetComponent<PlayMakerFSM>() == null)
        {
            Debug.LogError("The PlayMaker Unity 2D resource lacks its event proxy.");
            return;
        }
        var instance = Object.Instantiate(prefab);
        instance.name = name;
        Object.DontDestroyOnLoad(instance);
    }
}
