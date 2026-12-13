#!/bin/bash
# Build MoreConsequencesMod.dll against your own copy of Probably Stolen.
# Needs Mono (mcs). Usage: ./build.sh [path to the game folder]
set -e
G="${1:-$HOME/.local/share/Steam/steamapps/common/Probably Stolen}"
M="$G/Probably Stolen_Data/Managed"
cd "$(dirname "$0")"
res=""; for f in faces/*.png; do res="$res -resource:$f,$(basename "$f")"; done
mcs -target:library -nostdlib -noconfig -nowarn:1685 -out:MoreConsequencesMod.dll \
  -r:"$M/mscorlib.dll" -r:"$M/netstandard.dll" -r:"$M/System.dll" -r:"$M/System.Core.dll" \
  -r:"$M/Assembly-CSharp.dll" -r:"$M/0Harmony.dll" -r:"$M/UnityEngine.dll" -r:"$M/UnityEngine.CoreModule.dll" \
  -r:"$M/Newtonsoft.Json.dll" -r:"$M/Unity.TextMeshPro.dll" -r:"$M/UnityEngine.UI.dll" -r:"$M/UnityEngine.UIModule.dll" \
  -r:"$M/UnityEngine.TextRenderingModule.dll" -r:"$M/UnityEngine.ImageConversionModule.dll" -r:"$M/UnityEngine.ScreenCaptureModule.dll" -r:"$M/UnityEngine.InputLegacyModule.dll" -r:"$M/Unity.Localization.dll" -r:"$M/Unity.ResourceManager.dll" \
  $res src/*.cs
echo "Built MoreConsequencesMod.dll. Copy it with manifest.xml, src/ and Localization/ into \"$G/Mods/MoreConsequences/\"."
