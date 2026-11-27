using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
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

        string fuente = "SIN POSE";
        int muestras;
        Vector3 ultimaPosicion;

        /// <summary>Texto corto para el HUD: origen de la pose y número de muestras.</summary>
        public string Diagnostico => fuente + " · " + muestras;

        void OnEnable()
        {
            Application.onBeforeRender += AplicarPose;
        }

        void OnDisable()
        {
            Application.onBeforeRender -= AplicarPose;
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

            // ARCore registra HandheldARInputDevice cuando Input System está activo.
            // Leemos el control directamente para evitar depender de los enlaces
            // de un InputAction (que pueden quedar sin resolver en el dispositivo).
            if (LeerInputSystem(out posicion, out rotacion, out origen) ||
                LeerXRClasico(out posicion, out rotacion, out origen))
            {
                var t = camara.transform;
                t.localPosition = posicion;
                t.localRotation = rotacion;
                ultimaPosicion = t.position;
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

            if (!LeerNodo(XRNode.CenterEye, ref posicion, ref rotacion, ref origen))
                LeerNodo(XRNode.Head, ref posicion, ref rotacion, ref origen);
            return !string.IsNullOrEmpty(origen);
        }

        bool LeerNodo(XRNode nodo, ref Vector3 posicion, ref Quaternion rotacion, ref string origen)
        {
            dispositivosXR.Clear();
            InputDevices.GetDevicesAtXRNode(nodo, dispositivosXR);
            for (int i = 0; i < dispositivosXR.Count; i++)
            {
                var dispositivo = dispositivosXR[i];
                bool hayPosicion =
                    dispositivo.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out posicion) ||
                    dispositivo.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyePosition, out posicion);
                bool hayRotacion =
                    dispositivo.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out rotacion) ||
                    dispositivo.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyeRotation, out rotacion);

                if (!hayPosicion || !hayRotacion) continue;
                origen = "POSE XR " + nodo;
                return true;
            }
            return false;
        }
    }
}
