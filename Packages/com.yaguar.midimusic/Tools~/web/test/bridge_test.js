// Prueba de MidiMusic.jslib (el puente que usa Unity) con un entorno Emscripten mínimo emulado:
// memoria, _malloc y strings UTF-8. Llama a las funciones como lo hace WebMidiBackend.cs.
window.bridgeTests = async function (check, log, sleep, until) {
  "use strict";
  log("== Puente MidiMusic.jslib (emulando Emscripten)");

  // ---- entorno Emscripten mínimo
  var memory = new ArrayBuffer(64 * 1024 * 1024);
  window.HEAPU8 = new Uint8Array(memory);
  window.HEAP32 = new Int32Array(memory);
  var next = 1024;
  window._malloc = function (n) { var p = next; next += (n + 7) & ~7; return p; };
  window.lengthBytesUTF8 = function (s) { return new TextEncoder().encode(s).length; };
  window.stringToUTF8 = function (s, ptr, size) {
    var b = new TextEncoder().encode(s);
    HEAPU8.set(b.subarray(0, size - 1), ptr);
    HEAPU8[ptr + Math.min(b.length, size - 1)] = 0;
  };
  window.UTF8ToString = function (ptr) {
    var end = ptr;
    while (HEAPU8[end]) end++;
    return new TextDecoder().decode(HEAPU8.subarray(ptr, end));
  };
  function cstr(s) { var n = lengthBytesUTF8(s) + 1, p = _malloc(n); stringToUTF8(s, p, n); return p; }
  function bytes(buf) { var u = new Uint8Array(buf), p = _malloc(u.length); HEAPU8.set(u, p); return p; }
  function ints(arr) { var p = _malloc(arr.length * 4); HEAP32.set(arr, p >> 2); return p; }

  var lib = {};
  window.LibraryManager = { library: lib };
  window.mergeInto = function (target, obj) { for (var k in obj) target[k] = obj[k]; };
  eval(await (await fetch("/jslib/MidiMusic.jslib")).text());
  window.MidiMusicBridge = lib.$MidiMusicBridge;
  var J = lib;

  // ---- prueba
  check("estado inicial", J.MidiMusic_GetState() === 0, J.MidiMusic_GetState());
  J.MidiMusic_Init(cstr("/sa/web/"), 2);
  check("iniciando", J.MidiMusic_GetState() === 1 || J.MidiMusic_GetState() === 2);
  var ok = await until(function () { return J.MidiMusic_GetState() !== 1; }, 10);
  check("listo", ok && J.MidiMusic_GetState() === 2, UTF8ToString(J.MidiMusic_GetError()));
  var ctx = window.YaguarMidiMusic._internal.ctx;
  if (ctx.state !== "running") await ctx.resume();

  J.MidiMusic_LoadBank(cstr("gm"), cstr(new URL("/sa/GeneralUser-GS.sf2", location.href).href), cstr(""));
  ok = await until(function () { return J.MidiMusic_BankState(cstr("gm")) !== 1; }, 20);
  check("paquete cargado por el puente", J.MidiMusic_BankState(cstr("gm")) === 2, UTF8ToString(J.MidiMusic_BankError(cstr("gm"))));

  var aventura = await (await fetch("/sa/midi/loop_aventura.mid")).arrayBuffer();
  var len = aventura.byteLength;
  // canales 2 y 3 silenciados, canal 0 -> programa 40
  J.MidiMusic_Play(0, cstr("gm"), bytes(aventura), len, 1, 0.8, 1, 0, 0, 2, (1 << 2) | (1 << 3), ints([0, 40]), 1);
  await sleep(0.6);
  var slot = window.YaguarMidiMusic._internal.slots[0];
  var chs = slot.synth.midiChannels;
  check("Play: suena", J.MidiMusic_IsPlaying(0) === 1 && J.MidiMusic_GetPosition(0) > 0.3, J.MidiMusic_GetPosition(0).toFixed(3));
  check("Play: canales silenciados por máscara", chs[2].systemParameters.isMuted && chs[3].systemParameters.isMuted && !chs[1].systemParameters.isMuted);
  check("Play: instrumento por pares (canal, programa)", chs[0].patch.program === 40, chs[0].patch.program);
  check("Play: transponer", chs[0].systemParameters.keyShift === 2);
  check("Play: volumen", Math.abs(slot.gain.gain.value - 0.8) < 0.01, slot.gain.gain.value.toFixed(3));

  J.MidiMusic_SetChannelMuted(0, 2, 0);
  check("SetChannelMuted", !chs[2].systemParameters.isMuted);
  J.MidiMusic_SetTranspose(0, -1);
  check("SetTranspose", chs[0].systemParameters.keyShift === -1);
  J.MidiMusic_Pause(0);
  check("Pause/IsPaused", J.MidiMusic_IsPaused(0) === 1);
  J.MidiMusic_Resume(0);
  J.MidiMusic_Seek(0, 4.0);
  await sleep(0.2);
  check("Seek", Math.abs(J.MidiMusic_GetPosition(0) - 4.2) < 0.15, J.MidiMusic_GetPosition(0).toFixed(3));

  var salto = await (await fetch("/sa/midi/fx_salto.mid")).arrayBuffer();
  J.MidiMusic_Play(1, cstr("gm"), bytes(salto), salto.byteLength, 0, 1, 1, 0, 0, 0, 0, ints([]), 0);
  ok = await until(function () { return J.MidiMusic_ConsumeEnded(1) === 1; }, 2);
  check("ConsumeEnded", ok && J.MidiMusic_IsPlaying(1) === 0);

  var stats = UTF8ToString(J.MidiMusic_GetStats());
  check("GetStats devuelve texto", /Slot 0/.test(stats), stats.split("\n")[0]);
  J.MidiMusic_Stop(0, 0);
  J.MidiMusic_Dispose();
  check("Dispose", J.MidiMusic_GetState() === 0);
};
