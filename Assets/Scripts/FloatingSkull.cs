using UnityEngine;

namespace DeadShotAR
{
    /// <summary>
    /// Calavera flotante: se mantiene suspendida, gira lentamente y se destruye
    /// cuando recibe un hechizo del jugador.
    /// </summary>
    public class FloatingSkull : MonoBehaviour
    {
        ARSkullGame juego;
        Vector3 posicionBase;
        float fase;
        float velocidadGiro;
        bool impactado;

        public bool Impactado => impactado;

        /// <summary>Posición de la zona donde se creó; se libera al destruir la calavera.</summary>
        public Vector3 PosicionZona => posicionBase;

        public void Configurar(ARSkullGame juegoReferencia, Vector3 posicion, float faseInicial)
        {
            juego = juegoReferencia;
            posicionBase = posicion;
            fase = faseInicial;
            velocidadGiro = Random.Range(18f, 36f) * (Random.value > 0.5f ? 1f : -1f);
        }

        void Update()
        {
            if (impactado) return;
            transform.position = posicionBase + Vector3.up * Mathf.Sin(Time.time * 1.7f + fase) * 0.055f;
            transform.Rotate(Vector3.up, velocidadGiro * Time.deltaTime, Space.Self);
        }

        public void RecibirDisparo()
        {
            if (impactado) return;
            impactado = true;
            if (juego != null) juego.CalaveraDestruida(this);
            Destroy(gameObject);
        }
    }
}
