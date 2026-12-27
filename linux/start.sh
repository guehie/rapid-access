#!/bin/sh
set -eu
cd "$(dirname "$0")"
if [ "$(id -u)" -eq 0 ]; then
    echo '请以普通桌面用户运行，勿使用 sudo。' >&2
    exit 1
fi
python=python3
if [ "${1:-}" = "--setup" ]; then
    python3 -m venv .venv
    .venv/bin/python -m pip install --only-binary=:all: -r requirements.txt
fi
if [ -x .venv/bin/python ]; then
    python=.venv/bin/python
fi
if ! "$python" -c 'import sys; assert sys.version_info >= (3, 10); from PySide6 import QtWidgets' 2>/dev/null; then
    echo '请检查 Python 3.10+ 和 Qt 6。可运行 sh start.sh --setup 在本目录安装依赖。' >&2
    exit 1
fi
exec "$python" rapid_access.py
