using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Si el arma se cae por debajo del mapa o la lanzas demasiado lejos,
// vuelve sola a su lugar (la mesa de armas).
[RequireComponent(typeof(Rigidbody))]
public class RegresoArma : MonoBehaviour
{
    public float caidaMaxima = 10f;      // metros por debajo de su posición inicial
    public float distanciaMaxima = 80f;  // metros desde su posición inicial

    Vector3 posicionInicial;
    Quaternion rotacionInicial;
    Rigidbody rb;
    XRBaseInteractable interactable;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        interactable = GetComponent<XRBaseInteractable>();
        posicionInicial = transform.position;
        rotacionInicial = transform.rotation;
    }

    void FixedUpdate()
    {
        if (interactable != null && interactable.isSelected) return; // la tienes en la mano

        bool seCayo = transform.position.y < posicionInicial.y - caidaMaxima;
        bool muyLejos = (transform.position - posicionInicial).sqrMagnitude > distanciaMaxima * distanciaMaxima;
        if (!seCayo && !muyLejos) return;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = posicionInicial;
        rb.rotation = rotacionInicial;
        transform.SetPositionAndRotation(posicionInicial, rotacionInicial);
    }
}
