"""Geliştirme için sahte Xtream Codes sunucusu.

Kullanım: python tools/fake_xtream.py <ornek_medya> [port]
Kullanıcı: demo / demo123. Tüm yayınlar verilen medya dosyasını döndürür (video ya da görsel).
İçerik adları tools/demo-content.json'dan, logo/afişler tools/demo-assets/ klasöründen gelir
(önce: dotnet run --project tools/DemoAssets -- .).
"""
import base64
import json
import os
import sys
import time
import mimetypes
import hashlib
from http.server import ThreadingHTTPServer, BaseHTTPRequestHandler
from urllib.parse import urlparse, parse_qs

VIDEO = sys.argv[1]
PORT = int(sys.argv[2]) if len(sys.argv) > 2 else 8765
USER, PASS = "demo", "demo123"

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, "demo-assets")
with open(os.path.join(HERE, "demo-content.json"), encoding="utf-8") as fh:
    CONTENT = json.load(fh)
BASE = f"http://127.0.0.1:{PORT}"

LIVE_CATS = [(str(i + 1), name) for i, name in enumerate(CONTENT["live"].keys())]
LIVE_NAMES = {str(i + 1): names for i, names in enumerate(CONTENT["live"].values())}
VOD_GENRES = sorted({m[1] for m in CONTENT["movies"]})
SERIES_GENRES = sorted({m[1] for m in CONTENT["series"]})
VOD_CATS = [(str(10 + i), g) for i, g in enumerate(VOD_GENRES)]
SERIES_CATS = [(str(30 + i), g) for i, g in enumerate(SERIES_GENRES)]


# Güncelleme testi: FAKE_RELEASE_FILE ortam değişkeni verilirse sahte bir "en son sürüm" yayınlanır.
RELEASE_FILE = os.environ.get("FAKE_RELEASE_FILE")
RELEASE_TAG = os.environ.get("FAKE_RELEASE_TAG", "v9.9.9")
RELEASE_SHA = None
SLOW = float(os.environ.get("FAKE_SLOW", "0"))
if RELEASE_FILE:
    with open(RELEASE_FILE, "rb") as fh:
        RELEASE_SHA = hashlib.sha256(fh.read()).hexdigest()


def asset(name):
    return f"{BASE}/assets/{name}" if os.path.exists(os.path.join(ASSETS, name)) else ""


def live_streams():
    out, sid = [], 100
    for cid, names in LIVE_NAMES.items():
        for n in names:
            sid += 1
            out.append({"num": sid - 100, "name": n, "stream_type": "live", "stream_id": sid,
                        "stream_icon": asset(f"logo_{sid}.png"), "epg_channel_id": f"ch{sid}", "category_id": cid})
    return out


def vod_streams():
    return [{"num": i, "name": t, "stream_id": 5000 + i, "stream_icon": asset(f"poster_{5000 + i}.png"), "rating": r,
             "category_id": VOD_CATS[VOD_GENRES.index(g)][0], "container_extension": "mp4", "added": "1700000000"}
            for i, (t, g, r, y) in enumerate(CONTENT["movies"])]


def series():
    return [{"num": i, "name": n, "series_id": 7000 + i, "cover": asset(f"poster_{7000 + i}.png"),
             "plot": f"{n}: sırlarla dolu bir hikâye.", "releaseDate": f"{y}-01-01", "rating": str(r),
             "category_id": SERIES_CATS[SERIES_GENRES.index(g)][0]}
            for i, (n, g, r, y) in enumerate(CONTENT["series"])]


def b64(s):
    return base64.b64encode(s.encode("utf-8")).decode()


