using UnityEditor;
using UnityEditor.Build.Reporting;
using System.Linq;
public static class CrazyRunBuild
{
    public static void Web()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var report = BuildPipeline.BuildPlayer(scenes, "Builds/Preview", BuildTarget.WebGL, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Web build failed");
    }
}
