#!/bin/sh
# kullanım: ./snap.sh out.png [Sayfa] [Dark|Light] [gecikme] [açılacak dosya/url]
VOC_SNAPSHOT="$(cygpath -w "$1")" VOC_SNAPSHOT_PAGE="$2" VOC_SNAPSHOT_THEME="$3" VOC_SNAPSHOT_DELAY="$4" ./src/VOC/bin/Debug/net10.0-windows/VOC.exe "$5"
