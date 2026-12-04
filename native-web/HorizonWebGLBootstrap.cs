using UnityEngine;
using UnityEngine.SceneManagement;

public static class HorizonWebGLBootstrap
{
    private static bool registered;

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal", EntryPoint = "JS_FileSystem_Sync")]
    public static extern void SyncSaveSlots();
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
