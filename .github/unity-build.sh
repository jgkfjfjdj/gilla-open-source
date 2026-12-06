#!/usr/bin/env bash
# Runs inside the unityci/editor image (see .github/workflows/build-apk.yml): gets a Unity license,
# builds the APK with DreafulBuild.Apk, and gives the license back.
set -uo pipefail
cd /project
LIC_DIR="$HOME/.local/share/unity3d/Unity"
mkdir -p "$LIC_DIR"

activated=0
if [ -n "${UNITY_LICENSE:-}" ]; then
  echo "== using the license file from UNITY_LICENSE"
  printf '%s' "$UNITY_LICENSE" > "$LIC_DIR/Unity_lic.ulf"
  activated=1
elif [ -n "${UNITY_SERIAL:-}" ]; then
  echo "== activating with the serial"
  unity-editor -batchmode -nographics -quit -logFile logs/activate.log \
    -serial "$UNITY_SERIAL" -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" && activated=1
else
  echo "== signing in with the Unity account (Personal license)"
  # the licensing client that ships with Unity 6 can fetch a Personal entitlement for a signed-in user
  unity-editor -batchmode -nographics -quit -logFile logs/activate.log \
    -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" && activated=1
fi
grep -iE "licens|entitle|serial|error" logs/activate.log 2>/dev/null | grep -viE "password" | tail -40 || true

echo "== building the APK"
unity-editor -batchmode -nographics -quit -logFile logs/build.log \
  -projectPath /project -buildTarget Android \
  -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" \
  -executeMethod DreafulBuild.Apk
code=$?
grep -E "\[DreafulBuild\]|error CS|Build Finished|BuildFailedException|No valid Unity Editor license|licens" logs/build.log | tail -80 || true

if [ -n "${UNITY_SERIAL:-}" ]; then
  unity-editor -batchmode -nographics -quit -logFile logs/return.log \
    -returnlicense -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" || true
fi

# show the important lines on the run's summary page too
note() {
  f="$1"; [ -f "$f" ] || return 0
  grep -iE "licens|entitle|serial|sign.?in|login|token|error CS|BuildFailed|Exception|\[DreafulBuild\]|abort|fatal" "$f" \
    | grep -viE "password" | grep -v "^\s*$" | tail -9 | while IFS= read -r line; do
      line="${line//%/%25}"; line="${line//$'\r'/}"
      echo "::warning title=$(basename "$f")::${line:0:400}"
    done
}
note logs/activate.log
note logs/build.log

if [ ! -f build/Android/DreafulApes.apk ]; then
  echo "::error title=No APK::the Unity build didn't make an APK (exit code $code); see the unity-logs artifact"
  exit 1
fi
ls -la build/Android
