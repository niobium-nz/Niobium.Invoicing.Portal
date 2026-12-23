#!/usr/bin/env python3
"""Loopback-only static Release artifact server, with SPA route fallback and raw Brotli files."""
import argparse
import functools
import http.server
from pathlib import Path
from urllib.parse import urlsplit

class Handler(http.server.SimpleHTTPRequestHandler):
    protocol_version = 'HTTP/1.1'

    def do_GET(self):
        if not Path(self.translate_path(self.path)).exists() and '.' not in urlsplit(self.path).path.split('/')[-1]:
            self.path = '/index.html'
        super().do_GET()

    def log_message(self, *args):
        pass

class Server(http.server.ThreadingHTTPServer):
    request_queue_size = 256

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('wwwroot', type=Path)
    parser.add_argument('--port', type=int, default=8765)
    args = parser.parse_args()
    if not (args.wwwroot / 'index.html').is_file():
        raise SystemExit('Choose the exact published wwwroot, not project source.')
    server = Server(('127.0.0.1', args.port), functools.partial(Handler, directory=str(args.wwwroot.resolve())))
    print(f'http://127.0.0.1:{server.server_port}', flush=True)
    server.serve_forever()
