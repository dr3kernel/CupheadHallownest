using UnityEngine;

public static class HorizonWebGLBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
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
