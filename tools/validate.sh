#!/bin/bash
# Checks sample invoices with the KoSIT validator (XRechnung) and Mustang (ZUGFeRD, PDF/A).
#
#   EINVOICE_SAMPLES=<samples> dotnet test
#   tools/validate.sh <samples> <KoSIT folder> <Mustang-CLI.jar>
set -u
if [ $# -ne 3 ]; then
  echo "Usage: $0 <samples> <KoSIT folder> <Mustang-CLI.jar>" >&2
  exit 2
fi
samples="$1" kosit="$2" mustang="$3"
failed=0

for xml in "$samples"/*.xml; do
  case "$xml" in *-report.xml) continue ;; esac
  if java -jar "$kosit"/validator-*-standalone.jar -s "$kosit/conf/scenarios.xml" -r "$kosit/conf" \
    -o "$samples/reports" "$xml" >"$samples/kosit.log" 2>&1; then
    echo "valid    $(basename "$xml")"
  else
    echo "INVALID  $(basename "$xml")"
    failed=1
  fi
done

for pdf in "$samples"/*-zugferd.pdf; do
  java -Xmx1G -jar "$mustang" --no-notices --action validate --source "$pdf" >"$pdf.report" 2>/dev/null
  if grep -q '<summary status="valid"' "$pdf.report" && ! grep -qE '<summary status="invalid"|isCompliant="false"' "$pdf.report"; then
    echo "valid    $(basename "$pdf")"
  else
    echo "INVALID  $(basename "$pdf"), see $pdf.report"
    failed=1
  fi
done

exit $failed
