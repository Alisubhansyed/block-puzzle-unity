#!/usr/bin/env bash
# Upload a file to a Slack channel using Slack's current upload API
# (files.getUploadURLExternal -> upload -> files.completeUploadExternal).
#
# Usage:   ci/slack_upload.sh <file> [comment]
# Env:     SLACK_BOT_TOKEN  (xoxb-..., scopes: files:write, chat:write)
#          SLACK_CHANNEL_ID (C0...; the bot must be a member of the channel)
set -euo pipefail

FILE="${1:?usage: slack_upload.sh <file> [comment]}"
COMMENT="${2:-New build}"
: "${SLACK_BOT_TOKEN:?SLACK_BOT_TOKEN is not set}"
: "${SLACK_CHANNEL_ID:?SLACK_CHANNEL_ID is not set}"

NAME="$(basename "$FILE")"
SIZE="$(stat -c%s "$FILE")"
echo "Uploading $NAME ($SIZE bytes) to Slack..."

# 1) Ask Slack for an upload URL
RESP="$(curl -sS -X POST https://slack.com/api/files.getUploadURLExternal \
  -H "Authorization: Bearer $SLACK_BOT_TOKEN" \
  --data-urlencode "filename=$NAME" \
  --data-urlencode "length=$SIZE")"
if [ "$(echo "$RESP" | jq -r .ok)" != "true" ]; then
  echo "getUploadURLExternal failed: $(echo "$RESP" | jq -r .error)"; exit 1
fi
UPLOAD_URL="$(echo "$RESP" | jq -r .upload_url)"
FILE_ID="$(echo "$RESP" | jq -r .file_id)"

# 2) Send the bytes
curl -sS --fail -X POST "$UPLOAD_URL" -F "file=@$FILE" > /dev/null

# 3) Share it in the channel
BODY="$(jq -n --arg id "$FILE_ID" --arg title "$NAME" --arg ch "$SLACK_CHANNEL_ID" --arg msg "$COMMENT" \
  '{files: [{id: $id, title: $title}], channel_id: $ch, initial_comment: $msg}')"
RESP="$(curl -sS -X POST https://slack.com/api/files.completeUploadExternal \
  -H "Authorization: Bearer $SLACK_BOT_TOKEN" \
  -H "Content-Type: application/json; charset=utf-8" \
  --data "$BODY")"
if [ "$(echo "$RESP" | jq -r .ok)" != "true" ]; then
  echo "completeUploadExternal failed: $(echo "$RESP" | jq -r .error)"; exit 1
fi
echo "Posted $NAME to Slack."
