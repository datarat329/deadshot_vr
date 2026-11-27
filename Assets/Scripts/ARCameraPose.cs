using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.XR;
#endif

namespace DeadShotAR
{
    /// <summary>
    /// Mueve la cámara AR con la pose que informa ARCore. Es una fuente directa:
    /// no depende de que TrackedPoseDriver tenga bien resueltos sus enlaces.
    /// La pose XR se aplica como transform LOCAL de la cámara, igual que hace
    /// TrackedPoseDriver, porque está expresada respecto al XR Origin.
    /// </summary>
    public sealed class ARCameraPose : MonoBehaviour
    {
        public Camera camara;

        readonly List<UnityEngine.XR.InputDevice> dispositivosXR = new List<UnityEngine.XR.InputDevice>();
        readonly List<UnityEngine.XR.InputDevice> todosLosDispositivosXR = new List<UnityEngine.XR.InputDevice>();

        string fuente = "SIN POSE";
        int muestras;

        /// <summary>Texto corto para el HUD: origen de la pose y número de muestras.</summary>
        public string Diagnostico => fuente + " · " + muestras;

        /// <summary>Estado detallado de subsistemas y dispositivos, para diagnóstico en el teléfono.</summary>
        public string DiagnosticoDetallado
        {
            get
            {
                int disp = 0;
#if ENABLE_INPUT_SYSTEM
                disp = InputSystem.devices.Count;
#endif
                dispositivosXR.Clear();
                InputDevices.GetDevicesAtXRNode(XRNode.CenterEye, dispositivosXR);
                int centro = dispositivosXR.Count;
                InputDevices.GetDevicesAtXRNode(XRNode.Head, dispositivosXR);
                int cabeza = dispositivosXR.Count;
                InputDevices.GetDevices(todosLosDispositivosXR);
                int todos = todosLosDispositivosXR.Count;

                var input = FindAnyObjectByType<ARInputManager>();
                string sub = input == null ? "NO INPUT" :
                    input.subsystem == null ? "SUB NULL" :
                    input.subsystem.running ? "SUB ON" : "SUB OFF";

                string mgr = XRGeneralSettings.Instance != null &&
                             XRGeneralSettings.Instance.Manager != null &&
                             XRGeneralSettings.Instance.Manager.activeLoader != null
                    ? "LOADER" : "NO LOADER";

                return "DIAG disp=" + disp + " xr=" + centro + "/" + cabeza + "/" + todos +
                       " " + sub + " " + mgr;
            }
        }

#if ENABLE_INPUT_SYSTEM
        /// <summary>
        /// ARCore registra su dispositivo de Input System en BeforeSceneLoad, pero
        /// si el loader aún no está presente ese registro se omite. Aquí se fuerza
        /// en SubsystemRegistration, antes que cualquier otro evento de arranque.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void RegistrarDispositivoARCore()
        {
            var tipo = Type.GetType("UnityEngine.XR.ARSubsystems.HandheldARInputDevice, Unity.XR.ARSubsystems");
            if (tipo == null) return;

            InputSystem.RegisterLayout(tipo, matches: new InputDeviceMatcher()
                .WithInterface(XRUtilities.InterfaceMatchAnyVersion)
                .WithProduct("(ARCore)"));
        }
#endif

        void OnEnable()
        {
            Application.onBeforeRender += AplicarPose;
            StartCoroutine(ReintentarInputManager());
        }

        void OnDisable()
        {
            Application.onBeforeRender -= AplicarPose;
        }

        /// <summary>
        /// Si ARInputManager se activó antes de que XRGeneralSettings tuviera un
        /// loader activo, no consiguió subsystem. Lo reactivamos unos segundos
        /// hasta que el subsistema de entrada exista.
        /// </summary>
        IEnumerator ReintentarInputManager()
        {
            for (int i = 0; i < 12; i++)
            {
                yield return new WaitForSeconds(0.25f);
                if (muestras > 0) yield break;

                var input = FindAnyObjectByType<ARInputManager>();
                if (input != null && input.subsystem == null)
                {
                    input.enabled = false;
                    input.enabled = true;
                }
            }
        }

