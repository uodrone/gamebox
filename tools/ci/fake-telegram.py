"""Фиктивный Telegram Bot API для CI: печатает каждый запрос (путь и тело) и отвечает как настоящий sendMessage."""
import json
from http.server import BaseHTTPRequestHandler, HTTPServer


class FakeTelegram(BaseHTTPRequestHandler):
    RESULT = {"message_id": 1, "date": 0, "chat": {"id": -1001, "type": "group", "title": "ci"}, "text": "ok"}

    def do_POST(self):
        length = int(self.headers.get("content-length", "0"))
        body = self.rfile.read(length).decode("utf-8", "replace")
        print(f"POST {self.path} {body}", flush=True)
        reply = json.dumps({"ok": True, "result": FakeTelegram.RESULT}).encode()
        self.send_response(200)
        self.send_header("content-type", "application/json")
        self.send_header("content-length", str(len(reply)))
        self.end_headers()
        self.wfile.write(reply)

    def log_message(self, *args):
        pass


if __name__ == "__main__":
    HTTPServer(("0.0.0.0", 8080), FakeTelegram).serve_forever()
