using System;
using System.IO;
using System.Linq;
using AmpPortableDataViz.Presentation.Visualization;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RayNeoScoreTrialBuild
{
    private const string HeadsetScene = "Assets/Scenes/ampPortable_xrGlassesDemo.unity";
    private const string PreviewScene = "Assets/Scenes/RayNeoScoreTrialPreview.unity";
    private const string BoardPrefab = "Assets/Prefabs/ImageBoard.prefab";
    private const string TrialShader = "Assets/Shaders/RayNeoScoreTrial.shader";

    [MenuItem("AMPLIFY/RayNeo Trial/Open Desktop Preview")]
    public static void OpenDesktopPreview()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(PreviewScene) != null)
        {
            EditorSceneManager.OpenScene(PreviewScene);
            return;
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var board = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BoardPrefab), scene);
        Configure(board.GetComponentInChildren<RuntimePngLoader>(true));
        var camera = new GameObject("Score Trial Camera", typeof(Camera)).GetComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -2);
        camera.orthographic = true;
        camera.orthographicSize = 0.68f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.04f, 0.048f, 0.065f);
        EditorSceneManager.SaveScene(scene, PreviewScene);
    }

    public static void Build()
    {
        string apk = Environment.GetEnvironmentVariable("AMPLIFY_TRIAL_APK");
        if (string.IsNullOrWhiteSpace(apk))
            throw new BuildFailedException("Set AMPLIFY_TRIAL_APK to an unused APK output path.");
        apk = Path.GetFullPath(apk);
        if (File.Exists(apk))
            throw new BuildFailedException("Choose a new APK path to keep the previous build.");
        Directory.CreateDirectory(Path.GetDirectoryName(apk));

        string folderGuid = AssetDatabase.CreateFolder("Assets", "RayNeoScoreTrialBuild");
        string folder = AssetDatabase.GUIDToAssetPath(folderGuid);
        if (string.IsNullOrEmpty(folder))
            throw new BuildFailedException("Could not create a temporary scene folder.");

        string path = folder + "/RayNeoScoreTrial.unity";
        var android = NamedBuildTarget.Android;
        string originalId = PlayerSettings.GetApplicationIdentifier(android);
        InsecureHttpOption originalHttp = PlayerSettings.insecureHttpOption;
        string originalName = PlayerSettings.productName;
        bool originalBundle = EditorUserBuildSettings.buildAppBundle;
        bool originalExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
        Scene trial = default;
        try
        {
            if (!AssetDatabase.CopyAsset(HeadsetScene, path))
                throw new BuildFailedException("Could not copy the RayNeo viewer scene.");
            trial = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var loader = trial.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<RuntimePngLoader>(true))
                .Single(candidate => candidate.meshRenderer != null && candidate.gameObject.name == "ImageBoard");
            Configure(loader);
            EditorSceneManager.SaveScene(trial);
            EditorSceneManager.CloseScene(trial, true);

            PlayerSettings.SetApplicationIdentifier(android, "com.TUS.RayNeoScoreTrial");
            PlayerSettings.productName = "RayNeo Score Trial";
            PlayerSettings.insecureHttpOption = InsecureHttpOption.DevelopmentOnly;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { path },
                locationPathName = apk,
                target = BuildTarget.Android,
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"RayNeo trial build {report.summary.result} ({report.summary.totalErrors} errors).");
        }
        finally
        {
            PlayerSettings.SetApplicationIdentifier(android, originalId);
            PlayerSettings.productName = originalName;
            PlayerSettings.insecureHttpOption = originalHttp;
            EditorUserBuildSettings.buildAppBundle = originalBundle;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = originalExport;
            if (trial.IsValid() && trial.isLoaded)
                EditorSceneManager.CloseScene(trial, true);
            AssetDatabase.DeleteAsset(folder);
            AssetDatabase.SaveAssets();
        }
    }

    private static void Configure(RuntimePngLoader loader)
    {
        if (loader == null || loader.meshRenderer == null)
            throw new BuildFailedException("The score board has no mesh renderer.");
        // The trial component owns texture lifetime and checks the revision before showing a PNG.
        loader.enabled = false;
        var view = new SerializedObject(loader.gameObject.AddComponent<RayNeoScoreTrialView>());
        view.FindProperty("scoreBoard").objectReferenceValue = loader.meshRenderer;
        view.FindProperty("scoreShader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Shader>(TrialShader);
        view.ApplyModifiedPropertiesWithoutUndo();
    }
}
