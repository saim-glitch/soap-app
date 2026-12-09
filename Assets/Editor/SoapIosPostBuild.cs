#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace SoapStudio.EditorTools
{
    /// <summary>Links CoreHaptics into the Xcode project (needed by SoapHapticsBridge.mm).</summary>
    public static class SoapIosPostBuild
    {
        [PostProcessBuild(100)]
        public static void OnPostProcessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromString(File.ReadAllText(projectPath));
            string framework = project.GetUnityFrameworkTargetGuid();
            // Weak link, so the app still starts on a device without Core Haptics.
            project.AddFrameworkToProject(framework, "CoreHaptics.framework", true);
            File.WriteAllText(projectPath, project.WriteToString());
        }
    }
}
#endif
