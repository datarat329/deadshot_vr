using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

namespace DeadShotAR
{
    /// <summary>
    /// DeadShot: escanea el entorno con ARCore cuando está disponible y coloca
    /// calaveras flotantes que se destruyen tocándolas. En equipos sin ARCore
    /// usa la cámara real y el giroscopio para crear una ilusión de RA.
    /// </summary>
    public class ARSkullGame : MonoBehaviour
    {
        [Header("Referencias de la escena AR")]
        public ARSession sesionAR;
        public ARRaycastManager raycastManager;
        public ARPlaneManager planeManager;
        public Camera camara;
        public GameObject prefabCalavera;
        public GameObject reticle;

        [Header("Reglas")]
        public int calaverasTotales = 8;
        public int hechizosIniciales = 14;
        public float duracionPartida = 90f;

        public const string NombreAlumno = "Emmanuel Del R.";
        public const string Matricula = "1-22-0100";

        enum EstadoJuego { Cargando, Menu, Jugando, Terminado }

        readonly List<FloatingSkull> calaveras = new List<FloatingSkull>();
        readonly List<ARRaycastHit> impactosAR = new List<ARRaycastHit>();

        EstadoJuego estado;
        string estadoCarga = "Preparando DeadShot...";
        string estadoARDetalle = "Sin verificar";
        bool arReal;
        bool compatibilidad;
        bool camaraLista;
        bool permisoCamara;
        bool modoGiro;

        int puntos;
        int hechizos;
        int generadas;
        int destruidas;
        float tiempoRestante;
        float siguienteAparicion;
        bool terminado;
        bool ganado;
        string mensaje = "";
        float mensajeHasta;
        Coroutine rutinaGeneracion;

        GUIStyle estiloTexto;
        GUIStyle estiloPanel;
        GUIStyle estiloBoton;
        GUIStyle estiloNombre;
        GUIStyle estiloCentro;
        GUIStyle estiloTitulo;
        GUIStyle estiloIndicador;
        GUIStyle estiloIndicadorDetalle;
        Texture2D texPanel;
        Texture2D texBoton;
        Material materialRayo;
        Material materialFondo;
        GameObject fondoGo;
        WebCamTexture texturaCamara;
        int anchoTextura;
        int altoTextura;
        float anguloCamara;
        bool espejoCamara;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            if (!camara) camara = Camera.main;
            if (!sesionAR) sesionAR = FindAnyObjectByType<ARSession>();
            if (!raycastManager) raycastManager = FindAnyObjectByType<ARRaycastManager>();
            if (!planeManager) planeManager = FindAnyObjectByType<ARPlaneManager>();

            if (!prefabCalavera)
                Debug.LogWarning("[DeadShot] Falta el prefab de calavera; se creará una de reserva.");

            InicializarEstilos();
        }

        void Start()
        {
            estado = EstadoJuego.Cargando;
            materialRayo = new Material(Shader.Find("Sprites/Default"));
            materialRayo.color = new Color(0.85f, 0.35f, 1f, 1f);

            StartCoroutine(PrepararJuego());
        }

        /// <summary>
        /// Prepara sensores y cámara antes de mostrar el menú. La partida no empieza
        /// hasta que el jugador pulsa Iniciar, así que el cronómetro no corre mientras
        /// se muestra la pantalla de carga.
        /// </summary>
        IEnumerator PrepararJuego()
        {
            yield return new WaitForSeconds(0.5f);

            // ARCore no puede iniciar la cámara sin el permiso concedido antes.
            estadoCarga = "Solicitando permiso de cámara...";
            yield return StartCoroutine(SolicitarPermisoCamara());

            estadoCarga = "Consultando compatibilidad con ARCore...";
            yield return StartCoroutine(VerificarARCore());

            estadoCarga = "Detectando realidad aumentada...";
            yield return StartCoroutine(DetectarAR());

            if (!arReal)
            {
                estadoCarga = "Preparando la cámara del dispositivo...";
                ActivarCompatibilidad();
                yield return StartCoroutine(PrepararCamara());
            }
            else
            {
                camaraLista = true;
                estadoCarga = "AR real detectado";
            }

            yield return new WaitForSeconds(0.4f);
            estado = EstadoJuego.Menu;
        }

