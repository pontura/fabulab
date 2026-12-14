# Archivos web de MIDI Music

- `yaguar_midimusic.js`: la capa web (fuente). `npm run copy_layer` la copia a StreamingAssets.
- `npm test`: pruebas en Chrome o Edge sin ventana (ver `test/serve.mjs`).

## Bundle de SpessaSynth

`MidiMusic.jslib` no puede importar módulos ES, así que se arma un script único (IIFE)
que expone `window.SpessaSynthLib = { WorkletSynthesizer, Sequencer }`.

```sh
npm install
npm run build
# copiar dist/* a Assets/StreamingAssets/MidiMusic/web/
```
