# Yaguar MIDI Music (`com.yaguar.midimusic`)

Reproducción de archivos MIDI con una SoundFont (SF2) en Unity:

| Plataforma | Motor | Salida |
|---|---|---|
| Editor, escritorio, Android, iOS | [MeltySynth](https://github.com/sinshu/meltysynth) (C#, MIT) | `OnAudioFilterRead` en un `AudioSource`, enviado a un grupo del `AudioMixer` |
| WebGL | [SpessaSynth](https://github.com/spessasus/spessasynth_lib) (JS, Apache‑2.0) | AudioWorklet en un `AudioContext` propio, controlado desde `MidiMusic.jslib` |

Plan completo: `_MidiMusicLibrary/MidiMusicLibrary_Plan.md` (fuera del repo).

**Estado: etapa 4 (historias).** Nativo y WebGL ofrecen las mismas funciones, con las diferencias de web que se listan más abajo. Las historias de Fabulab ya pueden tener música y efectos por cuadro.

## Uso

```csharp
using Yaguar.MidiMusic;
using Yaguar.MidiMusic.Core;

// Un MidiMusicPlayer en la escena (carga el catálogo al iniciar).
player.Play(MidiMusicPlayer.MusicSlot, "loop_aventura");   // loop según el tipo de la pieza
player.Play(MidiMusicPlayer.FxSlot, "fx_salto");

// Con parámetros guardados (lo que se serializa en una historia o un juego):
var cue = new MidiCue("loop_misterio") { volume = 0.7f, speed = 1.2f, transpose = -2, fadeIn = 1f };
cue.mutedTracks.Add(3);
player.Play(MidiMusicPlayer.MusicSlot, cue);

player.Pause(MidiMusicPlayer.MusicSlot);
player.Seek(MidiMusicPlayer.MusicSlot, 4.0);              // segundos
player.SetVolume(MidiMusicPlayer.MusicSlot, 0.3f, fadeSeconds: 0.5f);
player.Stop(MidiMusicPlayer.MusicSlot, fadeOutSeconds: 1f);

// Para que suene sin espera (por ejemplo, antes de reproducir una historia):
yield return player.PrepareAll(new[] { "loop_misterio", "fx_ganar" });

player.CueEnded += (slot, cue) => { /* terminó una pieza sin loop, o un Stop con fade */ };
MidiCue paraGuardar = player.GetCurrentCue(MidiMusicPlayer.MusicSlot);
```

- **Slots:** cada slot es un reproductor independiente. Por convención el 0 es música y el 1 efectos; la cantidad se configura en `Settings.slotCount`. Cada slot puede salir a su propio grupo del mixer (`slotMixerGroups`).
- **Play no bloquea:** si la pieza o su paquete no están cargados, los carga y suena al terminar (`CueStarted` avisa). Un `Play` o `Stop` posterior en el mismo slot cancela el pendiente.
- **Tiempo en segundos.** Para algo armado por cuadros (una historia), `KeyframeMusicTimeline` resuelve qué pieza suena en cada cuadro y en qué segundo de ella. La música elegida en un cuadro sigue hasta que otro la cambie (`Silence` = "-" la corta, `Keep` = "" no cambia nada); elegir la misma pieza otra vez no la reinicia. Cada cuadro puede tener además un efecto al empezar. En Fabulab lo usa `Assets/scripts/StoryMaker/StoryMusic.cs`.
- **Loop:** si el MIDI tiene marcadores `loopStart` / `loopEnd`, el loop es entre ellos; si no, el archivo entero.
- **Memoria:** los paquetes quedan cargados hasta `UnloadUnusedBanks()`, salvo los `preload`, que no se descargan nunca.
- **Calidad automática (solo nativo, `Settings.autoQuality`, activada por defecto):**
  - La primera vez en cada dispositivo, al cargar el primer paquete y antes de que suene nada, se mide en segundo plano el costo de sintetizar 1 s denso (~34 voces, con los efectos y la polifonía configurados) a frecuencia completa.
  - Si supera `autoQualityThreshold` (12 % del tiempo real por defecto), la síntesis pasa a media frecuencia.
  - **Calibración del umbral:** la Galaxy Tab S6 Lite y el Moto G Stylus 2025 miden entre 3,6 % y 4 %. En la tablet, el peor caso en tiempo real (`Stress` a 2x, 48 kHz, buffer 512) tuvo un pico de 30 %, unas 7,5 veces la medición. Con 12 %, pasa a media frecuencia un dispositivo unas 3 veces más lento que la tablet, que en el peor caso estaría cerca del 90 %.
  - Se guarda la medición (no la decisión) en `PlayerPrefs`: en cada inicio se compara con el umbral vigente, así ajustar el umbral no obliga a medir de nuevo. Con `QualityBenchmark.Version` se invalidan las mediciones guardadas si cambia la forma de medir.
  - `QualityCheck` expone el resultado; `RerunQualityCheck()` mide de nuevo y aplica al instante.
  - Con `autoQuality` activado, la medición decide `sampleRateDivisor`; para fijarlo a mano hay que desactivarla.

## Catálogo

Un JSON (en StreamingAssets o en una URL) con paquetes de sonidos y piezas. Las rutas son relativas al catálogo. Ejemplo: `Assets/StreamingAssets/MidiMusic/catalog.json`.

```json
{
  "version": 1,
  "banks": [ { "id": "fx", "sf2": "banks/fx.v1.sf2", "sf3": "banks/fx.v1.sf3", "sha256": "", "preload": true } ],
  "items": [ { "id": "fx_salto", "type": "fx", "bank": "fx", "midi": "midi/fx_salto.v1.mid", "title": "Salto" } ]
}
```

- **`type`:** `loop`, `fx` o `stinger`.
- **Nombres versionados:** un cambio de contenido es un archivo nuevo. Así el caché nunca devuelve una versión vieja.
- **Caché:** lo que se descarga por http/https se guarda en `persistentDataPath/MidiMusic/cache/`. Las versiones que ya no figuran en el catálogo se borran al cargarlo.
- **`sha256` (opcional):** si está, el archivo descargado se verifica.

## Estructura

```
Runtime/
  Core/                       C# puro, sin UnityEngine (asmdef Yaguar.MidiMusic.Core)
    MidiSequence.cs           parser de MIDI: eventos con pista, tempo, compás, marcadores de loop
    MidiSequencer.cs          secuenciador sobre MeltySynth: loop, seek, pausa, fades, transponer, pistas, instrumentos
    MidiCue.cs                lo que se guarda en una historia o juego
    MusicCatalog.cs           catálogo: paquetes y piezas
    QualityBenchmark.cs       medición para la calidad automática
    MidiFileUtil.cs           marcadores de loop para web, canales por pista
    KeyframeMusicTimeline.cs  música y efectos por cuadro (historias)
  MidiMusicPlayer.cs          fachada: catálogo, preparación, slots, eventos
  IMidiMusicBackend.cs        contrato de los motores + MidiMusicSettings
  Loading/FileCache.cs        lectura local/remota con caché en disco
  Native/                     MeltySynthBackend, MeltySynthVoice, OfflineMidiRenderer
  Web/                        WebMidiBackend + Plugins/MidiMusic.jslib
  MidiAsset.cs                .mid importado como asset (alternativa al catálogo)
  ThirdParty/MeltySynth/      MeltySynth 2.4.1 (commit 4ba079c), con cambios para IL2CPP (ver ArrayMath.cs)
Editor/
  MidiAssetImporter.cs        importa .mid/.midi como MidiAsset
Tests~/Core.Tests/            pruebas del núcleo con xUnit (fuera de Unity)
Tools~/
  gen_test_midis.mjs          genera los MIDI de prueba (material original)
  download_soundfont.sh       descarga la SoundFont de prueba
  web/
    yaguar_midimusic.js       capa web (fuente): slots, paquetes, caché, controles
    test/                     pruebas de la capa web y del .jslib en Chrome
    entry.js, package.json    arman el bundle de SpessaSynth
```

Archivos fuera del paquete:

- `Assets/StreamingAssets/MidiMusic/`: `catalog.json`, `midi/` y `GeneralUser-GS.sf2` (SoundFont de prueba, 32 MB, **no se versiona**).
- `Assets/StreamingAssets/MidiMusic/web/`: `yaguar_midimusic.js` (copia), `spessasynth_bundle.min.js`, `spessasynth_processor.min.js` y la licencia.
- `Assets/MidiMusicSpike/`: escena de prueba.

## Pruebas

**Núcleo (fuera de Unity):** desde `Tests~/Core.Tests`, correr `dotnet test`. Hace falta el SDK de .NET y la SoundFont de prueba. Cubren:
- **parser:** duración contra MeltySynth, marcadores, cambios de tempo, running status;
- **secuenciador:** envolvente contra MeltySynth, loop sin deriva, seek que conserva instrumentos, pausa, fades, transponer sin notas colgadas, pistas silenciadas, cambio de instrumento;
- **render sin reservar memoria;**
- **marcadores de loop** que se agregan para web y canales por pista.

**Capa web (fuera de Unity):** desde `Tools~/web`, correr `node test/serve.mjs --chrome` (o `npm test`). Levanta un servidor local y corre las pruebas en Chrome o Edge sin ventana. Con `node test/serve.mjs` se puede abrir `http://localhost:8765/test/` y escuchar. Cubren:
- **paquetes:** caché, sha256, descarga, segundo paquete, cambio de paquete por pieza, limpieza del caché;
- **reproducción:** duración igual al nativo, loop con y sin marcadores, pausa que conserva notas, seek, volumen, velocidad, transponer, silenciar, cambio de instrumento, fin de pieza, stop con y sin fade;
- **el puente `MidiMusic.jslib`,** emulando la memoria de Emscripten.

**Escena de prueba:**
1. Si falta la SoundFont: `sh Packages/com.yaguar.midimusic/Tools~/download_soundfont.sh` desde la raíz del repo.
2. En Unity: **Fabulab → MIDI Music → Crear escena de prueba**. Música sale por el grupo `Music` y efectos por `Sfx`.
3. Play en el Editor, o un build solo con esa escena.

La pantalla arma los botones desde el catálogo, y tiene:
- **Transporte:** pausa, stop con y sin fade, seek con slider.
- **Parámetros:** volumen con fade, velocidad, transponer y silenciar pistas por nombre.
- **Calidad y diagnóstico:** el panel de calidad, un registro de eventos y métricas.

## WebGL

**Cómo funciona:** `WebMidiBackend` llama a `MidiMusic.jslib`, un puente mínimo hacia `yaguar_midimusic.js`. Esa capa usa SpessaSynth: un `WorkletSynthesizer` y un `Sequencer` por slot, en un `AudioContext` propio que se habilita con el primer toque o clic. La fuente de `yaguar_midimusic.js` está en `Tools~/web/`; la copia que se usa está en `StreamingAssets/MidiMusic/web/` (`npm run copy_layer` la actualiza).

**Caché:** los paquetes se guardan en Cache Storage del navegador (`yaguar-midimusic-v1`), aunque vengan de StreamingAssets, y se verifica el `sha256` si el catálogo lo trae. Al iniciar se borran los paquetes que ya no figuran en el catálogo. Sin contexto seguro (http fuera de localhost) no hay Cache Storage: se descarga cada vez. Los MIDI usan el caché HTTP normal del navegador. Paquetes en otro dominio necesitan CORS.

**Paridad con nativo:**
- **Loop:** el backend envía el MIDI con marcadores `loopStart`/`loopEnd` explícitos, con los puntos que resolvió el parser propio. Sin eso, SpessaSynth loopea desde la primera nota (no desde 0) y no reconoce variantes como "Loop Start".
- **Pausa:** silencia el slot y congela el tiempo del secuenciador; las notas sostenidas siguen y vuelven al reanudar. Las que decaen solas (piano) siguen decayendo durante la pausa, mientras que en nativo quedan congeladas.
- **Inicio en un punto (`startTime`):** el slot queda en silencio hasta que SpessaSynth aplica el salto (unos milisegundos).

**Diferencias que quedan:**
- **Memoria:** cada slot tiene su copia de cada paquete cargado (tamaño x slots), porque cada sintetizador corre en su propio procesador de audio. Con 2 slots y paquetes de 3 a 8 MB, son 6 a 16 MB.
- **Silenciar pistas:** web silencia canales. Si una pista silenciada comparte canal con otra que suena, se silencian las dos (avisa en consola).
- **Loops por controladores** (CC 111 de RPG Maker, CC 116/117 de EMIDI): SpessaSynth los reconoce y nativo no. Usar marcadores.
- **Calidad automática:** solo en nativo; en web la síntesis siempre es a la frecuencia del navegador.
- **Paquetes SF3:** web prefiere `sf3` si el catálogo lo trae; nativo usa siempre `sf2` (MeltySynth no lee SF3).

## Qué medir en cada plataforma (etapa 1)

| Métrica | Dónde se ve | Criterio orientativo |
|---|---|---|
| Tiempo de carga del paquete | "Paquete '...': ... cargado en" | < 3 s en mobile con la SF2 curada |
| Carga de CPU del render (nativo) | "Slot N: ... carga X% (pico Y%)" | promedio < 20 %, pico < 60 % con `Stress` |
| Cortes o clicks | de oído, con `Stress` y velocidad 2x | ninguno |
| Latencia de efectos | tocar rápido un efecto | que se sienta inmediato |
| Loop sin cortes | `Aventura` varios ciclos | sin hueco en el punto de loop |
| Mixer (nativo) | bajar el grupo `Music` del mixer en Play | la música baja |
| Desbloqueo de audio (web) | primer toque en la página | empieza a sonar sin recargar |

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

### Ronda 3 (2026-12-11), salida a 48 kHz

La ronda 2 en la tablet había corrido a 24 kHz sin saberlo: con `System Sample Rate = 0`, Unity usa la frecuencia que elige el dispositivo, y la Galaxy Tab S6 Lite reportó 24000 Hz. Eso afectaba a todo el audio de la app, no solo al MIDI. Se fijó **Project Settings → Audio → System Sample Rate = 48000**.

| Galaxy Tab S6 Lite, 48 kHz, `Stress` a velocidad 2x, todo activado | Pico de carga | Audio |
|---|---|---|
| Buffer DSP 512 | 30 % | bien |
| Buffer DSP 256 | 60 % | bien |

El resto de los sonidos de la app también se escucharon bien a 48 kHz.

**Decisiones:**
- **Salida del proyecto a 48 kHz** por defecto.
- **Síntesis a 48 kHz** (`sampleRateDivisor = 1`). La media frecuencia queda como recurso para dispositivos con problemas de rendimiento.
- **Buffer DSP:** 512 (Good latency) deja margen; 256 tiene pico de 60 % en el peor caso y es riesgoso en dispositivos más débiles que la tablet.

## Licencias de terceros

| Componente | Licencia | Archivo |
|---|---|---|
| MeltySynth | MIT | `Runtime/ThirdParty/MeltySynth/LICENSE.txt` |
| SpessaSynth (spessasynth_lib + spessasynth_core) | Apache‑2.0 | `Assets/StreamingAssets/MidiMusic/web/LICENSE-spessasynth.txt` |
| GeneralUser GS 2.0.3 (solo prueba) | GeneralUser GS License v2.0 (uso libre, también comercial) | https://github.com/mrbumpy409/GeneralUser-GS |
