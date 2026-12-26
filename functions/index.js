// The links the web shares (web/client/src/player/ShareButton.tsx): /historia/{id} and /juego/{id}.
// WhatsApp, Telegram and the like do not run JavaScript: to show the name and the thumbnail of the work they read
// the Open Graph tags of the page itself. This answers those links with a small page that has them, and sends
// people on to the player of the site (?story= / ?minigame=, as the home opens them).
// Firebase Hosting sends these paths here (firebase.json, rewrites)
const { onRequest } = require('firebase-functions/v2/https')
const { initializeApp } = require('firebase-admin/app')
const { getDatabase } = require('firebase-admin/database')
const { getStorage, getDownloadURL } = require('firebase-admin/storage')

initializeApp()

const kinds = {
  historia: {
    meta: 'stories', // metadata/stories/{id}
    images: 'stories', // images/{userID}/stories/{id}.jpg
    param: 'story',
    untitled: 'Una historia',
    describe: (artist) => (artist ? `Una historia de ${artist} en Fabulab` : 'Una historia hecha en Fabulab'),
  },
  juego: {
    meta: 'minigames',
    images: 'minigames',
    param: 'minigame',
    untitled: 'Un juego',
    describe: (artist) => (artist ? `Un juego de ${artist} en Fabulab. ¡Jugalo!` : 'Un juego hecho en Fabulab. ¡Jugalo!'),
  },
}

// Firebase push ids and the ids of the app
const ID = /^[A-Za-z0-9_-]{1,64}$/

exports.share = onRequest({ region: 'us-central1', memory: '256MiB', maxInstances: 10 }, async (req, res) => {
  const [, path, rawId] = req.path.split('/')
  const kind = kinds[path]
  const id = rawId ? decodeURIComponent(rawId) : ''
  const origin = `https://${req.get('x-forwarded-host') || req.get('host')}`

  if (!kind || !ID.test(id)) {
    res.redirect(302, '/')
    return
  }

  const target = `/?${kind.param}=${encodeURIComponent(id)}`
  const page = {
    title: 'Fabulab',
    description: 'Un laboratorio para crear personajes, historias y juegos.',
    image: `${origin}/images/logo.png`,
    url: `${origin}/${path}/${encodeURIComponent(id)}`,
    target,
  }

  try {
    const meta = (await getDatabase().ref(`metadata/${kind.meta}/${id}`).get()).val()
    // Private works: the link works, but shows nothing of them
    if (meta && (meta.isPublic === true || meta.isPublic === 'true')) {
      const name = typeof meta.name === 'string' ? meta.name.trim() : ''
      page.title = name || kind.untitled
      page.description = kind.describe(await artistName(meta.userID))
      const image = await thumbnail(meta.userID, kind.images, id)
      if (image) page.image = image
    }
  } catch (e) {
    console.error('Could not read the work', path, id, e)
  }

  // Kept a while by the CDN of Hosting: the link is usually opened by many at once
  res.set('Cache-Control', 'public, max-age=300, s-maxage=600')
  res.status(200).send(html(page))
})

async function artistName(uid) {
  if (typeof uid !== 'string' || !ID.test(uid)) return ''
  const name = (await getDatabase().ref(`artists/${uid}/username`).get()).val()
  return typeof name === 'string' ? name.trim() : ''
}

// The URL of the thumbnail the app uploaded. null: there is none
async function thumbnail(uid, folder, id) {
  if (typeof uid !== 'string' || !ID.test(uid)) return null
  try {
    const file = getStorage().bucket().file(`images/${uid}/${folder}/${id}.jpg`)
    const [exists] = await file.exists()
    return exists ? await getDownloadURL(file) : null
  } catch (e) {
    console.error('Could not get the thumbnail', uid, folder, id, e)
    return null
  }
}

function escape(text) {
  return String(text)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;')
}

function html({ title, description, image, url, target }) {
  const t = escape(title)
  const d = escape(description)
  const i = escape(image)
  const u = escape(url)
  const to = escape(target)
  return `<!doctype html>
<html lang="es">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${t} · Fabulab</title>
<meta name="description" content="${d}">
<meta property="og:type" content="website">
<meta property="og:site_name" content="Fabulab">
<meta property="og:locale" content="es_AR">
<meta property="og:title" content="${t}">
<meta property="og:description" content="${d}">
<meta property="og:image" content="${i}">
<meta property="og:url" content="${u}">
<meta name="twitter:card" content="summary_large_image">
<meta name="twitter:title" content="${t}">
<meta name="twitter:description" content="${d}">
<meta name="twitter:image" content="${i}">
<meta http-equiv="refresh" content="0; url=${to}">
</head>
<body>
<p><a href="${to}">Abrir en Fabulab</a></p>
<script>location.replace(${JSON.stringify(target)})</script>
</body>
</html>`
}
