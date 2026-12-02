using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HorizonSmokeBuild
{
    public static void Build()
    {
        string scenePath = "Assets/SmokeScene.unity";
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "HorizonSmokeCube";
        EditorSceneManager.SaveScene(scene, scenePath);

        string outDir = Path.GetFullPath("Build/WebGL");
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        Directory.CreateDirectory(outDir);

        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.decompressionFallback = false;

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = outDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(opts);
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new Exception("Smoke WebGL build failed: " + report.summary.result);
        }
        Debug.Log("HORIZON_SMOKE_WEBGL_OK output=" + outDir + " bytes=" + report.summary.totalSize);
    }
}
