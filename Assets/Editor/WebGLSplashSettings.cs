using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

// The MaslowGames HTML loader already displays the Unity credit.
internal sealed class WebGLSplashSettings : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    const string RestoreKey = "ClimbUp.RestoreUnitySplash";
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.WebGL ||
            PlayerSettings.WebGL.template != "PROJECT:MaslowGames" ||
            !PlayerSettings.SplashScreen.show) return;

        SessionState.SetBool(RestoreKey, true);
        PlayerSettings.SplashScreen.show = false;
        EditorApplication.update += RestoreAfterBuild;
    }

    public void OnPostprocessBuild(BuildReport report) => Restore();

    // Failed builds can skip OnPostprocessBuild.
    [InitializeOnLoadMethod]
    static void ResumeRestore()
    {
        if (SessionState.GetBool(RestoreKey, false))
            EditorApplication.update += RestoreAfterBuild;
    }

    static void RestoreAfterBuild()
    {
        if (!BuildPipeline.isBuildingPlayer) Restore();
    }

    static void Restore()
    {
        EditorApplication.update -= RestoreAfterBuild;
        if (!SessionState.GetBool(RestoreKey, false)) return;
        PlayerSettings.SplashScreen.show = true;
        SessionState.EraseBool(RestoreKey);
    }
}
