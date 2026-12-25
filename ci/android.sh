#!/usr/bin/env bash
# Activates Unity, runs the EditMode tests, then builds the APK.
# Runs inside the unityci/editor image, from the repository root.
set -euo pipefail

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

echo "::group::EditMode tests"
run_unity -runTests -testPlatform EditMode -testResults "$out/editmode.xml"
echo "::endgroup::"
if [ ! -s "$out/editmode.xml" ]; then
  echo "::error::Unity wrote no test results."
  exit 1
fi

echo "::group::APK"
run_unity -quit -buildTarget Android -executeMethod Afterburn.Build.Editor.AndroidBuild.Apk
echo "::endgroup::"
test -s game/Builds/Afterburn.apk
