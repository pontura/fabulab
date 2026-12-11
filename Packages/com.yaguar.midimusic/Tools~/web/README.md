# Bundle web de SpessaSynth

`MidiMusic.jslib` no puede importar módulos ES, así que se arma un script único (IIFE)
que expone `window.SpessaSynthLib = { WorkletSynthesizer, Sequencer }`.

```sh
npm install
npm run build
# copiar dist/* a Assets/StreamingAssets/MidiMusic/web/
```
