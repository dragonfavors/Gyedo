#!/usr/bin/env bash
set -euo pipefail
dir=$1
"$ANDROID_HOME/emulator/emulator" -avd gyedo -no-window -no-snapshot -no-audio -gpu swiftshader_indirect > "$dir/emulator.log" 2>&1 &
emulator=$!
trap 'kill "$emulator" 2>/dev/null || true' EXIT
timeout 300 bash -c 'adb wait-for-device; until [[ $(adb shell getprop sys.boot_completed | tr -d "\r") == 1 ]]; do sleep 2; done'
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
