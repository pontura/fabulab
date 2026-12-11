# Yaguar MIDI Music (`com.yaguar.midimusic`)

Reproducción de archivos MIDI con una SoundFont (SF2) en Unity:

| Plataforma | Motor | Salida |
|---|---|---|
| Editor, escritorio, Android, iOS | [MeltySynth](https://github.com/sinshu/meltysynth) (C#, MIT) | `OnAudioFilterRead` en un `AudioSource`, enviado a un grupo del `AudioMixer` |
| WebGL | [SpessaSynth](https://github.com/spessasus/spessasynth_lib) (JS, Apache‑2.0) | AudioWorklet en un `AudioContext` propio, controlado desde `MidiMusic.jslib` |

Plan completo: `Docs/MidiMusicLibrary_Plan.md` (en la raíz del repo).

**Estado: prueba de factibilidad (etapa 1).** La API todavía no es definitiva.

## Estructura

```
Runtime/
  IMidiMusicBackend.cs        contrato común + MidiMusicSettings
  MidiMusicPlayer.cs          fachada (elige backend por plataforma)
  MidiAsset.cs                .mid importado
  Native/                     MeltySynthBackend, MeltySynthVoice, SoundFontLoader, OfflineMidiRenderer (plan B)
  Web/                        WebMidiBackend + Plugins/MidiMusic.jslib
  ThirdParty/MeltySynth/      fuente de MeltySynth 2.4.1 (commit 4ba079c), con "#nullable enable" agregado
Editor/
  MidiAssetImporter.cs        importa .mid/.midi como MidiAsset
Tools~/
  gen_test_midis.mjs          genera los MIDI de prueba (material original)
  download_soundfont.sh       descarga la SoundFont de prueba
  web/                        arma el bundle de SpessaSynth para WebGL
```

Archivos fuera del paquete (por ahora deben vivir en `Assets/`):

- `Assets/StreamingAssets/MidiMusic/GeneralUser-GS.sf2`: SoundFont de prueba, 32 MB, **no se versiona** (ver `.gitignore`).
- `Assets/StreamingAssets/MidiMusic/web/`: `spessasynth_bundle.min.js`, `spessasynth_processor.min.js` y la licencia.
- `Assets/MidiMusicSpike/`: escena y MIDI de la prueba de factibilidad.

## Cómo correr la prueba de factibilidad

1. Si falta la SoundFont: `sh Packages/com.yaguar.midimusic/Tools~/download_soundfont.sh` desde la raíz del repo.
2. En Unity: menú **Fabulab → MIDI Music → Crear escena de prueba**. Crea `Assets/MidiMusicSpike/MidiMusicSpike.unity`, con el player apuntando al grupo `Music` del mixer.
3. Play en el Editor. Para dispositivos, hacer un build solo con esa escena (Android, iOS y WebGL).

La pantalla muestra botones de loops, efectos y `STRESS` (64 voces), sliders de volumen y velocidad, el plan B (render offline) y métricas en vivo.

## Qué medir en cada plataforma

| Métrica | Dónde se ve | Criterio orientativo |
|---|---|---|
| Tiempo de carga del motor + SF2 | "SoundFont: ... total" / "Carga total" | < 3 s en mobile con la SF2 curada |
| Carga de CPU del render (nativo) | "Slot N: ... carga X% (pico Y%)" | promedio < 20 %, pico < 60 % con `STRESS` |
| Cortes o clicks | de oído, con `STRESS` y velocidad 2x | ninguno |
| Latencia de efectos | tocar rápido un `fx_*` | que se sienta inmediato |
| Loop sin cortes | `loop_aventura` varios ciclos | sin hueco en el punto de loop |
| Memoria | "Memoria Unity" / "JS heap" | anotar valores con 1 y 2 slots |
| Mixer (nativo) | bajar el grupo `Music` del mixer en Play | la música baja |
| Desbloqueo de audio (web) | primer toque en la página | empieza a sonar sin recargar |
| Plan B en WebGL | botón "Render offline" | anotar si funciona y cuánto tarda |

Medición ya hecha en escritorio (.NET 9, fuera de Unity, 48 kHz, bloques de 1024): la SF2 se parsea en 0,03 s. El MIDI `stress_denso` (64 voces, reverb + chorus) usa ~2 % de un núcleo, y los loops normales < 1 %.

## Resultados

### Ronda 1 (2026-12-11), SoundFont GeneralUser GS de 30 MB

| | Moto G Stylus 2025 (Android) | Galaxy Tab S6 Lite (Android) | Editor PC |
|---|---|---|---|
| **Nativo**: carga | 0,68 s | — | bien |
| **Nativo**: `loop_aventura` | carga 67 %, pico 141 % | peor que el Moto | bien |
| **Nativo**: `loop_persecucion` | ~100 %, pico 300 %, mucho ruido | peor | bien |
| **Nativo**: `STRESS` | casi no corre | peor | bien |
| **Nativo**: latencia de efectos | algo, no exagerada | algo | — |
| **WebGL**: carga | mucho más lenta (30 MB) | mucho más lenta | — |
| **WebGL**: loops | bien | bien | bien |
| **WebGL**: `STRESS` | empieza a sonar mal | empieza a sonar mal | bien |
| **WebGL**: latencia de efectos | ninguna | ninguna | ninguna |

**Diagnóstico:** el costo nativo en Android es unas 80 veces el de la PC, cuando lo esperable era 3 a 10 veces. Sospecha principal: `ArrayMath.MultiplyAdd` de MeltySynth usaba `Vector<float>` + `MemoryMarshal.Cast`. Eso en IL2CPP compila a código genérico lento, y se llama por cada voz en cada bloque de 64 muestras, por eso el costo escala con las voces.

**Cambios para la ronda 2:**
- `ArrayMath` reescrito con bucles escalares.
- `Il2CppSetOption` sin chequeos de null ni de límites en las clases del render.
- Opción de sintetizar a media frecuencia (`sampleRateDivisor = 2`).
- Panel de calidad en vivo en la escena: voces máximas, reverb y chorus, media frecuencia, buffer DSP.
- La pantalla muestra si el build es IL2CPP o Mono y si es development.

### Ronda 2 (2026-12-11), Android nativo con los cambios anteriores (build release, no development)

| Galaxy Tab S6 Lite, `STRESS` a velocidad 2x | Carga promedio | Pico | Latencia de efectos |
|---|---|---|---|
| Buffer DSP 512 | 6 % | 8 % | mínima |
| Buffer DSP 256 | 6 % | 20 % | ninguna perceptible |

**Conclusión:** el problema era el código genérico de `Vector<float>` bajo IL2CPP. Corregido, MeltySynth en C# alcanza con mucho margen en el dispositivo más débil, incluso en el peor caso. La ronda 1 midió ~100 % con `loop_persecucion`; ahora `STRESS` al doble de velocidad usa 6 %.

**Decisiones:**
- Backend nativo: **MeltySynth** (con el parche de `ArrayMath`). No hace falta un plugin en C.
- Buffer DSP recomendado: **256** si el resto del juego lo tolera (sin latencia, pico 20 %), o **512** como opción conservadora. Es un ajuste global de Unity (Project Settings → Audio), afecta a todo el audio.
- La síntesis a media frecuencia y la reducción de voces quedan como opciones, no como requisito.
- Regla para el resto del paquete: **nada de `Vector<T>`, `MemoryMarshal.Cast` ni genéricos en el camino de audio**.

## Licencias de terceros

| Componente | Licencia | Archivo |
|---|---|---|
| MeltySynth | MIT | `Runtime/ThirdParty/MeltySynth/LICENSE.txt` |
| SpessaSynth (spessasynth_lib + spessasynth_core) | Apache‑2.0 | `Assets/StreamingAssets/MidiMusic/web/LICENSE-spessasynth.txt` |
| GeneralUser GS 2.0.3 (solo prueba) | GeneralUser GS License v2.0 (uso libre, también comercial) | https://github.com/mrbumpy409/GeneralUser-GS |
