using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TagGame.Juice
{
    /// <summary>
    /// Safety net for builds: if the post-processing shaders didn't make it into the build (Unity says they're "not
    /// supported"), the cameras would draw nothing but a black screen. This turns post-processing off on every camera
    /// instead so the game is always visible, and switches off the ambient-occlusion effect if its shader is missing.
    /// </summary>
    public class RenderGuard : MonoBehaviour
    {
        public static bool PostFxBroken { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<RenderGuard>() != null) return;
            var go = new GameObject("RenderGuard");
            DontDestroyOnLoad(go);
            go.AddComponent<RenderGuard>();
        }

        private IEnumerator Start()
        {
            var uber = Shader.Find("Hidden/Universal Render Pipeline/UberPost");
            PostFxBroken = uber == null || !uber.isSupported;
            if (PostFxBroken) Debug.LogWarning("[Tag Game] Post-processing shaders are missing in this build: turning post-processing off so the game still shows.");
            FixSsao();
            while (PostFxBroken)
            {
                foreach (var cam in Camera.allCameras)
                {
                    var data = cam.GetComponent<UniversalAdditionalCameraData>();
                    if (data != null && data.renderPostProcessing) data.renderPostProcessing = false;
                }
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }

        private static void FixSsao()
        {
#if !UNITY_EDITOR
            var ssao = Shader.Find("Hidden/Universal Render Pipeline/ScreenSpaceAmbientOcclusion");
            if (ssao != null && ssao.isSupported) return;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;
            try
            {
                var renderer = urp.GetRenderer(0);
                var prop = typeof(ScriptableRenderer).GetProperty("rendererFeatures", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (prop?.GetValue(renderer) is List<ScriptableRendererFeature> list)
                    foreach (var f in list)
                        if (f != null && f.GetType().Name.Contains("AmbientOcclusion")) { f.SetActive(false); Debug.Log("[Tag Game] Ambient occlusion shader missing: effect turned off."); }
            }
            catch (System.Exception e) { Debug.Log("[Tag Game] Couldn't switch off ambient occlusion: " + e.Message); }
#endif
        }
    }
}
