// Genera los MIDI de prueba de la prueba de factibilidad (sin dependencias).
// Uso: node gen_test_midis.mjs <carpeta_salida>
// Todo el material es original y generado por código: sin problemas de licencia.
import { writeFileSync, mkdirSync } from "node:fs";
import { join } from "node:path";

const PPQ = 480;
const Q = PPQ, E = PPQ / 2, S = PPQ / 4, H = PPQ * 2, W = PPQ * 4;

function vlq(n) {
  const bytes = [n & 0x7f];
  while ((n >>= 7)) bytes.unshift((n & 0x7f) | 0x80);
  return bytes;
}

// Una pista = lista de eventos {t, data:[...]} con tiempo absoluto en ticks.
class Track {
  constructor(name) { this.events = []; if (name) this.meta(0, 0x03, [...Buffer.from(name)]); }
  meta(t, type, data) { this.events.push({ t, data: [0xff, type, ...vlq(data.length), ...data], order: 0 }); return this; }
  tempo(t, bpm) { const us = Math.round(60000000 / bpm); return this.meta(t, 0x51, [(us >> 16) & 255, (us >> 8) & 255, us & 255]); }
  timeSig(t, num, den) { return this.meta(t, 0x58, [num, Math.log2(den), 24, 8]); }
  program(t, ch, prog) { this.events.push({ t, data: [0xc0 | ch, prog], order: 1 }); return this; }
  cc(t, ch, num, val) { this.events.push({ t, data: [0xb0 | ch, num, val], order: 1 }); return this; }
  note(t, ch, key, dur, vel = 96) {
    this.events.push({ t, data: [0x90 | ch, key, vel], order: 3 });
    this.events.push({ t: t + dur, data: [0x80 | ch, key, 0], order: 2 }); // note-off antes que note-on en el mismo tick
    return this;
  }
  chord(t, ch, keys, dur, vel) { keys.forEach(k => this.note(t, ch, k, dur, vel)); return this; }
  bytes(endTick) {
    const evs = [...this.events].sort((a, b) => a.t - b.t || a.order - b.order);
    const out = [];
    let last = 0;
    for (const e of evs) { out.push(...vlq(e.t - last), ...e.data); last = e.t; }
    const end = Math.max(endTick ?? last, last);
    out.push(...vlq(end - last), 0xff, 0x2f, 0x00);
    return [0x4d, 0x54, 0x72, 0x6b, ...u32(out.length), ...out];
  }
}

function u32(n) { return [(n >>> 24) & 255, (n >>> 16) & 255, (n >>> 8) & 255, n & 255]; }

function writeMidi(path, tracks, endTick) {
  const header = [0x4d, 0x54, 0x68, 0x64, ...u32(6), 0, 1, (tracks.length >> 8) & 255, tracks.length & 255, (PPQ >> 8) & 255, PPQ & 255];
  const data = Buffer.from([...header, ...tracks.flatMap(t => t.bytes(endTick))]);
  writeFileSync(path, data);
  console.log(`${path}  (${data.length} bytes)`);
}

const DRUMS = 9;
const KICK = 36, SNARE = 38, HAT = 42, OPEN_HAT = 46, CRASH = 49, TOM_H = 50, TOM_L = 45;

const outDir = process.argv[2] ?? ".";
mkdirSync(outDir, { recursive: true });

// ---------- loop_aventura: 120 bpm, 4 compases, alegre ----------
{
  const bars = 4, end = bars * W;
  const conductor = new Track("loop_aventura").tempo(0, 120).timeSig(0, 4, 4);
  const piano = new Track("piano").program(0, 0, 0).cc(0, 0, 7, 90);
  const bass = new Track("bass").program(0, 1, 33).cc(0, 1, 7, 110);
  const flute = new Track("melody").program(0, 2, 73).cc(0, 2, 7, 100).cc(0, 2, 91, 50);
  const drums = new Track("drums").cc(0, DRUMS, 7, 100);
  const chords = [[60, 64, 67], [57, 60, 64], [53, 57, 60], [55, 59, 62]];
  const roots = [36, 33, 29, 31];
  const melody = [[72, 74, 76, 79], [76, 74, 72, 69], [69, 72, 74, 72], [71, 74, 79, 77]];
  for (let b = 0; b < bars; b++) {
    const t0 = b * W;
    for (let beat = 0; beat < 4; beat++) piano.chord(t0 + beat * Q, 0, chords[b], E, beat % 2 ? 60 : 75);
    bass.note(t0, 1, roots[b], Q + E, 100).note(t0 + Q + E, 1, roots[b], E, 80).note(t0 + H, 1, roots[b] + 7, Q, 90).note(t0 + H + Q, 1, roots[b] + 12, Q, 85);
    melody[b].forEach((k, i) => flute.note(t0 + i * Q, 2, k, Q - 20, 90));
    for (let i = 0; i < 8; i++) drums.note(t0 + i * E, DRUMS, HAT, E, i % 2 ? 50 : 70);
    drums.note(t0, DRUMS, KICK, E, 110).note(t0 + H, DRUMS, KICK, E, 105).note(t0 + H + E, DRUMS, KICK, E, 80);
    drums.note(t0 + Q, DRUMS, SNARE, E, 100).note(t0 + 3 * Q, DRUMS, SNARE, E, 100);
  }
  writeMidi(join(outDir, "loop_aventura.mid"), [conductor, piano, bass, flute, drums], end);
}

