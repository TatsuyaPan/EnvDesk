"""Check macOS stdio and disconnect with a real, unanswered local prompt."""
import json
import os
from pathlib import Path
import select
import subprocess
import sys
import tempfile
import time

with tempfile.TemporaryDirectory() as home:
    env = dict(HOME=home, ZDOTDIR=home, PATH="/usr/bin:/bin", LANG="en_US.UTF-8",
               TMPDIR=os.environ["TMPDIR"], DEMO="private-process-value")
    profile = Path(home, ".zshrc")
    original = "export DEMO=public\n"
    profile.write_text(original)
    command = ["/usr/bin/sandbox-exec", "-p", "(version 1)(allow default)(deny network*)",
               sys.argv[1], "--mcp", "--target", "zsh", "--read", "DEMO",
               "--prompt", "DEMO_TOKEN"]
    process = subprocess.Popen(command, env=env, stdin=subprocess.PIPE,
                               stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
    try:
        def send(method, params, request_id=None):
            data = dict(jsonrpc="2.0", method=method, params=params)
            if request_id is not None:
                data["id"] = request_id
            process.stdin.write(json.dumps(data) + "\n")
            process.stdin.flush()

        def receive(request_id):
            assert select.select([process.stdout], [], [], 10)[0], "MCP timeout"
            line = process.stdout.readline()
            assert "private-process-value" not in line and home not in line
            result = json.loads(line)
            assert result["id"] == request_id
            return result["result"]

        send("initialize", dict(protocolVersion="2025-11-25", capabilities={},
                                clientInfo=dict(name="smoke", version="1")), 1)
        assert "tools" in receive(1)["capabilities"]
        send("notifications/initialized", {})
        send("tools/call", dict(name="env_get", arguments=dict(name="DEMO")), 2)
        assert "public" in receive(2)["content"][0]["text"]
        send("tools/call", dict(name="env_request_secret", arguments=dict(name="DEMO_TOKEN")), 3)
        time.sleep(1)
        send("tools/call", dict(name="env_get", arguments=dict(name="DEMO")), 4)
        assert "busy" in receive(4)["content"][0]["text"]
        process.stdin.close()
        assert process.wait(timeout=5) == 0
        assert profile.read_text() == original
        assert "private-process-value" not in process.stderr.read()
        print("PASS MCP stdio and disconnect during local input")
    finally:
        if process.poll() is None:
            process.kill()
            process.wait()
