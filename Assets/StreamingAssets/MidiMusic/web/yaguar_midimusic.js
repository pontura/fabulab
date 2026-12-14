// Yaguar MIDI Music — capa web (WebGL).
//
// Expone window.YaguarMidiMusic: varios slots (cada uno un WorkletSynthesizer + Sequencer de
// SpessaSynth), paquetes de sonidos bajo demanda con caché en Cache Storage, y los mismos
// controles que el backend nativo (loop, seek, pausa, fades, transponer, silenciar, instrumentos).
//
// MidiMusic.jslib es un puente mínimo hacia este archivo. La lógica vive acá para poder probarla
// en un navegador real sin Unity (Tools~/web/test).
//
// Requiere en la misma carpeta: spessasynth_bundle.min.js y spessasynth_processor.min.js.
(function () {
  "use strict";

  var DRUM_CHANNEL = 9;
  // Pausa: en vez de pausar el secuenciador de SpessaSynth (que corta las notas), se silencia el
  // slot y se congela el tiempo con una velocidad casi nula. Las notas sostenidas siguen vivas y
  // vuelven al reanudar, como en nativo.
  var FROZEN_RATE = 1e-6;
  var PAUSE_FADE = 0.02;
  var UNLOCK_EVENTS = ["pointerdown", "touchend", "mousedown", "keydown"];

  var M = {
    state: 0,          // 0 sin iniciar, 1 iniciando, 2 listo, 3 error
    error: "",
    ctx: null,
    master: null,
    slots: [],
    banks: {},         // id -> { state, buffer, bytes, fromCache, error }
    cacheName: "yaguar-midimusic-v1",
    voiceCap: 64,
    effectsEnabled: true,
    unlock: null
  };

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

  // ---------------------------------------------------------------- caché

  function cacheAvailable() {
    return typeof caches !== "undefined" && window.isSecureContext;
  }

  // Descarga con caché propio (Cache Storage). Los nombres de archivo están versionados, así
  // que una entrada cacheada nunca queda vieja. Si Cache Storage no está disponible (http sin
  // TLS, modo privado), descarga directo.
  async function cachedFetch(url) {
    if (cacheAvailable()) {
      try {
        var cache = await caches.open(M.cacheName);
        var hit = await cache.match(url);
        if (hit) return { buffer: await hit.arrayBuffer(), fromCache: true };
        var response = await fetch(url);
        if (!response.ok) throw new Error("HTTP " + response.status + ": " + url);
        await cache.put(url, response.clone());
        return { buffer: await response.arrayBuffer(), fromCache: false };
      } catch (e) {
        if (String(e.message || e).indexOf("HTTP ") === 0) throw e;
        console.warn("[MidiMusic] Cache Storage no disponible, descarga directa:", e);
      }
    }
    var r = await fetch(url);
    if (!r.ok) throw new Error("HTTP " + r.status + ": " + url);
    return { buffer: await r.arrayBuffer(), fromCache: false };
  }

  async function sha256Hex(buffer) {
    if (!window.crypto || !crypto.subtle) return null; // sin contexto seguro no se puede verificar
    var digest = new Uint8Array(await crypto.subtle.digest("SHA-256", buffer));
    var hex = "";
    for (var i = 0; i < digest.length; i++) hex += (digest[i] < 16 ? "0" : "") + digest[i].toString(16);
    return hex;
  }

  async function deleteFromCache(url) {
    if (!cacheAvailable()) return;
    try { await (await caches.open(M.cacheName)).delete(url); } catch (e) { /* nada */ }
  }

  function requestPersistence() {
    // Pide que el navegador no borre el caché. Solo en Chromium, que lo concede sin mostrar
    // un diálogo (Firefox le pregunta al usuario, y eso no conviene en una app para chicos).
    try {
      if (navigator.userAgentData && navigator.storage && navigator.storage.persist)
        navigator.storage.persist();
    } catch (e) { /* opcional */ }
  }

  // ---------------------------------------------------------------- slots

  function createSlot(index) {
    var SL = window.SpessaSynthLib;
    var synth = new SL.WorkletSynthesizer(M.ctx);
    var gain = M.ctx.createGain();
    synth.connect(gain);
    gain.connect(M.master);
    var seq = new SL.Sequencer(synth);
    seq.skipToFirstNoteOn = false; // como en nativo: el silencio inicial se respeta
    seq.autoNextSong = false;
    var slot = {
      index: index,
      synth: synth,
      seq: seq,
      gain: gain,
      banks: {},          // paquetes ya cargados en este sintetizador
      activeBank: null,
      token: 0,           // invalida operaciones asíncronas viejas (Play reemplazado por otro Play o Stop)
      active: false,      // hay una pieza en curso (o por empezar)
      paused: false,
      loop: false,
      ended: false,       // se consumió con consumeEnded
      stopTimer: null,
      transpose: 0,
      volume: 1,
      speed: 1,
      pausedAt: 0
    };
    seq.eventHandler.addEvent("songChange", "yaguar-" + index, function () {
      var r = slot.onSongChange;
      slot.onSongChange = null;
      if (r) r();
    });
    seq.eventHandler.addEvent("songEnded", "yaguar-" + index, function () {
      if (slot.loop || !slot.active) return;
      slot.active = false;
      slot.ended = true;
    });
    return slot;
  }

  function ensureSlotBank(slot, bankId) {
    var bank = M.banks[bankId];
    if (!bank || bank.state !== 2 || !slot.banks[bankId]) throw new Error("Paquete no cargado: " + bankId);
    if (slot.activeBank !== bankId) {
      var order = slot.synth.soundBankManager.priorityOrder.filter(function (id) { return id !== bankId; });
      slot.synth.soundBankManager.priorityOrder = [bankId].concat(order);
      slot.activeBank = bankId;
    }
  }

  function channel(slot, ch) {
    return slot.synth.midiChannels[ch];
  }

  function applyTranspose(slot) {
    for (var ch = 0; ch < 16; ch++) {
      var c = channel(slot, ch);
      if (c) c.setSystemParameter("keyShift", ch === DRUM_CHANNEL ? 0 : slot.transpose);
    }
  }

  function applyChannelOptions(slot, opts) {
    var muted = opts.mutedChannels || [];
    var overrides = {};
    (opts.overrideChannels || []).forEach(function (ch, i) { overrides[ch] = opts.overridePrograms[i]; });
    for (var ch = 0; ch < 16; ch++) {
      var c = channel(slot, ch);
      if (!c) continue;
      c.setSystemParameter("isMuted", muted.indexOf(ch) >= 0);
      c.setSystemParameter("presetLock", false);
      if (overrides[ch] !== undefined) {
        slot.synth.programChange(ch, overrides[ch]);
        c.setSystemParameter("presetLock", true); // los cambios de programa del MIDI se ignoran
      }
    }
    applyTranspose(slot);
  }

  function rampGain(slot, target, seconds) {
    var now = M.ctx.currentTime, g = slot.gain.gain;
    g.cancelScheduledValues(now);
    g.setValueAtTime(g.value, now);
    if (seconds > 0) g.linearRampToValueAtTime(target, now + seconds);
    else g.setValueAtTime(target, now);
  }

  function stopNow(slot) {
    if (slot.stopTimer) { clearTimeout(slot.stopTimer); slot.stopTimer = null; }
    slot.seq.pause();
    slot.synth.stopAll(true);
    slot.active = false;
    slot.paused = false;
  }

  function getSlot(i) {
    return M.state === 2 ? M.slots[i] : null;
  }

  // ---------------------------------------------------------------- API

  var api = {
    get state() { return M.state; },
    get error() { return M.error; },

    init: async function (opts) {
      if (M.state === 1 || M.state === 2) return;
      M.state = 1;
      try {
        if (opts.cacheName) M.cacheName = opts.cacheName;
        var base = opts.libraryBaseUrl;
        if (base && base[base.length - 1] !== "/") base += "/";
        await loadScript(base + "spessasynth_bundle.min.js");
        var Ctx = window.AudioContext || window.webkitAudioContext;
        M.ctx = new Ctx();
        await M.ctx.audioWorklet.addModule(base + "spessasynth_processor.min.js");
        M.master = M.ctx.createGain();
        M.master.connect(M.ctx.destination);

        // Los navegadores arrancan el audio suspendido hasta un gesto del usuario.
        M.unlock = function () { if (M.ctx && M.ctx.state !== "running") M.ctx.resume(); };
        UNLOCK_EVENTS.forEach(function (ev) { document.addEventListener(ev, M.unlock, { capture: true }); });

        for (var i = 0; i < (opts.slotCount || 2); i++) M.slots.push(createSlot(i));
        requestPersistence();
        M.state = 2;
      } catch (e) {
        M.state = 3;
        M.error = String((e && e.message) || e);
        console.error("[MidiMusic]", e);
      }
    },

    // 0 desconocido, 1 cargando, 2 listo, 3 error
    bankState: function (id) {
      var b = M.banks[id];
      return b ? b.state : 0;
    },

    bankError: function (id) {
      var b = M.banks[id];
      return (b && b.error) || "";
    },

    // Descarga (o lee del caché), verifica el sha256 si se indica y carga el paquete en todos
    // los slots. Cada sintetizador corre en su propio procesador de audio y necesita su copia:
    // la memoria es tamaño del paquete x slots (por eso conviene que los paquetes sean chicos).
    loadBank: async function (id, url, sha256) {
      if (M.banks[id] && M.banks[id].state !== 3) return;
      if (M.state !== 2) { M.banks[id] = { state: 3, error: "El motor web no está listo." }; return; }
      M.banks[id] = { state: 1 };
      var t0 = performance.now();
      try {
        var r = await cachedFetch(url);
        if (sha256) {
          var actual = await sha256Hex(r.buffer);
          if (actual && actual !== sha256.toLowerCase()) {
            await deleteFromCache(url);
            throw new Error("sha256 no coincide (esperado " + sha256 + ", recibido " + actual + ")");
          }
        }
        var bytes = r.buffer.byteLength; // el último slot recibe el buffer original y lo deja vacío
        for (var i = 0; i < M.slots.length; i++) {
          var slot = M.slots[i];
          var copy = i === M.slots.length - 1 ? r.buffer : r.buffer.slice(0);
          await slot.synth.soundBankManager.addSoundBank(copy, id);
          slot.banks[id] = true;
        }
        M.banks[id] = { state: 2, bytes: bytes, fromCache: r.fromCache, url: url, seconds: (performance.now() - t0) / 1000 };
      } catch (e) {
        M.banks[id] = { state: 3, error: "No se pudo cargar el paquete " + id + ": " + ((e && e.message) || e) };
        console.error("[MidiMusic]", e);
      }
    },

    unloadBank: function (id) {
      M.slots.forEach(function (slot) {
        if (!slot.banks[id]) return;
        if (slot.activeBank === id) { stopNow(slot); slot.activeBank = null; }
        slot.synth.soundBankManager.deleteSoundBank(id);
        delete slot.banks[id];
      });
      delete M.banks[id];
    },

    pruneCache: async function (keepUrls) {
      if (!cacheAvailable()) return 0;
      var cache = await caches.open(M.cacheName);
      var keep = {};
      keepUrls.forEach(function (u) { keep[new URL(u, location.href).href] = true; });
      var removed = 0;
      var keys = await cache.keys();
      for (var i = 0; i < keys.length; i++) {
        if (!keep[keys[i].url]) { await cache.delete(keys[i]); removed++; }
      }
      return removed;
    },

    // opts: { loop, volume, speed, startTime, fadeIn, transpose, mutedChannels[], overrideChannels[], overridePrograms[] }
    play: async function (i, bankId, midiBuffer, opts) {
      var slot = getSlot(i);
      if (!slot) return;
      var token = ++slot.token;
      if (slot.stopTimer) { clearTimeout(slot.stopTimer); slot.stopTimer = null; }
      slot.active = true;
      slot.paused = false;
      slot.ended = false;
      slot.loop = !!opts.loop;
      if (M.ctx.state !== "running") M.ctx.resume();
      try {
        ensureSlotBank(slot, bankId);
      } catch (e) {
        if (token === slot.token) { slot.active = false; }
        console.error("[MidiMusic]", e);
        return;
      }
      if (token !== slot.token) return; // reemplazado mientras se cargaba el paquete

      slot.seq.pause();
      slot.synth.stopAll(true);
      slot.volume = opts.volume;
      function startGain() {
        if (opts.fadeIn > 0) { rampGain(slot, 0, 0); rampGain(slot, opts.volume, opts.fadeIn); }
        else rampGain(slot, opts.volume, 0);
      }
      var delayedStart = opts.startTime > 0;
      if (delayedStart) rampGain(slot, 0, 0); // silencio hasta que se aplique el punto de inicio
      else startGain();

      slot.transpose = opts.transpose || 0;
      slot.seq.loopCount = slot.loop ? Infinity : 0;
      slot.speed = opts.speed > 0 ? opts.speed : 1;
      slot.seq.playbackRate = slot.speed;
      var loaded = new Promise(function (resolve) {
        slot.onSongChange = resolve;
        setTimeout(resolve, 2000);
      });
      slot.seq.loadNewSongList([{ binary: midiBuffer, fileName: "cue.mid" }]);
      applyChannelOptions(slot, opts);
      slot.seq.play();
      if (opts.startTime > 0) {
        // Con marcadores de loop, SpessaSynth ignora un setTime enviado junto con la carga:
        // se espera a que la pieza esté cargada.
        await loaded;
        if (token !== slot.token) return;
        slot.seq.currentTime = opts.startTime;
        startGain();
      }
      slot.started = true;
    },

    stop: function (i, fadeOut) {
      var slot = getSlot(i);
      if (!slot) return;
      slot.token++;
      if (fadeOut > 0 && slot.active) {
        rampGain(slot, 0, fadeOut);
        if (slot.stopTimer) clearTimeout(slot.stopTimer);
        slot.stopTimer = setTimeout(function () {
          stopNow(slot);
          slot.ended = true; // igual que en nativo: un Stop con fade avisa el fin
        }, fadeOut * 1000);
      } else {
        stopNow(slot);
      }
    },

    pause: function (i) {
      var slot = getSlot(i);
      if (!slot || !slot.active || slot.paused) return;
      slot.pausedAt = slot.seq.currentHighResolutionTime;
      slot.seq.playbackRate = FROZEN_RATE;
      rampGain(slot, 0, PAUSE_FADE);
      slot.paused = true;
    },

    resume: function (i) {
      var slot = getSlot(i);
      if (!slot || !slot.active || !slot.paused) return;
      slot.seq.playbackRate = slot.speed;
      rampGain(slot, slot.volume, PAUSE_FADE);
      slot.paused = false;
    },

    seek: function (i, seconds) {
      var slot = getSlot(i);
      if (!slot || !slot.active) return;
      slot.seq.currentTime = seconds;
      if (slot.paused) slot.pausedAt = seconds;
    },

    setVolume: function (i, volume, fadeSeconds) {
      var slot = getSlot(i);
      if (!slot) return;
      slot.volume = volume;
      if (!slot.paused) rampGain(slot, volume, fadeSeconds > 0 ? fadeSeconds : 0.02); // en pausa se aplica al reanudar
    },

    setSpeed: function (i, speed) {
      var slot = getSlot(i);
      if (!slot) return;
      slot.speed = speed > 0 ? speed : 1;
      if (!slot.paused) slot.seq.playbackRate = slot.speed;
    },

    setTranspose: function (i, semitones) {
      var slot = getSlot(i);
      if (!slot) return;
      slot.transpose = semitones;
      applyTranspose(slot);
    },

    setChannelMuted: function (i, ch, muted) {
      var slot = getSlot(i);
      var c = slot && channel(slot, ch);
      if (c) c.setSystemParameter("isMuted", !!muted);
    },

    setMasterVolume: function (volume) {
      if (!M.master) return;
      var now = M.ctx.currentTime;
      M.master.gain.cancelScheduledValues(now);
      M.master.gain.setTargetAtTime(volume, now, 0.02);
    },

    setQuality: function (voiceCap, effectsEnabled) {
      M.voiceCap = voiceCap;
      M.effectsEnabled = !!effectsEnabled;
      M.slots.forEach(function (slot) {
        try {
          slot.synth.setSystemParameter("voiceCap", voiceCap);
          slot.synth.setSystemParameter("effectsEnabled", !!effectsEnabled);
        } catch (e) { console.warn("[MidiMusic] setQuality", e); }
      });
    },

    position: function (i) {
      var slot = getSlot(i);
      if (!slot || !slot.active) return 0;
      return slot.paused ? slot.pausedAt : slot.seq.currentHighResolutionTime;
    },

    isPlaying: function (i) {
      var slot = getSlot(i);
      return !!(slot && slot.active);
    },

    isPaused: function (i) {
      var slot = getSlot(i);
      return !!(slot && slot.active && slot.paused);
    },

    // Devuelve true una vez por cada fin de pieza (sin loop, o Stop con fade).
    consumeEnded: function (i) {
      var slot = getSlot(i);
      if (!slot || !slot.ended) return false;
      slot.ended = false;
      return true;
    },

    stats: function () {
      if (!M.ctx) return "";
      var c = M.ctx, lines = [];
      lines.push("AudioContext: " + c.state + " | " + c.sampleRate + " Hz | baseLatency " +
        ((c.baseLatency || 0) * 1000).toFixed(1) + " ms | outputLatency " + ((c.outputLatency || 0) * 1000).toFixed(1) + " ms");
      lines.push("Caché: " + (cacheAvailable() ? "Cache Storage (" + M.cacheName + ")" : "no disponible (sin contexto seguro)") +
        " | voces máx/slot " + M.voiceCap + " | efectos " + M.effectsEnabled);
      Object.keys(M.banks).forEach(function (id) {
        var b = M.banks[id];
        if (b.state === 2) lines.push("Paquete '" + id + "': " + (b.bytes / 1048576).toFixed(1) + " MB x " + M.slots.length + " slots | " + (b.fromCache ? "desde caché" : "descargado") + " | listo en " + b.seconds.toFixed(2) + " s");
        else if (b.state === 3) lines.push("Paquete '" + id + "': ERROR " + b.error);
        else lines.push("Paquete '" + id + "': cargando");
      });
      M.slots.forEach(function (slot) {
        lines.push("Slot " + slot.index + " [" + (slot.activeBank || "-") + "]: voces " + slot.synth.voiceCount +
          " | " + (slot.active ? (slot.paused ? "en pausa" : "sonando") : "detenido") +
          " | paquetes en el sintetizador: " + Object.keys(slot.banks).join(", "));
      });
      if (performance.memory) lines.push("JS heap: " + (performance.memory.usedJSHeapSize / 1048576).toFixed(0) + " MB");
      return lines.join("\n");
    },

    dispose: function () {
      if (M.unlock) UNLOCK_EVENTS.forEach(function (ev) { document.removeEventListener(ev, M.unlock, { capture: true }); });
      M.slots.forEach(function (slot) { try { stopNow(slot); slot.synth.destroy(); } catch (e) { } });
      if (M.ctx) M.ctx.close();
      M.slots = [];
      M.banks = {};
      M.ctx = null;
      M.state = 0;
    },

    // Solo para pruebas.
    _internal: M
  };

  window.YaguarMidiMusic = api;
})();
