#!/usr/bin/env bash
# Meshy API kalitini xavfsiz saqlaydi: ~/.config/ovion/meshy_key (faqat sizga o'qiladi).
# Kalit ekranda ko'rinmaydi va hech qayerga yuborilmaydi.
set -euo pipefail
dir="$HOME/.config/ovion"
mkdir -p "$dir"
chmod 700 "$dir"
read -rsp "Meshy API kalitini kiriting (ko'rinmaydi), keyin Enter: " key
echo
if [ -z "$key" ]; then echo "Kalit bo'sh, hech narsa saqlanmadi."; exit 1; fi
umask 077
printf '%s' "$key" > "$dir/meshy_key"
chmod 600 "$dir/meshy_key"
echo "Saqlandi: $dir/meshy_key"
