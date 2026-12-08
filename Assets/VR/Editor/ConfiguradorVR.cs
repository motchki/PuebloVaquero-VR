// Herramienta de Editor para convertir el nivel "Pueblo Vaquero" a VR (Meta Quest)
// usando XR Interaction Toolkit.
//
// Añade el menú "Pueblo VR" con 4 pasos:
//   1. Instalar paquetes XR (XR Interaction Toolkit, OpenXR, XR Plug-in Management)
//   2. Importar los Starter Assets de XRI (trae el prefab XR Origin con locomoción)
//   3. Configurar la escena: XR Origin, Teleportation Area, Teleportation Anchors
//      y las armas con XR Grab Interactable (martillo = Near, lanzatomates = Far)
//   4. Abrir la configuración de XR Plug-in Management (OpenXR + Meta Quest)
//
// Los componentes de XRI se buscan por nombre (reflexión) para que este script
// compile aunque el paquete todavía no esté instalado.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.PackageManager.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ConfiguradorVR
{
    const string PaqueteXRI = "com.unity.xr.interaction.toolkit";

    // Objetos del nivel (nombres tal como están en la jerarquía)
    const string ArmaNear = "martillo";      // vuela a la mano como el martillo de Thor
    const string ArmaFar = "lanzatomates";   // se controla desde lejos
    static readonly string[] SuelosTeleport = { "Terrain", "Ground", "camino principal", "camino secundario" };
    static readonly (string edificio, string etiqueta)[] DestinosAncla =
    {
        ("saloon", "Saloon"),
        ("train station", "Estacion de tren"),
        ("oficina del sheriff", "Oficina del Sheriff"),
    };

    static readonly string[] Edificios =
    {
        "saloon", "train station", "oficina del sheriff", "hotel", "general store", "establo",
        "filler building", "filler building.002", "filler building.003",
    };

    static AddAndRemoveRequest peticionPaquetes;

    // ───────────────────────────── PASO 1 ─────────────────────────────
    [MenuItem("Pueblo VR/1. Instalar paquetes XR", priority = 1)]
    static void InstalarPaquetes()
    {
        peticionPaquetes = Client.AddAndRemove(new[]
        {
            PaqueteXRI,
            "com.unity.xr.management",
            "com.unity.xr.openxr",
        });
        EditorApplication.update += EsperarInstalacion;
        Debug.Log("[Pueblo VR] Instalando paquetes XR... (puede tardar un par de minutos)");
    }

    static void EsperarInstalacion()
    {
        if (peticionPaquetes == null || !peticionPaquetes.IsCompleted) return;
        EditorApplication.update -= EsperarInstalacion;

        if (peticionPaquetes.Status == StatusCode.Success)
            Debug.Log("[Pueblo VR] Paquetes instalados. Siguiente: 'Pueblo VR/2. Importar Starter Assets de XRI'.");
        else
            Debug.LogError("[Pueblo VR] Error instalando paquetes: " + peticionPaquetes.Error?.message);
        peticionPaquetes = null;
    }

    // ───────────────────────────── PASO 2 ─────────────────────────────
    [MenuItem("Pueblo VR/2. Importar Starter Assets de XRI", priority = 2)]
    static void ImportarStarterAssets()
    {
        var muestras = Sample.FindByPackage(PaqueteXRI, null).ToList();
        if (muestras.Count == 0)
        {
            EditorUtility.DisplayDialog("Pueblo VR", "No encuentro XR Interaction Toolkit. Ejecuta primero el paso 1.", "OK");
            return;
        }

        var starter = muestras.FirstOrDefault(s => s.displayName != null && s.displayName.Contains("Starter Assets"));
        if (string.IsNullOrEmpty(starter.displayName))
        {
            EditorUtility.DisplayDialog("Pueblo VR", "No encuentro la muestra 'Starter Assets'. Impórtala desde Package Manager > XR Interaction Toolkit > Samples.", "OK");
            return;
        }

        if (starter.isImported)
        {
            Debug.Log("[Pueblo VR] Starter Assets ya estaban importados.");
            return;
        }

        starter.Import(Sample.ImportOptions.OverridePreviousImports);
        Debug.Log("[Pueblo VR] Starter Assets importados. Si sale una ventana de 'Project Validation', pulsa 'Fix All'. Siguiente: paso 3.");
    }

    // ───────────────────────────── PASO 3 ─────────────────────────────
    [MenuItem("Pueblo VR/3. Configurar escena VR", priority = 3)]
    static void ConfigurarEscena()
    {
        var tipoGrab = BuscarTipo("XRGrabInteractable");
        var tipoArea = BuscarTipo("TeleportationArea");
        var tipoAncla = BuscarTipo("TeleportationAnchor");
        var tipoOrigin = BuscarTipo("XROrigin");
        if (tipoGrab == null || tipoArea == null || tipoAncla == null)
        {
            EditorUtility.DisplayDialog("Pueblo VR", "Falta XR Interaction Toolkit. Ejecuta primero el paso 1.", "OK");
            return;
        }

        var prefabRig = BuscarPrefab("XR Interaction Setup");
        if (prefabRig == null) prefabRig = BuscarPrefab("XR Origin (XR Rig)");
        if (prefabRig == null)
        {
            EditorUtility.DisplayDialog("Pueblo VR", "No encuentro el prefab 'XR Interaction Setup'. Ejecuta primero el paso 2 (Starter Assets).", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Configurar escena VR");
        int grupoUndo = Undo.GetCurrentGroup();
        var informe = new List<string>();
        Physics.SyncTransforms();

        // ── 1) XR Origin: sustituye al mapache en tercera persona ──
        Vector3 inicio = CentroDe("camino principal") ?? Vector3.zero;
        float giroInicio = 0f;

        foreach (var jugador in Todos<ControlJugador>())
        {
            inicio = jugador.transform.position;
            giroInicio = jugador.transform.eulerAngles.y;
            Undo.RecordObject(jugador.gameObject, "Desactivar jugador");
            jugador.gameObject.SetActive(false);
            informe.Add($"Desactivado el jugador en tercera persona '{jugador.name}'.");
        }

        foreach (var cam in Todos<Camera>())
        {
            bool esCamaraVieja = cam.GetComponent<CamaraTerceraPersona>() != null || cam.CompareTag("MainCamera");
            bool esDelRig = tipoOrigin != null && cam.GetComponentInParent(tipoOrigin, true) != null;
            if (esCamaraVieja && !esDelRig && cam.gameObject.activeSelf)
            {
                Undo.RecordObject(cam.gameObject, "Desactivar camara");
                cam.gameObject.SetActive(false);
                informe.Add($"Desactivada la cámara '{cam.name}' (ahora la cámara es el casco).");
            }
        }

        bool yaHayRig = tipoOrigin != null && Todos(tipoOrigin).Any();
        if (!yaHayRig)
        {
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefabRig, SceneManager.GetActiveScene());
            Undo.RegisterCreatedObjectUndo(rig, "Crear XR Origin");
            inicio.y = AlturaSuelo(inicio, inicio.y + 20f);
            rig.transform.SetPositionAndRotation(inicio, Quaternion.Euler(0f, giroInicio, 0f));
            informe.Add($"Añadido '{prefabRig.name}' (XR Origin + mandos + locomoción).");
        }
        else
        {
            informe.Add("Ya había un XR Origin en la escena; no se duplica.");
        }

        // ── 2) Teleportation Area en el suelo ──
        uint capaTeleport = MascaraTeleport();
        foreach (var nombre in SuelosTeleport)
        {
            var suelo = GameObject.Find(nombre);
            if (suelo == null) continue;

            AsegurarColliders(suelo, convexo: false);
            var area = ObtenerOAnadir(suelo, tipoArea);
            PonerCapaInteraccion(area, capaTeleport);
            informe.Add($"Teleportation Area en '{nombre}'.");
        }

        // ── 3) Teleportation Anchors en lugares importantes ──
        var raizAnclas = GameObject.Find("VR - Anclas Teleport");
        if (raizAnclas == null)
        {
            raizAnclas = new GameObject("VR - Anclas Teleport");
            Undo.RegisterCreatedObjectUndo(raizAnclas, "Crear anclas");
        }

        var material = MaterialAncla();
        Vector3 centroPueblo = CentroDe("camino principal") ?? inicio;
        foreach (var (nombreEdificio, etiqueta) in DestinosAncla)
        {
            string nombreAncla = "Ancla - " + etiqueta;
            if (raizAnclas.transform.Find(nombreAncla) != null) continue;

            var edificio = GameObject.Find(nombreEdificio);
            if (edificio == null) { informe.Add($"(No encontré '{nombreEdificio}', sin ancla)"); continue; }

            Bounds b = BoundsDe(edificio);
            Vector3 haciaCentro = centroPueblo - b.center; haciaCentro.y = 0f;
            if (haciaCentro.sqrMagnitude < 0.01f) haciaCentro = Vector3.forward;
            haciaCentro.Normalize();

            Vector3 punto = b.ClosestPoint(new Vector3(centroPueblo.x, b.center.y, centroPueblo.z)) + haciaCentro * 2f;
            punto.y = AlturaSuelo(punto, b.max.y + 5f) + 0.03f;

            CrearAncla(raizAnclas.transform, nombreAncla, punto, -haciaCentro, tipoAncla, material, capaTeleport); // mira al edificio
            informe.Add($"Teleportation Anchor frente a '{nombreEdificio}'.");
        }

        // ── 4) Armas con XR Grab Interactable ──
        ConfigurarArma(ArmaNear, "Near", tipoGrab, informe);
        ConfigurarArma(ArmaFar, "Far", tipoGrab, informe);

        // ── 5) Paredes sólidas: sin collider caminas a través de los edificios
        //        y el rayo de teletransporte te deja dentro de ellos ──
        int conCollider = 0;
        foreach (var nombre in Edificios)
        {
            var edificio = GameObject.Find(nombre);
            if (edificio == null || edificio.GetComponentInChildren<Collider>(true) != null) continue;
            AsegurarColliders(edificio, convexo: false);
            conCollider++;
        }
        if (conCollider > 0) informe.Add($"Mesh Collider añadido a {conCollider} edificios (ya no se atraviesan).");

        Undo.CollapseUndoOperations(grupoUndo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        string texto = string.Join("\n", informe);
        Debug.Log("[Pueblo VR] Escena configurada:\n" + texto);
        EditorUtility.DisplayDialog("Pueblo VR - listo",
            texto + "\n\nGuarda la escena (Ctrl+S). Revisa la posición de las anclas y del XR Origin por si quieres moverlas.",
            "OK");
    }

    static void ConfigurarArma(string nombre, string modoFar, Type tipoGrab, List<string> informe)
    {
        var arma = GameObject.Find(nombre);
        if (arma == null) { informe.Add($"(No encontré el arma '{nombre}')"); return; }

        // Un objeto que se mueve no puede ser estático
        foreach (var t in arma.GetComponentsInChildren<Transform>(true))
        {
            if (GameObjectUtility.GetStaticEditorFlags(t.gameObject) != 0)
            {
                Undo.RecordObject(t.gameObject, "Quitar static");
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            }
        }

        AsegurarColliders(arma, convexo: true);

        var rb = (Rigidbody)ObtenerOAnadir(arma, typeof(Rigidbody));
        Undo.RecordObject(rb, "Rigidbody arma");
        rb.useGravity = true;
        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var grab = ObtenerOAnadir(arma, tipoGrab);
        var so = new SerializedObject(grab);
        // Far Attach Mode: Near = el arma viaja a tu mano / Far = se queda lejos y la controlas a distancia
        PonerEnum(so, "m_FarAttachMode", modoFar);
        PonerEnum(so, "m_MovementType", "VelocityTracking");
        var lanzar = so.FindProperty("m_ThrowOnDetach");
        if (lanzar != null) lanzar.boolValue = true;
        so.ApplyModifiedProperties();

        informe.Add($"XR Grab Interactable en '{nombre}' con Far Attach Mode = {modoFar}.");
    }

    // ───────────────────────────── PASO 4 ─────────────────────────────
    [MenuItem("Pueblo VR/4. Abrir XR Plug-in Management (OpenXR)", priority = 4)]
    static void AbrirXRSettings()
    {
        SettingsService.OpenProjectSettings("Project/XR Plug-in Management");
    }

    // ───────────────────────────── PASO 5 ─────────────────────────────
    // Las armas estaban a ~100 m del jugador y medio enterradas: las pone en una
    // mesa frente a donde apareces, añade el disparo al lanzatomates y un ancla
    // de teletransporte para volver a la mesa desde cualquier parte.
    [MenuItem("Pueblo VR/5. Mesa de armas + disparo del lanzatomates", priority = 5)]
    static void MesaDeArmas()
    {
        var tipoOrigin = BuscarTipo("XROrigin");
        var tipoGrab = BuscarTipo("XRGrabInteractable");
        var tipoAncla = BuscarTipo("TeleportationAnchor");
        var rig = tipoOrigin == null ? null : Todos(tipoOrigin).FirstOrDefault();
        var martillo = GameObject.Find(ArmaNear);
        var lanzatomates = GameObject.Find(ArmaFar);

        if (rig == null || tipoGrab == null || martillo == null || lanzatomates == null ||
            martillo.GetComponent(tipoGrab) == null || lanzatomates.GetComponent(tipoGrab) == null)
        {
            EditorUtility.DisplayDialog("Pueblo VR",
                "Falta el XR Origin o las armas no tienen XR Grab Interactable. Ejecuta primero el paso 3 en SampleScene.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Mesa de armas");
        int grupoUndo = Undo.GetCurrentGroup();
        Physics.SyncTransforms();

        // ── Mesa a 1.6 m enfrente de donde aparece el jugador ──
        Vector3 frente = rig.transform.forward; frente.y = 0f;
        frente = frente.sqrMagnitude < 0.01f ? Vector3.forward : frente.normalized;

        var mesa = GameObject.Find("Mesa de armas");
        float suelo;
        if (mesa == null)
        {
            Vector3 basePos = rig.transform.position + frente * 1.6f;
            suelo = AlturaSuelo(basePos, rig.transform.position.y + 3f);

            mesa = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(mesa, "Crear mesa");
            mesa.name = "Mesa de armas";
            mesa.transform.SetPositionAndRotation(new Vector3(basePos.x, suelo + 0.45f, basePos.z), Quaternion.LookRotation(frente));
            mesa.transform.localScale = new Vector3(1.6f, 0.9f, 0.7f);
            var madera = MaterialColor("Assets/VR/MaterialMesa.mat", new Color(0.45f, 0.28f, 0.15f), Color.black);
            if (madera != null) mesa.GetComponent<MeshRenderer>().sharedMaterial = madera;
        }
        else
        {
            suelo = mesa.transform.position.y - mesa.transform.lossyScale.y / 2f;
        }

        float arriba = mesa.transform.position.y + mesa.transform.lossyScale.y / 2f;
        Vector3 lado = mesa.transform.right * 0.45f;
        PonerSobreMesa(martillo, mesa.transform.position - lado, arriba);
        PonerSobreMesa(lanzatomates, mesa.transform.position + lado, arriba);

        // ── Disparo del lanzatomates (gatillo) ──
        var lanza = lanzatomates.GetComponent<LanzaTomates>();
        if (lanza == null) lanza = Undo.AddComponent<LanzaTomates>(lanzatomates);
        Undo.RecordObject(lanza, "Material tomate");
        lanza.materialTomate = MaterialColor("Assets/VR/MaterialTomate.mat", new Color(0.85f, 0.08f, 0.05f), new Color(0.2f, 0f, 0f));

        // ── Si se caen del mapa o las lanzas lejos, regresan a la mesa ──
        foreach (var arma in new[] { martillo, lanzatomates })
            if (arma.GetComponent<RegresoArma>() == null) Undo.AddComponent<RegresoArma>(arma);

        // ── Ancla de teletransporte en la mesa (lugar importante: la armería) ──
        var raizAnclas = GameObject.Find("VR - Anclas Teleport");
        if (raizAnclas == null)
        {
            raizAnclas = new GameObject("VR - Anclas Teleport");
            Undo.RegisterCreatedObjectUndo(raizAnclas, "Crear anclas");
        }
        if (tipoAncla != null && raizAnclas.transform.Find("Ancla - Mesa de armas") == null)
        {
            Vector3 puntoAncla = mesa.transform.position - mesa.transform.forward * 1.3f;
            puntoAncla.y = suelo + 0.03f;
            CrearAncla(raizAnclas.transform, "Ancla - Mesa de armas", puntoAncla, mesa.transform.forward,
                       tipoAncla, MaterialAncla(), MascaraTeleport());
        }

        Undo.CollapseUndoOperations(grupoUndo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = mesa;
        SceneView.lastActiveSceneView?.FrameSelected();

        EditorUtility.DisplayDialog("Pueblo VR - listo",
            "• 'Mesa de armas' creada frente a donde apareces, con el martillo y el lanzatomates encima.\n" +
            "• Lanzatomates: aprieta el GATILLO mientras lo agarras para disparar tomates.\n" +
            "• Si un arma se cae del mapa o la lanzas muy lejos, regresa sola a la mesa.\n" +
            "• Nueva ancla 'Ancla - Mesa de armas' para volver a la mesa.\n\nGuarda la escena (Ctrl+S).",
            "OK");
    }

    static void PonerSobreMesa(GameObject arma, Vector3 punto, float alturaMesa)
    {
        Undo.RecordObject(arma.transform, "Mover arma");
        Bounds b = BoundsDe(arma);
        Vector3 desfase = arma.transform.position - b.center;
        arma.transform.position = new Vector3(punto.x, alturaMesa + b.extents.y + 0.03f, punto.z) + desfase;
    }

    static GameObject CrearAncla(Transform padre, string nombre, Vector3 punto, Vector3 mirarHacia,
                                 Type tipoAncla, Material material, uint capaTeleport)
    {
        var ancla = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Undo.RegisterCreatedObjectUndo(ancla, "Crear ancla");
        ancla.name = nombre;
        ancla.transform.SetParent(padre, true);
        ancla.transform.SetPositionAndRotation(punto, Quaternion.LookRotation(mirarHacia, Vector3.up));
        ancla.transform.localScale = new Vector3(1.5f, 0.03f, 1.5f);
        UnityEngine.Object.DestroyImmediate(ancla.GetComponent<Collider>());
        ancla.AddComponent<BoxCollider>();
        if (material != null) ancla.GetComponent<MeshRenderer>().sharedMaterial = material;

        var comp = ancla.AddComponent(tipoAncla);
        var so = new SerializedObject(comp);
        var pTransform = so.FindProperty("m_TeleportAnchorTransform");
        if (pTransform != null) pTransform.objectReferenceValue = ancla.transform;
        PonerEnum(so, "m_MatchOrientation", "TargetUpAndForward");
        so.ApplyModifiedPropertiesWithoutUndo();
        PonerCapaInteraccion(comp, capaTeleport);
        return ancla;
    }

    // ───────────────────────────── Utilidades ─────────────────────────────
    static Type BuscarTipo(string nombre) =>
        TypeCache.GetTypesDerivedFrom<MonoBehaviour>().FirstOrDefault(t => t.Name == nombre && !t.IsAbstract);

    static GameObject BuscarPrefab(string nombre)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab"))
        {
            string ruta = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(ruta) == nombre)
                return AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
        }
        return null;
    }

    static IEnumerable<T> Todos<T>() where T : Component =>
        SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true));

    static IEnumerable<Component> Todos(Type tipo) =>
        SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren(tipo, true));

    static Component ObtenerOAnadir(GameObject go, Type tipo) =>
        go.TryGetComponent(tipo, out var c) ? c : Undo.AddComponent(go, tipo);

    static Bounds BoundsDe(GameObject go)
    {
        var renders = go.GetComponentsInChildren<Renderer>();
        if (renders.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        var b = renders[0].bounds;
        foreach (var r in renders) b.Encapsulate(r.bounds);
        return b;
    }

    static Vector3? CentroDe(string nombre)
    {
        var go = GameObject.Find(nombre);
        return go == null ? (Vector3?)null : BoundsDe(go).center;
    }

    static float AlturaSuelo(Vector3 punto, float desdeAltura)
    {
        var origen = new Vector3(punto.x, desdeAltura, punto.z);
        if (Physics.Raycast(origen, Vector3.down, out var hit, 1000f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        if (Terrain.activeTerrain != null)
            return Terrain.activeTerrain.SampleHeight(punto) + Terrain.activeTerrain.transform.position.y;
        return punto.y;
    }

    static void AsegurarColliders(GameObject go, bool convexo)
    {
        var existentes = go.GetComponentsInChildren<Collider>(true);
        if (existentes.Length == 0)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mc = Undo.AddComponent<MeshCollider>(mf.gameObject);
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = convexo;
            }
        }
        else if (convexo)
        {
            // Un Rigidbody dinámico necesita MeshColliders convexos
            foreach (var mc in existentes.OfType<MeshCollider>())
            {
                Undo.RecordObject(mc, "Collider convexo");
                mc.convex = true;
            }
        }
    }

    static void PonerEnum(SerializedObject so, string propiedad, string valor)
    {
        var p = so.FindProperty(propiedad);
        if (p == null || p.propertyType != SerializedPropertyType.Enum)
        {
            Debug.LogWarning($"[Pueblo VR] No encontré la propiedad '{propiedad}' en {so.targetObject.GetType().Name}. Ajústala a mano en el Inspector.");
            return;
        }
        int i = Array.FindIndex(p.enumNames, n => string.Equals(n, valor, StringComparison.OrdinalIgnoreCase));
        if (i >= 0) p.enumValueIndex = i;
        else Debug.LogWarning($"[Pueblo VR] '{valor}' no es un valor válido de '{propiedad}'.");
    }

    // Capa de interacción "Teleport" (los Starter Assets usan la 31 para el rayo de teletransporte)
    static uint MascaraTeleport()
    {
        var tipoMascara = Type.GetType("UnityEngine.XR.Interaction.Toolkit.InteractionLayerMask, Unity.XR.Interaction.Toolkit");
        var getMask = tipoMascara?.GetMethod("GetMask", new[] { typeof(string[]) });
        if (getMask != null)
        {
            int m = (int)getMask.Invoke(null, new object[] { new[] { "Teleport" } });
            if (m != 0) return (uint)m;
        }
        Debug.LogWarning("[Pueblo VR] La capa de interacción 'Teleport' no tiene nombre. Usando la capa 31. " +
                         "Si el teletransporte no funciona: Project Settings > XR Plug-in Management > Project Validation > Fix All.");
        return 1u << 31;
    }

    static void PonerCapaInteraccion(Component c, uint bits)
    {
        var so = new SerializedObject(c);
        var p = so.FindProperty("m_InteractionLayers.m_Bits");
        if (p == null) return;
        p.uintValue = bits;
        so.ApplyModifiedProperties();
    }

    static Material MaterialAncla() =>
        MaterialColor("Assets/VR/MaterialAncla.mat", new Color(0.1f, 0.8f, 1f), new Color(0.1f, 0.6f, 0.9f));

    static Material MaterialColor(string ruta, Color color, Color emision)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (mat != null) return mat;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;
        mat = new Material(shader) { color = color };
        if (emision != Color.black)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emision);
        }
        AssetDatabase.CreateAsset(mat, ruta);
        return mat;
    }
}
