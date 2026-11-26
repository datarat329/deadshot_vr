# DeadShot — Cazador de Calaveras

Videojuego de disparos en **realidad aumentada** desarrollado en Unity 6000.6.4f1 para Android.
El teléfono escanea el entorno con la cámara, detecta superficies horizontales y coloca calaveras
flotantes sobre ellas. El jugador les dispara con un toque en la pantalla.

**Autor:** Emmanuel Del R. — Matrícula 1-22-0100 (visible en la esquina superior derecha del juego).

## Cómo jugar

1. Instala `DeadShot.apk` y concede permiso de cámara cuando se solicite.
2. Al abrir verás una **pantalla de carga** mientras se preparan cámara y sensores; el tiempo aún no corre.
3. Después aparece el **menú inicial**: pulsa **INICIAR** para comenzar.
4. Si hay ARCore, mueve el teléfono lentamente hasta que aparezca el anillo de superficie detectada.
   Si no lo hay, gira el teléfono para recorrer la imagen de tu habitación con el giroscopio.
5. Aparecerán calaveras flotantes repartidas; toca una para lanzarle un hechizo. Cada acierto suma 25 puntos.
6. Tienes 14 hechizos y 90 segundos. Destruye 8 calaveras para ganar.
7. Al terminar puedes volver a jugar sin reiniciar la aplicación.

Si el aparato no tiene Google Play Services for AR o no es compatible con ARCore, el juego detecta
esa situación y activa automáticamente un **modo de ilusión de RA**: muestra la imagen de la cámara
real como fondo (`WebCamTexture`) y usa el giroscopio (`Input.gyro.attitude`) para orientar la vista,
de modo que las calaveras se desplazan sobre la imagen de tu habitación al girar el teléfono. El HUD,
los disparos, la puntuación y los menús funcionan igual, y en pantalla aparece
`ILUSIÓN RA CON CÁMARA`. El shader `DeadShot/CameraFeed` corrige la rotación (`videoRotationAngle`),
el espejo vertical y el recorte para que la imagen no salga estirada, girada ni invertida. En la
esquina superior derecha, debajo del nombre, un indicador pequeño muestra `AR ACTIVO`, `AR SIMULADO`
o `AR NO DETECTADO` y, en una segunda línea, el estado interno de ARCore (`ARCore: Ready`,
`Sesion AR: SessionInitializing`, etc.). El permiso de cámara se solicita **antes** de comprobar
ARCore, porque sin él el proveedor nunca llega a `SessionTracking`. El giroscopio usa la conversión
para cámara trasera, de modo que girar a la derecha mueve la vista a la derecha. Si la cámara no
responde, se muestra un fondo tenue con un aviso para no dejar la pantalla negra.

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
| `Assets/Scripts/ARSkullGame.cs` | Sesión AR, búsqueda de planos, ilusión de RA con cámara y giroscopio, aparición de calaveras, disparos, puntuación, temporizador, menús e HUD. |
| `Assets/Scripts/FloatingSkull.cs` | Movimiento flotante, giro y destrucción de cada calavera. |
| `Assets/Editor/ARBuild.cs` | Crea la escena, configura Android/ARCore y genera el APK. |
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
