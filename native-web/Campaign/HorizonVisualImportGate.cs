using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

// Copy into the disposable project's Assets/Editor for a shader-only WebGL check.
public static class HorizonVisualImportGate
{
    public static void Verify()
    {
        string project = Directory.GetParent(Application.dataPath).FullName;
        string run = Directory.GetParent(project).FullName;
        if (Path.GetFileName(project) != "Project" || Path.GetFileName(run) != "recovery-06" ||
            !File.Exists(Path.Combine(run, "structural-preflight.json")) ||
            !File.Exists(Path.Combine(run, "visual-gate.json")) ||
            Application.unityVersion != "2020.2.2f1" || EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            throw new InvalidOperationException("Expected the staged recovery-06 copy with WebGL selected.");

        var paths = Directory.EnumerateFiles(Application.dataPath, "*.shader", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains("//HorizonVisualRecovery:"))
            .Select(path => "Assets/" + path.Substring(Application.dataPath.Length + 1).Replace('\\', '/'))
            .OrderBy(path => path, StringComparer.Ordinal).ToArray();
        if (paths.Length != 33)
            throw new InvalidOperationException("Expected 33 recovered shaders for directed validation.");

        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 });
        if (!PlayerSettings.GetGraphicsAPIs(BuildTarget.WebGL).SequenceEqual(new[] { GraphicsDeviceType.OpenGLES3 }))
            throw new InvalidOperationException("WebGL GLES3 graphics API could not be selected.");

        foreach (string path in paths)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (!shader) throw new InvalidOperationException("Shader import failed: " + path);
            RequireNoCompilerErrors(shader);
        }

        string output = Path.Combine(run, "gles3-shader-gate");
        Directory.CreateDirectory(output);
        var request = new AssetBundleBuild { assetBundleName = "recovery-shaders", assetNames = paths };
        var manifest = BuildPipeline.BuildAssetBundles(output, new[] { request },
            BuildAssetBundleOptions.StrictMode | BuildAssetBundleOptions.ForceRebuildAssetBundle, BuildTarget.WebGL);
        if (!manifest || !File.Exists(Path.Combine(output, request.assetBundleName)))
            throw new InvalidOperationException("The directed WebGL shader bundle did not compile.");

        foreach (string path in paths)
            RequireNoCompilerErrors(AssetDatabase.LoadAssetAtPath<Shader>(path));

        AssetDatabase.SaveAssets();
        File.WriteAllText(Path.Combine(output, "gate.txt"), "GLES3x | 33 shaders | strict WebGL AssetBundle\n");
        Debug.Log("HORIZON_GLES3_SHADER_GATE=33");
    }

    private static void RequireNoCompilerErrors(Shader shader)
    {
        foreach (var message in ShaderUtil.GetShaderMessages(shader))
        {
            if (message.severity == ShaderCompilerMessageSeverity.Error)
                throw new InvalidOperationException(shader.name + ": " + message.message);
        }
    }
}
