#!/bin/sh
CFG_FILE="/var/packages/EmbyServer/var/.oppo_restart_cfg"
SAVED_KEY=""
SAVED_PORT="8096"

if [ -f "$CFG_FILE" ]; then
    # parsed, never sourced; only a hexadecimal key and a numeric port are taken
    K=$(sed -n 's/^API_KEY=//p' "$CFG_FILE" | sed -n '1p' | tr -d ' \t\r')
    P=$(sed -n 's/^PORT=//p' "$CFG_FILE" | sed -n '1p' | tr -d ' \t\r')
    case "$K" in ""|*[!0-9a-fA-F]*) ;; *) SAVED_KEY="$K" ;; esac
    case "$P" in ""|*[!0-9]*) ;; *) SAVED_PORT="$P" ;; esac
fi

OUT_TARGET="${SYNOPKG_TEMP_LOGFILE:-/dev/stdout}"

cat <<EOF > "$OUT_TARGET"
[
    {
        "step_title": "Restart Emby Server After Uninstall",
        "items": [
            {
                "type": "textfield",
                "desc": "Emby API Key and Port used to automatically restart Emby Server after uninstalling (clear the API Key field if you prefer to restart manually):",
                "subitems": [
                    {
                        "key": "wizard_uninst_api_key",
                        "desc": "Emby API Key (Optional)",
                        "defaultValue": "${SAVED_KEY}"
                    },
                    {
                        "key": "wizard_uninst_port",
                        "desc": "Emby HTTP Port",
                        "defaultValue": "${SAVED_PORT}"
                    }
                ]
            }
        ]
    }
]
EOF
exit 0
