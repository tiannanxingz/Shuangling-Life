"""Black-box checks for the desktop banner, using a disposable local index."""
import datetime
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import tempfile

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

    def check(expected):
        subprocess.run([str(APP), "--task-test"], cwd=td, env=dict(os.environ, CODEX_HOME=td),
                       check=True, timeout=15)
        text = (root / "qa" / "task-test.txt").read_text(encoding="utf-8-sig")
        assert text == expected, (expected, text)

    def event(kind, age=0):
        now = datetime.datetime.now(datetime.timezone.utc)
        at = (now - datetime.timedelta(seconds=age)).isoformat()
        e = {"timestamp": at, "type": "event_msg", "payload": {"type": kind}}
        with log.open("a", encoding="utf8") as out:
            out.write(json.dumps(e, separators=(",", ":")) + "\n")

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
    print("Task status fixtures passed.")
