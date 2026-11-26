using System;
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
    /// Todo el dibujado está protegido para que un error nunca deje la pantalla vacía.
    /// </summary>
    public class ARDiagnostico : MonoBehaviour
    {
        public ARSession sesion;
        public ARPlaneManager planos;
        public ARCameraManager camaraAR;

        readonly List<string> historial = new List<string>();
        GUIStyle estilo;
        GUIStyle estiloTitulo;
        string ultimoError = "";

        void OnEnable()
        {
            ARSession.stateChanged += AlCambiarEstado;
            Application.logMessageReceived += AlRegistrarLog;
        }

        void OnDisable()
        {
            ARSession.stateChanged -= AlCambiarEstado;
            Application.logMessageReceived -= AlRegistrarLog;
        }

        void AlRegistrarLog(string condicion, string traza, LogType tipo)
        {
            if (tipo != LogType.Error && tipo != LogType.Exception) return;
            ultimoError = condicion + "\n" + traza;
        }

        void AlCambiarEstado(ARSessionStateChangedEventArgs e)
        {
            Registrar("Cambio de estado -> " + e.state);
        }

        void Registrar(string texto)
        {
            string linea = Time.timeSinceLevelLoad.ToString("0.0") + " s  " + texto;
            historial.Add(linea);
            if (historial.Count > 8) historial.RemoveAt(0);
            Debug.Log("[DeadShot Diag] " + linea);
        }

        /// <summary>
        /// Crea los estilos sin depender de GUI.skin, que en Android todavía no
        /// existe cuando se llama a Start. Se ejecuta dentro de OnGUI.
        /// </summary>
        void AsegurarEstilos()
        {
            if (estilo != null) return;

            estilo = new GUIStyle
            {
                fontSize = Mathf.Max(18, Mathf.RoundToInt(Screen.height * 0.035f)),
                wordWrap = true,
                alignment = TextAnchor.UpperLeft
            };
            estilo.normal.textColor = Color.white;

            estiloTitulo = new GUIStyle(estilo)
            {
                fontSize = estilo.fontSize + 8,
                fontStyle = FontStyle.Bold
            };
            estiloTitulo.normal.textColor = new Color(1f, 0.78f, 0.3f);

            Registrar("Panel listo. Estado=" + ARSession.state);
        }

        void OnGUI()
        {
            // Primero dibujamos algo sí o sí, aunque el resto falle.
            var rect = new Rect(8f, 8f, Mathf.Max(320f, Screen.width - 16f),
                Mathf.Max(240f, Screen.height - 16f));
            GUI.Box(rect, "");

            try
            {
                AsegurarEstilos();

                var estado = ARSession.state;
                bool activo = estado == ARSessionState.SessionTracking;

                GUI.Label(new Rect(rect.x + 16f, rect.y + 10f, rect.width - 32f, 44f),
                    "DIAGNOSTICO ARCORE - DeadShot", estiloTitulo);

                var estiloEstado = new GUIStyle(estiloTitulo);
                estiloEstado.normal.textColor = activo
                    ? new Color(0.4f, 1f, 0.5f)
                    : new Color(1f, 0.45f, 0.45f);
                GUI.Label(new Rect(rect.x + 16f, rect.y + 52f, rect.width - 32f, 42f),
                    activo ? "SESION AR ACTIVA" : "SESION AR NO ACTIVA", estiloEstado);

                float y = rect.y + 100f;
                float altoLinea = estilo.fontSize + 6f;

                var sb = new StringBuilder();
                sb.Append("Estado: ").AppendLine(estado.ToString());
                sb.Append("Motivo: ").AppendLine(ARSession.notTrackingReason.ToString());

                var general = XRGeneralSettings.Instance;
                var manager = general != null ? general.Manager : null;
                string loader = "sin manager";
                string init = "n/d";
                if (manager != null)
                {
                    init = manager.isInitializationComplete ? "completa" : "pendiente";
                    loader = manager.activeLoader == null
                        ? "NINGUN loader activo"
                        : manager.activeLoader.name;
                }
                sb.Append("Loader: ").AppendLine(loader);
                sb.Append("Inicializacion XR: ").AppendLine(init);

                string permiso = "n/d";
#if UNITY_ANDROID && !UNITY_EDITOR
                permiso = UnityEngine.Android.Permission.HasUserAuthorizedPermission(
                    UnityEngine.Android.Permission.Camera) ? "concedido" : "denegado";
#endif
                sb.Append("Permiso de camara: ").AppendLine(permiso);

                string camara = camaraAR == null ? "sin ARCameraManager"
                    : (camaraAR.subsystem == null ? "sin subsystem de camara" : "subsystem de camara presente");
                sb.Append("Camara AR: ").AppendLine(camara);
                sb.Append("Planos detectados: ").AppendLine(planos == null ? "0" : planos.trackables.count.ToString());
                sb.Append("Sesion habilitada: ").AppendLine(sesion == null ? "n/d" : sesion.enabled.ToString());
                sb.Append("Pantalla: ").Append(Screen.width).Append("x").AppendLine(Screen.height.ToString());
                sb.Append("Tiempo: ").Append(Time.timeSinceLevelLoad.ToString("0.0")).AppendLine(" s");

                GUI.Label(new Rect(rect.x + 16f, y, rect.width - 32f, 12f * altoLinea), sb.ToString(), estilo);
                y += 12f * altoLinea + 8f;

                if (!string.IsNullOrEmpty(ultimoError))
                {
                    GUI.Label(new Rect(rect.x + 16f, y, rect.width - 32f, 160f),
                        "ERROR:\n" + ultimoError, estilo);
                    y += 160f;
                }

                var hist = new StringBuilder("HISTORIAL:\n");
                foreach (var linea in historial) hist.AppendLine(linea);
                GUI.Label(new Rect(rect.x + 16f, y, rect.width - 32f, Mathf.Max(60f, rect.y + rect.height - y - 12f)),
                    hist.ToString(), estilo);
            }
            catch (Exception e)
            {
                GUI.Label(new Rect(rect.x + 16f, rect.y + 10f, rect.width - 32f, rect.height - 20f),
                    "ERROR EN EL PANEL:\n" + e, estilo ?? new GUIStyle());
            }
        }
    }
}
