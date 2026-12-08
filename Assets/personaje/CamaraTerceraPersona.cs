using UnityEngine;

public class CamaraTerceraPersona : MonoBehaviour
{
    public Transform objetivo;
    public float distancia = 4.5f;
    public float altura = 1.8f;
    public float sensibilidadMouse = 3.0f;
    public float limiteVerticalMin = -20f;
    public float limiteVerticalMax = 60f;

    private float rotacionX = 15f;
    private float rotacionY = 0f;

    void Start()
    {
        // Ocultar y fijar el cursor en pantalla (presiona ESC en Play para liberarlo)
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (objetivo != null)
        {
            rotacionY = objetivo.eulerAngles.y;
        }
    }

    void LateUpdate()
    {
        if (objetivo == null) return;

        // Entrada del ratón
        rotacionY += Input.GetAxis("Mouse X") * sensibilidadMouse;
        rotacionX -= Input.GetAxis("Mouse Y") * sensibilidadMouse;
        rotacionX = Mathf.Clamp(rotacionX, limiteVerticalMin, limiteVerticalMax);

        // Calcular posición y rotación orbital
        Quaternion rotacion = Quaternion.Euler(rotacionX, rotacionY, 0f);
        Vector3 puntoEnfoque = objetivo.position + Vector3.up * altura;
        Vector3 posicionFinal = puntoEnfoque - (rotacion * Vector3.forward * distancia);

        transform.rotation = rotacion;
        transform.position = posicionFinal;
    }
}