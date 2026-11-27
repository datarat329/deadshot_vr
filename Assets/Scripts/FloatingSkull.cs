using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace DeadShotAR
{
    /// <summary>
    /// Calavera flotante: sigue constantemente al plano real donde apareció
    /// (ARCore corrige la pose del plano en cada frame), gira lentamente y se
    /// destruye cuando recibe un hechizo del jugador.
    /// </summary>
    public class FloatingSkull : MonoBehaviour
    {
        const float AlturaFlotante = 0.38f;

        ARSkullGame juego;
        Vector3 posicionFija;
        Vector3 puntoLocal;
        ARPlane plano;
        float fase;
        float velocidadGiro;
        bool impactado;

        public bool Impactado => impactado;

        /// <summary>Posición de la zona donde se creó; se libera al destruir la calavera.</summary>
        public Vector3 PosicionZona => posicionFija;

        public void Configurar(ARSkullGame juegoReferencia, Vector3 posicion, float faseInicial,
            ARPlane planoReferencia = null)
        {
            juego = juegoReferencia;
            posicionFija = posicion;
            plano = planoReferencia;
            puntoLocal = plano ? plano.transform.InverseTransformPoint(posicion) : Vector3.zero;
            fase = faseInicial;
            velocidadGiro = Random.Range(18f, 36f) * (Random.value > 0.5f ? 1f : -1f);
        }

        void Update()
        {
            if (impactado) return;

            // Si el plano se mueve o ARCore reajusta el mundo, la calavera se
            // recalcula desde su punto local: así conserva la profundidad real y
            // no queda pegada a la pantalla.
            Vector3 basePlano = plano ? plano.transform.TransformPoint(puntoLocal) : posicionFija;
            float oscilacion = Mathf.Sin(Time.time * 1.7f + fase) * 0.055f;
            transform.position = basePlano + Vector3.up * (AlturaFlotante + oscilacion);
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
