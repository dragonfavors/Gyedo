#!/usr/bin/env bash
set -euo pipefail
dir=$1
adb start-server
"$ANDROID_HOME/emulator/emulator" -avd gyedo -no-window -no-snapshot -no-audio \
  -no-boot-anim -gpu swiftshader > "$dir/emulator.log" 2>&1 &
emulator=$!
trap 'kill "$emulator" 2>/dev/null || true' EXIT

deadline=$((SECONDS + 300))
until [[ $(timeout 10 adb shell getprop sys.boot_completed 2>/dev/null | tr -d '\r') == 1 ]]; do
  if ! kill -0 "$emulator" 2>/dev/null || (( SECONDS >= deadline )); then
    echo "Android emulator failed to boot" >&2
    tail -n 80 "$dir/emulator.log" >&2
    exit 1
  fi
  sleep 2
done
adb shell input keyevent 82
for app in Gyedo.Samples.Avalonia GyedoSmoke; do
  id=org.gyedo.samples
  if [[ $app == GyedoSmoke ]]; then id=com.example.GyedoSmoke; fi
  adb install "$dir/$app.apk"
  adb shell monkey -p "$id" -c android.intent.category.LAUNCHER 1
  sleep 8
  if ! adb shell pidof "$id"; then
    adb logcat -b crash -d
    exit 1
  fi
  adb exec-out screencap -p > "$dir/$app.png"
  adb shell am force-stop "$id"
done
