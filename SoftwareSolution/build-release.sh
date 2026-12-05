#!/bin/bash
# A Release build of the services, with Wolverine's and Marten's code written ahead, so there's no compiler in it.
#   ./build-release.sh [where to put it]      (the default is ./artifacts)
# Writing the code needs the compiler, so that part is a Debug build. It needs no database and no NATS, but the
# services won't start without being told where those are, so they're told something.
set -euo pipefail
cd "$(dirname "$0")"
OUT="${1:-artifacts}"; mkdir -p "$OUT"; OUT="$(cd "$OUT" && pwd)"
SERVICES="VendorManagement Catalog People Bff.Yarp HelpDeskBridge"

# Left behind, it would be compiled into Debug builds too, and go out of date.
clean() { for s in $SERVICES; do rm -rf "$s/Internal/Generated"; rmdir "$s/Internal" 2>/dev/null || true; done; }
trap clean EXIT
clean

for s in $SERVICES; do
  dotnet build "$s" -c Debug --artifacts-path "$OUT/writing" --nologo -v q
  (cd "$s" && env DOTNET_ENVIRONMENT=Development ASPNETCORE_ENVIRONMENT=Development \
    ConnectionStrings__nats=nats://unused ConnectionStrings__software=Host=unused \
    ConnectionStrings__catalog-db=Host=unused ConnectionStrings__people-db=Host=unused ConnectionStrings__bff-db=Host=unused ConnectionStrings__help-desk-bridge-db=Host=unused \
    "$OUT/writing/bin/$s/debug/$s" codegen write > "$OUT/codegen-$s.log" 2>&1) || { cat "$OUT/codegen-$s.log"; exit 1; }
  dotnet publish "$s" -c Release --artifacts-path "$OUT" --nologo -v q
  echo "$s: $OUT/publish/$s/release"
done
