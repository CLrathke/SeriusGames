#!/bin/zsh
set -euo pipefail

REPO="/Users/christianlang/SeriusGames"
VR_SRC="$REPO/VR_Cros"
VR_DST="/Users/christianlang/VR_Cros"
EXO_SRC="$REPO/ExoWorld"
EXO_DST="/Users/christianlang/Desktop/ExoWorld/ExoWorld"

# O pacote compartilhado fica sempre apontando para o repositorio.
if [[ -d "$REPO/Shared" ]]; then
  ln -sfn "$REPO/Shared" /Users/christianlang/Shared
  if [[ -d /Users/christianlang/Desktop/ExoWorld ]]; then
    ln -sfn "$REPO/Shared" /Users/christianlang/Desktop/ExoWorld/Shared
  fi
fi

# Espelha os projetos, preservando Library/, Logs/, Temp/, .venv/ e UserSettings/ locais.
if [[ -d "$VR_SRC" && -d "$VR_DST" ]]; then
  rsync -a --delete \
    --exclude='Library/' --exclude='Logs/' --exclude='Temp/' --exclude='UserSettings/' --exclude='.venv/' --exclude='.DS_Store' \
    "$VR_SRC/" "$VR_DST/"
fi

if [[ -d "$EXO_SRC" && -d "$EXO_DST" ]]; then
  rsync -a --delete \
    --exclude='Library/' --exclude='Logs/' --exclude='UserSettings/' --exclude='.DS_Store' \
    "$EXO_SRC/" "$EXO_DST/"
fi
