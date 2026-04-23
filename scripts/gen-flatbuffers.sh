#!/bin/bash
# Sinh code FlatBuffers từ schemas/ cho cả C# và TypeScript.
# flatc 2.0.8 xuất namespace `FlatBuffers` (cũ) nhưng NuGet Google.FlatBuffers 24.x dùng
# namespace `Google.FlatBuffers` → patch lại sau khi generate.
#
# Chạy: bash scripts/gen-flatbuffers.sh

set -euo pipefail
cd "$(dirname "$0")/.."

# Ưu tiên flatc trên PATH (Linux: apt install flatbuffers-compiler;
#   Windows: choco install flatc; macOS: brew install flatbuffers).
# Fallback: tools/flatc/usr/bin/flatc (Linux local, không commit).
if command -v flatc >/dev/null 2>&1; then
  FLATC="$(command -v flatc)"
elif [ -x "tools/flatc/usr/bin/flatc" ]; then
  FLATC="tools/flatc/usr/bin/flatc"
else
  echo "ERROR: không tìm thấy flatc. Cài qua package manager hoặc đặt binary vào tools/flatc/usr/bin/flatc" >&2
  exit 1
fi
echo ">>> Dùng flatc: $FLATC ($("$FLATC" --version 2>&1 | head -1))"

echo ">>> Generate C# → src/DemoWpf.Core/FlatBuffers/"
"$FLATC" --csharp --gen-mutable -o src/DemoWpf.Core/FlatBuffers schemas/chart.fbs

echo ">>> Patch namespace FlatBuffers → Google.FlatBuffers"
find src/DemoWpf.Core/FlatBuffers -name "*.cs" -exec sed -i \
  -e 's|using global::FlatBuffers;|using global::Google.FlatBuffers;|g' \
  -e 's|FlatBuffers\.ByteBuffer|Google.FlatBuffers.ByteBuffer|g' \
  -e 's|FlatBuffers\.FlatBufferBuilder|Google.FlatBuffers.FlatBufferBuilder|g' \
  -e 's|FlatBuffers\.Offset|Google.FlatBuffers.Offset|g' \
  -e 's|FlatBuffers\.IFlatbufferObject|Google.FlatBuffers.IFlatbufferObject|g' \
  -e 's|FlatBuffers\.VectorOffset|Google.FlatBuffers.VectorOffset|g' \
  -e 's|FlatBuffers\.Struct|Google.FlatBuffers.Struct|g' \
  -e 's|FlatBuffers\.Table|Google.FlatBuffers.Table|g' \
  {} \;

echo ">>> Generate TypeScript → web/demo-chart/src/app/flatbuffers/"
mkdir -p web/demo-chart/src/app/flatbuffers
"$FLATC" --ts -o web/demo-chart/src/app/flatbuffers schemas/chart.fbs

echo ">>> Done."
