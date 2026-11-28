"""Loopback-only host for the isolated prototype and its two existing libraries."""
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import unquote, urlsplit
import argparse

ROOT = Path(__file__).resolve().parents[2]

class Handler(SimpleHTTPRequestHandler):
    extensions_map = {**SimpleHTTPRequestHandler.extensions_map, '.mjs': 'text/javascript', '.js': 'text/javascript'}

    def do_GET(self):
        path = unquote(urlsplit(self.path).path)
        if path == '/demo-health':
            self.send_response(200)
            self.send_header('Content-Type', 'application/json')
            self.end_headers()
            self.wfile.write(b'{"demo":"worldgen-city-history","version":1}')
            return
        if path == '/':
            self.send_response(302)
            self.send_header('Location', '/experiments/city-history/')
            self.end_headers()
            return
        target = Path(self.translate_path(path)).resolve()
        allowed = [ROOT / 'experiments/city-history', ROOT / 'node_modules/delaunator', ROOT / 'node_modules/robust-predicates']
        if not any(target.is_relative_to(folder) for folder in allowed):
            self.send_error(404)
            return
        super().do_GET()

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--port', type=int, default=8879)
    args = parser.parse_args()
    server = ThreadingHTTPServer(('127.0.0.1', args.port), partial(Handler, directory=str(ROOT)))
    print(f'City-history demo: http://127.0.0.1:{args.port}/experiments/city-history/', flush=True)
    server.serve_forever()