class H(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def send_json(self, obj):
        data = json.dumps(obj, ensure_ascii=False).encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        u = urlparse(self.path)
        q = {k: v[0] for k, v in parse_qs(u.query).items()}
        if u.path == "/player_api.php":
            if q.get("username") != USER or q.get("password") != PASS:
                return self.send_json({"user_info": {"auth": 0}})
            a = q.get("action")
            if a is None:
                return self.send_json({"user_info": {"username": USER, "auth": 1, "status": "Active",
                                                     "exp_date": str(int(time.time()) + 86400 * 90),
                                                     "active_cons": "0", "max_connections": "2", "is_trial": "0"},
                                       "server_info": {"url": "127.0.0.1", "port": str(PORT)}})
            if a == "get_live_categories":
                return self.send_json([{"category_id": c, "category_name": n, "parent_id": 0} for c, n in LIVE_CATS])
            if a == "get_vod_categories":
                return self.send_json([{"category_id": c, "category_name": n, "parent_id": 0} for c, n in VOD_CATS])
            if a == "get_series_categories":
                return self.send_json([{"category_id": c, "category_name": n, "parent_id": 0} for c, n in SERIES_CATS])
            if a == "get_live_streams":
                return self.send_json(live_streams())
            if a == "get_vod_streams":
                return self.send_json(vod_streams())
            if a == "get_series":
                return self.send_json(series())
            if a == "get_vod_info":
                vid = int(q.get("vod_id", "5000")) - 5000
                t, g, r, y = CONTENT["movies"][vid] if 0 <= vid < len(CONTENT["movies"]) else ("Film", "Macera", 7.5, 2024)
                return self.send_json({"info": {"plot": f"{t}: sınırları zorlayan, nefes kesen bir yolculuk. Geçmişin izleri ile geleceğin umudu arasında kalan bir ekip, her şeyi değiştirecek bir karar vermek zorunda.",
                                                "genre": g, "releasedate": f"{y}-05-01", "rating": str(r), "movie_image": asset(f"poster_{5000 + vid}.png"),
                                                "duration": "01:52:00", "director": "Ayşe Yönetmen", "cast": "Ali Oyuncu, Zeynep Oyuncu"},
                                       "movie_data": {"stream_id": q.get("vod_id"), "container_extension": "mp4"}})
            if a == "get_series_info":
                sid = int(q.get("series_id", "7000"))
                eps = {str(s): [{"id": f"{sid}{s}{e:02d}", "episode_num": e, "title": f"{s}. Sezon {e}. Bölüm",
                                 "container_extension": "mp4", "season": s, "info": {}} for e in range(1, 7)]
                       for s in (1, 2)}
                k = sid - 7000
                n, g, r, y = CONTENT["series"][k] if 0 <= k < len(CONTENT["series"]) else ("Dizi", "Dram", 8.0, 2024)
                return self.send_json({"info": {"name": n, "plot": f"{n}: küçük bir kasabada başlayan, her bölümde yeni bir sırrın açığa çıktığı sürükleyici bir hikâye.",
                                                "genre": g, "releaseDate": f"{y}-01-01", "rating": str(r), "cover": asset(f"poster_{sid}.png")}, "episodes": eps})
            if a == "get_short_epg":
                now = int(time.time()) // 1800 * 1800
                progs = ["Akşam Bülteni", "Gündem Özel", "Belgesel Kuşağı", "Gece Sineması"]
                return self.send_json({"epg_listings": [
                    {"title": b64(progs[i]), "description": b64(progs[i] + " açıklaması"),
                     "start_timestamp": str(now + i * 1800), "stop_timestamp": str(now + (i + 1) * 1800)} for i in range(4)]})
            return self.send_json([])
        if u.path.endswith("/releases/latest") and RELEASE_FILE:
            name = f"VOC-Setup-{RELEASE_TAG.lstrip('v')}.exe"
            return self.send_json({"tag_name": RELEASE_TAG, "draft": False, "prerelease": False,
                                   "body": chr(10).join(["## Yenilikler", "- Yeni güncelleme ekranı", "- Hata düzeltmeleri"]),
                                   "assets": [{"name": name, "size": os.path.getsize(RELEASE_FILE),
                                               "digest": f"sha256:{RELEASE_SHA}",
                                               "browser_download_url": f"{BASE}/dl/{name}"}]})
        if u.path.startswith("/dl/") and RELEASE_FILE:
            return self.send_file(RELEASE_FILE)
        if u.path.startswith("/assets/"):
            name = os.path.basename(u.path)
            path = os.path.join(ASSETS, name)
            if os.path.exists(path):
                return self.send_file(path)
        parts = u.path.strip("/").split("/")
        if len(parts) == 4 and parts[0] in ("live", "movie", "series"):
            if parts[1] != USER or parts[2] != PASS:
                self.send_response(403)
                self.end_headers()
                return
            return self.send_file(VIDEO)
        self.send_response(404)
        self.end_headers()

    def send_file(self, path):
        size = os.path.getsize(path)
        start, end = 0, size - 1
        rng = self.headers.get("Range")
        if rng and rng.startswith("bytes="):
            a, _, b = rng[6:].partition("-")
            start = int(a) if a else 0
            end = int(b) if b else size - 1
            self.send_response(206)
            self.send_header("Content-Range", f"bytes {start}-{end}/{size}")
        else:
            self.send_response(200)
        self.send_header("Content-Type", mimetypes.guess_type(path)[0] or "application/octet-stream")
        self.send_header("Accept-Ranges", "bytes")
        self.send_header("Content-Length", str(end - start + 1))
        self.end_headers()
        with open(path, "rb") as f:
            f.seek(start)
            left = end - start + 1
            try:
                while left > 0:
                    chunk = f.read(min(65536, left))
                    if not chunk:
                        break
                    self.wfile.write(chunk)
                    left -= len(chunk)
                    if SLOW and path == RELEASE_FILE:
                        time.sleep(SLOW)
            except (ConnectionResetError, BrokenPipeError, ConnectionAbortedError):
                pass


if __name__ == "__main__":
    print(f"Sahte Xtream: http://127.0.0.1:{PORT}  kullanıcı {USER} / {PASS}", flush=True)
    ThreadingHTTPServer(("127.0.0.1", PORT), H).serve_forever()
