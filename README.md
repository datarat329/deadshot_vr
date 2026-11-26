# DeadShot AR — Cazador de Calaveras

Videojuego de disparos en **realidad aumentada** desarrollado en Unity 6000.6.4f1 para Android.
El teléfono escanea el entorno con la cámara, detecta superficies horizontales y coloca calaveras
flotantes sobre ellas. El jugador les dispara con un toque en la pantalla.

**Autor:** Emmanuel Del R. — Matrícula 1-22-0100 (visible en la esquina superior derecha del juego).

## Cómo jugar

1. Instala el APK en un teléfono Android compatible con ARCore y concede permiso de cámara.
2. Mueve el teléfono lentamente hasta que aparezca el anillo de superficie detectada.
3. Aparecerán calaveras flotantes sobre los planos encontrados.
4. Toca una calavera para lanzarle un hechizo. Cada acierto suma 25 puntos.
5. Tienes 14 hechizos y 90 segundos. Destruye 8 calaveras para ganar.
6. Al terminar puedes volver a jugar.

Si el aparato no tiene Google Play Services for AR o no es compatible con ARCore, el juego detecta
esa situación y activa automáticamente un **modo de compatibilidad con giroscopio**: crea una
habitación virtual con suelo, paredes e iluminación, orienta la cámara con `Input.gyro.attitude` y
reparte las calaveras alrededor del jugador. Hay que girar el teléfono para encontrarlas. El HUD,
los disparos, la puntuación y los menús funcionan igual, y en pantalla aparece
`MODO GIROSCOPIO (SIMULADO)`. Si no hay giroscopio, se intenta usar la cámara directa. Cuando
ARCore sí está disponible se usa detección de planos real sin cambiar el APK.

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
| `Assets/Scripts/ARSkullGame.cs` | Sesión AR, búsqueda de planos, modo de compatibilidad con giroscopio, aparición de calaveras, disparos, puntuación, temporizador, menús e HUD. |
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
El resultado queda en `Builds/DeadShotAR.apk` junto a `build-result.txt`.

## Entrega

- Código: repositorio público de GitHub.
- Investigación: `Entrega/Investigacion_RA_RV.docx`.
- Juego publicado: enlace de itch.io con el APK.
