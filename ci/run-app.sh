#!/usr/bin/env bash
# Runs the app on the booted emulator: first with TextureView, then with SurfaceView. Each view type gets up to 3 runs of 60 s and stops at its
# first crash. Writes one line per run to results.tsv.
set -u -o pipefail

api="${1:?usage: run-app.sh <api-level>}"
package="com.example.surfaceviewremovalrepro"
out="artifacts/api-$api"
mkdir -p "$out"

apk=$(find bin/Release -name "*-Signed.apk" | head -1)
[ -n "$apk" ] || { echo "No signed APK found."; exit 1; }
timeout 300 adb install -r "$apk" || { sleep 10; timeout 300 adb install -r "$apk"; } || exit 1

adb logcat -G 16M
adb shell getprop ro.build.fingerprint | tr -d '\r' > "$out/fingerprint.txt"
adb shell input keyevent KEYCODE_WAKEUP
adb shell wm dismiss-keyguard

for view in TextureView SurfaceView; do
    for attempt in 1 2 3; do
        log="$out/$view-$attempt.log"
        adb logcat -c
        adb shell am start -S -W -n "$package/.MainActivity" -e view "$view" -e seconds 60 > "$out/am-start.txt" 2>&1
        outcome="timeout"
        for _ in $(seq 1 60); do
            sleep 2
            adb logcat -d -v threadtime > "$log"
            if grep -aq "Fatal signal" "$log"; then sleep 5; adb logcat -d -v threadtime > "$log"; outcome="crash"; break; fi
            if grep -aq "SurfaceViewRepro.*DONE" "$log"; then outcome="done"; break; fi
        done
        thread=$(grep -aoE 'Fatal signal .* in tid [0-9]+ \([^)]*\)' "$log" | head -1 | sed -E 's/.*\(([^)]*)\)$/\1/')
        removals=$(grep -aoE '[0-9]+ removals in [0-9]+ s' "$log" | tail -1)
        printf '%s\t%s\t%s\t%s\t%s\t%s\n' "$api" "$view" "$attempt" "$outcome" "${thread:--}" "${removals:--}" | tee -a "$out/results.tsv"
        [ "$outcome" = "crash" ] && break
    done
done
adb shell am force-stop "$package"
exit 0
