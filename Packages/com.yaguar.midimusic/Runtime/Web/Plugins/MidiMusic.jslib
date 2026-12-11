// Puente Unity WebGL <-> SpessaSynth (spessasynth_lib, Apache-2.0).
// Unity WebGL no permite generar audio desde C# (OnAudioFilterRead), así que la síntesis
// corre en un AudioWorklet dentro de un AudioContext propio. C# consulta el estado por polling.
//
// Archivos necesarios (en StreamingAssets/<webLibraryFolder>):
//   spessasynth_bundle.min.js     -> expone window.SpessaSynthLib = { WorkletSynthesizer, Sequencer }
//   spessasynth_processor.min.js  -> procesador del AudioWorklet
mergeInto(LibraryManager.library, {

  MidiMusic_Init: function (libraryBaseUrlPtr, soundFontUrlPtr, slotCount) {
    var libraryBaseUrl = UTF8ToString(libraryBaseUrlPtr);
    var soundFontUrl = UTF8ToString(soundFontUrlPtr);

    var M = window.__yaguarMidiMusic = {
      state: 1, // 0 sin iniciar, 1 cargando, 2 listo, 3 error
      error: "",
      loadTime: 0,
      soundFontBytes: 0,
      ctx: null,
      master: null,
      slots: [],
      unlockHandler: null
    };
    var t0 = performance.now();

    // Los navegadores arrancan el AudioContext suspendido hasta un gesto del usuario.
    M.unlockHandler = function () {
      if (M.ctx && M.ctx.state !== "running") M.ctx.resume();
    };
    ["pointerdown", "touchend", "mousedown", "keydown"].forEach(function (ev) {
      document.addEventListener(ev, M.unlockHandler, { capture: true });
    });

    function loadScript(url) {
      return new Promise(function (resolve, reject) {
        if (window.SpessaSynthLib) { resolve(); return; }
        var s = document.createElement("script");
        s.src = url;
        s.onload = function () { resolve(); };
        s.onerror = function () { reject(new Error("No se pudo cargar " + url)); };
        document.head.appendChild(s);
      });
    }

    // Cadena de promesas (sin async/await) para no depender del nivel de ES que acepte el
    // procesado de .jslib en builds de release.
    var soundFont = null;
    loadScript(libraryBaseUrl + "spessasynth_bundle.min.js").then(function () {
      var Ctx = window.AudioContext || window.webkitAudioContext;
      M.ctx = new Ctx();
      return M.ctx.audioWorklet.addModule(libraryBaseUrl + "spessasynth_processor.min.js");
    }).then(function () {
      return fetch(soundFontUrl);
    }).then(function (response) {
      if (!response.ok) throw new Error("No se pudo descargar la SoundFont (" + response.status + "): " + soundFontUrl);
      return response.arrayBuffer();
    }).then(function (buffer) {
      soundFont = buffer;
      M.soundFontBytes = buffer.byteLength;
      M.master = M.ctx.createGain();
      M.master.connect(M.ctx.destination);

      function createSlot() {
        var synth = new window.SpessaSynthLib.WorkletSynthesizer(M.ctx);
        // Copia por slot: el buffer puede transferirse al worklet.
        return synth.soundBankManager.addSoundBank(soundFont.slice(0), "main").then(function () {
          return synth.isReady;
        }).then(function () {
          var gain = M.ctx.createGain();
          synth.connect(gain);
          gain.connect(M.master);
          var seq = new window.SpessaSynthLib.Sequencer(synth);
          M.slots.push({ synth: synth, seq: seq, gain: gain, active: false });
        });
      }

      var chain = Promise.resolve();
      for (var i = 0; i < slotCount; i++) chain = chain.then(createSlot);
      return chain;
    }).then(function () {
      M.loadTime = (performance.now() - t0) / 1000;
      M.state = 2;
    }).catch(function (e) {
      M.state = 3;
      M.error = String((e && e.message) || e);
      console.error("[MidiMusic]", e);
    });
  },

  MidiMusic_GetState: function () {
    var M = window.__yaguarMidiMusic;
    return M ? M.state : 0;
  },

  MidiMusic_GetError: function () {
    var M = window.__yaguarMidiMusic;
    var str = (M && M.error) || "";
    var size = lengthBytesUTF8(str) + 1;
    var buffer = _malloc(size);
    stringToUTF8(str, buffer, size);
    return buffer;
  },

  MidiMusic_GetLoadTime: function () {
    var M = window.__yaguarMidiMusic;
    return M ? M.loadTime : 0;
  },

  MidiMusic_Play: function (slot, dataPtr, length, loop, volume, speed, startTime, fadeIn) {
    var M = window.__yaguarMidiMusic;
    var s = M && M.slots[slot];
    if (!s) return;
    if (M.ctx.state !== "running") M.ctx.resume();
    if (s.stopTimer) { clearTimeout(s.stopTimer); s.stopTimer = null; }
    var bytes = HEAPU8.slice(dataPtr, dataPtr + length).buffer;
    var now = M.ctx.currentTime;
    var g = s.gain.gain;
    g.cancelScheduledValues(now);
    if (fadeIn > 0) { g.setValueAtTime(0, now); g.linearRampToValueAtTime(volume, now + fadeIn); }
    else g.setValueAtTime(volume, now);
    s.seq.loopCount = loop ? Infinity : 0;
    s.seq.playbackRate = speed;
    s.seq.loadNewSongList([{ binary: bytes, fileName: "cue.mid" }]);
    s.seq.currentTime = startTime > 0 ? startTime : 0;
    s.seq.play();
    s.active = true;
    s.paused = false;
  },

  MidiMusic_Stop: function (slot, fadeOut) {
    var M = window.__yaguarMidiMusic;
    var s = M && M.slots[slot];
    if (!s) return;
    var stopNow = function () {
      s.seq.pause();
      s.synth.stopAll(false);
      s.active = false;
      s.paused = false;
      s.stopTimer = null;
    };
    if (s.stopTimer) { clearTimeout(s.stopTimer); s.stopTimer = null; }
    if (fadeOut > 0 && s.active) {
      var now = M.ctx.currentTime, g = s.gain.gain;
      g.cancelScheduledValues(now);
      g.setValueAtTime(g.value, now);
      g.linearRampToValueAtTime(0, now + fadeOut);
      s.stopTimer = setTimeout(stopNow, fadeOut * 1000);
    } else {
      stopNow();
    }
  },

  MidiMusic_Pause: function (slot) {
    var M = window.__yaguarMidiMusic;
    var s = M && M.slots[slot];
    if (!s || !s.active || s.paused) return;
    s.seq.pause();
    s.synth.stopAll(false);
    s.paused = true;
  },

  MidiMusic_Resume: function (slot) {
    var M = window.__yaguarMidiMusic;
    var s = M && M.slots[slot];
    if (!s || !s.active || !s.paused) return;
    s.seq.play();
    s.paused = false;
  },

  MidiMusic_Seek: function (slot, seconds) {
    var M = window.__yaguarMidiMusic;
    var s = M && M.slots[slot];
    if (s && s.active) s.seq.currentTime = seconds;
  },

  MidiMusic_SetVolume: function (slot, volume, fadeSeconds) {
    var M = window.__yaguarMidiMusic;
    var s = M && M.slots[slot];
    if (!s) return;
    var now = M.ctx.currentTime, g = s.gain.gain;
    g.cancelScheduledValues(now);
    g.setValueAtTime(g.value, now);
    if (fadeSeconds > 0) g.linearRampToValueAtTime(volume, now + fadeSeconds);
    else g.setTargetAtTime(volume, now, 0.02);
  },

  MidiMusic_SetSpeed: function (slot, speed) {
    var M = window.__yaguarMidiMusic;
    var s = M && M.slots[slot];
    if (s) s.seq.playbackRate = speed;
  },

  MidiMusic_SetMasterVolume: function (volume) {
    var M = window.__yaguarMidiMusic;
    if (M && M.master) M.master.gain.setTargetAtTime(volume, M.ctx.currentTime, 0.02);
  },

  MidiMusic_SetQuality: function (voiceCap, effectsEnabled) {
    var M = window.__yaguarMidiMusic;
    if (!M) return;
    M.voiceCap = voiceCap;
    M.effectsEnabled = !!effectsEnabled;
    M.slots.forEach(function (s) {
      try {
        s.synth.setSystemParameter("voiceCap", voiceCap);
        s.synth.setSystemParameter("effectsEnabled", !!effectsEnabled);
      } catch (e) { console.warn("[MidiMusic] SetQuality", e); }
    });
  },

  MidiMusic_GetPosition: function (slot) {
    var M = window.__yaguarMidiMusic;
    var s = M && M.slots[slot];
    return s && s.active ? s.seq.currentTime : 0;
  },

  MidiMusic_IsPlaying: function (slot) {
    var M = window.__yaguarMidiMusic;
    var s = M && M.slots[slot];
    if (!s || !s.active) return 0;
    if (s.paused) return 1;
    if (s.seq.paused) { s.active = false; return 0; } // terminó solo
    return 1;
  },

  MidiMusic_IsPaused: function (slot) {
    var M = window.__yaguarMidiMusic;
    var s = M && M.slots[slot];
    return s && s.active && s.paused ? 1 : 0;
  },

  MidiMusic_GetStats: function () {
    var M = window.__yaguarMidiMusic;
    var lines = [];
    if (M && M.ctx) {
      var c = M.ctx;
      lines.push("AudioContext: " + c.state + " | " + c.sampleRate + " Hz | baseLatency " +
        ((c.baseLatency || 0) * 1000).toFixed(1) + " ms | outputLatency " + ((c.outputLatency || 0) * 1000).toFixed(1) + " ms");
      lines.push("SoundFont: " + (M.soundFontBytes / 1048576).toFixed(1) + " MB (cargada " + M.slots.length + " veces, una por slot)");
      lines.push("Voces máx/slot: " + M.voiceCap + " | efectos: " + M.effectsEnabled);
      for (var i = 0; i < M.slots.length; i++) {
        var s = M.slots[i];
        lines.push("Slot " + i + ": voces " + s.synth.voiceCount + " | " + (s.active && !s.seq.paused ? "sonando" : "detenido"));
      }
      if (performance.memory) {
        lines.push("JS heap (hilo principal): " + (performance.memory.usedJSHeapSize / 1048576).toFixed(0) + " MB");
      }
    }
    var str = lines.join("\n");
    var size = lengthBytesUTF8(str) + 1;
    var buffer = _malloc(size);
    stringToUTF8(str, buffer, size);
    return buffer;
  },

  MidiMusic_Dispose: function () {
    var M = window.__yaguarMidiMusic;
    if (!M) return;
    ["pointerdown", "touchend", "mousedown", "keydown"].forEach(function (ev) {
      document.removeEventListener(ev, M.unlockHandler, { capture: true });
    });
    M.slots.forEach(function (s) { try { s.seq.pause(); s.synth.destroy(); } catch (e) { } });
    if (M.ctx) M.ctx.close();
    window.__yaguarMidiMusic = null;
  }
});
