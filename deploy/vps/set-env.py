#!/usr/bin/env python3
"""Update keys in /opt/toeicspace-lms/.env from KEY=VALUE lines on stdin. Prints names and last 4 chars only."""
import os, re, sys
path = sys.argv[1] if len(sys.argv) > 1 else "/opt/toeicspace-lms/.env"
allowed = set(os.environ.get("ALLOWED_KEYS", "").split(",")) - {""}
updates = {}
for line in sys.stdin:
    m = re.match(r"^([A-Z][A-Z0-9_]*)=(\S*)$", line.strip())
    if m and (not allowed or m.group(1) in allowed):
        updates[m.group(1)] = m.group(2)
if not updates:
    sys.exit("no KEY=VALUE lines received; .env unchanged")
text = open(path, encoding="utf-8").read()
for k, v in updates.items():
    if re.search(rf"(?m)^{k}=", text):
        text = re.sub(rf"(?m)^{k}=.*$", lambda _: f"{k}={v}", text)
    else:
        text += f"{k}={v}\n"
    print(f"set {k} (...{v[-4:]})" if len(v) > 8 else f"set {k}")
tmp = path + ".tmp"
fd = os.open(tmp, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
with os.fdopen(fd, "w", encoding="utf-8") as f:
    f.write(text)
st = os.stat(path); os.chown(tmp, st.st_uid, st.st_gid); os.replace(tmp, path)
