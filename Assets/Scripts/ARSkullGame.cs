using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace DeadShotAR
{
    /// <summary>
    /// DeadShot AR: escanea el entorno, coloca calaveras flotantes sobre los planos
    /// detectados y permite dispararles con un toque en la pantalla del teléfono.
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

        readonly List<FloatingSkull> calaveras = new List<FloatingSkull>();
        readonly List<ARRaycastHit> impactosAR = new List<ARRaycastHit>();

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

        GUIStyle estiloTexto;
        GUIStyle estiloPanel;
        GUIStyle estiloBoton;
        GUIStyle estiloNombre;
        GUIStyle estiloCentro;
        Texture2D texPanel;
        Texture2D texBoton;
        Material materialRayo;
        Material materialFondo;
        WebCamTexture texturaCamara;
        bool compatibilidad;
        bool modoGiro;
        int anchoTextura;
        int altoTextura;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            if (!camara) camara = Camera.main;
            if (!sesionAR) sesionAR = FindAnyObjectByType<ARSession>();
            if (!raycastManager) raycastManager = FindAnyObjectByType<ARRaycastManager>();
            if (!planeManager) planeManager = FindAnyObjectByType<ARPlaneManager>();

            if (!prefabCalavera)
                Debug.LogWarning("[DeadShot AR] Falta el prefab de calavera; se creará una de reserva.");

            InicializarEstilos();
        }

        void Start()
        {
            puntos = 0;
            hechizos = hechizosIniciales;
            generadas = 0;
            destruidas = 0;
            tiempoRestante = duracionPartida;
            siguienteAparicion = Time.time + 2f;
            terminado = false;
            mensaje = "Escanea lentamente el suelo o la mesa...";
            mensajeHasta = 4f;

            materialRayo = new Material(Shader.Find("Sprites/Default"));
            materialRayo.color = new Color(0.85f, 0.35f, 1f, 1f);

            StartCoroutine(GenerarCalaveras());
            StartCoroutine(DetectarCompatibilidad());
        }

        /// <summary>
        /// Comprueba si ARCore está funcionando. Si el equipo no es compatible o no
        /// tiene instalado el servicio, activa el modo de cámara directa para que el
        /// juego siga siendo jugable en cualquier teléfono.
        /// </summary>
        IEnumerator DetectarCompatibilidad()
        {
            yield return new WaitForSeconds(1.5f);

            float espera = 9f;
            while (espera > 0f && !compatibilidad)
            {
                var estado = ARSession.state;
                if (estado == ARSessionState.Unsupported)
                {
                    ActivarCompatibilidad();
                    yield break;
                }

                if (estado == ARSessionState.SessionTracking &&
                    planeManager != null && planeManager.trackables.count > 0)
                    yield break; // ARCore funciona: se mantiene el modo real.

                espera -= Time.deltaTime;
                yield return null;
            }

            if (!compatibilidad) ActivarCompatibilidad();
        }

        void ActivarCompatibilidad()
        {
            if (compatibilidad) return;
            compatibilidad = true;
            Debug.Log("[DeadShot AR] ARCore no disponible: se activa modo compatible con cámara directa.");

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
                if (pose) pose.enabled = false; // Evita que ARCore sobrescriba la rotación del giroscopio.
                camara.clearFlags = CameraClearFlags.SolidColor;
                camara.backgroundColor = new Color(0.03f, 0.03f, 0.05f);
            }

            if (SystemInfo.supportsGyroscope)
            {
                ActivarModoGiro();
                mensaje = "Gira el teléfono para encontrar las calaveras";
            }
            else
            {
                mensaje = "Escaneando el entorno...";
                StartCoroutine(PrepararCamara());
            }
            mensajeHasta = 8f;
        }

        void ActivarModoGiro()
        {
            if (modoGiro) return;
            modoGiro = true;
            Input.gyro.enabled = true;
            Input.gyro.updateInterval = 0.016f;
            CrearSalaVirtual();
            Debug.Log("[DeadShot AR] Modo giroscopio activado: entorno simulado.");
        }

        void CrearSalaVirtual()
        {
            RenderSettings.ambientLight = new Color(0.32f, 0.28f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.04f, 0.04f, 0.07f);
            RenderSettings.fogDensity = 0.035f;

            var luzGo = new GameObject("LuzSala");
            var luz = luzGo.AddComponent<Light>();
            luz.type = LightType.Directional;
            luz.intensity = 1.1f;
            luz.color = new Color(1f, 0.9f, 0.78f);
            luzGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            var suelo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            suelo.name = "SueloVirtual";
            suelo.transform.position = new Vector3(0f, -1.25f, 0f);
            suelo.transform.localScale = new Vector3(6f, 1f, 6f);
            var matSuelo = new Material(Shader.Find("Standard"));
            matSuelo.color = new Color(0.22f, 0.2f, 0.26f);
            matSuelo.mainTexture = CrearTexturaCuadricula();
            matSuelo.mainTextureScale = new Vector2(12f, 12f);
            suelo.GetComponent<Renderer>().material = matSuelo;

            for (int i = 0; i < 4; i++)
            {
                var pared = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pared.name = "ParedVirtual";
                float ang = i * 90f * Mathf.Deg2Rad;
                pared.transform.position = new Vector3(Mathf.Sin(ang) * 7f, 0.75f, Mathf.Cos(ang) * 7f);
                pared.transform.rotation = Quaternion.Euler(0f, i * 90f, 0f);
                pared.transform.localScale = new Vector3(14f, 4f, 0.15f);
                var mat = new Material(Shader.Find("Standard")) { color = new Color(0.16f, 0.14f, 0.22f) };
                pared.GetComponent<Renderer>().material = mat;
            }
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
                        : new Color(0.18f, 0.17f, 0.22f);
                }
            }
            tex.SetPixels(pixeles);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }

        IEnumerator PrepararCamara()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(
                    UnityEngine.Android.Permission.Camera))
                UnityEngine.Android.Permission.RequestUserPermission(
                    UnityEngine.Android.Permission.Camera);
