using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeonMindLab.EditorTools
{
    /// <summary>
    /// Editor helpers: one-click scene + URP setup and Windows build.
    /// Menu: Brain Blocks > Create Main Scene / Setup URP / Build Windows EXE
    /// </summary>
    public static class NeonMindLabEditor
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Brain Blocks/Create Main Scene")]
        public static void CreateMainScene()
        {
            PlayerSettings.productName = "Brain Blocks";
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bootstrap = new GameObject("NeonMindLab");
            bootstrap.AddComponent<GameBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.Refresh();
            Debug.Log("[NeonMindLab] Scene created at " + ScenePath + " and added to Build Settings.");
            EditorUtility.DisplayDialog("BRAIN BLOCKS",
                "Main scene created. Press Play to run the game.", "OK");
        }

        [MenuItem("Brain Blocks/Setup URP Pipeline Asset")]
        public static void SetupUrp()
        {
            Directory.CreateDirectory("Assets/Settings");
            const string path = "Assets/Settings/NeonURP.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create();
                AssetDatabase.CreateAsset(pipeline, path);
            }
            pipeline.supportsHDR = true;
            pipeline.msaaSampleCount = 4;
            pipeline.shadowDistance = 45f;
            pipeline.shadowCascadeCount = 4;
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            AssetDatabase.SaveAssets();
            Debug.Log("[NeonMindLab] URP pipeline assigned (HDR, 4x MSAA, shadows).");
            EditorUtility.DisplayDialog("BRAIN BLOCKS",
                "URP pipeline created and assigned. Bloom/Vignette/Motion Blur are added at runtime by GameBootstrap.", "OK");
        }

        [MenuItem("Brain Blocks/Build Windows EXE")]
        public static void BuildWindows()
        {
            PlayerSettings.productName = "Brain Blocks";
            if (!File.Exists(ScenePath)) CreateMainScene();
            Directory.CreateDirectory("Builds/Windows");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/Windows/BrainBlocks.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[NeonMindLab] Build result: " + report.summary.result
                    + " (" + report.summary.totalSize / (1024 * 1024) + " MB)");
            EditorUtility.DisplayDialog("BRAIN BLOCKS",
                "Build finished: " + report.summary.result + "\nBuilds/Windows/BrainBlocks.exe", "OK");
        }

        [MenuItem("Brain Blocks/Open Save Folder")]
        public static void OpenSaveFolder()
        {
            EditorUtility.RevealInFinder(Application.persistentDataPath);
        }
    }
}
