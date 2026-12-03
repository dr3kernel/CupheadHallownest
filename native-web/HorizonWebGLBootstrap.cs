using UnityEngine;
using UnityEngine.SceneManagement;

public static class HorizonWebGLBootstrap
{
    private static bool registered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        EnsurePlayMakerUnity2D();
        if (!registered)
        {
            registered = true;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => EnsurePlayMakerUnity2D();
        }
    }

    private static void EnsurePlayMakerUnity2D()
    {
        if (GameObject.Find("PlayMaker Unity 2D") != null) return;
        var prefab = Resources.Load<GameObject>("PlayMaker Unity 2D");
        if (prefab != null)
        {
            var inst = Object.Instantiate(prefab);
            inst.name = "PlayMaker Unity 2D";
            Object.DontDestroyOnLoad(inst);
        }
    }
}
