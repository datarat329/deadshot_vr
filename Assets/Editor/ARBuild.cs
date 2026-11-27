using System;
using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARCore;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;

namespace DeadShotAR.Editor
{
    /// <summary>
    /// Crea la escena AR y compila el APK. Se puede ejecutar desde el menú o en batch:
    /// Unity.exe -batchmode -quit -projectPath ... -executeMethod DeadShotAR.Editor.ARBuild.BuildApk
    /// </summary>
    public static class ARBuild
    {
        const string Escena = "Assets/Scenes/CalaverasAR.unity";
        const string RutaCalavera = "Assets/Models/Calavera.fbx";

        [MenuItem("DeadShot AR/Generar escena y compilar APK")]
        public static void BuildApk()
        {
            string raiz = Path.GetDirectoryName(Application.dataPath);
            string apk = Path.Combine(raiz, "Builds", "DeadShot.apk");
            string informePath = Path.Combine(raiz, "Builds", "build-result.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(apk));

            Debug.Log("[DeadShot AR] Cambiando a Android...");
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            Debug.Log("[DeadShot AR] Configurando Android...");
            ConfigurarAndroid();
            HabilitarARCore();
            AsegurarDefineVR();
            GenerarEscena();

            var opciones = new BuildPlayerOptions
            {
                scenes = new[] { Escena },
                locationPathName = apk,
                target = BuildTarget.Android,
                // La instalación actual del módulo Android solo trae las librerías
                // estáticas IL2CPP de la variante Development; Release está incompleta.
                options = BuildOptions.Development
            };

            Debug.Log("[DeadShot AR] Compilando APK en " + apk);
            BuildReport informe = BuildPipeline.BuildPlayer(opciones);

            string texto = "Resultado: " + informe.summary.result + Environment.NewLine +
                           "Errores: " + informe.summary.totalErrors + Environment.NewLine +
                           "Avisos: " + informe.summary.totalWarnings + Environment.NewLine +
                           "Tamaño: " + informe.summary.totalSize + " bytes" + Environment.NewLine +
                           "APK: " + apk;
            File.WriteAllText(informePath, texto);
            Debug.Log("[DeadShot AR] " + texto);

            if (informe.summary.result != BuildResult.Succeeded)
                throw new Exception("[DeadShot AR] Falló la compilación. Ver " + informePath);
        }

        static void ConfigurarAndroid()
        {
            // Unity 6 permite indicar las herramientas externas desde código.
            // Se usan las variables de entorno o la ruta estándar de Android SDK.
            string sdk = Environment.GetEnvironmentVariable("ANDROID_HOME");
            if (string.IsNullOrEmpty(sdk)) sdk = Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT");
            if (string.IsNullOrEmpty(sdk))
                sdk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk");
            if (Directory.Exists(sdk))
            {
                AndroidExternalToolsSettings.sdkRootPath = sdk;
                EditorPrefs.SetString("AndroidSdkRoot", sdk);
                string ndkPadre = Path.Combine(sdk, "ndk");
                if (Directory.Exists(ndkPadre))
                {
                    var versiones = Directory.GetDirectories(ndkPadre);
                    string elegido = System.Array.Find(versiones,
                        v => v.Contains("27.2.12479018"));
                    if (string.IsNullOrEmpty(elegido) && versiones.Length > 0) elegido = versiones[0];
                    if (!string.IsNullOrEmpty(elegido))
                    {
                        AndroidExternalToolsSettings.ndkRootPath = elegido;
                        EditorPrefs.SetString("AndroidNdkRoot", elegido);
                    }
                }
            }

            string jdk = Environment.GetEnvironmentVariable("JAVA_HOME");
            if (!string.IsNullOrEmpty(jdk) && Directory.Exists(jdk))
            {
                AndroidExternalToolsSettings.jdkRootPath = jdk;
                EditorPrefs.SetString("JdkPath", jdk);
            }

            Debug.Log("[DeadShot AR] SDK=" + AndroidExternalToolsSettings.sdkRootPath +
                      " | JDK=" + AndroidExternalToolsSettings.jdkRootPath);

            PlayerSettings.companyName = "DeadShot";
            PlayerSettings.productName = "DeadShot";
            PlayerSettings.bundleVersion = "1.1";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.deadshot.ar");
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
        }

        /// <summary>
        /// ARCore solo registra su dispositivo de entrada XR (HandheldARInputDevice)
        /// cuando ENABLE_VR está definido. Sin ese símbolo, TrackedPoseDriver no
        /// recibe la pose del teléfono y la cámara virtual se queda quieta.
        /// </summary>
        static void AsegurarDefineVR()
        {
            string simbolos = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Android);
            var lista = new System.Collections.Generic.List<string>(
                simbolos.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries));
            if (!lista.Contains("ENABLE_VR"))
            {
                lista.Add("ENABLE_VR");
                PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Android,
                    string.Join(";", lista));
            }
        }

        static void HabilitarARCore()
        {
            const string rutaGeneral = "Assets/XR/Settings/XRGeneralSettingsPerBuildTarget.asset";
            Directory.CreateDirectory("Assets/XR/Settings");

            var generalContenedor = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(rutaGeneral);
            if (generalContenedor == null)
            {
                generalContenedor = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(generalContenedor, rutaGeneral);
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, generalContenedor, true);
            }

            if (!generalContenedor.HasSettingsForBuildTarget(BuildTargetGroup.Android))
                generalContenedor.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);

            var general = generalContenedor.SettingsForBuildTarget(BuildTargetGroup.Android);
            general.InitManagerOnStart = true;

            if (general.Manager == null)
            {
                var manager = ScriptableObject.CreateInstance<XRManagerSettings>();
                manager.name = "ARCore Loader Manager";
                AssetDatabase.AddObjectToAsset(manager, rutaGeneral);
                general.Manager = manager;
                EditorUtility.SetDirty(general);
            }

            // ARCore obligatorio: DeadShot es un juego de RA real, no una ilusión
            // con cámara. Así el manifiesto declara com.google.ar.core como required
            // y nunca se activa una ruta simulada.
            var ajustesARCore = UnityEditor.XR.ARCore.ARCoreSettings.GetOrCreateSettings();
            ajustesARCore.requirement = UnityEditor.XR.ARCore.ARCoreSettings.Requirement.Required;
            ajustesARCore.depth = UnityEditor.XR.ARCore.ARCoreSettings.Requirement.Optional;
            EditorUtility.SetDirty(ajustesARCore);

            bool asignado = XRPackageMetadataStore.IsLoaderAssigned(typeof(ARCoreLoader).FullName, BuildTargetGroup.Android);
            if (!asignado)
            {
                bool ok = XRPackageMetadataStore.AssignLoader(general.Manager, typeof(ARCoreLoader).FullName, BuildTargetGroup.Android);
                Debug.Log("[DeadShot AR] ARCore loader asignado: " + ok);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static void GenerarEscena()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Sesión AR.
            var sesionGo = new GameObject("AR Session");
            var sesion = sesionGo.AddComponent<ARSession>();

            // Origen XR con cámara y gestores de planos/raycasts.
            var origenGo = new GameObject("XR Origin");
            var origen = origenGo.AddComponent<XROrigin>();

            // SIN ESTE COMPONENTE NO HAY POSE: ARInputManager inicia el
            // XRInputSubsystem. La sesión y los planos pueden funcionar, pero
            // TrackedPoseDriver no recibe devicePosition/deviceRotation y la
            // cámara virtual queda fija. Es obligatorio en AR Foundation 6.
            origenGo.AddComponent<ARInputManager>();

            // Jerarquía oficial: XR Origin > Camera Offset > Main Camera.
            var offsetGo = new GameObject("Camera Offset");
            offsetGo.transform.SetParent(origenGo.transform, false);
            origen.CameraFloorOffsetObject = offsetGo;
            // Recomendación oficial de AR Foundation: sin desplazamiento de altura
            // añadido. La pose del dispositivo llega directamente desde ARCore.
            origen.CameraYOffset = 0f;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(offsetGo.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 68f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 100f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<ARCameraManager>();
            camGo.AddComponent<ARCameraBackground>();

            // Configuración EXACTA del menú oficial "XR Origin (Mobile AR)" de
            // AR Foundation (XROriginCreateUtil.CreateARMainCamera): un
            // TrackedPoseDriver con dos enlaces por eje, uno genérico XRHMD y
            // otro específico de HandheldARInputDevice. Es la ruta que Unity
            // usa en sus ejemplos oficiales y la que mueve la cámara con ARCore.
            var tpd = camGo.AddComponent<TrackedPoseDriver>();
            var posicion = new InputAction("Position",
                binding: "<XRHMD>/centerEyePosition", expectedControlType: "Vector3");
            posicion.AddBinding("<HandheldARInputDevice>/devicePosition");
            var rotacion = new InputAction("Rotation",
                binding: "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion");
            rotacion.AddBinding("<HandheldARInputDevice>/deviceRotation");
            tpd.positionInput = new InputActionProperty(posicion);
            tpd.rotationInput = new InputActionProperty(rotacion);
            tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            tpd.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            tpd.ignoreTrackingState = false;

            // Diagnóstico del HUD. Ya no mueve la cámara si TrackedPoseDriver
            // tiene sus acciones resueltas; solo informa del origen de la pose.
            var controlPose = camGo.AddComponent<ARCameraPose>();
            controlPose.camara = cam;

            origen.Camera = cam;

            var raycasts = origenGo.AddComponent<ARRaycastManager>();
            var planos = origenGo.AddComponent<ARPlaneManager>();
            planos.planePrefab = CrearPrefabPlano();
            planos.requestedDetectionMode = UnityEngine.XR.ARSubsystems.PlaneDetectionMode.Horizontal;

            // Reticle: anillo que marca dónde se detectó una superficie.
            var reticle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            reticle.name = "Reticle";
            UnityEngine.Object.DestroyImmediate(reticle.GetComponent<Collider>());
            reticle.transform.localScale = new Vector3(0.22f, 0.006f, 0.22f);
            // Sprites/Default siempre está incluido; Unlit/Color puede ser
            // eliminado por el stripping y entonces Unity pinta el objeto de magenta.
            var matReticle = new Material(Shader.Find("Sprites/Default"))
            {
                color = new Color(0.5f, 1f, 0.9f, 0.85f)
            };
            reticle.GetComponent<Renderer>().sharedMaterial = matReticle;
            reticle.SetActive(false);

            // Controlador del juego.
            var juegoGo = new GameObject("DeadShot AR Game");
            var juego = juegoGo.AddComponent<ARSkullGame>();
            juego.sesionAR = sesion;
            juego.raycastManager = raycasts;
            juego.planeManager = planos;
            juego.camara = cam;
            juego.reticle = reticle;
            juego.prefabCalavera = AssetDatabase.LoadAssetAtPath<GameObject>(RutaCalavera);
            if (!juego.prefabCalavera)
                Debug.LogWarning("[DeadShot AR] No se encontró " + RutaCalavera + "; se usará calavera de reserva.");

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, Escena);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Escena, true) };
            AssetDatabase.SaveAssets();
        }

        static GameObject CrearPrefabPlano()
        {
            const string ruta = "Assets/Prefabs/PlanoAR.prefab";
            const string rutaMaterial = "Assets/Materials/PlanoAR.mat";
            Directory.CreateDirectory("Assets/Prefabs");
            Directory.CreateDirectory("Assets/Materials");

            // El material DEBE ser un asset. Si se crea solo en memoria, al guardar
            // el prefab la referencia queda en fileID:0 y Unity pinta la malla del
            // plano de magenta (el cuadro que se desplazaba por la pantalla).
            var shader = Shader.Find("Sprites/Default");
            if (!shader) shader = Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(rutaMaterial);
            if (!mat)
            {
                mat = new Material(shader) { name = "PlanoAR" };
                AssetDatabase.CreateAsset(mat, rutaMaterial);
            }
            else
            {
                mat.shader = shader;
            }
            mat.color = new Color(0.35f, 0.85f, 1f, 0.28f);
            EditorUtility.SetDirty(mat);

            var go = new GameObject("PlanoAR");
            go.AddComponent<ARPlane>();
            go.AddComponent<MeshFilter>();
            var meshRenderer = go.AddComponent<MeshRenderer>();
            go.AddComponent<ARPlaneMeshVisualizer>();
            go.AddComponent<MeshCollider>();
            meshRenderer.sharedMaterial = mat;

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, ruta);
            AssetDatabase.SaveAssets();
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }
    }
}
