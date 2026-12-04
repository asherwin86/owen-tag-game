using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tag Game > Set up Android, TV and VR: makes one Android app (.apk) that runs on phones, tablets, Android TV and
/// Meta Quest. Installs the VR packages (XR Plug-in Management + OpenXR), sets the Android build settings, and after
/// Unity reloads, switches on OpenXR for Android with Meta Quest support and Touch controllers.
/// On phones and TVs the VR part simply doesn't start, so the same app works everywhere.
/// </summary>
[InitializeOnLoad]
public static class TagGameAndroidSetup
{
    private const string Pending = "TagGame.PendingXRSetup";
    private static AddAndRemoveRequest _req;

    static TagGameAndroidSetup()
    {
        // after the packages install, Unity reloads scripts: finish the VR part then
        if (EditorPrefs.GetBool(Pending, false)) EditorApplication.delayCall += FinishXR;
    }

    [MenuItem("Tag Game/Set up Android, TV and VR")]
    public static void Setup()
    {
        ApplyAndroidSettings();
        EditorPrefs.SetBool(Pending, true);
        _req = Client.AddAndRemove(new[] { "com.unity.xr.management", "com.unity.xr.openxr" }, null);
        EditorApplication.update += WaitForPackages;
        Debug.Log("[Tag Game] Android settings done. Installing the VR packages (XR Plug-in Management + OpenXR)...");
    }

    private static void WaitForPackages()
    {
        if (_req == null || !_req.IsCompleted) return;
        EditorApplication.update -= WaitForPackages;
        if (_req.Status == StatusCode.Success) Debug.Log("[Tag Game] VR packages installed. Unity will reload, then VR gets switched on for Android.");
        else { Debug.LogError("[Tag Game] Couldn't install the VR packages: " + _req.Error?.message); EditorPrefs.SetBool(Pending, false); }
        _req = null;
    }

    [MenuItem("Tag Game/Apply Android build settings only")]
    public static void ApplyAndroidSettings()
    {
        var t = NamedBuildTarget.Android;
        PlayerSettings.companyName = "Owen";
        PlayerSettings.productName = "Tag Game";
        PlayerSettings.SetApplicationIdentifier(t, "com.owen.taggame");
        PlayerSettings.bundleVersion = TagGame.UI.GameVersion.Number;
        string[] parts = TagGame.UI.GameVersion.Number.Split('.');
        int code = 0;
        foreach (var p in parts) { int.TryParse(p, out int n); code = code * 100 + n; }
        PlayerSettings.Android.bundleVersionCode = Math.Max(1, code);
        PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;           // Quest and modern phones/TVs
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;     // Android 10+, what Quest needs
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.Android.androidTVCompatibility = true;                             // shows up on Android TV, works with a remote
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.SetMobileMTRendering(t, true);
        AssetDatabase.SaveAssets();
        Debug.Log("[Tag Game] Android build settings: com.owen.taggame, v" + PlayerSettings.bundleVersion + ", ARM64, IL2CPP, Android 10+, Android TV on.");
    }

    [MenuItem("Tag Game/Switch on VR for Android (OpenXR + Meta Quest)")]
    public static void FinishXR()
    {
        EditorPrefs.SetBool(Pending, false);
        try
        {
            // XR Plug-in Management: OpenXR loader for Android (all by reflection, so this file builds before the packages exist)
            var store = Type.GetType("UnityEditor.XR.Management.Metadata.XRPackageMetadataStore, Unity.XR.Management.Editor");
            var perTarget = Type.GetType("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget, Unity.XR.Management.Editor");
            if (store == null || perTarget == null) { Debug.LogWarning("[Tag Game] XR Plug-in Management isn't installed yet. Run Tag Game > Set up Android, TV and VR first."); return; }
            var getOrCreate = perTarget.GetMethod("XRGeneralSettingsForBuildTarget", BindingFlags.Public | BindingFlags.Static);
            object general = getOrCreate?.Invoke(null, new object[] { BuildTargetGroup.Android });
            if (general == null)
            {
                // make the settings asset the way the Project Settings window does
                var ensure = perTarget.GetMethod("GetOrCreate", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
                ensure?.Invoke(null, null);
                general = getOrCreate?.Invoke(null, new object[] { BuildTargetGroup.Android });
            }
            var mgrProp = general?.GetType().GetProperty("AssignedSettings") ?? general?.GetType().GetProperty("Manager");
            object manager = mgrProp?.GetValue(general);
            var assign = store.GetMethod("AssignLoader", BindingFlags.Public | BindingFlags.Static);
            bool ok = manager != null && assign != null && (bool)assign.Invoke(null, new object[] { manager, "UnityEngine.XR.OpenXR.OpenXRLoader", BuildTargetGroup.Android });
            // VR starts by itself on Quest; on phones and TVs OpenXR finds no headset and the game carries on normally
            var initProp = general?.GetType().GetProperty("InitManagerOnStart");
            initProp?.SetValue(general, true);

            // OpenXR features for Android: Meta Quest support and the Touch controllers
            int features = 0;
            var settingsType = Type.GetType("UnityEngine.XR.OpenXR.OpenXRSettings, Unity.XR.OpenXR");
            var getFor = Type.GetType("UnityEditor.XR.OpenXR.OpenXRSettingsEditorExtensions, Unity.XR.OpenXR.Editor")?.GetMethod("GetSettingsForBuildTargetGroup", BindingFlags.Public | BindingFlags.Static)
                         ?? settingsType?.GetMethod("GetSettingsForBuildTargetGroup", BindingFlags.Public | BindingFlags.Static);
            object xr = getFor?.Invoke(null, new object[] { BuildTargetGroup.Android });
            var getFeatures = xr?.GetType().GetMethods().FirstOrDefault(m => m.Name == "GetFeatures" && !m.IsGenericMethod && m.GetParameters().Length == 0);
            if (getFeatures?.Invoke(xr, null) is Array list)
                foreach (var f in list)
                {
                    string n = f.GetType().Name;
                    if (n.Contains("MetaQuest") || n.Contains("OculusQuest") || n.Contains("OculusTouchController") || n.Contains("MetaQuestTouch"))
                    {
                        f.GetType().GetProperty("enabled")?.SetValue(f, true);
                        features++;
                    }
                }
            if (xr is UnityEngine.Object o) EditorUtility.SetDirty(o);
            AssetDatabase.SaveAssets();
            Debug.Log("[Tag Game] VR for Android: OpenXR loader " + (ok ? "on" : "(please tick it in Project Settings > XR Plug-in Management > Android)") +
                      ", Quest features switched on: " + features + (features == 0 ? " (tick Meta Quest Support and Oculus Touch Controller Profile in Project Settings > XR Plug-in Management > OpenXR > Android)" : "") + ".");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Tag Game] Couldn't switch VR on automatically (" + e.Message + "). In Project Settings > XR Plug-in Management > Android tab: tick OpenXR, then under OpenXR tick Meta Quest Support and add Oculus Touch Controller Profile.");
        }
    }
}
