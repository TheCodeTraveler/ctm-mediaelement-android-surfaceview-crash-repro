#!/usr/bin/env bash
# Runs the app with one view type on the booted emulator: up to 3 runs of 60 s, and stops at the first crash. Writes one line per run to results.tsv.
set -u -o pipefail

api="${1:?usage: run-app.sh <api-level> <view-type>}"
view="${2:?usage: run-app.sh <api-level> <view-type>}"
package="com.example.surfaceviewremovalrepro"
# Android shortens the process name in its crash line to the last 15 characters
crash="Fatal signal .* pid [0-9]+ \(${package: -15}\)"
out="artifacts/api-$api-$view"
mkdir -p "$out"

apk=$(find bin/Release -name "*-Signed.apk" | head -1)
[ -n "$apk" ] || { echo "No signed APK found."; exit 1; }
timeout 300 adb install -r "$apk" || { sleep 10; timeout 300 adb install -r "$apk"; } || exit 1

adb logcat -G 16M
adb shell getprop ro.build.fingerprint | tr -d '\r' > "$out/fingerprint.txt"
adb shell input keyevent KEYCODE_WAKEUP
adb shell wm dismiss-keyguard

for attempt in 1 2 3; do
    log="$out/run-$attempt.log"
    marker="RUN-$view-$attempt-START"
    # "logcat -c" can fail and leave the previous run's lines, so only what follows this marker counts
    adb shell log -t SurfaceViewRepro "$marker"
    save_log() { adb logcat -d -v threadtime | awk -v marker="$marker" 'index($0, marker) { found = 1 } found' > "$log"; }

    adb shell am start -S -W -n "$package/.MainActivity" -e view "$view" -e seconds 60 -e run "$attempt" > "$out/am-start.txt" 2>&1
    outcome="timeout"
    for _ in $(seq 1 60); do
        sleep 2
        save_log
        if grep -aEq "$crash" "$log"; then sleep 5; save_log; outcome="crash"; break; fi
        if grep -aq "SurfaceViewRepro.*\[$attempt\].*DONE" "$log"; then outcome="done"; break; fi
    done
    thread=$(grep -aoE "$crash" "$log" | head -1 | sed -E 's/.* in tid [0-9]+ \(([^)]*)\).*/\1/')
    removals=$(grep -aoE '[0-9]+ removals in [0-9]+ s' "$log" | tail -1)
    printf '%s\t%s\t%s\t%s\t%s\t%s\n' "$api" "$view" "$attempt" "$outcome" "${thread:--}" "${removals:--}" | tee -a "$out/results.tsv"
    [ "$outcome" = "crash" ] && break
done
adb shell am force-stop "$package"
exit 0
