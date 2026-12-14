// Puente Unity WebGL <-> yaguar_midimusic.js (que usa SpessaSynth, Apache-2.0).
// Unity WebGL no permite generar audio desde C# (OnAudioFilterRead), así que la síntesis
// corre en AudioWorklets dentro de un AudioContext propio. C# consulta el estado por polling.
//
// La lógica vive en yaguar_midimusic.js (Tools~/web, con pruebas en navegador); este archivo solo
// convierte tipos. Archivos necesarios en StreamingAssets/<webLibraryFolder>:
//   yaguar_midimusic.js, spessasynth_bundle.min.js, spessasynth_processor.min.js
//
// Sin async/await ni sintaxis moderna: el procesado de .jslib en builds de release puede no aceptarla.
mergeInto(LibraryManager.library, {

  $MidiMusicBridge: {
    loading: false,
    error: "",
    api: function () { return window.YaguarMidiMusic && window.YaguarMidiMusic.state > 0 ? window.YaguarMidiMusic : null; },
    str: function (s) {
      s = s || "";
      var size = lengthBytesUTF8(s) + 1;
      var buffer = _malloc(size);
      stringToUTF8(s, buffer, size);
      return buffer;
    }
  },

  MidiMusic_Init__deps: ["$MidiMusicBridge"],
  MidiMusic_Init: function (libraryBaseUrlPtr, slotCount) {
    var base = UTF8ToString(libraryBaseUrlPtr);
    var B = MidiMusicBridge;
    if (B.loading || (window.YaguarMidiMusic && window.YaguarMidiMusic.state > 0)) return;
    B.loading = true;
    function start() {
      window.YaguarMidiMusic.init({ libraryBaseUrl: base, slotCount: slotCount }).then(function () { B.loading = false; });
    }
    if (window.YaguarMidiMusic) { start(); return; }
    var s = document.createElement("script");
    s.src = base + "yaguar_midimusic.js";
    s.onload = start;
    s.onerror = function () { B.loading = false; B.error = "No se pudo cargar " + s.src; };
    document.head.appendChild(s);
  },

  // 0 sin iniciar, 1 iniciando, 2 listo, 3 error
  MidiMusic_GetState__deps: ["$MidiMusicBridge"],
  MidiMusic_GetState: function () {
    var B = MidiMusicBridge;
    if (B.error) return 3;
    var Y = window.YaguarMidiMusic;
    if (Y && Y.state > 0) return Y.state;
    return B.loading ? 1 : 0;
  },

  MidiMusic_GetError__deps: ["$MidiMusicBridge"],
  MidiMusic_GetError: function () {
    var Y = window.YaguarMidiMusic;
    return MidiMusicBridge.str(MidiMusicBridge.error || (Y && Y.error) || "");
  },

  MidiMusic_LoadBank__deps: ["$MidiMusicBridge"],
  MidiMusic_LoadBank: function (idPtr, urlPtr, shaPtr) {
    var Y = MidiMusicBridge.api();
    if (Y) Y.loadBank(UTF8ToString(idPtr), UTF8ToString(urlPtr), UTF8ToString(shaPtr));
  },

  MidiMusic_BankState__deps: ["$MidiMusicBridge"],
  MidiMusic_BankState: function (idPtr) {
    var Y = MidiMusicBridge.api();
    return Y ? Y.bankState(UTF8ToString(idPtr)) : 0;
  },

  MidiMusic_BankError__deps: ["$MidiMusicBridge"],
  MidiMusic_BankError: function (idPtr) {
    var Y = MidiMusicBridge.api();
    return MidiMusicBridge.str(Y ? Y.bankError(UTF8ToString(idPtr)) : "");
  },

  MidiMusic_UnloadBank__deps: ["$MidiMusicBridge"],
  MidiMusic_UnloadBank: function (idPtr) {
    var Y = MidiMusicBridge.api();
    if (Y) Y.unloadBank(UTF8ToString(idPtr));
  },

  // urls: lista separada por saltos de línea
  MidiMusic_PruneCache__deps: ["$MidiMusicBridge"],
  MidiMusic_PruneCache: function (urlsPtr) {
    var Y = MidiMusicBridge.api();
    if (!Y) return;
    var urls = UTF8ToString(urlsPtr).split("\n").filter(function (u) { return u.length > 0; });
    Y.pruneCache(urls).then(function (removed) {
      if (removed > 0) console.log("[MidiMusic] Caché web: " + removed + " archivo(s) viejo(s) borrado(s).");
    });
  },

  // mutedMask: bit c = canal c silenciado. overrides: pares (canal, programa) de int32.
  MidiMusic_Play__deps: ["$MidiMusicBridge"],
  MidiMusic_Play: function (slot, bankIdPtr, dataPtr, length, loop, volume, speed, startTime, fadeIn, transpose, mutedMask, overridesPtr, overridesCount) {
    var Y = MidiMusicBridge.api();
    if (!Y) return;
    var bytes = HEAPU8.slice(dataPtr, dataPtr + length).buffer;
    var muted = [], chans = [], progs = [];
    for (var c = 0; c < 16; c++) if (mutedMask & (1 << c)) muted.push(c);
    for (var i = 0; i < overridesCount; i++) {
      chans.push(HEAP32[(overridesPtr >> 2) + 2 * i]);
      progs.push(HEAP32[(overridesPtr >> 2) + 2 * i + 1]);
    }
    Y.play(slot, UTF8ToString(bankIdPtr), bytes, {
      loop: !!loop, volume: volume, speed: speed, startTime: startTime, fadeIn: fadeIn,
      transpose: transpose, mutedChannels: muted, overrideChannels: chans, overridePrograms: progs
    });
  },

  MidiMusic_Stop__deps: ["$MidiMusicBridge"],
  MidiMusic_Stop: function (slot, fadeOut) { var Y = MidiMusicBridge.api(); if (Y) Y.stop(slot, fadeOut); },

  MidiMusic_Pause__deps: ["$MidiMusicBridge"],
  MidiMusic_Pause: function (slot) { var Y = MidiMusicBridge.api(); if (Y) Y.pause(slot); },

  MidiMusic_Resume__deps: ["$MidiMusicBridge"],
  MidiMusic_Resume: function (slot) { var Y = MidiMusicBridge.api(); if (Y) Y.resume(slot); },

  MidiMusic_Seek__deps: ["$MidiMusicBridge"],
  MidiMusic_Seek: function (slot, seconds) { var Y = MidiMusicBridge.api(); if (Y) Y.seek(slot, seconds); },

  MidiMusic_SetVolume__deps: ["$MidiMusicBridge"],
  MidiMusic_SetVolume: function (slot, volume, fadeSeconds) { var Y = MidiMusicBridge.api(); if (Y) Y.setVolume(slot, volume, fadeSeconds); },

  MidiMusic_SetSpeed__deps: ["$MidiMusicBridge"],
  MidiMusic_SetSpeed: function (slot, speed) { var Y = MidiMusicBridge.api(); if (Y) Y.setSpeed(slot, speed); },

  MidiMusic_SetTranspose__deps: ["$MidiMusicBridge"],
  MidiMusic_SetTranspose: function (slot, semitones) { var Y = MidiMusicBridge.api(); if (Y) Y.setTranspose(slot, semitones); },

  MidiMusic_SetChannelMuted__deps: ["$MidiMusicBridge"],
  MidiMusic_SetChannelMuted: function (slot, channel, muted) { var Y = MidiMusicBridge.api(); if (Y) Y.setChannelMuted(slot, channel, !!muted); },

  MidiMusic_SetMasterVolume__deps: ["$MidiMusicBridge"],
  MidiMusic_SetMasterVolume: function (volume) { var Y = MidiMusicBridge.api(); if (Y) Y.setMasterVolume(volume); },

  MidiMusic_SetQuality__deps: ["$MidiMusicBridge"],
  MidiMusic_SetQuality: function (voiceCap, effectsEnabled) { var Y = MidiMusicBridge.api(); if (Y) Y.setQuality(voiceCap, !!effectsEnabled); },

  MidiMusic_GetPosition__deps: ["$MidiMusicBridge"],
  MidiMusic_GetPosition: function (slot) { var Y = MidiMusicBridge.api(); return Y ? Y.position(slot) : 0; },

  MidiMusic_IsPlaying__deps: ["$MidiMusicBridge"],
  MidiMusic_IsPlaying: function (slot) { var Y = MidiMusicBridge.api(); return Y && Y.isPlaying(slot) ? 1 : 0; },

  MidiMusic_IsPaused__deps: ["$MidiMusicBridge"],
  MidiMusic_IsPaused: function (slot) { var Y = MidiMusicBridge.api(); return Y && Y.isPaused(slot) ? 1 : 0; },

  MidiMusic_ConsumeEnded__deps: ["$MidiMusicBridge"],
  MidiMusic_ConsumeEnded: function (slot) { var Y = MidiMusicBridge.api(); return Y && Y.consumeEnded(slot) ? 1 : 0; },

  MidiMusic_GetStats__deps: ["$MidiMusicBridge"],
  MidiMusic_GetStats: function () {
    var Y = MidiMusicBridge.api();
    return MidiMusicBridge.str(Y ? Y.stats() : "");
  },

  MidiMusic_Dispose__deps: ["$MidiMusicBridge"],
  MidiMusic_Dispose: function () {
    var Y = window.YaguarMidiMusic;
    if (Y) Y.dispose();
    MidiMusicBridge.loading = false;
    MidiMusicBridge.error = "";
  }
});
