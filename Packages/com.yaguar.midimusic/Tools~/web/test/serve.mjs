// Servidor local para probar la capa web (yaguar_midimusic.js) en un navegador real, sin Unity.
//
//   node serve.mjs            -> abre http://localhost:8765/test/ en un navegador y mirá la página
//   node serve.mjs --chrome   -> corre la prueba en Chrome sin ventana e imprime el resultado
//
// Sirve:
//   /sa/...   Assets/StreamingAssets/MidiMusic (paquetes, MIDI, bundle de SpessaSynth)
//   /sa/web/yaguar_midimusic.js  desde Tools~/web (la fuente, no la copia de StreamingAssets)
//   /jslib/MidiMusic.jslib  el puente de Unity (Runtime/Web/Plugins)
//   /test/... esta carpeta
// POST /report recibe el resultado de la página.
import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import { spawn } from "node:child_process";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const webTools = path.resolve(here, "..");
const repo = path.resolve(here, "../../../../..");
const streaming = path.join(repo, "Assets/StreamingAssets/MidiMusic");
const port = 8765;
const runChrome = process.argv.includes("--chrome");

const types = { ".html": "text/html", ".js": "text/javascript", ".mjs": "text/javascript", ".json": "application/json", ".mid": "audio/midi", ".sf2": "application/octet-stream", ".sf3": "application/octet-stream", ".jslib": "text/javascript" };

function resolveFile(urlPath) {
  if (urlPath === "/sa/web/yaguar_midimusic.js") return path.join(webTools, "yaguar_midimusic.js");
  if (urlPath === "/jslib/MidiMusic.jslib") return path.join(webTools, "../../Runtime/Web/Plugins/MidiMusic.jslib");
  if (urlPath.startsWith("/sa/")) return path.join(streaming, urlPath.slice(4));
  if (urlPath === "/test/" || urlPath === "/test") return path.join(here, "index.html");
  if (urlPath.startsWith("/test/")) return path.join(here, urlPath.slice(6));
  return null;
}

let chrome = null;
const server = http.createServer((req, res) => {
  const urlPath = decodeURIComponent(new URL(req.url, "http://localhost").pathname);
  if (req.method === "POST" && urlPath === "/report") {
    let body = "";
    req.on("data", c => (body += c));
    req.on("end", () => {
      res.end("ok");
      const report = JSON.parse(body);
      for (const line of report.lines) console.log(line);
      console.log(report.failed === 0 ? `\nOK: ${report.passed} pruebas` : `\nFALLARON ${report.failed} de ${report.passed + report.failed}`);
      if (runChrome) {
        chrome?.kill();
        server.close();
        process.exitCode = report.failed === 0 ? 0 : 1;
      }
    });
    return;
  }
  const file = resolveFile(urlPath);
  if (!file || !file.startsWith(repo) || !fs.existsSync(file) || fs.statSync(file).isDirectory()) {
    res.statusCode = 404;
    res.end("no existe: " + urlPath);
    return;
  }
  res.setHeader("Content-Type", types[path.extname(file)] || "application/octet-stream");
  res.setHeader("Cache-Control", "no-store");
  fs.createReadStream(file).pipe(res);
});

server.listen(port, () => {
  const url = `http://localhost:${port}/test/`;
  console.log("Sirviendo " + url);
  if (!runChrome) return;
  const candidates = [
    "C:/Program Files/Google/Chrome/Application/chrome.exe",
    "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe",
    "/usr/bin/google-chrome",
    "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
  ];
  const exe = candidates.find(p => fs.existsSync(p));
  if (!exe) { console.error("No encontré Chrome ni Edge"); process.exit(2); }
  const profile = fs.mkdtempSync(path.join(process.env.TEMP || "/tmp", "midimusic-chrome-"));
  chrome = spawn(exe, [
    "--headless=new", "--no-first-run", "--no-default-browser-check", "--disable-gpu",
    "--autoplay-policy=no-user-gesture-required", "--user-data-dir=" + profile, url
  ], { stdio: "ignore" });
  setTimeout(() => { console.error("Tiempo agotado"); chrome?.kill(); process.exit(3); }, 180000).unref();
});
