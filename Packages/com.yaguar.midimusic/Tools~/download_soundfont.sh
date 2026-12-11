#!/bin/sh
# Descarga la SoundFont de la prueba de factibilidad (GeneralUser GS 2.0.3, licencia permisiva,
# https://github.com/mrbumpy409/GeneralUser-GS) a StreamingAssets. Ejecutar desde la raíz del repo.
set -e
mkdir -p Assets/StreamingAssets/MidiMusic
curl -L -o Assets/StreamingAssets/MidiMusic/GeneralUser-GS.sf2 \
  https://github.com/mrbumpy409/GeneralUser-GS/raw/main/GeneralUser-GS.sf2
