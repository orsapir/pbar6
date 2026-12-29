"""Stands in for the model. It types the commands of a file into Claude Code, one after the other, and writes down what came back.

    python typist.py COMMANDS.json RESULTS.json PORT
"""
import json, sys
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

commands, results, port = json.load(open(sys.argv[1], encoding="utf-8")), sys.argv[2], int(sys.argv[3])


def read_results(messages):
    found = {}
    for message in messages:
        for part in message["content"] if isinstance(message["content"], list) else []:
            if part.get("type") == "tool_result":
                content = part.get("content")
                found[part["tool_use_id"]] = {"text": content if isinstance(content, str) else "\n".join(c.get("text", "") for c in content or []), "failed": bool(part.get("is_error"))}
    return found


class Model(BaseHTTPRequestHandler):
    def log_message(self, *_): pass
    def do_GET(self): self.reply({"data": []})
    def do_HEAD(self): self.send_response(200); self.end_headers()
    def reply(self, data):
        body = json.dumps(data).encode()
        self.send_response(200); self.send_header("content-type", "application/json"); self.send_header("content-length", str(len(body))); self.end_headers(); self.wfile.write(body)

    def do_POST(self):
        asked = json.loads(self.rfile.read(int(self.headers.get("content-length", 0))) or b"{}")
        if "count_tokens" in self.path: self.reply({"input_tokens": 10}); return
        done = read_results(asked.get("messages", []))
        can_type = any(tool.get("name") == "Bash" for tool in asked.get("tools", []))
        if can_type:
            json.dump([dict(command=command if isinstance(command, str) else f"{command['tool']} {list(command['input'].values())[0]}", **done.get(f"t{n}", {"text": None, "failed": None})) for n, command in enumerate(commands)], open(results, "w", encoding="utf-8"), indent=1)
            json.dump(sorted(tool["name"] for tool in asked["tools"]), open(results + ".tools", "w"))
        next_one = len(done) if can_type and len(done) < len(commands) else None
        self.send_response(200); self.send_header("content-type", "text/event-stream"); self.end_headers()
        self.event("message_start", message={"id": "m", "type": "message", "role": "assistant", "model": "stand-in", "content": [], "stop_reason": None, "stop_sequence": None, "usage": {"input_tokens": 1, "output_tokens": 1}})
        if next_one is None:
            self.event("content_block_start", index=0, content_block={"type": "text", "text": ""})
            self.event("content_block_delta", index=0, delta={"type": "text_delta", "text": "ok"})
        else:
            wanted = commands[next_one]
            name, words = (wanted["tool"], wanted["input"]) if isinstance(wanted, dict) else ("Bash", {"command": wanted, "description": "Next step of the skill", "timeout": 600000})
            self.event("content_block_start", index=0, content_block={"type": "tool_use", "id": f"t{next_one}", "name": name, "input": {}})
            self.event("content_block_delta", index=0, delta={"type": "input_json_delta", "partial_json": json.dumps(words)})
        self.event("content_block_stop", index=0)
        self.event("message_delta", delta={"stop_reason": "end_turn" if next_one is None else "tool_use", "stop_sequence": None}, usage={"output_tokens": 1})
        self.event("message_stop")

    def event(self, kind, **data): self.wfile.write(f"event: {kind}\ndata: {json.dumps(dict(type=kind, **data))}\n\n".encode()); self.wfile.flush()


ThreadingHTTPServer(("127.0.0.1", port), Model).serve_forever()
