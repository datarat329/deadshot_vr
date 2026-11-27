# DeadShot — Cazador de Calaveras

Videojuego de disparos en **realidad aumentada** desarrollado en Unity 6000.6.4f1 para Android.
El teléfono escanea el entorno con la cámara, detecta superficies horizontales y coloca calaveras
flotantes sobre ellas. El jugador les dispara con un toque en la pantalla.

**Autor:** Emmanuel Del R. — Matrícula 1-22-0100 (visible en la esquina superior derecha del juego).

## Cómo jugar

1. Instala `DeadShot.apk` (requiere Google Play Services for AR) y concede permiso de cámara.
2. Al abrir verás una **pantalla de carga** mientras ARCore inicia y escanea; el tiempo aún no corre.
3. Después aparece el **menú inicial**: pulsa **INICIAR** para comenzar.
4. Mueve el teléfono lentamente sobre el suelo o una mesa hasta que aparezca el anillo de superficie.
   Es normal que el indicador cambie entre `AR ACTIVO` y `BUSCANDO PLANOS`: ARCore pierde el
   seguimiento por falta de luz o de textura y lo recupera al volver a apuntar a una superficie.
5. Cada **zona habitable** detectada (plano horizontal con tamaño suficiente) genera una calavera
   flotante. Toca una para lanzarle un hechizo; cada acierto suma 25 puntos.
6. Solo hay **una calavera por zona**: si ya existe una allí no aparece otra hasta que la elimines.
   Si hay otra zona distinta, esa sí puede tener su propia calavera. Al destruir una, su zona queda
   libre y puede volver a usarse. El HUD muestra `ZONAS n · EN JUEGO n`.
7. Tienes 14 hechizos y 90 segundos. Destruye 8 calaveras para ganar.
8. Al terminar puedes volver a jugar sin reiniciar la aplicación.

**No hay modo simulado.** El juego usa exclusivamente la cámara y el seguimiento de ARCore. La sesión
se escucha de forma continua mediante `ARSession.stateChanged`: un estado `SessionInitializing` con
motivo `InsufficientLight` o `InsufficientFeatures` solo muestra una pista al jugador, nunca detiene
el proveedor ni activa una cámara alternativa. En la esquina superior derecha, debajo del nombre, un
indicador muestra `AR ACTIVO`, `BUSCANDO PLANOS` o `AR NO ACTIVO`, con el motivo en una segunda línea.
`ARCoreSettings` está configurado como **Required**, por lo que el manifiesto declara
`com.google.ar.core` como obligatorio.

El spawn ya no depende de que el jugador apunte a un punto concreto de la pantalla: el juego recorre
directamente los planos que ARCore tiene en seguimiento y elige puntos dentro de cada uno. La distancia
mínima entre zonas es de 1,3 m; por eso no se apilan calaveras en el mismo sitio. Además, el juego
escucha `ARPlaneManager.trackablesChanged`, así que intenta generar una calavera en el instante en
que ARCore añade o actualiza un plano, sin esperar al siguiente sondeo. El cuadro magenta que
aparecía desplazándose por la parte inferior era la malla de visualización de planos: el material se
creaba solo en memoria, no se guardaba como asset y la referencia del prefab quedaba vacía
(`fileID: 0`), así que Unity la pintaba de magenta. Ahora `Assets/Materials/PlanoAR.mat` se guarda
como asset con `Sprites/Default` (siempre incluido) y color cian semitransparente; el reticle y el
proyectil usan el mismo shader.

**Profundidad real y actualización continua.** La cámara usa la configuración **oficial de AR
Foundation para móvil**: el menú `GameObject > XR > XR Origin (Mobile AR)` crea un
`TrackedPoseDriver` (Input System) con dos enlaces por señal:

- posición: `<XRHMD>/centerEyePosition` y `<HandheldARInputDevice>/devicePosition`;
- rotación: `<XRHMD>/centerEyeRotation` y `<HandheldARInputDevice>/deviceRotation`.

Esa configuración está tomada de `XROriginCreateUtil.CreateARMainCamera()` en el paquete
`com.unity.xr.arfoundation@6.7.1`, que es exactamente lo que Unity genera para sus proyectos de
ejemplo. El componente se actualiza en `UpdateAndBeforeRender`, con `trackingType =
RotationAndPosition` y `ignoreTrackingState = false`, por lo que la cámara sigue la pose real de
ARCore en cada frame antes de renderizar. `XROrigin.CameraYOffset` se deja en `0` siguiendo la
recomendación de la documentación oficial, para no añadir una altura artificial.