        void LateUpdate()
        {
            AplicarPose();
        }

        void AplicarPose()
        {
            if (!camara) camara = Camera.main;
            if (!camara) return;

            Vector3 posicion;
            Quaternion rotacion;
            string origen;

            if (LeerInputSystem(out posicion, out rotacion, out origen) ||
                LeerXRClasico(out posicion, out rotacion, out origen))
            {
                var t = camara.transform;
                t.localPosition = posicion;
                t.localRotation = rotacion;
                fuente = origen;
                muestras++;
            }
        }

#if ENABLE_INPUT_SYSTEM
        bool LeerInputSystem(out Vector3 posicion, out Quaternion rotacion, out string origen)
        {
            posicion = Vector3.zero;
            rotacion = Quaternion.identity;
            origen = "";

            var devices = InputSystem.devices;
            for (int d = 0; d < devices.Count; d++)
            {
                var dispositivo = devices[d];
                var controles = dispositivo.allControls;
                InputControl<Vector3> controlPosicion = null;
                InputControl<Quaternion> controlRotacion = null;

                for (int c = 0; c < controles.Count; c++)
                {
                    var control = controles[c];
                    string ruta = control.path;
                    if (controlPosicion == null &&
                        (ruta.EndsWith("/devicePosition") || ruta.EndsWith("/centerEyePosition")))
                        controlPosicion = control as InputControl<Vector3>;
                    else if (controlRotacion == null &&
                        (ruta.EndsWith("/deviceRotation") || ruta.EndsWith("/centerEyeRotation")))
                        controlRotacion = control as InputControl<Quaternion>;
                }

                if (controlPosicion == null || controlRotacion == null) continue;

                posicion = controlPosicion.ReadValue();
                rotacion = controlRotacion.ReadValue();
                origen = "POSE InputSystem";
                return true;
            }

            return false;
        }
#else
        bool LeerInputSystem(out Vector3 posicion, out Quaternion rotacion, out string origen)
        {
            posicion = Vector3.zero;
            rotacion = Quaternion.identity;
            origen = "";
            return false;
        }
#endif

        bool LeerXRClasico(out Vector3 posicion, out Quaternion rotacion, out string origen)
        {
            posicion = Vector3.zero;
            rotacion = Quaternion.identity;
            origen = "";

            if (!LeerNodo(XRNode.CenterEye, ref posicion, ref rotacion, ref origen) &&
                !LeerNodo(XRNode.Head, ref posicion, ref rotacion, ref origen))
            {
                // Último recurso: ARCore puede publicar el dispositivo sin
                // asignarlo a un nodo concreto. Lo buscamos en la lista global.
                todosLosDispositivosXR.Clear();
                InputDevices.GetDevices(todosLosDispositivosXR);
                for (int i = 0; i < todosLosDispositivosXR.Count; i++)
                {
                    if (LeerDispositivo(todosLosDispositivosXR[i], ref posicion, ref rotacion))
                    {
                        origen = "POSE XR ALL";
                        return true;
                    }
                }
            }
            return !string.IsNullOrEmpty(origen);
        }

        bool LeerNodo(XRNode nodo, ref Vector3 posicion, ref Quaternion rotacion, ref string origen)
        {
            dispositivosXR.Clear();
            InputDevices.GetDevicesAtXRNode(nodo, dispositivosXR);
            for (int i = 0; i < dispositivosXR.Count; i++)
            {
                if (!LeerDispositivo(dispositivosXR[i], ref posicion, ref rotacion)) continue;
                origen = "POSE XR " + nodo;
                return true;
            }
            return false;
        }

        bool LeerDispositivo(UnityEngine.XR.InputDevice dispositivo,
            ref Vector3 posicion, ref Quaternion rotacion)
        {
            bool hayPosicion =
                dispositivo.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out posicion) ||
                dispositivo.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyePosition, out posicion);
            bool hayRotacion =
                dispositivo.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out rotacion) ||
                dispositivo.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyeRotation, out rotacion);
            return hayPosicion && hayRotacion;
        }
    }
}
