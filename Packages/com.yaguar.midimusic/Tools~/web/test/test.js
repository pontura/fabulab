// Pruebas de yaguar_midimusic.js en un navegador real. Ver serve.mjs.
(async function () {
  "use strict";
  var Y = window.YaguarMidiMusic;
  var SF = "/sa/GeneralUser-GS.sf2";
  var SF_URL = new URL(SF, location.href).href;
  var out = document.getElementById("out");
  var lines = [], passed = 0, failed = 0;

  function log(text, cls) {
    lines.push(text);
    var span = document.createElement("span");
    if (cls) span.className = cls;
    span.textContent = text + "\n";
    out.appendChild(span);
  }
  function check(name, ok, detail) {
    if (ok) passed++; else failed++;
    log((ok ? "  ok   " : "  FALLA ") + name + (detail !== undefined ? "  (" + detail + ")" : ""), ok ? "" : "fail");
  }
  function near(a, b, tol) { return Math.abs(a - b) <= tol; }
  function sleep(s) { return new Promise(function (r) { setTimeout(r, s * 1000); }); }
  async function until(fn, timeout) {
    var t0 = performance.now();
    while (!fn()) { if (performance.now() - t0 > timeout * 1000) return false; await sleep(0.02); }
    return true;
  }
  async function midi(name) { return (await fetch("/sa/midi/" + name + ".mid")).arrayBuffer(); }
  function opts(extra) {
    var o = { loop: true, volume: 1, speed: 1, startTime: 0, fadeIn: 0, transpose: 0, mutedChannels: [], overrideChannels: [], overridePrograms: [] };
    for (var k in extra) o[k] = extra[k];
    return o;
  }

  // MIDI formato 0, 480 PPQ, 120 BPM (960 ticks = 1 s). events: [tick, bytes...] ordenados.
  function buildMidi(events) {
    var data = [], last = 0;
    function vlq(v) { var b = [v & 0x7f]; while ((v >>= 7) > 0) b.unshift((v & 0x7f) | 0x80); return b; }
    events.forEach(function (e) { data.push.apply(data, vlq(e[0] - last)); last = e[0]; data.push.apply(data, e.slice(1)); });
    var hdr = [0x4d,0x54,0x68,0x64, 0,0,0,6, 0,0, 0,1, 0x01,0xe0];
    var n = data.length;
    var trk = [0x4d,0x54,0x72,0x6b, (n>>>24)&255,(n>>>16)&255,(n>>>8)&255,n&255];
    return new Uint8Array(hdr.concat(trk, data)).buffer;
  }
  function marker(tick, text) {
    return [tick, 0xff, 0x06, text.length].concat(text.split("").map(function (c) { return c.charCodeAt(0); }));
  }

  // RMS de la salida de cada slot.
  var analysers = [];
  function rms(slot) {
    var a = analysers[slot], buf = new Float32Array(a.fftSize);
    a.getFloatTimeDomainData(buf);
    var s = 0;
    for (var i = 0; i < buf.length; i++) s += buf[i] * buf[i];
    return Math.sqrt(s / buf.length);
  }
  function pos(slot) { return Y.position(slot); }
  function ch(slot, c) { return Y._internal.slots[slot].synth.midiChannels[c]; }

  try {
    log("== Inicio");
    // Una caché propia por corrida para empezar sin datos.
    var cacheName = "yaguar-midimusic-test";
    await caches.delete(cacheName);
    await Y.init({ libraryBaseUrl: "/sa/web/", slotCount: 2, cacheName: cacheName });
    check("init", Y.state === 2, Y.error);
    if (Y.state !== 2) throw new Error("no inició");
    Y._internal.slots.forEach(function (slot, i) {
      var a = Y._internal.ctx.createAnalyser();
      a.fftSize = 2048;
      slot.gain.connect(a);
      analysers[i] = a;
    });
    if (Y._internal.ctx.state !== "running") await Y._internal.ctx.resume();
    check("AudioContext corriendo", Y._internal.ctx.state === "running", Y._internal.ctx.state);

    log("== Paquetes y caché");
    await Y.loadBank("gm", SF, "00".repeat(32));
    check("sha256 incorrecto -> error", Y.bankState("gm") === 3 && /sha256/.test(Y.bankError("gm")), Y.bankError("gm"));
    var cache = await caches.open(cacheName);
    check("sha256 incorrecto -> se borra del caché", !(await cache.match(SF_URL)));

    var t0 = performance.now();
    await Y.loadBank("gm", SF);
    var b = Y._internal.banks.gm;
    check("carga desde la red", Y.bankState("gm") === 2 && b.fromCache === false, ((performance.now() - t0) / 1000).toFixed(2) + " s");
    check("queda en Cache Storage", !!(await cache.match(SF_URL)));
    check("cargado en los dos slots", Y._internal.slots.every(function (s) { return s.banks.gm; }));

    Y.unloadBank("gm");
    check("unloadBank", Y.bankState("gm") === 0 && Y._internal.slots.every(function (s) { return !s.banks.gm; }));
    t0 = performance.now();
    await Y.loadBank("gm", SF);
    check("segunda carga desde el caché", Y.bankState("gm") === 2 && Y._internal.banks.gm.fromCache === true, ((performance.now() - t0) / 1000).toFixed(2) + " s");

    await Y.loadBank("otro", SF + "?copia");
    check("segundo paquete", Y.bankState("otro") === 2);

    log("== Reproducción y loop");
    var aventura = await midi("loop_aventura");
    await Y.play(0, "gm", aventura, opts({}));
    await sleep(1.0);
    var p = pos(0);
    // La duración se conoce cuando el procesador terminó de leer el MIDI (por eso después de esperar).
    check("suena", Y.isPlaying(0) && rms(0) > 0.005, "rms " + rms(0).toFixed(4));
    check("posición avanza", near(p, 1.0, 0.2), p.toFixed(3));
    check("duración igual al nativo (8 s)", near(Y._internal.slots[0].seq.duration, 8, 0.01), Y._internal.slots[0].seq.duration);

    var persecucion = await midi("loop_persecucion");
    await Y.play(0, "gm", persecucion, opts({ startTime: 2.9 }));
    await sleep(0.8);
    p = pos(0);
    check("duración igual al nativo (3,2 s)", near(Y._internal.slots[0].seq.duration, 3.2, 0.01), Y._internal.slots[0].seq.duration);
    check("loop vuelve al inicio sin desfase", near(p, 2.9 + 0.8 - 3.2, 0.2) && Y.isPlaying(0), p.toFixed(3));

    // Marcadores loopStart (1 s) y loopEnd (2 s) en un archivo de 3 s.
    var marked = buildMidi([
      [0, 0xff, 0x51, 3, 0x07, 0xa1, 0x20],
      [0, 0x90, 60, 100], marker(960, "loopStart"), marker(1920, "loopEnd"),
      [2880, 0x80, 60, 0], [2880, 0xff, 0x2f, 0]]);
    await Y.play(0, "gm", marked, opts({ startTime: 1.8 }));
    await sleep(0.5);
    check("marcadores loopStart/loopEnd", near(pos(0), 1.3, 0.15), pos(0).toFixed(3));

    log("== Pausa, seek, volumen");
    await Y.play(0, "gm", aventura, opts({}));
    await sleep(0.8);
    Y.pause(0);
    var p1 = pos(0);
    await sleep(0.6);
    var p2 = pos(0);
    check("pausa congela la posición", near(p1, p2, 0.02) && Y.isPaused(0), p1.toFixed(3) + " -> " + p2.toFixed(3));
    check("pausa sigue contando como reproduciendo", Y.isPlaying(0));
    Y.resume(0);
    await sleep(0.5);
    check("resume avanza", pos(0) > p2 + 0.3 && !Y.isPaused(0), pos(0).toFixed(3));
    var misterio = await midi("loop_misterio");
    await Y.play(0, "gm", misterio, opts({}));
    await sleep(1.5);
    var v1 = Y._internal.slots[0].synth.voiceCount;
    Y.pause(0);
    await sleep(0.3);
    check("pausa: silencio", rms(0) < 0.0005, "rms " + rms(0).toFixed(5));
    await sleep(0.7);
    Y.resume(0);
    await sleep(0.1);
    check("resume retoma las notas sostenidas", Y._internal.slots[0].synth.voiceCount > 0 && rms(0) > 0.002, v1 + " voces antes, " + Y._internal.slots[0].synth.voiceCount + " después, rms " + rms(0).toFixed(4));
    Y.pause(0);
    Y.seek(0, 3.0);
    check("seek en pausa", near(pos(0), 3.0, 0.01) && Y.isPaused(0), pos(0).toFixed(3));
    Y.resume(0);
    await sleep(0.3);
    check("resume después de seek", near(pos(0), 3.3, 0.15), pos(0).toFixed(3));

    await Y.play(0, "gm", aventura, opts({}));
    await sleep(0.5);
    Y.seek(0, 5.0);
    await sleep(0.3);
    check("seek", near(pos(0), 5.3, 0.2), pos(0).toFixed(3));
    Y.setVolume(0, 0.5, 0.2);
    await sleep(0.35);
    check("volumen con fade", near(Y._internal.slots[0].gain.gain.value, 0.5, 0.01), Y._internal.slots[0].gain.gain.value.toFixed(3));
    Y.setSpeed(0, 2);
    var s0 = pos(0);
    await sleep(0.5);
    check("velocidad x2", near(pos(0) - s0, 1.0, 0.25), (pos(0) - s0).toFixed(3));

    log("== Transponer, silenciar, instrumentos");
    await Y.play(0, "gm", aventura, opts({ transpose: 3 }));
    await sleep(0.4);
    check("transponer al iniciar (canal 0 = 3)", ch(0, 0).systemParameters.keyShift === 3, ch(0, 0).systemParameters.keyShift);
    check("batería sin transponer (canal 9 = 0)", ch(0, 9).systemParameters.keyShift === 0, ch(0, 9).systemParameters.keyShift);
    Y.setTranspose(0, -2);
    check("transponer en vivo", ch(0, 0).systemParameters.keyShift === -2 && ch(0, 9).systemParameters.keyShift === 0);

    var all = []; for (var c = 0; c < 16; c++) all.push(c);
    await Y.play(0, "gm", aventura, opts({ mutedChannels: all }));
    await sleep(0.6);
    check("silenciar todos los canales al iniciar", rms(0) < 0.0005, "rms " + rms(0).toFixed(5));
    all.forEach(function (c) { Y.setChannelMuted(0, c, false); });
    await sleep(0.5);
    check("quitar silencio en vivo", rms(0) > 0.005, "rms " + rms(0).toFixed(4));

    await Y.play(0, "gm", aventura, opts({ overrideChannels: [0], overridePrograms: [40] }));
    await sleep(0.5);
    check("instrumento reemplazado (canal 0 = 40)", ch(0, 0).patch.program === 40, ch(0, 0).patch.program);
    await Y.play(0, "gm", aventura, opts({}));
    await sleep(0.3);
    check("sin reemplazo vuelve al del MIDI", ch(0, 0).patch.program !== 40, ch(0, 0).patch.program);

    log("== Fin de pieza y stop");
    var salto = await midi("fx_salto");
    await Y.play(1, "gm", salto, opts({ loop: false }));
    var tSalto = performance.now();
    var ended = await until(function () { return Y.consumeEnded(1); }, 2);
    check("duración fx_salto (0,25 s)", near(Y._internal.slots[1].seq.duration, 0.25, 0.01), Y._internal.slots[1].seq.duration);
    log("       fin avisado a los " + ((performance.now() - tSalto) / 1000).toFixed(2) + " s");
    check("efecto sin loop avisa el fin", ended && !Y.isPlaying(1));

    Y.stop(0, 0.3);
    check("stop con fade: sigue sonando durante el fade", Y.isPlaying(0));
    ended = await until(function () { return Y.consumeEnded(0); }, 1);
    check("stop con fade avisa el fin", ended && !Y.isPlaying(0));
    await Y.play(0, "gm", aventura, opts({}));
    await sleep(0.3);
    Y.stop(0, 0);
    var decay = [];
    for (var k = 0; k < 6; k++) { await sleep(0.2); decay.push(rms(0).toFixed(4) + "/" + Y._internal.slots[0].synth.voiceCount + "v"); }
    log("       rms/voces cada 0,2 s después del stop: " + decay.join(" "));
    check("stop sin fade no avisa fin", !Y.consumeEnded(0) && !Y.isPlaying(0));
    check("stop sin fade: queda solo la cola de la reverb", rms(0) < 0.001, "rms " + rms(0).toFixed(5));

    log("== Paquetes por pieza");
    var stopTokenPlay = Y.play(0, "gm", aventura, opts({}));
    Y.stop(0, 0);
    await stopTokenPlay;
    await sleep(0.2);
    check("stop durante play pendiente gana", !Y.isPlaying(0));
    await Y.play(0, "otro", aventura, opts({}));
    await sleep(0.5);
    var order = Y._internal.slots[0].synth.soundBankManager.priorityOrder;
    check("cambia de paquete", Y._internal.slots[0].activeBank === "otro" && order[0] === "otro", order.join(","));
    check("suena con el otro paquete", rms(0) > 0.005, "rms " + rms(0).toFixed(4));
    await Y.play(1, "noexiste", salto, opts({ loop: false }));
    check("paquete inexistente no suena", !Y.isPlaying(1));
    Y.stop(0, 0);

    var removed = await Y.pruneCache([SF_URL]);
    var keys = (await cache.keys()).map(function (k) { return k.url; });
    check("pruneCache borra lo que no está en uso", removed === 1 && keys.length === 1 && keys[0] === SF_URL, "borrados " + removed);

    log("\n" + Y.stats());
    Y.dispose();
    check("dispose", Y.state === 0);
    await caches.delete(cacheName);

    if (window.bridgeTests) await window.bridgeTests(check, log, sleep, until);
  } catch (e) {
    failed++;
    log("ERROR: " + (e && e.stack || e), "fail");
  }

  log("\n" + (failed === 0 ? "OK: " + passed + " pruebas" : "FALLARON " + failed + " de " + (passed + failed)));
  try {
    await fetch("/report", { method: "POST", body: JSON.stringify({ lines: lines, passed: passed, failed: failed }) });
  } catch (e) { /* abierto sin serve.mjs */ }
})();