Tras comparar con el repositorio oficial `Unity-Technologies/arfoundation-samples`, se conservó
también `ARInputManager` en `XR Origin` (necesario para iniciar el `XRInputSubsystem`), el registro
forzado del layout `HandheldARInputDevice` en `SubsystemRegistration` y el reinicio de
`ARInputManager` si se creó antes de que existiera el loader. `Assets/Scripts/ARCameraPose.cs` ya no
sobrescribe la cámara cuando `TrackedPoseDriver` tiene sus acciones resueltas: solo sirve como
respaldo y para mostrar el diagnóstico en pantalla (`POSE`, `CAM`, `DIAG` y `DEV`).

Cada calavera guarda el plano AR al que pertenece y recalcula su posición desde un punto local en
cada `Update`: si ARCore corrige el plano o la sesión se re-localiza, la calavera sigue anclada al
sitio físico. Para que Input System pudiera enumerar el dispositivo XR se cambió `activeInputHandler`
a `Both`, manteniendo también la entrada táctil clásica y `ENABLE_VR` en Android. No se requiere modo
simulado, giroscopio ni marcadores impresos.

**Fuentes externas validadas**

- Documentación oficial de AR Foundation 6.7 — *XR Origin component*:
  https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.7/manual/features/device-tracking/xr-origin.html
- Repositorio oficial de ejemplos de Unity — `arfoundation-samples`:
  https://github.com/Unity-Technologies/arfoundation-samples
- Generador oficial de cámara AR (`XROriginCreateUtil.cs`, incluido en el paquete
  `com.unity.xr.arfoundation@6.7.1` instalado en `Library/PackageCache`).

## Tecnología usada

- Unity 6000.6.4f1
- AR Foundation 6.7.1 + Google ARCore XR Plugin 6.7.1
- XR Plug-in Management (proveedor ARCore activado para Android)
- IL2CPP, ARM64, OpenGL ES 3, orientación vertical
- Compilación en modo Development (la instalación local del módulo Android solo incluye las
  bibliotecas estáticas IL2CPP de la variante Development)
- Interfaz dibujada con IMGUI (sin dependencia de Canvas)

## Estructura del código

| Archivo | Función |
| --- | --- |
| `Assets/Scripts/ARSkullGame.cs` | Escucha continua de `ARSession.stateChanged`, búsqueda de planos, aparición de calaveras, disparos, puntuación, temporizador, menús e HUD. |
| `Assets/Scripts/FloatingSkull.cs` | Movimiento flotante, giro, destrucción y liberación de su zona (`PosicionZona`). |
| `Assets/Editor/ARBuild.cs` | Crea la escena, los materiales visibles (sin magenta), configura Android/ARCore y genera el APK. |
| `Assets/Scenes/CalaverasAR.unity` | Escena principal: AR Session, XR Origin, cámara AR, reticle y controlador. |
| `Assets/Models/Calavera.fbx` | Modelo 3D de calavera. |
| `Entrega/Investigacion_RA_RV.docx` | Investigación de RA y RV entregada con el juego (DOCX solicitado por el alumno; también hay PDF generado desde el mismo contenido). |

## Compilar de nuevo

Desde la línea de comandos (con el módulo Android de Unity instalado):

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.6.4f1\Editor\Unity.exe' `
  -batchmode -quit -projectPath 'E:\DeadShotAR' `
  -executeMethod 'DeadShotAR.Editor.ARBuild.BuildApk' `
  -logFile 'E:\DeadShotAR\apk-build.log'
```

También se puede usar el menú `DeadShot AR > Generar escena y compilar APK` desde el editor.
El resultado queda en `Builds/DeadShot.apk` junto a `build-result.txt`. El nombre instalable de la
aplicación también es `DeadShot`.

## Verificación limpia de ARCore

Para comprobar si ARCore arranca en un dispositivo sin ninguna lógica del juego:

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.6.4f1\Editor\Unity.exe' `
  -batchmode -quit -projectPath 'E:\DeadShotAR' `
  -executeMethod 'DeadShotAR.Editor.ARDiagnosticoBuild.Build' `
  -logFile 'E:\DeadShotAR\diag-build.log'
```

Genera `Builds/DeadShot_Diagnostico.apk` (paquete `com.deadshot.diag`, para poder instalarlo junto
al juego). Fuerza ARCore como obligatorio, elimina el loader de simulación, muestra `ARSession.state`,
`ARSession.notTrackingReason`, el loader activo, el permiso de cámara, los planos detectados y un
historial de cambios de estado. No usa WebCamTexture, giroscopio ni shaders propios. Al terminar,
el script restaura la configuración ARCore original del proyecto.

## Entrega

- Código: repositorio público de GitHub.
- Investigación: `Entrega/Investigacion_RA_RV.docx`.
- Juego publicado: enlace de itch.io con el APK.
