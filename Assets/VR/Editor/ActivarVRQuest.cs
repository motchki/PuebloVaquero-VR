// Activa OpenXR para jugar con el Meta Quest por Link (PC / Standalone).
//
// El proyecto ya tenía instalados XR Plug-in Management y OpenXR, pero OpenXR no estaba
// activado como "Plug-in Provider" y no había perfiles de control. Sin eso Unity no
// detecta el casco aunque la escena tenga XR Origin.
//
// Este script lo arregla solo al abrir el proyecto (una vez) y también se puede
// correr a mano desde el menú: Pueblo VR > 5. Activar OpenXR para Quest (Link).

using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

[InitializeOnLoad]
public static class ActivarVRQuest
{
    const BuildTargetGroup Grupo = BuildTargetGroup.Standalone;
    const string LoaderOpenXR = "UnityEngine.XR.OpenXR.OpenXRLoader";
    const string RutaAsset = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";

    static readonly System.Type[] PerfilesQuest =
    {
        typeof(MetaQuestTouchPlusControllerProfile), // mandos del Quest 3 / 3S
        typeof(OculusTouchControllerProfile),        // mandos del Quest 2 (y respaldo por Link)
    };

    static ActivarVRQuest()
    {
        EditorApplication.delayCall += RevisarAlAbrir;
    }

    static void RevisarAlAbrir()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += RevisarAlAbrir;
            return;
        }
        if (!EstaActivo()) Activar();
    }

    static bool EstaActivo()
    {
        EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget porPlataforma);
        var manager = porPlataforma != null ? porPlataforma.ManagerSettingsForBuildTarget(Grupo) : null;
        if (manager == null || manager.activeLoaders.Count == 0) return false;

        var openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(Grupo);
        if (openxr == null) return false;
        foreach (var tipo in PerfilesQuest)
        {
            var perfil = openxr.GetFeature(tipo);
            if (perfil == null || !perfil.enabled) return false;
        }
        return true;
    }

    [MenuItem("Pueblo VR/5. Activar OpenXR para Quest (Link)", priority = 5)]
    public static void Activar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[Pueblo VR] Sal de Play para activar OpenXR.");
            return;
        }

        // 1) Asset de XR Plug-in Management
        EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget porPlataforma);
        if (porPlataforma == null)
        {
            var encontrados = AssetDatabase.FindAssets("t:XRGeneralSettingsPerBuildTarget");
            if (encontrados.Length > 0)
                porPlataforma = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(AssetDatabase.GUIDToAssetPath(encontrados[0]));
        }
        if (porPlataforma == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/XR")) AssetDatabase.CreateFolder("Assets", "XR");
            porPlataforma = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(porPlataforma, RutaAsset);
        }
        EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, porPlataforma, true);

        if (!porPlataforma.HasManagerSettingsForBuildTarget(Grupo))
            porPlataforma.CreateDefaultManagerSettingsForBuildTarget(Grupo);

        var general = porPlataforma.SettingsForBuildTarget(Grupo);
        general.InitManagerOnStart = true;

        // 2) OpenXR como Plug-in Provider (PC)
        bool loaderOk = general.Manager.activeLoaders.Count > 0 ||
                        XRPackageMetadataStore.AssignLoader(general.Manager, LoaderOpenXR, Grupo);

        EditorUtility.SetDirty(general);
        EditorUtility.SetDirty(general.Manager);
        EditorUtility.SetDirty(porPlataforma);

        // 3) Perfiles de control del Quest
        FeatureHelpers.RefreshFeatures(Grupo);
        var openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(Grupo);
        int perfiles = 0;
        if (openxr != null)
        {
            foreach (var tipo in PerfilesQuest)
            {
                var perfil = openxr.GetFeature(tipo);
                if (perfil == null) continue;
                perfil.enabled = true;
                EditorUtility.SetDirty(perfil);
                perfiles++;
            }
            EditorUtility.SetDirty(openxr);
        }

        // 4) Que no se congele el casco cuando la ventana de Unity pierde el foco
        PlayerSettings.runInBackground = true;

        AssetDatabase.SaveAssets();

        string resumen = $"OpenXR activado: {(loaderOk ? "sí" : "NO")} | Perfiles del Quest activados: {perfiles}/{PerfilesQuest.Length}";
        if (loaderOk && perfiles == PerfilesQuest.Length)
            Debug.Log("[Pueblo VR] Listo para jugar con el Quest por Link. " + resumen);
        else
            Debug.LogError("[Pueblo VR] No se pudo activar todo. " + resumen +
                           ". Revisa Edit > Project Settings > XR Plug-in Management.");
    }
}
