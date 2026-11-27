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

**Profundidad real y actualización continua.** Tras comprobar en el dispositivo que ni
`TrackedPoseDriver` ni `ARPoseDriver` movían la cámara virtual, se sustituyeron por un controlador
propio (`Assets/Scripts/ARCameraPose.cs`). Este lee directamente `devicePosition`/`deviceRotation`
del dispositivo `HandheldARInputDevice` de ARCore, prueba después `centerEyePosition`/
`centerEyeRotation` y, como último respaldo, la API XR clásica (`InputDevices` / `CommonUsages`).
La pose se aplica como transform local de la cámara en `LateUpdate` y en `onBeforeRender`, es decir,
en cada frame antes de dibujar. Así la vista sigue al teléfono y lo virtual no queda pegado a la
pantalla mientras el vídeo avanza. Cada calavera guarda el plano AR al que pertenece y recalcula su
posición desde un punto local en cada `Update`: si ARCore corrige el plano o la sesión se
re-localiza, la calavera sigue anclada al sitio físico. Para que Input System pudiera enumerar el
dispositivo XR se cambió `activeInputHandler` a `Both`, manteniendo también la entrada táctil clásica.
El HUD incluye `CAM x y z` y una línea `POSE origen · muestras` para verificar en el teléfono que la
pose cambia al moverlo.

**Causa raíz del fallo `SIN POSE`:** la escena no tenía `ARInputManager`. Ese componente es obligatorio
en AR Foundation 6: inicia el `XRInputSubsystem` que publica `devicePosition`/`deviceRotation`. Sin
él, `ARSession` y la detección de planos funcionan (por eso se veían las zonas), pero no existe
dispositivo de pose y la cámara virtual queda en cero. La escena generada ahora sigue la jerarquía
oficial `XR Origin > Camera Offset > Main Camera`, con `ARInputManager` en `XR Origin` y el controlador
directo de pose en la cámara. El controlador también fuerza el registro del layout
`HandheldARInputDevice` en `SubsystemRegistration` (antes de que ARCore lo intente en
`BeforeSceneLoad`) y reactiva `ARInputManager` desde `Start` si se creó antes de que existiera el loader.
El HUD añade una línea `DIAG disp=… xr=… sub=… mgr=…` para identificar cualquier fallo restante.
No se requiere modo simulado, giroscopio ni marcadores impresos.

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
