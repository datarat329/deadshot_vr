using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;

namespace DeadShotAR
{
    /// <summary>
    /// Diagnóstico mínimo: muestra en pantalla el estado real de la sesión ARCore.
    /// No tiene cámara alternativa, giroscopio ni lógica de juego: solo observa.
    /// </summary>
    public class ARDiagnostico : MonoBehaviour
    {
        public ARSession sesion;
        public ARPlaneManager planos;
        public ARCameraManager camaraAR;

        readonly List<string> historial = new List<string>();
        GUIStyle estilo;
        GUIStyle estiloTitulo;
        Texture2D fondo;

        void OnEnable()
        {
            ARSession.stateChanged += AlCambiarEstado;
        }

        void OnDisable()
        {
            ARSession.stateChanged -= AlCambiarEstado;
        }

        void Start()
        {
            estilo = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26,
                wordWrap = true,
                normal = { textColor = Color.white }
            };
            estiloTitulo = new GUIStyle(estilo)
            {
                fontSize = 34,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.78f, 0.3f) }
            };
            fondo = new Texture2D(1, 1);
            fondo.SetPixel(0, 0, new Color(0.03f, 0.03f, 0.05f, 0.88f));
            fondo.Apply();

            Registrar("Inicio de la escena. Estado=" + ARSession.state);
        }

        void AlCambiarEstado(ARSessionStateChangedEventArgs e)
        {
            Registrar("Cambio de estado -> " + e.state);
        }

        void Registrar(string texto)
        {
            string linea = Time.timeSinceLevelLoad.ToString("0.0") + " s  " + texto;
            historial.Add(linea);
            if (historial.Count > 9) historial.RemoveAt(0);
            Debug.Log("[DeadShot Diag] " + linea);
        }

        void OnGUI()
        {
            float ancho = Mathf.Min(Screen.width - 20f, 1000f);
            float alto = Mathf.Min(Screen.height - 20f, 900f);
            float x = 10f;
            float y = 10f;

            GUI.DrawTexture(new Rect(x, y, ancho, alto), fondo);

            var estado = ARSession.state;
            bool activo = estado == ARSessionState.SessionTracking;

            GUI.Label(new Rect(x + 20f, y + 16f, ancho - 40f, 45f),
                "DIAGNOSTICO ARCORE - DeadShot", estiloTitulo);
            GUI.Label(new Rect(x + 20f, y + 66f, ancho - 40f, 42f),
                activo ? "● SESION AR ACTIVA" : "● SESION AR NO ACTIVA",
                new GUIStyle(estiloTitulo)
                {
                    normal = { textColor = activo ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.45f, 0.45f) }
                });

            var sb = new StringBuilder();
            sb.AppendLine("Estado: ").Append(estado);
            sb.AppendLine("Motivo: ").Append(ARSession.notTrackingReason);

            var general = XRGeneralSettings.Instance;
            var manager = general != null ? general.Manager : null;
            string loader = "sin manager";
            string init = "n/d";
            if (manager != null)
            {
                init = manager.isInitializationComplete ? "completa" : "pendiente";
                loader = manager.activeLoader == null ? "NINGUN loader activo" : manager.activeLoader.name;
            }
            sb.AppendLine("Loader: ").Append(loader);
            sb.AppendLine("Inicializacion XR: ").Append(init);

            string permiso = "n/d";
#if UNITY_ANDROID && !UNITY_EDITOR
            permiso = UnityEngine.Android.Permission.HasUserAuthorizedPermission(
                UnityEngine.Android.Permission.Camera) ? "concedido" : "denegado";
#endif
            sb.AppendLine("Permiso de camara: ").Append(permiso);

            string camara = camaraAR == null ? "sin ARCameraManager"
                : (camaraAR.subsystem == null ? "sin subsystem de camara" : "subsystem de camara presente");
            sb.AppendLine("Camara AR: ").Append(camara);

            int numeroPlanos = planos == null ? 0 : planos.trackables.count;
            sb.AppendLine("Planos detectados: ").Append(numeroPlanos);
            sb.AppendLine("Sesion habilitada: ").Append(sesion == null ? "n/d" : sesion.enabled.ToString());
            sb.AppendLine("Pantalla: ").Append(Screen.width).Append("x").Append(Screen.height);
            sb.AppendLine("Tiempo: ").Append(Time.timeSinceLevelLoad.ToString("0.0")).Append(" s");

            GUI.Label(new Rect(x + 20f, y + 116f, ancho - 40f, 430f), sb.ToString(), estilo);

            var hist = new StringBuilder("HISTORIAL:\n");
            foreach (var linea in historial) hist.AppendLine(linea);
            GUI.Label(new Rect(x + 20f, y + 560f, ancho - 40f, alto - 580f), hist.ToString(), estilo);
        }
    }
}