// ---------- loop_misterio: 80 bpm, 4 compases ----------
{
  const bars = 4, end = bars * W;
  const conductor = new Track("loop_misterio").tempo(0, 80).timeSig(0, 4, 4);
  const strings = new Track("strings").program(0, 0, 48).cc(0, 0, 7, 85).cc(0, 0, 91, 90);
  const celesta = new Track("celesta").program(0, 1, 8).cc(0, 1, 7, 80).cc(0, 1, 91, 100);
  const pizz = new Track("pizz").program(0, 2, 45).cc(0, 2, 7, 100);
  const chords = [[50, 53, 57], [46, 50, 53], [43, 46, 50], [45, 49, 52]];
  for (let b = 0; b < bars; b++) {
    const t0 = b * W;
    strings.chord(t0, 0, chords[b], W - 10, 70);
    const arp = [...chords[b].map(k => k + 24), chords[b][1] + 36];
    for (let i = 0; i < 8; i++) celesta.note(t0 + i * E, 1, arp[i % arp.length], E, 55 + (i % 3) * 8);
    for (let i = 0; i < 4; i++) pizz.note(t0 + i * Q, 2, chords[b][0] - 12 + (i === 2 ? 7 : 0), E, 90);
  }
  writeMidi(join(outDir, "loop_misterio.mid"), [conductor, strings, celesta, pizz], end);
}

// ---------- loop_persecucion: 150 bpm, 2 compases ----------
{
  const bars = 2, end = bars * W;
  const conductor = new Track("loop_persecucion").tempo(0, 150).timeSig(0, 4, 4);
  const synthBass = new Track("synth bass").program(0, 0, 38).cc(0, 0, 7, 105);
  const brass = new Track("brass").program(0, 1, 61).cc(0, 1, 7, 95);
  const drums = new Track("drums").cc(0, DRUMS, 7, 105);
  const line = [40, 40, 52, 40, 40, 50, 40, 47];
  for (let b = 0; b < bars; b++) {
    const t0 = b * W;
    for (let i = 0; i < 16; i++) synthBass.note(t0 + i * S, 0, line[i % 8] + (b === 1 && i >= 8 ? 3 : 0), S - 10, i % 4 === 0 ? 110 : 85);
    brass.chord(t0, 1, [64, 67, 71], E, 100).chord(t0 + Q + E, 1, [64, 67, 71], E, 90).chord(t0 + 3 * Q, 1, b ? [67, 71, 74] : [62, 66, 69], Q, 100);
    for (let i = 0; i < 16; i++) drums.note(t0 + i * S, DRUMS, HAT, S, i % 2 ? 45 : 70);
    for (let i = 0; i < 4; i++) drums.note(t0 + i * Q, DRUMS, KICK, E, 110);
    drums.note(t0 + Q, DRUMS, SNARE, E, 105).note(t0 + 3 * Q, DRUMS, SNARE, E, 105);
    if (b === 1) drums.note(t0 + 3 * Q + E, DRUMS, TOM_H, S, 100).note(t0 + 3 * Q + E + S, DRUMS, TOM_L, S, 100);
  }
  drums.note(0, DRUMS, CRASH, Q, 90);
  writeMidi(join(outDir, "loop_persecucion.mid"), [conductor, synthBass, brass, drums], end);
}

// ---------- Efectos ----------
{
  const t = new Track("fx_salto").tempo(0, 120).program(0, 0, 13).cc(0, 0, 7, 110);
  [72, 76, 79, 84].forEach((k, i) => t.note(i * 40, 0, k, 120, 100));
  writeMidi(join(outDir, "fx_salto.mid"), [t]);
}
{
  const t = new Track("fx_moneda").tempo(0, 120).program(0, 0, 9).cc(0, 0, 7, 110);
  t.note(0, 0, 83, 60, 110).note(60, 0, 88, 360, 110);
  writeMidi(join(outDir, "fx_moneda.mid"), [t]);
}
{
  const t = new Track("fx_ganar").tempo(0, 120).program(0, 0, 56).cc(0, 0, 7, 110).cc(0, 0, 91, 60);
  [60, 64, 67].forEach((k, i) => t.note(i * S * 1.5, 0, k, S, 105));
  t.chord(S * 4.5, 0, [60, 64, 67, 72], H, 115);
  t.note(S * 4.5, DRUMS, CRASH, H, 100);
  writeMidi(join(outDir, "fx_ganar.mid"), [t]);
}
{
  const t = new Track("fx_perder").tempo(0, 100).program(0, 0, 57).cc(0, 0, 7, 110);
  [62, 61, 60].forEach((k, i) => t.note(i * Q, 0, k, Q - 30, 95));
  t.note(3 * Q, 0, 59, H, 90);
  writeMidi(join(outDir, "fx_perder.mid"), [t]);
}

// ---------- stress_denso: muchas voces simultáneas (para medir CPU) ----------
{
  const bars = 4, end = bars * W;
  const conductor = new Track("stress_denso").tempo(0, 140).timeSig(0, 4, 4);
  const tracks = [conductor];
  const progs = [48, 49, 0, 4, 11, 46, 73, 61, 89, 52, 24, 33];
  progs.forEach((prog, ch) => {
    const c = ch >= DRUMS ? ch + 1 : ch; // saltear el canal de batería
    const tr = new Track("layer " + ch).program(0, c, prog).cc(0, c, 7, 70).cc(0, c, 91, 80);
    for (let b = 0; b < bars; b++) {
      const t0 = b * W;
      if (ch < 3) tr.chord(t0, c, [48, 55, 60, 64, 67].map(k => k + ch * 2), W - 10, 60);
      else for (let i = 0; i < 16; i++) tr.note(t0 + i * S, c, 48 + ((i * 7 + ch * 5) % 36), Q, 70);
    }
    tracks.push(tr);
  });
  const drums = new Track("drums");
  for (let i = 0; i < bars * 16; i++) drums.note(i * S, DRUMS, i % 4 ? HAT : KICK, S, 80);
  tracks.push(drums);
  writeMidi(join(outDir, "stress_denso.mid"), tracks, end);
}
