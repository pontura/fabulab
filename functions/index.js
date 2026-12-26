// The links the web shares (web/client/src/player/ShareButton.tsx): /historia/{id} and /juego/{id}.
// WhatsApp, Telegram and the like do not run JavaScript: to show the name and the thumbnail of the work they read
// the Open Graph tags of the page itself. This answers those links with a small page that has them, and sends
// people on to the player of the site (?story= / ?minigame=, as the home opens them).
// /historia/{id}/imagen.jpg and /juego/{id}/imagen.jpg: its thumbnail, from this same site and enlarged
// (the app uploads them at 256 px, and WhatsApp skips images under about 300 px).
// Firebase Hosting sends these paths here (firebase.json, rewrites)
const sharp = require('sharp')
const { onRequest } = require('firebase-functions/v2/https')
const { initializeApp } = require('firebase-admin/app')
const { getDatabase } = require('firebase-admin/database')
const { getStorage } = require('firebase-admin/storage')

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

// Side of the image of the preview (px)
const IMAGE_SIZE = 600
const IMAGE_NAME = 'imagen.jpg'

exports.share = onRequest({ region: 'us-central1', memory: '512MiB', maxInstances: 10 }, async (req, res) => {
  const [, path, rawId, extra] = req.path.split('/')
  const kind = kinds[path]
  const id = rawId ? decodeURIComponent(rawId) : ''
  const origin = `https://${req.get('x-forwarded-host') || req.get('host')}`

  if (!kind || !ID.test(id) || (extra && extra !== IMAGE_NAME)) {
    res.redirect(302, '/')
    return
  }
  if (extra === IMAGE_NAME) {
    await sendImage(res, kind, id)
    return
  }

  const target = `/?${kind.param}=${encodeURIComponent(id)}`
  const page = {
    title: 'Fabulab',
    description: 'Un laboratorio para crear personajes, historias y juegos.',
    image: `${origin}/images/logo.png`,
    imageSize: null,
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
      if (await thumbnailFile(meta.userID, kind.images, id)) {
        page.image = `${origin}/${path}/${encodeURIComponent(id)}/${IMAGE_NAME}`
        page.imageSize = IMAGE_SIZE
      }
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

// The thumbnail the app uploaded, in Storage. null: there is none
async function thumbnailFile(uid, folder, id) {
  if (typeof uid !== 'string' || !ID.test(uid)) return null
  try {
    const file = getStorage().bucket().file(`images/${uid}/${folder}/${id}.jpg`)
    const [exists] = await file.exists()
    return exists ? file : null
  } catch (e) {
    console.error('Could not find the thumbnail', uid, folder, id, e)
    return null
  }
}

// The thumbnail of a public work, as a square JPEG of IMAGE_SIZE. Else the logo of the site
async function sendImage(res, kind, id) {
  try {
    const meta = (await getDatabase().ref(`metadata/${kind.meta}/${id}`).get()).val()
    if (meta && (meta.isPublic === true || meta.isPublic === 'true')) {
      const file = await thumbnailFile(meta.userID, kind.images, id)
      if (file) {
        const [data] = await file.download()
        const image = await sharp(data)
          .resize(IMAGE_SIZE, IMAGE_SIZE, { fit: 'cover', kernel: 'lanczos3' })
          .jpeg({ quality: 85 })
          .toBuffer()
        res.set('Content-Type', 'image/jpeg')
        res.set('Cache-Control', 'public, max-age=3600, s-maxage=86400')
        res.status(200).send(image)
        return
      }
    }
  } catch (e) {
    console.error('Could not make the image', kind.meta, id, e)
  }
  res.redirect(302, '/images/logo.png')
}

function escape(text) {
  return String(text)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;')
}

function html({ title, description, image, imageSize, url, target }) {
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
<meta property="og:image:secure_url" content="${i}">${
    imageSize
      ? `
<meta property="og:image:type" content="image/jpeg">
<meta property="og:image:width" content="${imageSize}">
<meta property="og:image:height" content="${imageSize}">`
      : ''
  }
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
