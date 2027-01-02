#!/usr/bin/env bash
set -euo pipefail
dir=$1
device=$(xcrun simctl list devices available -j | python3 -c '
import sys, json
items = json.load(sys.stdin)["devices"]
print(next(d["udid"] for runtime in sorted(items, reverse=True) if ".iOS-" in runtime
           for d in items[runtime] if d["name"].startswith("iPhone")))
')
xcrun simctl bootstatus "$device" -b
for app in Gyedo.Samples.Avalonia GyedoSmoke; do
  bundle="$dir/$app.app"
  id=$(plutil -extract CFBundleIdentifier raw "$bundle/Info.plist")
  xcrun simctl install "$device" "$bundle"
  pid=$(xcrun simctl launch "$device" "$id" | awk '{print $NF}')
  sleep 6
  kill -0 "$pid"
  xcrun simctl io "$device" screenshot --display=1 "$dir/$app.png"
  xcrun simctl terminate "$device" "$id"
done