#endif

            float espera = 8f;
            while (espera > 0f && texturaCamara == null)
            {
                WebCamDevice[] dispositivos = WebCamTexture.devices;
                if (dispositivos.Length > 0)
                {
                    string nombre = null;
                    foreach (var dispositivo in dispositivos)
                    {
                        if (!dispositivo.isFrontFacing) { nombre = dispositivo.name; break; }
                    }
                    if (string.IsNullOrEmpty(nombre)) nombre = dispositivos[0].name;

                    texturaCamara = new WebCamTexture(nombre, 1280, 720, 30);
                    texturaCamara.Play();
                    CrearFondoCamara();
                    yield break;
                }

                espera -= Time.deltaTime;
                yield return null;
            }

            if (texturaCamara == null)
            {
                mensaje = "No se pudo activar la cámara. Revisa el permiso.";
                mensajeHasta = 8f;
            }
        }

        void CrearFondoCamara()
        {
            if (!camara) return;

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

            materialFondo = new Material(Shader.Find("Unlit/Texture"));
            materialFondo.mainTexture = texturaCamara;
            quad.GetComponent<Renderer>().material = materialFondo;
        }

        void ActualizarTexturaCamara()
        {
            if (!compatibilidad || texturaCamara == null || materialFondo == null) return;
            if (!texturaCamara.isPlaying || texturaCamara.width <= 0) return;
            if (texturaCamara.width == anchoTextura && texturaCamara.height == altoTextura) return;

            anchoTextura = texturaCamara.width;
            altoTextura = texturaCamara.height;
            float aspectoTextura = (float)anchoTextura / altoTextura;
            float aspectoPantalla = (float)Screen.width / Mathf.Max(1, Screen.height);

            if (aspectoTextura > aspectoPantalla)
            {
                float visible = aspectoPantalla / aspectoTextura;
                materialFondo.mainTextureScale = new Vector2(visible, 1f);
                materialFondo.mainTextureOffset = new Vector2((1f - visible) * 0.5f, 0f);
            }
            else
            {
                float visible = aspectoTextura / aspectoPantalla;
                materialFondo.mainTextureScale = new Vector2(1f, visible);
                materialFondo.mainTextureOffset = new Vector2(0f, (1f - visible) * 0.5f);
            }
        }

        IEnumerator GenerarCalaveras()
        {
            while (!terminado)
            {
                if (Time.time >= siguienteAparicion && calaveras.Count < 4 && generadas < calaverasTotales)
                {
                    CrearCalaveraBuscandoPlano();
                    siguienteAparicion = Time.time + Random.Range(1.2f, 2.1f);
                }
                yield return null;
            }
        }

        void CrearCalaveraBuscandoPlano()
        {
            Vector3 posicion =Vector3.zero;
            bool encontrado = false;

            if (modoGiro && camara != null)
            {
                // Las calaveras se reparten alrededor del jugador: hay que girar el
                // teléfono con el giroscopio para encontrarlas.
                float angulo = (generadas * 47f + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
                float radio = Random.Range(2.2f, 3.6f);
                posicion = new Vector3(
                    Mathf.Sin(angulo) * radio,
                    Random.Range(-0.55f, 0.25f),
                    Mathf.Cos(angulo) * radio);
                encontrado = true;
            }
            else if (!compatibilidad && raycastManager != null && camara != null)
            {
                for (int i = 0; i < 14 && !encontrado; i++)
                {
                    Vector2 punto = new Vector2(
                        Random.Range(Screen.width * 0.18f, Screen.width * 0.82f),
                        Random.Range(Screen.height * 0.22f, Screen.height * 0.78f));

                    impactosAR.Clear();
                    if (raycastManager.Raycast(punto, impactosAR, TrackableType.PlaneWithinPolygon) && impactosAR.Count > 0)
                    {
                        Vector3 p = impactosAR[0].pose.position;
                        float dist = Vector3.Distance(p, camara.transform.position);
                        if (dist > 0.6f && dist < 7f)
                        {
                            posicion = p;
                            encontrado = true;
                        }
                    }
                }
            }

            // Modo de prueba (editor / móvil sin ARCore): coloca calaveras delante de la cámara.
            if (!encontrado && camara != null)
            {
                Vector3 adelante = camara.transform.forward;
                adelante.y = 0f;
                if (adelante.sqrMagnitude < 0.01f) adelante = Vector3.forward;
                adelante.Normalize();
                Vector3 lado = Vector3.Cross(Vector3.up, adelante);
                posicion = camara.transform.position
                           + adelante * Random.Range(1.4f, 2.6f)
                           + lado * Random.Range(-0.9f, 0.9f);
                posicion.y = camara.transform.position.y - 0.45f;
                encontrado = true;
            }

            if (encontrado) InstanciarCalavera(posicion);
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
                Quaternion a = Input.gyro.attitude;
                camara.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) *
                    new Quaternion(a.x, a.y, -a.z, -a.w);
            }

            ActualizarReticle();

            if (!terminado)
            {
                tiempoRestante -= Time.deltaTime;
                if (tiempoRestante <= 0f) Finalizar(false, "Se acabó el tiempo");
            }

            if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
                Disparar(Input.GetTouch(0).position);
