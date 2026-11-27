# DeadShot — Cazador de Calaveras

Juego de disparos en **realidad aumentada** para Android con Unity 6000.6.4f1, AR Foundation 6.7.1 y Google ARCore XR Plugin 6.7.1.

**Autor:** Emmanuel Del R. — Matrícula 1-22-0100 (visible en el HUD, esquina superior derecha).

## Cómo jugar

1. Instala `DeadShot.apk` (requiere *Google Play Services for AR*) y concede permiso de cámara.
2. Pulsa **INICIAR**.
3. Mueve el teléfono lentamente hasta detectar superficies horizontales.
4. Cada zona habitable genera **una calavera**. Tócala para destruirla y sumar 25 puntos.
5. Hay 14 hechizos y 90 segundos. Destruye 8 calaveras para ganar.
6. Si una zona ya tiene calavera, no aparece otra allí hasta eliminarla; otra zona distinta sí puede tener la suya.

No hay modo simulado, giroscopio ni marcadores impresos. ARCore está configurado como **Required**.

## Cámara y seguimiento

La cámara sigue la pose real del teléfono con un `TrackedPoseDriver` configurado como en el proyecto oficial de AR Foundation:

- `<XRHMD>/centerEyePosition` y `<HandheldARInputDevice>/devicePosition`
- `<XRHMD>/centerEyeRotation` y `<HandheldARInputDevice>/deviceRotation`

La jerarquía es `XR Origin > Camera Offset > Main Camera`, con `ARInputManager` en `XR Origin` y `CameraYOffset = 0`.

Referencias: [XR Origin component](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.7/manual/features/device-tracking/xr-origin.html) y [arfoundation-samples](https://github.com/Unity-Technologies/arfoundation-samples).

## Código

| Archivo | Función |
| --- | --- |
| `Assets/Scripts/ARSkullGame.cs` | Sesión AR, zonas, calaveras, disparos, puntuación, temporizador, menús y HUD. |
| `Assets/Scripts/FloatingSkull.cs` | Animación, destrucción y liberación de la zona de cada calavera. |
| `Assets/Scripts/ARCameraPose.cs` | Registro/diagnóstico del dispositivo AR; respaldo de pose. |
| `Assets/Editor/ARBuild.cs` | Genera la escena, configura Android/ARCore y compila el APK. |

## Compilar

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.6.4f1\Editor\Unity.exe' `
  -batchmode -quit -projectPath 'E:\DeadShotAR' `
  -executeMethod 'DeadShotAR.Editor.ARBuild.BuildApk' `
  -logFile 'E:\DeadShotAR\apk-build.log'
```

El resultado queda en `Builds/DeadShot.apk`. También se puede usar el menú `DeadShot AR > Generar escena y compilar APK`.
