using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BrickBuild.EditorTools
{
    /// <summary>Thiết lập project một lần: URP, màn hình dọc, scene. Chạy lại được từ menu.</summary>
    public static class ProjectSetup
    {
        [MenuItem("Brick/Thiết lập project")]
        public static void Run()
        {
            const string rp = "Assets/Settings/URP_Renderer.asset", pp = "Assets/Settings/URP.asset", sp = "Assets/Scenes/Main.unity";
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rp);
            if (!rd) { rd = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(rd, rp); }
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pp);
            if (!urp) { urp = UniversalRenderPipelineAsset.Create(rd); AssetDatabase.CreateAsset(urp, pp); }
            urp.msaaSampleCount = 4; urp.supportsHDR = false; urp.shadowDistance = 19; urp.supportsCameraDepthTexture = false; urp.supportsCameraOpaqueTexture = false;
            var so = new SerializedObject(urp); so.FindProperty("m_SoftShadowsSupported").boolValue = true; so.FindProperty("m_MainLightShadowmapResolution").intValue = 2048; so.FindProperty("m_SoftShadowQuality").intValue = 3; so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp); GraphicsSettings.defaultRenderPipeline = urp;
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; }

            PlayerSettings.productName = "Brick Build"; PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait; PlayerSettings.runInBackground = true;
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            ps.FindProperty("activeInputHandler").intValue = 1; ps.ApplyModifiedPropertiesWithoutUndo();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); new GameObject("Game").AddComponent<Game>();
            RenderSettings.ambientMode = AmbientMode.Flat; EditorSceneManager.SaveScene(scene, sp);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(sp, true) };
            AssetDatabase.SaveAssets(); Debug.Log("[Setup] xong");
        }
    }
}
