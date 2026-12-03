using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class HorizonTutorial01Build
{
    public static void Build()
    {
        string[] scenes = new[]
        {
            "Assets/Scenes/Pre_Menu_Intro.unity",
            "Assets/Scenes/Menu_Title.unity",
            "Assets/Scenes/Opening_Sequence.unity",
            "Assets/Scenes/Data/Knight_Pickup.unity",
            "Assets/Scenes/Tutorial_01.unity"
        };
        foreach (string s in scenes)
        {
            if (!File.Exists(Path.GetFullPath(s)))
                throw new Exception("Missing original scene: " + s);
        }

        // Exclude Windows-only store SDK DLLs from WebGL if present
        foreach (string dll in new[] { "Assets/Plugins/GalaxyCSharp.dll", "Assets/Plugins/XGamingRuntime.dll" })
        {
            var importer = AssetImporter.GetAtPath(dll) as PluginImporter;
            if (importer != null)
            {
                importer.SetCompatibleWithPlatform(BuildTarget.WebGL, false);
                importer.SaveAndReimport();
            }
        }

        string outDir = Environment.GetEnvironmentVariable("HORIZON_WEBGL_OUT");
        if (string.IsNullOrEmpty(outDir) || Directory.Exists(outDir) || File.Exists(outDir))
            throw new IOException("HORIZON_WEBGL_OUT must name a new directory.");
        Directory.CreateDirectory(outDir);

        string defines = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL);
        if (string.IsNullOrEmpty(defines)) defines = "CUPHEAD_STATIC";
        else if (!defines.Contains("CUPHEAD_STATIC")) defines += ";CUPHEAD_STATIC";
        PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL, defines);

        PlayerSettings.WebGL.template = "APPLICATION:Default";
        PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.decompressionFallback = false;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
        PlayerSettings.WebGL.dataCaching = false;
        PlayerSettings.WebGL.memorySize = 512;
        PlayerSettings.stripEngineCode = true;

        var opts = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("HORIZON_TUTORIAL01_RESULT=" + report.summary.result +
                  " errors=" + report.summary.totalErrors +
                  " warnings=" + report.summary.totalWarnings +
                  " bytes=" + report.summary.totalSize +
                  " time=" + report.summary.totalTime);

        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception("Tutorial_01 WebGL build failed: " + report.summary.result);
    }
}
