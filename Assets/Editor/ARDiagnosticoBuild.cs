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
using UnityEngine.Rendering;
using UnityEngine.XR.ARCore;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;

namespace DeadShotAR.Editor
{
    /// <summary>
    /// Compila un APK mínimo que solo usa ARCore real. Sin cámara alternativa,
    /// sin giroscopio, sin shader propio y sin el código que libera el loader.
    /// Su único fin es verificar si ARCore arranca en el dispositivo.
    /// </summary>
    public static class ARDiagnosticoBuild
    {
        const string Escena = "Assets/Scenes/DiagnosticoAR.unity";
        const string RutaApk = "Builds/DeadShot_Diagnostico.apk";
        const string PaqueteDiagnostico = "com.deadshot.diag";

        [MenuItem("DeadShot AR/Compilar diagnóstico ARCore")]
        public static void Build()
        {
            string raiz = Path.GetDirectoryName(Application.dataPath);
            string apk = Path.Combine(raiz, RutaApk);
            Directory.CreateDirectory(Path.GetDirectoryName(apk));

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            ConfigurarHerramientas();
            ConfigurarXR();

            string productoAnterior = PlayerSettings.productName;
            string paqueteAnterior = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            var ajustesARCore = UnityEditor.XR.ARCore.ARCoreSettings.GetOrCreateSettings();
            var requisitoAnterior = ajustesARCore.requirement;
            var profundidadAnterior = ajustesARCore.depth;

            try
            {
                // ARCore obligatorio: si el teléfono no lo tuviera, el APK no se instalaría.
                // Eso elimina cualquier duda sobre si se está usando la ruta real.
                ajustesARCore.requirement = UnityEditor.XR.ARCore.ARCoreSettings.Requirement.Required;
                ajustesARCore.depth = UnityEditor.XR.ARCore.ARCoreSettings.Requirement.Optional;
                EditorUtility.SetDirty(ajustesARCore);

                PlayerSettings.productName = "DeadShot Diag";
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PaqueteDiagnostico);
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

                GenerarEscena();

                Debug.Log("[DeadShot Diag] Compilando " + apk);
                var opciones = new BuildPlayerOptions
                {
                    scenes = new[] { Escena },
                    locationPathName = apk,
                    target = BuildTarget.Android,
                    options = BuildOptions.Development
                };
                BuildReport informe = BuildPipeline.BuildPlayer(opciones);
                Debug.Log("[DeadShot Diag] Resultado: " + informe.summary.result +
                          " | Errores: " + informe.summary.totalErrors +
                          " | Avisos: " + informe.summary.totalWarnings);

                if (informe.summary.result != BuildResult.Succeeded)
                    throw new Exception("[DeadShot Diag] Falló la compilación del diagnóstico.");
            }
            finally
            {
                // Dejamos el proyecto principal tal como estaba para no afectar al juego final.
                ajustesARCore.requirement = requisitoAnterior;
                ajustesARCore.depth = profundidadAnterior;
                PlayerSettings.productName = productoAnterior;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, paqueteAnterior);
                EditorUtility.SetDirty(ajustesARCore);
                AssetDatabase.SaveAssets();
            }
        }

        static void ConfigurarHerramientas()
        {
            string sdk = Environment.GetEnvironmentVariable("ANDROID_HOME");
            if (string.IsNullOrEmpty(sdk)) sdk = Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT");
            if (string.IsNullOrEmpty(sdk))
                sdk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk");
            if (!Directory.Exists(sdk)) return;

            AndroidExternalToolsSettings.sdkRootPath = sdk;
            EditorPrefs.SetString("AndroidSdkRoot", sdk);

            string ndkPadre = Path.Combine(sdk, "ndk");
            if (Directory.Exists(ndkPadre))
            {
                string[] versiones = Directory.GetDirectories(ndkPadre);
                string elegido = Array.Find(versiones, v => v.Contains("27.2.12479018"));
                if (string.IsNullOrEmpty(elegido) && versiones.Length > 0) elegido = versiones[0];
                if (!string.IsNullOrEmpty(elegido))
                {
                    AndroidExternalToolsSettings.ndkRootPath = elegido;
                    EditorPrefs.SetString("AndroidNdkRoot", elegido);
                }
            }

            string jdk = Environment.GetEnvironmentVariable("JAVA_HOME");
            if (!string.IsNullOrEmpty(jdk) && Directory.Exists(jdk))
            {
                AndroidExternalToolsSettings.jdkRootPath = jdk;
                EditorPrefs.SetString("JdkPath", jdk);
            }
        }

        static void ConfigurarXR()
        {
            const string rutaGeneral = "Assets/XR/Settings/XRGeneralSettingsPerBuildTarget.asset";
            Directory.CreateDirectory("Assets/XR/Settings");

            var contenedor = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(rutaGeneral);
            if (contenedor == null)
            {
                contenedor = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(contenedor, rutaGeneral);
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, contenedor, true);
            }

            if (!contenedor.HasSettingsForBuildTarget(BuildTargetGroup.Android))
                contenedor.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);

            var general = contenedor.SettingsForBuildTarget(BuildTargetGroup.Android);
            general.InitManagerOnStart = true;

            if (general.Manager == null)
            {
                var manager = ScriptableObject.CreateInstance<XRManagerSettings>();
                manager.name = "ARCore Loader Manager";
                AssetDatabase.AddObjectToAsset(manager, rutaGeneral);
                general.Manager = manager;
                EditorUtility.SetDirty(general);
            }

            // Nos aseguramos de que el loader de simulación NO esté en la lista.
            var cargaActual = general.Manager.activeLoaders;
            foreach (var loader in cargaActual)
            {
                if (loader == null) continue;
                if (loader.GetType().Name.Contains("Simulation"))
                    general.Manager.TryRemoveLoader(loader);
            }

            bool asignado = XRPackageMetadataStore.IsLoaderAssigned(typeof(ARCoreLoader).FullName, BuildTargetGroup.Android);
            if (!asignado)
            {
                bool ok = XRPackageMetadataStore.AssignLoader(general.Manager, typeof(ARCoreLoader).FullName, BuildTargetGroup.Android);
                Debug.Log("[DeadShot Diag] ARCore loader asignado: " + ok);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static void GenerarEscena()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sesionGo = new GameObject("AR Session");
            var sesion = sesionGo.AddComponent<ARSession>();

            var origenGo = new GameObject("XR Origin");
            var origen = origenGo.AddComponent<XROrigin>();

            var camGo = new GameObject("AR Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(origenGo.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 68f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 100f;
            camGo.AddComponent<AudioListener>();
            var camaraAR = camGo.AddComponent<ARCameraManager>();
            camGo.AddComponent<ARCameraBackground>();
            camGo.AddComponent<ARPoseDriver>();
            origen.Camera = cam;

            var raycasts = origenGo.AddComponent<ARRaycastManager>();
            var planos = origenGo.AddComponent<ARPlaneManager>();
            planos.planePrefab = CrearPrefabPlano();
            planos.requestedDetectionMode = UnityEngine.XR.ARSubsystems.PlaneDetectionMode.Horizontal;

            var diagGo = new GameObject("Diagnostico");
            var diag = diagGo.AddComponent<ARDiagnostico>();
            diag.sesion = sesion;
            diag.planos = planos;
            diag.camaraAR = camaraAR;

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, Escena);
            AssetDatabase.SaveAssets();
        }

        static GameObject CrearPrefabPlano()
        {
            const string ruta = "Assets/Prefabs/PlanoDiagnostico.prefab";
            Directory.CreateDirectory("Assets/Prefabs");

            var go = new GameObject("PlanoDiagnostico");
            go.AddComponent<ARPlane>();
            go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            go.AddComponent<ARPlaneMeshVisualizer>();
            go.AddComponent<MeshCollider>();
            renderer.sharedMaterial = new Material(Shader.Find("Unlit/Transparent"))
            {
                color = new Color(0.35f, 0.85f, 1f, 0.22f)
            };

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, ruta);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }
    }
}
