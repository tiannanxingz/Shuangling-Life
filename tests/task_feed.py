"""Black-box checks for the desktop banner, using a disposable local index."""
import datetime
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time

APP = Path(__file__).resolve().parents[1] / "bin" / "Shuangling-Life.exe"
with tempfile.TemporaryDirectory() as td:
    root = Path(td)
    sessions = root / "sessions"
    sessions.mkdir()
    log = sessions / "rollout-fixture.jsonl"
    with sqlite3.connect(root / "state_5.sqlite") as db:
        db.execute("CREATE TABLE threads(rollout_path, name, archived, source, updated_at)")
        db.execute("INSERT INTO threads VALUES(?,?,0,'vscode',1)", (str(log), "标题测试"))
    db.close()

    def run(flag="--task-test"):
        subprocess.run([str(APP), flag], cwd=td, env=dict(os.environ, CODEX_HOME=td),
                       check=True, timeout=15)
        return (root / "qa" / "task-test.txt").read_text(encoding="utf-8-sig")

    def check(expected):
        text = run()
        assert text == expected, (expected, text)

    def event(kind, age=0, path=log, category="event_msg"):
        now = datetime.datetime.now(datetime.timezone.utc)
        at = (now - datetime.timedelta(seconds=age)).isoformat()
        e = {"timestamp": at, "ordinal": 23, "type": category, "payload": {"type": kind}}
        with path.open("a", encoding="utf8") as out:
            out.write(json.dumps(e, separators=(",", ":")) + "\n")

    check("offline")
    log.touch()
    check("idle")
    for event_name, state in [("task_started","进行中"), ("request_user_input","等待回应"),
                              ("user_input_response","进行中"), ("task_complete","已完成"),
                              ("turn_aborted","已中断"), ("task_failed","失败")]:
        event(event_name)
        event("agent_message")
        check(state + " / length 4")
    event("task_complete", 60)
    check("idle")
    event("task_started")
    with log.open("ab") as out:
        out.write(b'{"type":"other","data":"' + b'x'*150000 + b'"}\n')
    check("进行中 / length 4")
    event("task_started", 1300)
    check("idle")
    # A Windows writer can keep mtime far behind the event stream.
    event("custom_tool_call", 2, category="response_item")
    stale = time.time() - 6 * 3600
    os.utime(log, (stale, stale))
    check("进行中 / length 4")
    other = sessions / "rollout-extra.jsonl"
    with sqlite3.connect(root / "state_5.sqlite") as db:
        db.execute("INSERT INTO threads VALUES(?,?,0,'vscode',2)", (str(other), "另一项"))
    db.close()
    event("task_started", 128, other)
    event("request_user_input", 86, other)
    result = run("--tasks-test").splitlines()
    assert len(result) == 2 and result[0].startswith("等待回应 / length 3 / 02:"), result
    assert result[1].startswith("进行中 / length 4 / 21:") and result[1].endswith("调用工具"), result
    event("user_input_response", 1, other)
    event("custom_tool_call_output", path=other, category="response_item")
    assert run("--tasks-test").startswith("进行中 / length 3 / 02:"), "timer should continue after user input"
    event("task_complete", path=other)
    check("进行中 / length 4")
    event("task_complete")
    check("已完成 / length 4")
    print("Task status fixtures passed.")