        IEnumerator SolicitarPermisoCamara()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            const string permiso = UnityEngine.Android.Permission.Camera;
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(permiso))
            {
                UnityEngine.Android.Permission.RequestUserPermission(permiso);
                float espera = 15f;
                while (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(permiso) && espera > 0f)
                {
                    espera -= Time.deltaTime;
                    yield return null;
                }
            }
            permisoCamara = UnityEngine.Android.Permission.HasUserAuthorizedPermission(permiso);
#else
            Application.RequestUserAuthorization(UserAuthorization.WebCam);
            permisoCamara = true;
#endif
            estadoARDetalle = permisoCamara ? "Permiso de cámara concedido" : "Permiso de cámara denegado";
            yield break;
        }

        IEnumerator VerificarARCore()
        {
            estadoARDetalle = "Consultando ARCore...";
#pragma warning disable CS0618
            yield return StartCoroutine(ARSession.CheckAvailability());
#pragma warning restore CS0618
            estadoARDetalle = "ARCore: " + ARSession.state;
        }

        IEnumerator DetectarAR()
        {
            yield return new WaitForSeconds(1f);

            float espera = 6f;
            while (espera > 0f)
            {
                var estadoAR = ARSession.state;
                estadoARDetalle = "Sesión AR: " + estadoAR +
                                  (estadoAR == ARSessionState.SessionInitializing
                                      ? " (" + ARSession.notTrackingReason + ")"
                                      : "");
                if (estadoAR == ARSessionState.Unsupported)
                    yield break;

                // En cuanto ARCore está siguiendo, usamos su propia cámara, aunque
                // todavía no haya detectado planos. Así no se cae al modo WebCamTexture.
                if (estadoAR == ARSessionState.SessionTracking)
                {
                    arReal = true;
                    yield break;
                }

                espera -= Time.deltaTime;
                yield return null;
            }

            estadoARDetalle = "Sesión AR: " + ARSession.state + " | sin seguimiento";
        }

        void ActivarCompatibilidad()
        {
            if (compatibilidad) return;
            compatibilidad = true;
            Debug.Log("[DeadShot] ARCore no disponible: se activa ilusión de RA con cámara y giroscopio.");

            if (sesionAR) sesionAR.enabled = false;
            if (planeManager) planeManager.enabled = false;
            if (raycastManager) raycastManager.enabled = false;
            if (reticle) reticle.SetActive(false);

            if (camara)
            {
                var fondo = camara.GetComponent<ARCameraBackground>();
                if (fondo) fondo.enabled = false;
                var gestor = camara.GetComponent<ARCameraManager>();
                if (gestor) gestor.enabled = false;
                var pose = camara.GetComponent<ARPoseDriver>();
                if (pose) pose.enabled = false;

                camara.clearFlags = CameraClearFlags.SolidColor;
                camara.backgroundColor = new Color(0.03f, 0.03f, 0.05f);
            }

            // ARCore puede mantener el permiso exclusivo de la cámara aunque sus
            // componentes estén desactivados. Hay que liberar el loader antes de
            // abrir WebCamTexture, si no la imagen queda negra.
            LiberarLoaderAR();

            RenderSettings.ambientLight = new Color(0.35f, 0.32f, 0.4f);
            if (!FindAnyObjectByType<Light>())
            {
                var luzGo = new GameObject("LuzJuego");
                var luz = luzGo.AddComponent<Light>();
                luz.type = LightType.Directional;
                luz.intensity = 1.25f;
                luz.color = new Color(1f, 0.9f, 0.8f);
                luzGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }

            if (SystemInfo.supportsGyroscope)
            {
                modoGiro = true;
                Input.gyro.enabled = true;
                Input.gyro.updateInterval = 0.016f;
            }
        }

        static void LiberarLoaderAR()
        {
            var general = XRGeneralSettings.Instance;
            var manager = general != null ? general.Manager : null;
            if (manager == null || !manager.isInitializationComplete) return;

            try
            {
                manager.DeinitializeLoader();
                Debug.Log("[DeadShot] Loader de ARCore liberado antes de usar WebCamTexture.");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[DeadShot] No se pudo liberar el loader de ARCore: " + e.Message);
            }
        }

        IEnumerator PrepararCamara()
        {
            camaraLista = false;

            yield return StartCoroutine(SolicitarPermisoCamara());
            if (!permisoCamara)
            {
                estadoCarga = "Permiso de cámara denegado";
                CrearFondo(CrearTexturaCuadricula());
                yield break;
            }

            estadoCarga = "Abriendo la cámara...";
            float espera = 12f;
            while (espera > 0f)
            {
                WebCamDevice[] dispositivos = WebCamTexture.devices;
                if (dispositivos.Length > 0)
                {
                    if (texturaCamara == null)
                    {
                        string nombre = null;
                        foreach (var dispositivo in dispositivos)
                        {
                            if (!dispositivo.isFrontFacing) { nombre = dispositivo.name; break; }
                        }
                        if (string.IsNullOrEmpty(nombre)) nombre = dispositivos[0].name;

                        // Sin resolución forzada: algunos teléfonos solo entregan
                        // el tamaño nativo y fallan si se pide 1280x720.
                        texturaCamara = new WebCamTexture(nombre);
                        texturaCamara.Play();
                    }

                    if (texturaCamara.isPlaying && texturaCamara.width > 0)
                    {
                        CrearFondo(texturaCamara);
                        camaraLista = true;
                        estadoCarga = "Cámara lista";
                        Debug.Log("[DeadShot] WebCamTexture activa: " +
                                  texturaCamara.width + "x" + texturaCamara.height);
                        yield break;
                    }
                }

                espera -= Time.deltaTime;
                yield return null;
            }

            estadoCarga = "No se pudo mostrar la cámara";
            CrearFondo(CrearTexturaCuadricula());
        }

        /// <summary>Botón del menú para volver a intentarlo tras conceder el permiso.</summary>
        public void ReintentarCamara()
        {
            if (texturaCamara != null)
            {
                texturaCamara.Stop();
                Destroy(texturaCamara);
                texturaCamara = null;
            }
            anchoTextura = 0;
            altoTextura = 0;
            StartCoroutine(PrepararCamara());
        }

        static Texture2D CrearTexturaCuadricula()
        {
            var tex = new Texture2D(64, 64);
            var pixeles = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    pixeles[y * 64 + x] = (x < 3 || y < 3)
                        ? new Color(0.55f, 0.45f, 0.7f)
                        : new Color(0.16f, 0.15f, 0.2f);
                }
            }
            tex.SetPixels(pixeles);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }

        void CrearFondo(Texture textura)
        {
            if (!camara || textura == null) return;

            if (!fondoGo)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "FondoCamara";
                Destroy(quad.GetComponent<Collider>());
                quad.transform.SetParent(camara.transform, false);

                const float distancia = 8f;
                float alto = 2f * Mathf.Tan(camara.fieldOfView * 0.5f * Mathf.Deg2Rad) * distancia;
                float ancho = alto * Mathf.Max(0.1f, camara.aspect);
                quad.transform.localPosition = new Vector3(0f, 0f, distancia);
                quad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                quad.transform.localScale = new Vector3(ancho, alto, 1f);

                var plantilla = Resources.Load<Material>("CameraFeed");
                if (plantilla)
                {
                    materialFondo = new Material(plantilla);
                }
                else
                {
                    var shader = Shader.Find("DeadShot/CameraFeed");
                    if (!shader) shader = Shader.Find("Unlit/Texture");
                    materialFondo = new Material(shader);
                }
                fondoGo = quad;
            }

            materialFondo.mainTexture = textura;
            if (materialFondo.HasProperty("_Scale"))
                materialFondo.SetVector("_Scale", new Vector4(1f, 1f, 0f, 0f));
            if (materialFondo.HasProperty("_Offset"))
                materialFondo.SetVector("_Offset", new Vector4(0f, 0f, 0f, 0f));
            fondoGo.GetComponent<Renderer>().material = materialFondo;
            fondoGo.SetActive(true);
        }

        void ActualizarTexturaCamara()
        {
            if (!camaraLista || texturaCamara == null || materialFondo == null) return;
            if (!texturaCamara.isPlaying || texturaCamara.width <= 0) return;
            if (texturaCamara.width == anchoTextura &&
                texturaCamara.height == altoTextura &&
                Mathf.Approximately(anguloCamara, texturaCamara.videoRotationAngle) &&
                espejoCamara == texturaCamara.videoVerticallyMirrored)
                return;

            anchoTextura = texturaCamara.width;
            altoTextura = texturaCamara.height;
            anguloCamara = texturaCamara.videoRotationAngle;
            espejoCamara = texturaCamara.videoVerticallyMirrored;

            // Algunos teléfonos entregan la imagen ya girada en las dimensiones;
            // otros entregan horizontal y solo indican el giro. Elegimos la opción
            // cuyo aspecto encaja mejor con la pantalla para no estirar ni girar de más.
            float aspectoPantalla = (float)Screen.width / Mathf.Max(1, Screen.height);
            float aspectoNatural = (float)anchoTextura / altoTextura;
            float aspectoGirado = (float)altoTextura / anchoTextura;
            bool usarGiro = Mathf.Abs(Mathf.Log(aspectoGirado / aspectoPantalla)) <
                            Mathf.Abs(Mathf.Log(aspectoNatural / aspectoPantalla));
            float aspectoTextura = usarGiro ? aspectoGirado : aspectoNatural;
            float giroAplicado = usarGiro ? anguloCamara : 0f;

            float escalaX = 1f;
            float escalaY = 1f;
            float offsetX = 0f;
            float offsetY = 0f;

            if (aspectoTextura > aspectoPantalla)
            {
                escalaX = aspectoPantalla / aspectoTextura;
                offsetX = (1f - escalaX) * 0.5f;
            }
            else
            {
                escalaY = aspectoTextura / aspectoPantalla;
                offsetY = (1f - escalaY) * 0.5f;
            }

            if (materialFondo.HasProperty("_Scale"))
                materialFondo.SetVector("_Scale", new Vector4(escalaX, escalaY, 0f, 0f));
            if (materialFondo.HasProperty("_Offset"))
                materialFondo.SetVector("_Offset", new Vector4(offsetX, offsetY, 0f, 0f));
            if (materialFondo.HasProperty("_Rotation"))
                materialFondo.SetFloat("_Rotation", giroAplicado);
            if (materialFondo.HasProperty("_MirrorY"))
                materialFondo.SetFloat("_MirrorY", espejoCamara ? 1f : 0f);

            if (fondoGo && camara)
            {
                const float distancia = 8f;
                float altoQuad = 2f * Mathf.Tan(camara.fieldOfView * 0.5f * Mathf.Deg2Rad) * distancia;
                fondoGo.transform.localScale = new Vector3(altoQuad * camara.aspect, altoQuad, 1f);
            }

            Debug.Log("[DeadShot] Cámara " + anchoTextura + "x" + altoTextura +
                      " | giro aplicado " + giroAplicado + "º | espejoY " + espejoCamara);
        }

        public void ComenzarPartida()
        {
            if (rutinaGeneracion != null)
            {
                StopCoroutine(rutinaGeneracion);
                rutinaGeneracion = null;
            }

            foreach (var skull in calaveras)
                if (skull) Destroy(skull.gameObject);
            calaveras.Clear();

            puntos = 0;
            hechizos = hechizosIniciales;
            generadas = 0;
            destruidas = 0;
            tiempoRestante = duracionPartida;
            siguienteAparicion = Time.time + Random.Range(2.2f, 3.5f);
            terminado = false;
            ganado = false;
            mensaje = "Busca las calaveras girando el teléfono";
            mensajeHasta = 3.5f;

            estado = EstadoJuego.Jugando;
            rutinaGeneracion = StartCoroutine(GenerarCalaveras());
        }

        IEnumerator GenerarCalaveras()
        {
            while (estado == EstadoJuego.Jugando && !terminado)
            {
                if (Time.time >= siguienteAparicion &&
                    calaveras.Count < 3 &&
                    generadas < calaverasTotales)
                {
                    CrearCalaveraBuscandoPlano();
                    // Intervalo más largo y variable para que no aparezcan agrupadas.
                    siguienteAparicion = Time.time + Random.Range(2.2f, 4.2f);
                }
                yield return null;
            }
        }

        void CrearCalaveraBuscandoPlano()
        {
            Vector3 posicion = Vector3.zero;
            bool encontrado = false;

            if (modoGiro && camara != null)
            {
                // Se reparten en círculo alrededor del jugador, intentando concentrarlas.
                for (int i = 0; i < 24 && !encontrado; i++)
                {
                    float angulo = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                    float radio = Random.Range(1.8f, 4.2f);
                    Vector3 candidata = new Vector3(
                        Mathf.Sin(angulo) * radio,
                        Random.Range(-0.6f, 0.9f),
                        Mathf.Cos(angulo) * radio);

                    if (!PosicionMuyCercana(candidata, 1.6f))
                    {
                        posicion = candidata;
                        encontrado = true;
                    }
                }
            }
            else if (!compatibilidad && raycastManager != null && camara != null)
            {
                for (int i = 0; i < 18 && !encontrado; i++)
                {
                    Vector2 punto = new Vector2(
                        Random.Range(Screen.width * 0.14f, Screen.width * 0.86f),
                        Random.Range(Screen.height * 0.18f, Screen.height * 0.82f));

                    impactosAR.Clear();
                    if (raycastManager.Raycast(punto, impactosAR, TrackableType.PlaneWithinPolygon) &&
                        impactosAR.Count > 0)
                    {
                        Vector3 candidata = impactosAR[0].pose.position;
                        float dist = Vector3.Distance(candidata, camara.transform.position);
                        if (dist > 0.8f && dist < 7f && !PosicionMuyCercana(candidata, 1.3f))
                        {
                            posicion = candidata;
                            encontrado = true;
                        }
                    }
                }
            }

            if (!encontrado && camara != null)
            {
                Vector3 adelante = ObtenerAdelante();
                for (int i = 0; i < 16 && !encontrado; i++)
                {
                    float angulo = Random.Range(0f, 360f);
                    float radio = Random.Range(1.5f, 3.4f);
                    Vector3 candidata = camara.transform.position
                                        + Quaternion.AngleAxis(angulo, Vector3.up) * adelante * radio;
                    candidata.y = camara.transform.position.y + Random.Range(-0.7f, 0.7f);

                    if (!PosicionMuyCercana(candidata, 1.5f))
                    {
                        posicion = candidata;
                        encontrado = true;
                    }
                }
            }

            if (encontrado) InstanciarCalavera(posicion);
        }

        Vector3 ObtenerAdelante()
        {
            Vector3 adelante = camara.transform.forward;
            adelante.y = 0f;
            if (adelante.sqrMagnitude < 0.01f) adelante = Vector3.forward;
            return adelante.normalized;
        }

        bool PosicionMuyCercana(Vector3 candidata, float distanciaMinima)
        {
            foreach (var skull in calaveras)
            {
                if (skull && Vector3.Distance(skull.transform.position, candidata) < distanciaMinima)
                    return true;
            }
            return false;
        }

        void InstanciarCalavera(Vector3 posicion)
        {
            var contenedor = new GameObject("CalaveraFlotante");
            contenedor.transform.position = posicion + Vector3.up * 0.38f;

            var col = contenedor.AddComponent<SphereCollider>();
            col.radius = 0.26f;
            col.center = Vector3.zero;

            var script = contenedor.AddComponent<FloatingSkull>();
            script.Configurar(this, contenedor.transform.position, Random.Range(0f, 6.28f));

            GameObject modelo = prefabCalavera
                ? Instantiate(prefabCalavera, contenedor.transform)
                : CrearCalaveraReserva(contenedor.transform);
            modelo.name = "ModeloCalavera";
            modelo.transform.localPosition = Vector3.zero;
            modelo.transform.localRotation = Quaternion.identity;

            Bounds b = CalcularBounds(modelo);
            float factor = 0.46f / Mathf.Max(0.001f, b.size.y);
            modelo.transform.localScale *= factor;
            b = CalcularBounds(modelo);
            modelo.transform.position += contenedor.transform.position - b.center;

            calaveras.Add(script);
            generadas++;
        }

        static Bounds CalcularBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        static GameObject CrearCalaveraReserva(Transform padre)
        {
            var craneo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            craneo.name = "CraneoReserva";
            craneo.transform.SetParent(padre, false);
            Destroy(craneo.GetComponent<Collider>());
            var render = craneo.GetComponent<Renderer>();
            render.material = new Material(Shader.Find("Standard")) { color = new Color(0.92f, 0.85f, 0.68f) };

            var mandibula = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mandibula.name = "Mandibula";
            mandibula.transform.SetParent(padre, false);
            mandibula.transform.localPosition = new Vector3(0f, -0.32f, 0.12f);
            mandibula.transform.localScale = new Vector3(0.6f, 0.22f, 0.45f);
            Destroy(mandibula.GetComponent<Collider>());
            mandibula.GetComponent<Renderer>().material = render.material;

            return craneo;
        }

        void Update()
        {
            ActualizarTexturaCamara();

            if (modoGiro && camara != null && Input.gyro.enabled)
            {
                // Conversión probada para cámara trasera en horizontal del sensor:
                // corrige la mano del giroscopio y el sentido de giro.
                Quaternion giro = Input.gyro.attitude * Quaternion.Euler(0f, 0f, 180f);
                camara.transform.localRotation = Quaternion.Euler(90f, 180f, 0f) * giro;
            }

            if (estado != EstadoJuego.Jugando) return;

            ActualizarReticle();

            tiempoRestante -= Time.deltaTime;
            if (tiempoRestante <= 0f) Finalizar(false, "Se acabó el tiempo");

            if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
                Disparar(Input.GetTouch(0).position);
#if UNITY_EDITOR || UNITY_STANDALONE
            else if (Input.GetMouseButtonDown(0))
                Disparar(Input.mousePosition);
#endif
        }

        void ActualizarReticle()
        {
            if (compatibilidad || terminado)
            {
                if (reticle) reticle.SetActive(false);
                return;
            }
            if (!reticle || camara == null || raycastManager == null) return;

            impactosAR.Clear();
            bool visible = raycastManager.Raycast(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f),
                impactosAR, TrackableType.PlaneWithinPolygon);
            reticle.SetActive(visible);
            if (visible)
            {
                reticle.transform.position = impactosAR[0].pose.position;
                reticle.transform.rotation = impactosAR[0].pose.rotation;
            }
        }

        void Disparar(Vector2 posicionPantalla)
        {
            if (estado != EstadoJuego.Jugando || terminado || camara == null) return;
            if (hechizos <= 0)
            {
                Finalizar(false, "Te quedaste sin hechizos");
                return;
            }

            hechizos--;
            var rayo = camara.ScreenPointToRay(posicionPantalla);
            var hits = Physics.RaycastAll(rayo, 100f);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (var hit in hits)
            {
                var skull = hit.collider.GetComponentInParent<FloatingSkull>();
                if (skull == null || skull.Impactado) continue;

                Vector3 destino = hit.point;
                StartCoroutine(MostrarRayo(camara.transform.position + camara.transform.forward * 0.25f, destino));
                skull.RecibirDisparo();
                return;
            }

            if (hechizos <= 0) Finalizar(false, "Te quedaste sin hechizos");
        }

        IEnumerator MostrarRayo(Vector3 origen, Vector3 destino)
        {
            var bola = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bola.name = "Hechizo";
            Destroy(bola.GetComponent<Collider>());
            bola.transform.localScale = Vector3.one * 0.09f;
            if (materialRayo) bola.GetComponent<Renderer>().material = materialRayo;

            float duracion = 0.13f;
            float t = 0f;
            while (t < duracion)
            {
                t += Time.deltaTime;
                bola.transform.position = Vector3.Lerp(origen, destino, Mathf.Clamp01(t / duracion));
                yield return null;
            }
            Destroy(bola);
        }

        public void CalaveraDestruida(FloatingSkull skull)
        {
            if (estado != EstadoJuego.Jugando || terminado) return;
            calaveras.Remove(skull);
            destruidas++;
            puntos += 25;
            mensaje = "¡Calavera destruida! +25";
            mensajeHasta = 1.4f;

            if (destruidas >= calaverasTotales)
                Finalizar(true, "¡Eliminaste todas las calaveras!");
            else if (hechizos <= 0)
                Finalizar(false, "Te quedaste sin hechizos");
        }

        void Finalizar(bool gana, string motivo)
        {
            if (terminado) return;
            terminado = true;
            ganado = gana;
            mensaje = motivo;
            mensajeHasta = 999f;
            estado = EstadoJuego.Terminado;
            if (reticle) reticle.SetActive(false);
            Debug.Log("[DeadShot] " + motivo + " | Puntos: " + puntos);
        }

        void InicializarEstilos()
        {
            texPanel = Textura(new Color(0.04f, 0.04f, 0.06f, 0.88f));
            texBoton = Textura(new Color(0.35f, 0.12f, 0.5f, 0.95f));

            estiloTexto = new GUIStyle
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.95f, 0.9f, 1f) }
            };
            estiloPanel = new GUIStyle { normal = { background = texPanel } };
            estiloBoton = new GUIStyle
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = texBoton, textColor = Color.white },
                hover = { textColor = new Color(1f, 0.85f, 0.35f) }
            };
            estiloNombre = new GUIStyle(estiloTexto)
            {
                fontSize = 18,
                alignment = TextAnchor.UpperRight,
                normal = { textColor = new Color(1f, 0.82f, 0.35f) }
            };
            estiloCentro = new GUIStyle(estiloTexto)
            {
                fontSize = 28,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            estiloTitulo = new GUIStyle(estiloCentro)
            {
                fontSize = 64,
                normal = { textColor = new Color(1f, 0.78f, 0.3f) }
            };
            estiloIndicador = new GUIStyle(estiloTexto)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(0.75f, 1f, 0.8f) }
            };
            estiloIndicadorDetalle = new GUIStyle(estiloTexto)
            {
                fontSize = 11,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(0.7f, 0.72f, 0.78f) }
            };
        }

        static Texture2D Textura(Color color)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        void OnGUI()
        {
            if (estiloTexto == null) InicializarEstilos();

            float escala = Mathf.Min(Screen.width / 720f, Screen.height / 1280f);
            escala = Mathf.Max(0.7f, escala);
            GUI.matrix = Matrix4x4.Scale(new Vector3(escala, escala, 1f));
            const float ancho = 720f;
            const float alto = 1280f;
            float invAncho = Screen.width / escala;
            float invAlto = Screen.height / escala;

            switch (estado)
            {
                case EstadoJuego.Cargando:
                    DibujarCarga(ancho, alto, invAncho);
                    break;

                case EstadoJuego.Menu:
                    DibujarMenu(ancho, alto, invAncho);
                    break;

                case EstadoJuego.Jugando:
                    DibujarPartida(invAncho, invAlto);
                    break;

                case EstadoJuego.Terminado:
                    DibujarFinal(ancho, alto);
                    break;
            }

            // Nombre y matrícula siempre visibles en la esquina superior derecha.
            GUI.Box(new Rect(invAncho - 244f, 14f, 230f, 66f), "", estiloPanel);
            GUI.Label(new Rect(invAncho - 234f, 20f, 210f, 56f),
                NombreAlumno + "\n" + Matricula, estiloNombre);

            DibujarIndicadorAR(invAncho);
        }

        /// <summary>Indicador pequeño para saber si ARCore está activo o no.</summary>
        void DibujarIndicadorAR(float invAncho)
        {
            string texto;
            Color color;

            if (arReal)
            {
                texto = "● AR ACTIVO";
                color = new Color(0.45f, 1f, 0.55f);
            }
            else if (compatibilidad && camaraLista)
            {
                texto = "● AR SIMULADO";
                color = new Color(1f, 0.82f, 0.35f);
            }
            else
            {
                texto = "● AR NO DETECTADO";
                color = new Color(1f, 0.45f, 0.45f);
            }

            GUI.Box(new Rect(invAncho - 244f, 86f, 230f, 46f), "", estiloPanel);
            var estilo = new GUIStyle(estiloIndicador) { alignment = TextAnchor.MiddleRight };
            estilo.normal.textColor = color;
            GUI.Label(new Rect(invAncho - 238f, 88f, 218f, 22f), texto, estilo);

            string detalle = estadoARDetalle ?? "";
            if (detalle.Length > 34) detalle = detalle.Substring(0, 34);
            GUI.Label(new Rect(invAncho - 238f, 110f, 218f, 20f), detalle, estiloIndicadorDetalle);
        }

        void DibujarCarga(float ancho, float alto, float invAncho)
        {
            GUI.Box(new Rect(0f, 0f, ancho, alto), "", estiloPanel);
            GUI.Label(new Rect(60f, alto * 0.32f, 600f, 90f), "DEADSHOT", estiloTitulo);
            GUI.Label(new Rect(60f, alto * 0.32f + 100f, 600f, 50f),
                estadoCarga, estiloCentro);

            float progreso = Mathf.Repeat(Time.time * 0.55f, 1f);
            GUI.Box(new Rect(120f, alto * 0.32f + 180f, 480f, 16f), "", estiloPanel);
            GUI.color = new Color(0.55f, 1f, 0.85f, 0.9f);
            GUI.DrawTexture(new Rect(122f, alto * 0.32f + 182f, 476f * progreso, 12f),
                Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.Label(new Rect(60f, alto * 0.32f + 230f, 600f, 40f),
                "Preparando cámara y sensores...", estiloCentro);
        }

        void DibujarMenu(float ancho, float alto, float invAncho)
        {
            GUI.Box(new Rect(0f, 0f, ancho, alto), "", estiloPanel);
            GUI.Label(new Rect(60f, alto * 0.22f, 600f, 90f), "DEADSHOT", estiloTitulo);
            GUI.Label(new Rect(60f, alto * 0.22f + 92f, 600f, 46f),
                "CAZADOR DE CALAVERAS", estiloCentro);

            string modo = arReal
                ? "AR REAL CON ARCORE"
                : camaraLista ? "ILUSIÓN RA CON CÁMARA" : "CÁMARA NO DISPONIBLE";
            if (compatibilidad && camaraLista && texturaCamara != null)
                modo += "  " + anchoTextura + "x" + altoTextura + " · " + anguloCamara + "º";
            GUI.Label(new Rect(60f, alto * 0.22f + 150f, 600f, 44f), modo, estiloCentro);

            string sensores = SystemInfo.supportsGyroscope ? "Giroscopio: disponible" : "Giroscopio: no disponible";
            GUI.Label(new Rect(80f, alto * 0.22f + 195f, 560f, 130f),
                estadoARDetalle + "\n" + sensores +
                "\nGira el teléfono y toca las calaveras. 8 objetivos · 14 hechizos · 90 s",
                estiloCentro);

            if (GUI.Button(new Rect(180f, alto * 0.22f + 340f, 360f, 82f), "INICIAR", estiloBoton))
                ComenzarPartida();

            if (compatibilidad && !camaraLista &&
                GUI.Button(new Rect(210f, alto * 0.22f + 445f, 300f, 64f), "REINTENTAR CÁMARA", estiloBoton))
                ReintentarCamara();
        }

        void DibujarPartida(float invAncho, float invAlto)
        {
            GUI.Box(new Rect(14f, 14f, 410f, 74f), "", estiloPanel);
            GUI.Label(new Rect(26f, 20f, 390f, 30f),
                "PUNTOS " + puntos + "     HECHIZOS " + hechizos, estiloTexto);
            GUI.Label(new Rect(26f, 50f, 390f, 30f),
                "CALAVERAS " + destruidas + "/" + calaverasTotales +
                "     TIEMPO " + Mathf.CeilToInt(tiempoRestante) + "s", estiloTexto);

            GUI.color = new Color(1f, 1f, 1f, 0.8f);
            GUI.DrawTexture(new Rect(invAncho * 0.5f - 2f, invAlto * 0.5f - 2f, 4f, 4f),
                Texture2D.whiteTexture);
            GUI.color = Color.white;

            if (compatibilidad && !arReal && Time.time < mensajeHasta)
            {
                float yLinea = Mathf.PingPong(Time.time * 260f, invAlto);
                GUI.color = new Color(0.5f, 1f, 0.9f, 0.35f);
                GUI.DrawTexture(new Rect(0f, yLinea, invAncho, 3f), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            if (mensajeHasta > 0f && Time.time < mensajeHasta)
            {
                GUI.Box(new Rect(invAncho * 0.5f - 250f, invAlto - 190f, 500f, 48f), "", estiloPanel);
                GUI.Label(new Rect(invAncho * 0.5f - 240f, invAlto - 186f, 480f, 40f),
                    mensaje, estiloCentro);
            }

            if (compatibilidad)
            {
                GUI.Box(new Rect(14f, invAlto - 74f, 350f, 44f), "", estiloPanel);
                GUI.Label(new Rect(24f, invAlto - 70f, 330f, 36f),
                    camaraLista ? "ILUSIÓN RA CON CÁMARA" : "CÁMARA NO DISPONIBLE", estiloTexto);
            }

            GUI.Box(new Rect(invAncho * 0.5f - 330f, invAlto - 74f, 660f, 44f), "", estiloPanel);
            GUI.Label(new Rect(invAncho * 0.5f - 320f, invAlto - 70f, 640f, 36f),
                "Toca una calavera para lanzar hechizos", estiloCentro);
        }

        void DibujarFinal(float ancho, float alto)
        {
            GUI.Box(new Rect(0f, 0f, ancho, alto), "", estiloPanel);
            GUI.Label(new Rect(60f, alto * 0.30f, 600f, 90f),
                ganado ? "¡VICTORIA!" : "PARTIDA TERMINADA", estiloTitulo);
            GUI.Label(new Rect(60f, alto * 0.30f + 100f, 600f, 50f), mensaje, estiloCentro);
            GUI.Label(new Rect(60f, alto * 0.30f + 160f, 600f, 50f),
                "PUNTUACIÓN FINAL: " + puntos, estiloCentro);

            if (GUI.Button(new Rect(180f, alto * 0.30f + 250f, 360f, 78f),
                    "JUGAR DE NUEVO", estiloBoton))
                ComenzarPartida();
        }
    }
}
