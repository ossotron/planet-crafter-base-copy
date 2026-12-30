#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
g="${PLANET_CRAFTER_DIR:-$HOME/Games/The Planet Crafter}"
m="$g/Planet Crafter_Data/Managed"
if command -v mcs >/dev/null && command -v mono >/dev/null; then c=(mcs); rt=(mono)
else
  p="${MONO_TOOLCHAIN_DIR:-$PWD/tools/mono}"; if [[ ! -x "$p/usr/bin/mono" ]]; then echo "Install Mono (mcs and mono), or set MONO_TOOLCHAIN_DIR." >&2; exit 1; fi; export MONO_CFG_DIR="$p/etc" LD_LIBRARY_PATH="$p/usr/lib${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}" MONO_PATH="$p/usr/lib/mono/4.5";
  rt=("$p/usr/bin/mono" --config "$p/etc/mono/config"); c=("${rt[@]}" "$p/usr/lib/mono/4.5/mcs.exe")
fi
refs=(); for a in mscorlib netstandard System System.Core System.Runtime System.Xml System.Numerics System.Runtime.Serialization Newtonsoft.Json Assembly-CSharp UnityEngine UnityEngine.CoreModule UnityEngine.InputLegacyModule UnityEngine.PhysicsModule UnityEngine.IMGUIModule UnityEngine.TextRenderingModule Unity.InputSystem Unity.Netcode.Runtime; do refs+=("-r:$m/$a.dll"); done
mkdir -p dist
"${c[@]}" -noconfig -nostdlib -langversion:7 -target:library -optimize+ "${refs[@]}" "-r:$g/BepInEx/core/BepInEx.dll" -out:"$PWD/dist/BaseCopy.dll" "$PWD"/src/*.cs
if [[ -f tests/Tests.cs ]]; then
  "${c[@]}" -noconfig -nostdlib -langversion:7 -optimize+ "${refs[@]}" -out:"$PWD/dist/Tests.exe" "$PWD/src/Blueprint.cs" "$PWD/tests/Tests.cs"
  MONO_PATH="${MONO_PATH:-}:${m}" "${rt[@]}" "$PWD/dist/Tests.exe"
fi
