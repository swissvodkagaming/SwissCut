"""SwissCut stdio SDK. One process per workspace, no Python dependencies."""
import base64
import json
import os
from pathlib import Path
import shutil
import subprocess
import time


class SwissCut:
    def __init__(self, root, permissions="read", executable=None):
        binary = "SwissCut.Cli.exe" if os.name == "nt" else "SwissCut.Cli"
        exe = executable or os.getenv("SWISSCUT_CLI") or shutil.which(binary) or Path(__file__).with_name(binary)
        if not Path(exe).is_file() and (Path(__file__).parents[2] / binary).is_file():
            exe = Path(__file__).parents[2] / binary
        self.server = subprocess.Popen([exe, "mcp", Path(root).resolve(), permissions],
                                       stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                       encoding="utf-8", text=True)
        self.counter = 0
        self.rpc("initialize", protocolVersion="2025-06-18", capabilities={},
                 clientInfo={"name": "SwissCut Python", "version": "0.2"})
        self.send({"method": "notifications/initialized"})

    def send(self, request):
        self.server.stdin.write(json.dumps({"jsonrpc": "2.0", **request}) + "\n")
        self.server.stdin.flush()

    def rpc(self, method, **params):
        self.counter += 1
        self.send(dict(method=method, id=self.counter, params=params))
        line = self.server.stdout.readline()
        if not line:
            raise RuntimeError("SwissCut closed the connection")
        reply = json.loads(line)
        if "error" in reply:
            raise RuntimeError(reply["error"]["message"])
        return reply["result"]

    def cancel_current(self):
        """Interrupt a pending tool call from the UI thread."""
        self.send({"method": "notifications/cancelled", "params": {"requestId": self.counter}})

    def tools(self):
        return self.rpc("tools/list")["tools"]

    def call(self, tool, **args):
        result = self.rpc("tools/call", name=tool, arguments=args)
        if result.get("isError"):
            raise ValueError(result["content"][0]["text"])
        if tool in ("frames", "frame"):
            return [base64.b64decode(x["data"]) for x in result["content"] if x["type"] == "image"]
        return result["structuredContent"]["data"]

    def export(self, path, **options):
        job = self.call("render", path=str(path), **options)
        while job["state"] == "rendering":
            time.sleep(.15)
            job = self.call("job", job=job["job"])
        if job["state"] != "complete":
            raise RuntimeError(job["error"] or job["state"])
        return job["metadata"]

    def __enter__(self):
        return self

    def __exit__(self, *_):
        self.server.stdin.close()
        self.server.wait(timeout=30)
        self.server.stdout.close()
