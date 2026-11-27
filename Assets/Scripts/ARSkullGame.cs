using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace DeadShotAR
{
    /// <summary>
    /// DeadShot: juego de disparos en realidad aumentada con ARCore/AR Foundation.
    /// Escanea el entorno, detecta planos y coloca calaveras flotantes que se
    /// destruyen tocándolas. La sesión se escucha de forma continua: una pérdida
    /// temporal de seguimiento por falta de luz o de textura NO desactiva ARCore.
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
        readonly List<Vector3> posicionesCalaveras = new List<Vector3>();
        readonly List<ARRaycastHit> impactosAR = new List<ARRaycastHit>();

        /// <summary>Candidato de spawn con el plano real al que pertenece.</summary>
        struct ZonaCandidata
        {
            public Vector3 posicion;
            public ARPlane plano;
        }

        EstadoJuego estado;
        string estadoCarga = "Preparando DeadShot...";
        string estadoARDetalle = "Sin verificar";
        bool arActivo;
        NotTrackingReason motivoAR = NotTrackingReason.None;
        float ultimoCambioAR;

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
        ARCameraPose controlPose;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            if (!camara) camara = Camera.main;
            if (!sesionAR) sesionAR = FindAnyObjectByType<ARSession>();
            if (!raycastManager) raycastManager = FindAnyObjectByType<ARRaycastManager>();
            if (!planeManager) planeManager = FindAnyObjectByType<ARPlaneManager>();
            if (!controlPose) controlPose = FindAnyObjectByType<ARCameraPose>();

            if (!prefabCalavera)
                Debug.LogWarning("[DeadShot] Falta el prefab de calavera; se creará una de reserva.");

            InicializarEstilos();
        }

        void OnEnable()
        {
            ARSession.stateChanged += AlCambiarEstado;
            if (planeManager) planeManager.trackablesChanged.AddListener(AlCambiarPlanos);
        }

        void OnDisable()
        {
            ARSession.stateChanged -= AlCambiarEstado;
            if (planeManager) planeManager.trackablesChanged.RemoveListener(AlCambiarPlanos);
        }

        /// <summary>
        /// Reacción inmediata al escaneo: en cuanto ARCore añade o actualiza un
        /// plano, intentamos colocar una calavera en esa zona habitable.
        /// </summary>
        void AlCambiarPlanos(ARTrackablesChangedEventArgs<ARPlane> cambios)
        {
            if (estado != EstadoJuego.Jugando || terminado) return;
            if (cambios.added.Count == 0 && cambios.updated.Count == 0) return;
            if (Time.time < siguienteAparicion || calaveras.Count >= 3 || generadas >= calaverasTotales)
                return;

            CrearCalaveraBuscandoPlano();
            siguienteAparicion = Time.time + Random.Range(1.4f, 2.2f);
        }

        void Start()
        {
            materialRayo = new Material(Shader.Find("Sprites/Default"));
            materialRayo.color = new Color(0.6f, 1f, 0.9f, 1f);

            ProcesarEstado(ARSession.state);
            StartCoroutine(PrepararJuego());
        }

        /// <summary>
        /// Escucha continua de la sesión AR. Un cambio a SessionInitializing por
        /// InsufficientLight o InsufficientFeatures es normal: solo mostramos una
        /// pista al jugador, nunca cambiamos de modo ni detenemos ARCore.
        /// </summary>
        void AlCambiarEstado(ARSessionStateChangedEventArgs e)
        {
            ProcesarEstado(e.state);
        }

        void ProcesarEstado(ARSessionState estadoAR)
        {
            motivoAR = ARSession.notTrackingReason;
            ultimoCambioAR = Time.timeSinceLevelLoad;

            switch (estadoAR)
            {
                case ARSessionState.SessionTracking:
                    arActivo = true;
                    estadoARDetalle = "Seguimiento activo";
                    if (estado == EstadoJuego.Cargando) estadoCarga = "ARCore listo";
                    break;

                case ARSessionState.SessionInitializing:
                    arActivo = false;
                    estadoARDetalle = "Buscando superficies · " + motivoAR;
                    if (estado == EstadoJuego.Cargando) estadoCarga = "Escaneando el entorno...";
                    break;

                case ARSessionState.Unsupported:
                    arActivo = false;
                    estadoARDetalle = "ARCore no soportado";
                    if (estado == EstadoJuego.Cargando) estadoCarga = "ARCore no disponible";
                    break;

                default:
                    arActivo = false;
                    estadoARDetalle = "Sesión AR: " + estadoAR;
                    if (estado == EstadoJuego.Cargando) estadoCarga = "Iniciando ARCore...";
                    break;
            }

            Debug.Log("[DeadShot] AR: " + estadoAR + " | motivo " + motivoAR);
        }

        IEnumerator PrepararJuego()
        {
            yield return new WaitForSeconds(0.5f);

            // Esperamos con calma a que ARCore estabilice el seguimiento. En un
            // Samsung S20 Ultra puede alternar entre SessionTracking y
            // SessionInitializing mientras escanea; eso es normal y esperamos.
            float espera = 20f;
            while (espera > 0f &&
                   ARSession.state != ARSessionState.SessionTracking &&
                   ARSession.state != ARSessionState.Unsupported)
            {
                estadoARDetalle = "Sesión AR: " + ARSession.state +
                                  " · " + ARSession.notTrackingReason;
                espera -= Time.deltaTime;
                yield return null;
            }

            ProcesarEstado(ARSession.state);
            estadoCarga = "Listo";
            yield return new WaitForSeconds(0.4f);
            estado = EstadoJuego.Menu;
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
            posicionesCalaveras.Clear();

            puntos = 0;
            hechizos = hechizosIniciales;
            generadas = 0;
            destruidas = 0;
            tiempoRestante = duracionPartida;
            siguienteAparicion = Time.time + Random.Range(1.2f, 2.0f);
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
                    siguienteAparicion = Time.time + Random.Range(1.4f, 2.2f);
                }
                yield return null;
            }
        }

        /// <summary>
        /// Busca una "zona habitable": un plano horizontal real detectado por ARCore
        /// con tamaño suficiente. Solo se crea una calavera por zona: si ya hay una
        /// allí no se repite hasta que el jugador la elimine. Las demás zonas siguen
        /// disponibles aunque una esté ocupada.
        /// </summary>
        void CrearCalaveraBuscandoPlano()
        {
            var candidatas = new List<ZonaCandidata>();

            // 1) Puntos sobre los planos detectados por ARCore.
            if (planeManager != null && camara != null)
            {
                foreach (var plano in planeManager.trackables)
                {
                    if (plano.trackingState != TrackingState.Tracking) continue;
                    if (plano.alignment != PlaneAlignment.HorizontalUp &&
                        plano.alignment != PlaneAlignment.HorizontalDown) continue;
                    if (plano.extents.x < 0.22f || plano.extents.y < 0.22f) continue;

                    for (int i = 0; i < 4; i++)
                    {
                        var local = new Vector3(
                            Random.Range(-plano.extents.x * 0.6f, plano.extents.x * 0.6f),
                            0f,
                            Random.Range(-plano.extents.y * 0.6f, plano.extents.y * 0.6f));
                        candidatas.Add(new ZonaCandidata
                        {
                            posicion = plano.transform.TransformPoint(local),
                            plano = plano
                        });
                    }
                }
            }

            // 2) Impactos de raycast sobre esos planos desde la pantalla.
            if (raycastManager != null && camara != null)
            {
                for (int i = 0; i < 12; i++)
                {
                    Vector2 punto = new Vector2(
                        Random.Range(Screen.width * 0.15f, Screen.width * 0.85f),
                        Random.Range(Screen.height * 0.2f, Screen.height * 0.8f));
                    impactosAR.Clear();
                    if (raycastManager.Raycast(punto, impactosAR, TrackableType.PlaneWithinPolygon) &&
                        impactosAR.Count > 0)
                        candidatas.Add(new ZonaCandidata
                        {
                            posicion = impactosAR[0].pose.position,
                            plano = impactosAR[0].trackable as ARPlane
                        });
                }
            }

            // Mezclamos para no usar siempre el mismo plano.
            for (int i = candidatas.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                ZonaCandidata temporal = candidatas[i];
                candidatas[i] = candidatas[j];
                candidatas[j] = temporal;
            }

            foreach (var candidata in candidatas)
            {
                float dist = Vector3.Distance(candidata.posicion, camara.transform.position);
                if (dist < 0.8f || dist > 6f) continue;
                if (ZonaOcupada(candidata.posicion)) continue;
                InstanciarCalavera(candidata.posicion, candidata.plano);
                return;
            }

            // Si aún no hay planos, usamos una zona frente a la cámara dentro del
            // mundo de ARCore. La comprobación de ocupación evita duplicados.
            if (candidatas.Count == 0 && camara != null)
            {
                Vector3 adelante = ObtenerAdelante();
                for (int i = 0; i < 8; i++)
                {
                    float angulo = Random.Range(-45f, 45f);
                    Vector3 candidata = camara.transform.position
                                        + Quaternion.AngleAxis(angulo, Vector3.up) * adelante * Random.Range(1.6f, 3f);
                    candidata.y = camara.transform.position.y - 0.5f;
                    if (ZonaOcupada(candidata)) continue;
                    InstanciarCalavera(candidata);
                    return;
                }
            }
        }

        bool ZonaOcupada(Vector3 posicion)
        {
            foreach (var anterior in posicionesCalaveras)
                if (Vector3.Distance(anterior, posicion) < 1.3f) return true;
            return false;
        }

        Vector3 ObtenerAdelante()
        {
            Vector3 adelante = camara.transform.forward;
            adelante.y = 0f;
            if (adelante.sqrMagnitude < 0.01f) adelante = Vector3.forward;
            return adelante.normalized;
        }

        void InstanciarCalavera(Vector3 posicion, ARPlane plano = null)
        {
            var contenedor = new GameObject("CalaveraFlotante");
            contenedor.transform.position = posicion + Vector3.up * 0.38f;

            var col = contenedor.AddComponent<SphereCollider>();
            col.radius = 0.26f;
            col.center = Vector3.zero;

            var script = contenedor.AddComponent<FloatingSkull>();
            script.Configurar(this, posicion, Random.Range(0f, 6.28f), plano);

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
            // Guardamos la posición de la zona (sin la altura flotante), que es
            // la misma que FloatingSkull reporta al liberar la zona.
            posicionesCalaveras.Add(posicion);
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
            // Refresco de seguridad por si el evento no llegó en algún frame.
            if (sesionAR && sesionAR.enabled && ARSession.state == ARSessionState.SessionTracking && !arActivo)
                ProcesarEstado(ARSessionState.SessionTracking);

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
            if (terminado)
            {
                if (reticle) reticle.SetActive(false);
                return;
            }
            if (!reticle || camara == null || raycastManager == null) return;

            impactosAR.Clear();
            bool visible = raycastManager.Raycast(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f),
                impactosAR, TrackableType.PlaneWithinPolygon);
            reticle.SetActive(visible && arActivo);
            if (visible && arActivo && impactosAR.Count > 0)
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
                StartCoroutine(MostrarRayo(camara.transform.position + camara.transform.forward * 0.7f, destino));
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
            bola.transform.localScale = Vector3.one * 0.045f;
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
            posicionesCalaveras.Remove(skull.PosicionZona);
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
                    DibujarCarga(ancho, alto);
                    break;
                case EstadoJuego.Menu:
                    DibujarMenu(ancho, alto);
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

        /// <summary>Indicador pequeño del estado real de ARCore.</summary>
        void DibujarIndicadorAR(float invAncho)
        {
            string texto;
            Color color;

            if (arActivo)
            {
                texto = "● AR ACTIVO";
                color = new Color(0.45f, 1f, 0.55f);
            }
            else if (ARSession.state == ARSessionState.SessionInitializing)
            {
                texto = "● BUSCANDO PLANOS";
                color = new Color(1f, 0.82f, 0.35f);
            }
            else
            {
                texto = "● AR NO ACTIVO";
                color = new Color(1f, 0.45f, 0.45f);
            }

            GUI.Box(new Rect(invAncho - 244f, 86f, 230f, 124f), "", estiloPanel);
            var estilo = new GUIStyle(estiloIndicador) { alignment = TextAnchor.MiddleRight };
            estilo.normal.textColor = color;
            GUI.Label(new Rect(invAncho - 238f, 88f, 218f, 22f), texto, estilo);

            string detalle = estadoARDetalle ?? "";
            if (detalle.Length > 34) detalle = detalle.Substring(0, 34);
            GUI.Label(new Rect(invAncho - 238f, 110f, 218f, 20f), detalle, estiloIndicadorDetalle);

            // Diagnóstico visible de que la cámara sigue la pose real del teléfono.
            if (camara != null)
            {
                Vector3 p = camara.transform.position;
                GUI.Label(new Rect(invAncho - 238f, 130f, 218f, 18f),
                    "CAM " + p.x.ToString("F2") + " " + p.y.ToString("F2") + " " + p.z.ToString("F2"),
                    estiloIndicadorDetalle);
            }

            string pose = controlPose ? controlPose.Diagnostico : "SIN CONTROL DE POSE";
            if (pose.Length > 30) pose = pose.Substring(0, 30);
            GUI.Label(new Rect(invAncho - 238f, 150f, 218f, 18f), pose, estiloIndicadorDetalle);

            if (controlPose)
            {
                string detallePose = controlPose.DiagnosticoDetallado;
                if (detallePose.Length > 38) detallePose = detallePose.Substring(0, 38);
                GUI.Label(new Rect(invAncho - 238f, 168f, 218f, 18f), detallePose, estiloIndicadorDetalle);

                string features = controlPose.DiagnosticoDetallado2;
                if (features.Length > 38) features = features.Substring(0, 38);
                GUI.Label(new Rect(invAncho - 238f, 186f, 218f, 18f), features, estiloIndicadorDetalle);
            }
        }

        void DibujarCarga(float ancho, float alto)
        {
            GUI.Box(new Rect(0f, 0f, ancho, alto), "", estiloPanel);
            GUI.Label(new Rect(60f, alto * 0.32f, 600f, 90f), "DEADSHOT", estiloTitulo);
            GUI.Label(new Rect(60f, alto * 0.32f + 100f, 600f, 50f), estadoCarga, estiloCentro);

            float progreso = Mathf.Repeat(Time.time * 0.55f, 1f);
            GUI.Box(new Rect(120f, alto * 0.32f + 180f, 480f, 16f), "", estiloPanel);
            GUI.color = new Color(0.55f, 1f, 0.85f, 0.9f);
            GUI.DrawTexture(new Rect(122f, alto * 0.32f + 182f, 476f * progreso, 12f),
                Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.Label(new Rect(60f, alto * 0.32f + 230f, 600f, 40f),
                estadoARDetalle, estiloCentro);
        }

        void DibujarMenu(float ancho, float alto)
        {
            GUI.Box(new Rect(0f, 0f, ancho, alto), "", estiloPanel);
            GUI.Label(new Rect(60f, alto * 0.22f, 600f, 90f), "DEADSHOT", estiloTitulo);
            GUI.Label(new Rect(60f, alto * 0.22f + 92f, 600f, 46f),
                "CAZADOR DE CALAVERAS", estiloCentro);
            GUI.Label(new Rect(60f, alto * 0.22f + 150f, 600f, 44f),
                "AR REAL CON ARCORE", estiloCentro);

            int planos = planeManager == null ? 0 : planeManager.trackables.count;
            GUI.Label(new Rect(80f, alto * 0.22f + 195f, 560f, 130f),
                estadoARDetalle + "\nPlanos detectados: " + planos +
                "\nApunta al suelo o a una mesa para escanear." +
                "\n8 objetivos · 14 hechizos · 90 s", estiloCentro);

            if (GUI.Button(new Rect(180f, alto * 0.22f + 340f, 360f, 82f), "INICIAR", estiloBoton))
                ComenzarPartida();
        }

        void DibujarPartida(float invAncho, float invAlto)
        {
            GUI.Box(new Rect(14f, 14f, 410f, 74f), "", estiloPanel);
            GUI.Label(new Rect(26f, 20f, 390f, 30f),
                "PUNTOS " + puntos + "     HECHIZOS " + hechizos, estiloTexto);
            GUI.Label(new Rect(26f, 50f, 390f, 30f),
                "CALAVERAS " + destruidas + "/" + calaverasTotales +
                "     TIEMPO " + Mathf.CeilToInt(tiempoRestante) + "s", estiloTexto);

            int zonas = planeManager == null ? 0 : planeManager.trackables.count;
            GUI.Box(new Rect(14f, 94f, 330f, 34f), "", estiloPanel);
            GUI.Label(new Rect(24f, 98f, 310f, 28f),
                "ZONAS " + zonas + "  ·  EN JUEGO " + calaveras.Count, estiloTexto);

            GUI.color = new Color(1f, 1f, 1f, 0.8f);
            GUI.DrawTexture(new Rect(invAncho * 0.5f - 2f, invAlto * 0.5f - 2f, 4f, 4f),
                Texture2D.whiteTexture);
            GUI.color = Color.white;

            if (mensajeHasta > 0f && Time.time < mensajeHasta)
            {
                GUI.Box(new Rect(invAncho * 0.5f - 250f, invAlto - 190f, 500f, 48f), "", estiloPanel);
                GUI.Label(new Rect(invAncho * 0.5f - 240f, invAlto - 186f, 480f, 40f),
                    mensaje, estiloCentro);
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
