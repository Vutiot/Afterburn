#!/usr/bin/env bash
# Activates Unity, then builds the APK or runs the EditMode tests: android.sh apk|tests
# Runs inside the unityci/editor image, from the repository root.
set -euo pipefail

task=${1:-}
case $task in
  apk | tests) ;;
  *) echo "Usage: android.sh apk|tests" >&2; exit 2 ;;
esac

email=$UNITY_EMAIL
password=$UNITY_PASSWORD
# Unity runs project and package code: it must not inherit the credentials.
unset UNITY_EMAIL UNITY_PASSWORD

out=$PWD/ci-out
mkdir -p "$out"

client=$(find / -type f -name Unity.Licensing.Client -not -path '/proc/*' 2>/dev/null | head -n 1 || true)
if [ -z "$client" ]; then
  echo "::error::Unity licensing client not found in the image."
  exit 1
fi

return_license() {
  "$client" --deactivate-all --username "$email" --password "$password" ||
    echo "::warning::The Unity license was not returned."
}
trap return_license EXIT

activated=
for attempt in 1 2 3; do
  if "$client" --activate-all --include-personal --username "$email" --password "$password"; then
    activated=1
    break
  fi
  echo "Activation attempt $attempt failed."
  sleep 15
done
if [ -z "$activated" ]; then
  echo "::error::Unity refused the activation. Check the account, its password and two-factor sign-in."
  exit 1
fi

run_unity() {
  # Logs stay in the job console, where GitHub masks secrets; uploaded files are not masked.
  unity-editor -batchmode -nographics -projectPath "$PWD/game" -logFile - "$@"
}

if [ "$task" = apk ]; then
  run_unity -quit -buildTarget Android -executeMethod Afterburn.Build.Editor.AndroidBuild.Apk
  test -s game/Builds/Afterburn.apk
  exit
fi

# The layout tests measure texts in Liberation Sans, the font of Unity. Without its bold face, Linux takes a wider one.
apt-get update -qq && apt-get install -y -qq --no-install-recommends fonts-liberation
run_unity -buildTarget StandaloneLinux64 -runTests -testPlatform EditMode -testResults "$out/editmode.xml"
if [ ! -s "$out/editmode.xml" ]; then
  echo "::error::Unity wrote no test results."
  exit 1
fi
