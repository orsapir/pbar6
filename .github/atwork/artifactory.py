"""Plays the NuGet repository of a company's Artifactory: python artifactory.py FOLDER-WITH-NUPKG PORT USER TOKEN"""
import base64, json, pathlib, re, sys, zipfile
import xml.etree.ElementTree as xml
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

feed, port, login = pathlib.Path(sys.argv[1]), int(sys.argv[2]), base64.b64encode(f"{sys.argv[3]}:{sys.argv[4]}".encode()).decode()
base = f"http://localhost:{port}/artifactory/api/nuget/v3/nuget-all"
packages = {}
for file in feed.glob("*.nupkg"):
    with zipfile.ZipFile(file) as z:
        spec = xml.fromstring(z.read(next(n for n in z.namelist() if n.endswith(".nuspec") and "/" not in n)))
    space = re.match(r"\{.*\}", spec.tag).group()
    data = spec.find(space + "metadata")
    name, version = data.find(space + "id").text, data.find(space + "version").text
    packages.setdefault(name.lower(), {"name": name, "files": {}})["files"][version] = file
order = lambda version: [int(n) for n in re.findall(r"\d+", version)]


def answer(path):
    if path == "/index.json":
        kinds = {"RegistrationsBaseUrl": "registration/", "RegistrationsBaseUrl/3.4.0": "registration/", "RegistrationsBaseUrl/3.6.0": "registration/", "PackageBaseAddress/3.0.0": "flat/", "SearchQueryService": "query", "SearchQueryService/3.0.0-beta": "query", "SearchQueryService/3.5.0": "query"}
        return {"version": "3.0.0", "resources": [{"@id": f"{base}/{place}", "@type": kind} for kind, place in kinds.items()]}
    found = re.fullmatch(r"/(registration|flat)/([^/]+)/index\.json", path)
    if found and found[2].lower() in packages:
        one = packages[found[2].lower()]
        versions = sorted(one["files"], key=order)
        if found[1] == "flat":
            return {"versions": versions}
        content = lambda v: f"{base}/flat/{one['name'].lower()}/{v.lower()}/{one['name'].lower()}.{v.lower()}.nupkg"
        items = [{"@id": f"{base}/registration/{found[2]}/{v}.json", "packageContent": content(v), "catalogEntry": {"@id": f"{base}/catalog/{v}.json", "id": one["name"], "version": v, "listed": True, "authors": "-", "description": "-", "packageContent": content(v)}} for v in versions]
        return {"count": 1, "items": [{"@id": f"{base}/registration/{found[2]}/index.json#page", "count": len(items), "lower": versions[0], "upper": versions[-1], "items": items}]}
    found = re.fullmatch(r"/flat/([^/]+)/([^/]+)/[^/]+\.nupkg", path)
    if found and found[1].lower() in packages:
        return next((f for v, f in packages[found[1].lower()]["files"].items() if v.lower() == found[2].lower()), None)
    return {"totalHits": 0, "data": []} if path.startswith("/query") else None


class Artifactory(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    def log_message(self, *_): pass
    def do_GET(self):
        if self.headers.get("authorization") != f"Basic {login}":
            self.send_response(401); self.send_header("www-authenticate", 'Basic realm="Artifactory"'); self.send_header("content-length", "0"); self.end_headers(); return
        prefix = "/artifactory/api/nuget/v3/nuget-all"
        found = answer(self.path.split("?")[0][len(prefix):]) if self.path.startswith(prefix) else None
        body = found.read_bytes() if isinstance(found, pathlib.Path) else json.dumps(found or {}).encode()
        self.send_response(404 if found is None else 200); self.send_header("content-type", "application/json" if not isinstance(found, pathlib.Path) else "application/octet-stream"); self.send_header("content-length", str(len(body))); self.end_headers(); self.wfile.write(body)


print("Artifactory has", {one["name"]: sorted(one["files"], key=order) for one in packages.values()}, flush=True)


class Server(ThreadingHTTPServer):
    request_queue_size = 256
    daemon_threads = True


Server(("127.0.0.1", port), Artifactory).serve_forever()
