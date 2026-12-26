// Runs after vite build, on dist/. The Unity WebGL builds come compressed (Brotli *.br or gzip *.gz) for servers
// that send them with Content-Encoding (public/.htaccess). Firebase Hosting compresses some files on its own on top
// of that, and Unity then gets them still compressed and fails. So the site holds them uncompressed (Firebase
// compresses them for each browser): each *.br / *.gz of a build is decompressed, and its index.html changed to
// the new names
import { brotliDecompressSync, gunzipSync } from 'node:zlib'
import { existsSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'

const dist = new URL('../dist/', import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')

for (const app of readdirSync(dist, { withFileTypes: true })) {
  if (!app.isDirectory()) continue
  const buildDir = join(dist, app.name, 'Build')
  const indexFile = join(dist, app.name, 'index.html')
  if (!existsSync(buildDir) || !existsSync(indexFile)) continue

  let index = readFileSync(indexFile, 'utf8')
  for (const name of readdirSync(buildDir)) {
    const match = name.match(/^(.+)\.(br|gz)$/)
    if (!match) continue
    const file = join(buildDir, name)
    const data = readFileSync(file)
    writeFileSync(join(buildDir, match[1]), match[2] === 'br' ? brotliDecompressSync(data) : gunzipSync(data))
    rmSync(file)
    index = index.split(`/${name}"`).join(`/${match[1]}"`)
    console.log(`unity: ${app.name}/Build/${name} -> ${match[1]}`)
  }
  writeFileSync(indexFile, index)
}
