using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class ControlJugador : MonoBehaviour
{
    public float velocidad = 4.5f;
    public float velocidadRotacion = 12.0f;
    public float gravedad = -9.81f;
    public Transform camaraTransform;

    private CharacterController controller;
    private Animator animator;
    private Vector3 velocidadVertical;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();

        // Si no se asigna la cámara a mano, busca la Main Camera activa
        if (camaraTransform == null && Camera.main != null)
        {
            camaraTransform = Camera.main.transform;
        }
    }

    void Update()
    {
        // Adherencia al suelo
        if (controller.isGrounded && velocidadVertical.y < 0)
        {
            velocidadVertical.y = -2f;
        }

        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");
        Vector3 entrada = new Vector3(horizontal, 0f, vertical).normalized;

        if (entrada.magnitude >= 0.1f)
        {
            // Obtener hacia dónde apunta la cámara en el plano horizontal (ignorar inclinación vertical)
            Vector3 camForward = camaraTransform.forward;
            Vector3 camRight = camaraTransform.right;
            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();

            // Dirección relativa a la cámara: W siempre irá hacia donde mira la cámara
            Vector3 direccionMovimiento = (camForward * entrada.z + camRight * entrada.x).normalized;

            // Rotar al mapache suavemente hacia esa dirección
            float anguloObjetivo = Mathf.Atan2(direccionMovimiento.x, direccionMovimiento.z) * Mathf.Rad2Deg;
            float anguloSuave = Mathf.LerpAngle(transform.eulerAngles.y, anguloObjetivo, Time.deltaTime * velocidadRotacion);
            transform.rotation = Quaternion.Euler(0f, anguloSuave, 0f);

            // Desplazamiento
            controller.Move(direccionMovimiento * velocidad * Time.deltaTime);

            if (animator != null) animator.SetFloat("Speed", entrada.magnitude);
        }
        else
        {
            if (animator != null) animator.SetFloat("Speed", 0f);
        }

        // Gravedad
        velocidadVertical.y += gravedad * Time.deltaTime;
        controller.Move(velocidadVertical * Time.deltaTime);
    }
}