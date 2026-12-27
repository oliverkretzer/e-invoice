#!/bin/bash
# Checks sample invoices with the KoSIT validator (XRechnung) and Mustang (ZUGFeRD, PDF/A).
#
#   tools/get-validators.sh <validators>
#   EINVOICE_SAMPLES=<samples> dotnet test
#   tools/validate.sh <samples> <validators>
set -u
if [ $# -ne 2 ]; then
  echo "Usage: $0 <samples> <validators>" >&2
  exit 2
fi
samples="$1" validators="$2"

check_xrechnung() {
  local failed=0 xml log
  for xml in "$samples"/*.xml; do
    log="$xml.log"
    # KoSIT looks for input on stdin and fails on GitHub if that is not a pipe
    if : | java -jar "$validators"/validator-*-standalone.jar -s "$validators/conf/scenarios.xml" -r "$validators/conf" \
      -o "$samples/reports" "$xml" >"$log" 2>&1; then
      echo "valid    $(basename "$xml")"
    else
      echo "INVALID  $(basename "$xml")"
      cat "$log"
      failed=1
    fi
  done
  return $failed
}

check_zugferd() {
  local failed=0 pdf report
  for pdf in "$samples"/*-zugferd.pdf; do
    report="$pdf.report"
    java -Xmx1G -jar "$validators"/Mustang-CLI-*.jar --no-notices --action validate --source "$pdf" >"$report" 2>/dev/null
    if grep -q '<summary status="valid"' "$report" && ! grep -qE '<summary status="invalid"|isCompliant="false"' "$report"; then
      echo "valid    $(basename "$pdf")"
    else
      echo "INVALID  $(basename "$pdf")"
      cat "$report"
      failed=1
    fi
  done
  return $failed
}

check_xrechnung &
xrechnung=$!
check_zugferd &
zugferd=$!
failed=0
wait "$xrechnung" || failed=1
wait "$zugferd" || failed=1
exit $failed
