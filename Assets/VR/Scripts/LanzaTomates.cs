using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Dispara tomates al apretar el GATILLO (Trigger) mientras tienes agarrado el lanzatomates.
// Funciona agarrándolo de cerca o a distancia (modo Far).
[RequireComponent(typeof(XRGrabInteractable))]
public class LanzaTomates : MonoBehaviour
{
    [Tooltip("Opcional: punto de salida (boca del cañón). Su eje Z azul indica hacia dónde dispara. " +
             "Si está vacío, el tomate sale hacia donde apunta tu mando.")]
    public Transform boca;

    public Material materialTomate;
    public float velocidad = 18f;
    public float tamano = 0.15f;
    public float tiempoEntreDisparos = 0.25f;
    public float vidaTomate = 6f;
    public AudioClip sonidoDisparo;

    XRGrabInteractable grab;
    Collider[] misColliders;
    float siguienteDisparo;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        misColliders = GetComponentsInChildren<Collider>();
    }

    void OnEnable() => grab.activated.AddListener(AlActivar);
    void OnDisable() => grab.activated.RemoveListener(AlActivar);

    void AlActivar(ActivateEventArgs args)
    {
        if (Time.time < siguienteDisparo) return;
        siguienteDisparo = Time.time + tiempoEntreDisparos;

        Transform mando = args.interactorObject.transform;
        Vector3 direccion = boca != null ? boca.forward : mando.forward;
        Vector3 origen = boca != null ? boca.position : PuntoDeSalida(direccion);

        Disparar(origen, direccion);

        // Vibración en el mando que disparó
        var haptico = mando.GetComponentInParent<HapticImpulsePlayer>();
        if (haptico != null) haptico.SendHapticImpulse(0.6f, 0.1f);
    }

    // Sin "boca": el tomate sale del borde del arma en la dirección de disparo
    Vector3 PuntoDeSalida(Vector3 direccion)
    {
        var renders = GetComponentsInChildren<Renderer>();
        if (renders.Length == 0) return transform.position + direccion * 0.3f;
        Bounds b = renders[0].bounds;
        foreach (var r in renders) b.Encapsulate(r.bounds);
        return b.center + direccion * (b.extents.magnitude + tamano);
    }

    void Disparar(Vector3 origen, Vector3 direccion)
    {
        var tomate = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        tomate.name = "Tomate";
        tomate.transform.SetPositionAndRotation(origen, Quaternion.LookRotation(direccion));
        tomate.transform.localScale = Vector3.one * tamano;
        if (materialTomate != null) tomate.GetComponent<Renderer>().sharedMaterial = materialTomate;

        var col = tomate.GetComponent<Collider>();
        foreach (var c in misColliders)
            if (c != null) Physics.IgnoreCollision(col, c);

        var rb = tomate.AddComponent<Rigidbody>();
        rb.mass = 0.2f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.linearVelocity = direccion * velocidad;

        tomate.AddComponent<Tomate>();
        Destroy(tomate, vidaTomate);

        if (sonidoDisparo != null) AudioSource.PlayClipAtPoint(sonidoDisparo, origen);
    }
}

// Al chocar, el tomate empuja lo que golpea y se aplasta
public class Tomate : MonoBehaviour
{
    bool aplastado;

    void OnCollisionEnter(Collision choque)
    {
        if (aplastado) return;
        aplastado = true;

        if (choque.rigidbody != null)
            choque.rigidbody.AddForceAtPosition(-choque.relativeVelocity * 0.5f, choque.GetContact(0).point, ForceMode.Impulse);

        var rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        Vector3 normal = choque.GetContact(0).normal;
        transform.position = choque.GetContact(0).point + normal * 0.01f;
        transform.rotation = Quaternion.LookRotation(normal);
        transform.localScale = new Vector3(transform.localScale.x * 2f, transform.localScale.y * 2f, transform.localScale.z * 0.15f);
        Destroy(GetComponent<Collider>());
        Destroy(gameObject, 3f);
    }
}
