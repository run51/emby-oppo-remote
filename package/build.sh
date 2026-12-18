#!/usr/bin/env bash
set -euo pipefail

INFO_FILE="INFO"
PAYLOAD_DIR="payload"
CLI_VER=""

# Parse optional version argument: ./build.sh 0.2.0-beta1 or ./build.sh -v 0.2.0-beta1
while [[ $# -gt 0 ]]; do
    case "$1" in
        -v|--version)
            CLI_VER="${2:-}"
            shift 2
            ;;
        -*)
            echo "Unknown option: $1" >&2
            exit 1
            ;;
        *)
            CLI_VER="$1"
            shift
            ;;
    esac
done

# 1. Read package name and version from INFO
if [ ! -f "$INFO_FILE" ]; then
    echo "Error: '$INFO_FILE' not found." >&2
    exit 1
fi

PKG_NAME=$(awk -F'=' '/^package=/ {gsub(/["\r]/, "", $2); print $2; exit}' "$INFO_FILE")

if [ -n "$CLI_VER" ]; then
    PKG_VER="$CLI_VER"
else
    PKG_VER=$(awk -F'=' '/^version=/ {gsub(/["\r]/, "", $2); print $2; exit}' "$INFO_FILE")
fi

if [ -z "$PKG_NAME" ] || [ -z "$PKG_VER" ]; then
    echo "Error: Could not read 'package' or 'version' from '$INFO_FILE'." >&2
    exit 1
fi

# Detect beta suffix (e.g., 0.2.0-beta1 -> INFO version="0.2.0-0001" + beta="yes")
if [[ "${PKG_VER,,}" =~ ^([0-9]+\.[0-9]+\.[0-9]+)[-._]?beta([0-9]*)$ ]]; then
    IS_BETA="yes"
    BASE_VER="${BASH_REMATCH[1]}"
    BETA_NUM="${BASH_REMATCH[2]:-1}"
    INFO_VER=$(printf "%s-%04d" "$BASE_VER" "$((10#$BETA_NUM))")
else
    IS_BETA="no"
    INFO_VER="$PKG_VER"
    # a release gets build number 1000, above its betas (0001..0999): DSM then takes 0.2.0 as newer than 0.2.0-beta1
    [[ "$PKG_VER" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] && INFO_VER="${PKG_VER}-1000"
fi

SPK_FILE="${PKG_NAME}-${PKG_VER}.spk"

# 2. Gather Release DLLs into payload/
mkdir -p "$PAYLOAD_DIR"
rm -f "$PAYLOAD_DIR"/*.dll
find ../src/Emby.Oppo/bin/Release ../src/Emby.IsoBluray/bin/Release -type f \( -name "Emby.Oppo.dll" -o -name "Emby.IsoBluray.dll" \) -exec cp -t "./$PAYLOAD_DIR" {} +

shopt -s nullglob
DLLS=("$PAYLOAD_DIR"/*.dll)
shopt -u nullglob

if [ ${#DLLS[@]} -eq 0 ]; then
    echo "Error: No .dll files found in '$PAYLOAD_DIR/'." >&2
    exit 1
fi

echo "Building ${SPK_FILE} (beta=${IS_BETA}, INFO version=${INFO_VER}) with ${#DLLS[@]} DLL(s):"
printf '  - %s\n' "${DLLS[@]}"

# 3. Stage INFO with injected version & beta flag (leaving git-tracked INFO untouched)
TMP_DIR=$(mktemp -d)
trap 'rm -rf "$TMP_DIR"' EXIT

sed -e 's/\r$//' \
    -e "s/^version=.*/version=\"${INFO_VER}\"/" \
    -e '/^beta=/d' \
    "$INFO_FILE" > "$TMP_DIR/INFO"

if [ "$IS_BETA" = "yes" ]; then
    echo 'beta="yes"' >> "$TMP_DIR/INFO"
fi

# Ensure Unix LF line endings and executable permissions on scripts/wizards
shopt -s nullglob
SCRIPT_FILES=(scripts/* WIZARD_UIFILES/*.sh)
shopt -u nullglob
if [ ${#SCRIPT_FILES[@]} -gt 0 ]; then
    sed -i 's/\r$//' "${SCRIPT_FILES[@]}"
    chmod 755 "${SCRIPT_FILES[@]}"
fi

# 4. Pack payload into package.tgz (GNU tar format for Synology DSM compatibility)
rm -f package.tgz "$SPK_FILE" 
rm -rf "$PAYLOAD_DIR/ui"
cp -r ui "$PAYLOAD_DIR"
tar --format=gnu -czf package.tgz -C "$PAYLOAD_DIR" .

# 5. Pack final .spk archive using staged INFO
tar --format=gnu -cf "$SPK_FILE" \
    -C "$TMP_DIR" INFO \
    -C "$PWD" package.tgz conf scripts WIZARD_UIFILES PACKAGE_ICON.PNG PACKAGE_ICON_256.PNG

echo "Built $SPK_FILE successfully."

