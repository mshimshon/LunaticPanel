#!/usr/bin/env bash
set -e

# 1. Enforce root privileges
if [ "$EUID" -ne 0 ]; then
  echo "Error: This script must be run as root." >&2
  exit 1
fi

# ==========================================
# CONFIGURATION
# ==========================================
REPO="mshimshon/LunaticPanel"
SETUP_DIR="/tmp/lunaticpanel_setup"
TARGET_DOTNET_VERSION="10.0"

SERVICE_NAME="lunaticpanel"
TARGET_DIR="/srv/lunaticpanel"
WORKING_DIR="${TARGET_DIR}"

# Parse optional arguments
# Usage: ./deploy.sh [version] [plugin_id;plugin_id;plugin_id]
SPECIFIED_VERSION="$2"
PLUGINS_ARG="$1"

# 2. Clear and recreate the setup directory hierarchy
rm -rf "$SETUP_DIR"
mkdir -p "$SETUP_DIR/plugins"
mkdir -p "$SETUP_DIR/extracted"
# =================

# ==========================================
# GITHUB RELEASE RESOLUTION & VALIDATION
# ==========================================
if [ -n "$SPECIFIED_VERSION" ]; then
  # Keep the requested version and add the release tag prefix when needed.
  if [[ "$SPECIFIED_VERSION" == v* ]]; then
    LATEST_TAG="$SPECIFIED_VERSION"
  else
    LATEST_TAG="v${SPECIFIED_VERSION}"
  fi
  VERSION="${LATEST_TAG#v}"
else
  echo "Checking the stable LunaticPanel release..."
  STABLE_VERSION=$(wget -qO- "https://update.lunaticpanel.com/release/stable.txt")
  STABLE_VERSION=$(printf '%s' "$STABLE_VERSION" | sed 's/^[[:space:]]*//; s/[[:space:]]*$//')

  if [ -z "$STABLE_VERSION" ]; then
    echo "Error: Could not fetch the stable release version." >&2
    exit 1
  fi
  # stable.txt contains the version without the release tag's "v" prefix.
  VERSION="${STABLE_VERSION#v}"
  LATEST_TAG="v${VERSION}"
fi

echo "Target Release Tag: $LATEST_TAG"
echo "Extracted Version: $VERSION"

# Define asset structures
MAIN_ARCHIVE="lunaticpanel_${VERSION}.tar.gz"

# Parse plugin IDs for downloads.
if [ -n "$PLUGINS_ARG" ]; then
  IFS=';' read -ra PLUGINS_ARRAY <<< "$PLUGINS_ARG"
fi

echo "🚀 Proceeding to downloads..."


# Fixed URL string: added '$' and missing '/'
DOWNLOAD_TARGET="https://github.com/${REPO}/releases/download/${LATEST_TAG}/${MAIN_ARCHIVE}"
echo "📥 Downloading main payload from: ${DOWNLOAD_TARGET}"

if ! WGET_ERR=$(wget --tries=3 -O "${SETUP_DIR}/bin.tar.gz" "$DOWNLOAD_TARGET" 2>&1); then
  echo "❌ Error: Failed to download core archive from ${DOWNLOAD_TARGET}" >&2
  echo "$WGET_ERR" >&2
  exit 1
fi
if [ ! -s "${SETUP_DIR}/bin.tar.gz" ]; then
  echo "Error: Downloaded core archive is empty or failed." >&2
  exit 1
fi

# Download plugins if specified
if [ -n "$PLUGINS_ARG" ]; then
  for PLUGIN_ID in "${PLUGINS_ARRAY[@]}"; do
    PLUGIN_ID=$(echo "$PLUGIN_ID" | xargs)
    [ -z "$PLUGIN_ID" ] && continue

    EXPECTED_LPKG="${PLUGIN_ID}.${VERSION}.lpkg"

    # Fixed URL string here as well: added '$' and missing '/'
    PLUGIN_DOWNLOAD_URL="https://github.com/${REPO}/releases/download/${LATEST_TAG}/${EXPECTED_LPKG}"

    echo "📥 Downloading plugin: ${EXPECTED_LPKG}..."
    wget --tries=3 "$PLUGIN_DOWNLOAD_URL" -O "${SETUP_DIR}/plugins/${EXPECTED_LPKG}" || exit 1

    if [ ! -s "${SETUP_DIR}/plugins/${EXPECTED_LPKG}" ]; then
      echo "Error: Downloaded plugin archive ${EXPECTED_LPKG} failed or is empty." >&2
      exit 1
    fi
  done
fi


echo "🎉 Download successful"
