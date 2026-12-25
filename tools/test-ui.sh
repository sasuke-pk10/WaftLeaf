#!/bin/bash
# 画面の試験を組ごとに並列で走らせる。プロセスごと落ちた場合も失敗として数える。
cd "$(dirname "$0")/.." || exit 1
dotnet build tests/App.Tests -v q --nologo >/dev/null || { dotnet build tests/App.Tests | grep -E " error " | sort -u; exit 1; }
out=$(mktemp -d); pids=()
for f in tests/App.Tests/*Tests.cs; do
  name=$(basename "$f" .cs); names+=("$name")
  tests/App.Tests/bin/Debug/net10.0/App.Tests -class "WaftLeaf.App.Tests.$name" >"$out/$name" 2>&1 & pids+=($!)
done
bad=0
for i in "${!pids[@]}"; do
  wait "${pids[$i]}"; code=$?
  ran=$(grep -o 'Total: [0-9]*' "$out/${names[$i]}" | grep -o '[0-9]*'); have=$(grep -cE '^ *\[(Avalonia)?Fact\]' "tests/App.Tests/${names[$i]}.cs")
  echo "${names[$i]}: ${ran:-0}/$have 件 (終了コード $code)"
  if [ $code -ne 0 ] || [ "${ran:-0}" != "$have" ]; then bad=1; grep -vE '^\s*$|Discover|Starting' "$out/${names[$i]}" | head -30; fi
done
rm -r "$out"; exit $bad
