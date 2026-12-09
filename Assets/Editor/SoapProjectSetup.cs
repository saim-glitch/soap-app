using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SoapStudio.EditorTools
{
    /// <summary>
    /// "Soap > Setup Project" prepares a fresh checkout: it creates the Universal
    /// Render Pipeline asset and renderer, creates the Boot scene with the one
    /// bootstrap object, sets the player settings for a portrait phone game and puts
    /// the game's shaders in the Always Included Shaders list. Safe to run again.
    /// </summary>
    public static class SoapProjectSetup
    {
        const string SettingsFolder = "Assets/Settings";
        const string ScenesFolder = "Assets/Scenes";
        const string PipelinePath = SettingsFolder + "/SoapURP.asset";
        const string RendererPath = SettingsFolder + "/SoapURP_Renderer.asset";
        const string ScenePath = ScenesFolder + "/Boot.unity";
        const string ProductName = "Soap Studio";
        const string CompanyName = "Soap Studio Team";
        const string BundleId = "com.soapstudio.game"; // working value: change before release

        static readonly string[] ShaderPaths =
        {
            "Assets/Resources/Shaders/SoapLit.shader",
            "Assets/Resources/Shaders/SoapFx.shader"
        };

        static bool restartNeeded;

        [MenuItem("Soap/Setup Project", priority = 0)]
        public static void SetupProject()
        {
            var report = new List<string>();
            restartNeeded = false;
            try
            {
                EnsureFolder(SettingsFolder);
                EnsureFolder(ScenesFolder);
                SetupRenderPipeline(report);
                SetupAlwaysIncludedShaders(report);
                SetupPlayerSettings(report);
                SetupScene(report);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[Soap Setup] Done.\n - " + string.Join("\n - ", report.ToArray()));
                EditorUtility.DisplayDialog("Soap Studio", restartNeeded
                    ? "Project setup finished.\n\nThe input setting was changed: close and reopen the editor, then open Assets/Scenes/Boot.unity and press Play.\nDetails are in the Console."
                    : "Project setup finished.\n\nOpen Assets/Scenes/Boot.unity and press Play.\nDetails are in the Console.", "OK");
            }
            catch (Exception e)
            {
                Debug.LogError("[Soap Setup] Failed: " + e);
                EditorUtility.DisplayDialog("Soap Studio", "Project setup hit an error. See the Console for details.\n\n" + e.Message, "OK");
            }
        }

        [MenuItem("Soap/Open Boot Scene", priority = 20)]
        public static void OpenBootScene()
        {
            if (!File.Exists(ScenePath)) { SetupProject(); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Soap/Delete Local Save", priority = 40)]
        public static void DeleteLocalSave()
        {
            new SaveSystem().DeleteAll();
            foreach (string extra in new[] { "cloud_mock.json", "analytics_log.jsonl" })
            {
                string path = Path.Combine(Application.persistentDataPath, extra);
                if (File.Exists(path)) File.Delete(path);
            }
            PlayerPrefs.DeleteAll();
            Debug.Log("[Soap] Local save, mock cloud save and analytics log deleted. The next Play starts as a first launch.");
        }

        [MenuItem("Soap/Show Save Folder", priority = 41)]
        public static void ShowSaveFolder() { EditorUtility.RevealInFinder(Application.persistentDataPath); }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ---- render pipeline ----------------------------------------------------

        static void SetupRenderPipeline(List<string> report)
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                ScriptableRendererData renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
                if (renderer == null) renderer = CreateRendererData();
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                pipeline.supportsHDR = false;
                pipeline.msaaSampleCount = 2;
                pipeline.renderScale = 1f;
                pipeline.shadowDistance = 14f;
                pipeline.mainLightShadowmapResolution = 1024;
                pipeline.useSRPBatcher = true;
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
                report.Add("Created " + PipelinePath + " and " + RendererPath);
            }
            else report.Add("Render pipeline asset already present");

            GraphicsSettings.defaultRenderPipeline = pipeline;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(current, false);
            report.Add("Assigned the pipeline in Graphics settings and every Quality level");
        }

        static ScriptableRendererData CreateRendererData()
        {
            // URP's own "create renderer" helper is internal. Use it when it is there,
            // because it also fills in the renderer's default resources.
            try
            {
                MethodInfo create = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset",
                    BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (create != null)
                {
                    ParameterInfo[] parameters = create.GetParameters();
                    var args = new object[parameters.Length];
                    for (int i = 0; i < parameters.Length; i++)
                    {
                        if (i == 0) args[i] = RendererPath;
                        else if (parameters[i].ParameterType == typeof(RendererType)) args[i] = RendererType.UniversalRenderer;
                        else if (parameters[i].ParameterType == typeof(bool)) args[i] = false; // path is the final path
                        else args[i] = parameters[i].HasDefaultValue ? parameters[i].DefaultValue : null;
                    }
                    var made = create.Invoke(null, args) as ScriptableRendererData;
                    if (made != null) return made;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Soap Setup] URP helper not usable, creating the renderer directly. " + e.Message);
            }
            var data = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(data, RendererPath);
            ResourceReloader.ReloadAllNullIn(data, UniversalRenderPipelineAsset.packagePath);
            EditorUtility.SetDirty(data);
            return data;
        }

        // ---- shaders ------------------------------------------------------------

        static void SetupAlwaysIncludedShaders(List<string> report)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (assets == null || assets.Length == 0) { report.Add("WARNING: could not open GraphicsSettings.asset"); return; }
            var settings = new SerializedObject(assets[0]);
            SerializedProperty list = settings.FindProperty("m_AlwaysIncludedShaders");
            if (list == null) { report.Add("WARNING: Always Included Shaders list not found"); return; }

            int added = 0;
            foreach (string path in ShaderPaths)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (shader == null) { report.Add("WARNING: shader missing at " + path); continue; }
                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) { present = true; break; }
                if (present) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
                added++;
            }
            // Every material is made in code, so no material asset in the build asks for GPU
            // instancing; keep the instancing variants or the cube bar would not draw on phones.
            SerializedProperty instancing = settings.FindProperty("m_InstancingStripping");
            if (instancing != null) { instancing.intValue = 2; report.Add("Instancing Variants set to Keep All"); } // 2 = Keep All
            else report.Add("WARNING: set Project Settings > Graphics > Instancing Variants to Keep All by hand");
            settings.ApplyModifiedPropertiesWithoutUndo();
            report.Add(added > 0 ? "Added " + added + " shader(s) to Always Included Shaders" : "Always Included Shaders already up to date");
        }

        // ---- player settings ------------------------------------------------------

        static void SetupPlayerSettings(List<string> report)
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.colorSpace = ColorSpace.Linear;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            // Android: IL2CPP, 64 bit ARM. API 26 is the first with VibrationEffect.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);

            // iOS: IL2CPP is the only backend. Core Haptics needs iOS 13; Unity 6.3 itself needs iOS 15.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.iOS.requiresFullScreen = true;

            report.Add("Player settings: portrait, Linear colour, IL2CPP, ARM64, Android API 26+, iOS 15+");
            SetupInputHandling(report);
        }

        /// <summary>
        /// The game reads touches through the built in Input Manager. A project made from
        /// a template can have it switched off ("Input System Package (New)" only), which
        /// would throw on every frame, so switch it back on here.
        /// </summary>
        static void SetupInputHandling(List<string> report)
        {
            const int Old = 0, Both = 2;
            try
            {
                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
                if (assets == null || assets.Length == 0) { report.Add("WARNING: could not open ProjectSettings.asset to check Active Input Handling"); return; }
                var settings = new SerializedObject(assets[0]);
                SerializedProperty handler = settings.FindProperty("activeInputHandler");
                if (handler == null) { report.Add("WARNING: Active Input Handling not found. Set it to 'Input Manager (Old)' or 'Both' in Player settings"); return; }
                if (handler.intValue == Old || handler.intValue == Both) { report.Add("Active Input Handling already includes the Input Manager"); return; }
                bool hasInputSystemPackage = Type.GetType("UnityEngine.InputSystem.InputSystem, Unity.InputSystem") != null;
                handler.intValue = hasInputSystemPackage ? Both : Old;
                settings.ApplyModifiedPropertiesWithoutUndo();
                restartNeeded = true;
                report.Add("Active Input Handling switched to include the Input Manager. RESTART THE EDITOR for this to take effect");
            }
            catch (Exception e)
            {
                report.Add("WARNING: could not check Active Input Handling (" + e.Message + "). Set it to 'Input Manager (Old)' or 'Both' in Player settings");
            }
        }

        // ---- scene --------------------------------------------------------------

        static void SetupScene(List<string> report)
        {
            if (!File.Exists(ScenePath))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    report.Add("Scene creation skipped: the open scene has unsaved changes");
                    return;
                }
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var bootstrap = new GameObject("Bootstrap");
                bootstrap.AddComponent<GameBootstrap>();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                report.Add("Created " + ScenePath + " with one Bootstrap object");
            }
            else report.Add("Boot scene already present");

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            report.Add("Boot scene is the only scene in Build Settings");
        }
    }

    /// <summary>Reminds the developer to run the setup once on a fresh checkout.</summary>
    [InitializeOnLoad]
    static class SoapSetupReminder
    {
        static SoapSetupReminder()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists("Assets/Scenes/Boot.unity"))
                    Debug.LogWarning("[Soap Studio] First time here? Run the menu item  Soap > Setup Project  to create the Boot scene and project settings.");
            };
        }
    }
}