#if UNITY_EDITOR || UNITY_STANDALONE
            else if (Input.GetMouseButtonDown(0))
                Disparar(Input.mousePosition);
#endif
        }

        void ActualizarReticle()
        {
            if (compatibilidad)
            {
                if (reticle) reticle.SetActive(false);
                return;
            }
            if (!reticle || camara == null || raycastManager == null) return;
            impactosAR.Clear();
            bool visible = raycastManager.Raycast(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f),
                impactosAR, TrackableType.PlaneWithinPolygon);
            reticle.SetActive(visible && !terminado);
            if (visible)
            {
                reticle.transform.position = impactosAR[0].pose.position;
                reticle.transform.rotation = impactosAR[0].pose.rotation;
            }
        }

        void Disparar(Vector2 posicionPantalla)
        {
            if (terminado || camara == null) return;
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
            if (terminado) return;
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
            if (reticle) reticle.SetActive(false);
            Debug.Log("[DeadShot AR] " + motivo + " | Puntos: " + puntos);
        }

        void InicializarEstilos()
        {
            texPanel = Textura(new Color(0.04f, 0.04f, 0.06f, 0.86f));
            texBoton = Textura(new Color(0.35f, 0.12f, 0.5f, 0.95f));

            estiloTexto = new GUIStyle
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.95f, 0.9f, 1f) }
            };
            estiloPanel = new GUIStyle { normal = { background = texPanel } };
            // No usar GUI.skin aquí: solo se puede leer dentro de OnGUI y
            // InicializarEstilos también se llama desde Awake.
            estiloBoton = new GUIStyle
            {
                fontSize = 24,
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
                fontSize = 30,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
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

            // HUD izquierdo.
            GUI.Box(new Rect(14f, 14f, 410f, 74f), "", estiloPanel);
            GUI.Label(new Rect(26f, 20f, 390f, 30f),
                "PUNTOS " + puntos + "     HECHIZOS " + hechizos, estiloTexto);
            GUI.Label(new Rect(26f, 50f, 390f, 30f),
                "CALAVERAS " + destruidas + "/" + calaverasTotales + "     TIEMPO " + Mathf.CeilToInt(tiempoRestante) + "s", estiloTexto);

            // Nombre y matrícula en la esquina superior derecha.
            GUI.Box(new Rect(invAncho - 244f, 14f, 230f, 66f), "", estiloPanel);
            GUI.Label(new Rect(invAncho - 234f, 20f, 210f, 56f),
                NombreAlumno + "\n" + Matricula, estiloNombre);

            // Punto de mira.
            GUI.color = new Color(1f, 1f, 1f, 0.8f);
            GUI.DrawTexture(new Rect(invAncho * 0.5f - 2f, invAlto * 0.5f - 2f, 4f, 4f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Línea de escaneo mientras se "escanea" la habitación en modo compatible.
            if (compatibilidad && !terminado && Time.time < mensajeHasta)
            {
                float yLinea = Mathf.PingPong(Time.time * 260f, invAlto);
                GUI.color = new Color(0.5f, 1f, 0.9f, 0.35f);
                GUI.DrawTexture(new Rect(0f, yLinea, invAncho, 3f), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            if (mensajeHasta > 0f && Time.time < mensajeHasta && !terminado)
            {
                GUI.Box(new Rect(invAncho * 0.5f - 250f, invAlto - 190f, 500f, 48f), "", estiloPanel);
                GUI.Label(new Rect(invAncho * 0.5f - 240f, invAlto - 186f, 480f, 40f), mensaje, estiloCentro);
            }

            if (compatibilidad)
            {
                GUI.Box(new Rect(14f, invAlto - 74f, 350f, 44f), "", estiloPanel);
                GUI.Label(new Rect(24f, invAlto - 70f, 330f, 36f),
                    modoGiro ? "MODO GIROSCOPIO (SIMULADO)" : "MODO CÁMARA", estiloTexto);
            }

            GUI.Box(new Rect(invAncho * 0.5f - 330f, invAlto - 74f, 660f, 44f), "", estiloPanel);
            GUI.Label(new Rect(invAncho * 0.5f - 320f, invAlto - 70f, 640f, 36f),
                "Toca una calavera para lanzar hechizos", estiloCentro);

            if (terminado)
            {
                GUI.Box(new Rect(0f, 0f, ancho, alto), "", estiloPanel);
                GUI.Label(new Rect(60f, alto * 0.32f, 600f, 80f),
                    ganado ? "¡VICTORIA!" : "PARTIDA TERMINADA", estiloCentro);
                GUI.Label(new Rect(60f, alto * 0.32f + 80f, 600f, 50f), mensaje, estiloCentro);
                GUI.Label(new Rect(60f, alto * 0.32f + 140f, 600f, 50f),
                    "PUNTUACIÓN FINAL: " + puntos, estiloCentro);
                if (GUI.Button(new Rect(180f, alto * 0.32f + 230f, 360f, 70f), "VOLVER A JUGAR", estiloBoton))
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }
    }
}
