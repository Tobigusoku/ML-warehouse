"""Run a prepared Unity evaluation job and send its outcome to Discord."""

import argparse
from datetime import datetime
import os
from pathlib import Path
import subprocess
import sys


def modification_time(path: Path) -> int | None:
    try:
        return path.stat().st_mtime_ns
    except FileNotFoundError:
        return None


def unity_editor(project: Path) -> Path:
    version_file = project / 'ProjectSettings/ProjectVersion.txt'
    version = version_file.read_text(encoding='utf-8-sig').splitlines()[0].split(':', 1)[1].strip()
    program_files = Path(os.environ.get('ProgramFiles', 'C:/Program Files'))
    return program_files / 'Unity/Hub/Editor' / version / 'Editor/Unity.exe'


def notify_discord(env_file: Path, title: str, summary: str, succeeded: bool) -> bool:
    try:
        from dotenv import dotenv_values
        import requests
    except ImportError:
        print('Discord通知には requests と python-dotenv が必要です。', file=sys.stderr)
        return False

    webhook = os.environ.get('RL_DISCORD_WEBHOOK') or dotenv_values(env_file).get('RL_DISCORD_WEBHOOK')
    if not webhook:
        print(f'DiscordのWebhook設定を確認できません。設定元 {env_file}', file=sys.stderr)
        return False

    status = '✅ **推論完了**' if succeeded else '⚠️ **推論中断**'
    payload = {'content': f'{status} `{title}`\n{summary}', 'allowed_mentions': {'parse': []}}
    try:
        response = requests.post(webhook, json=payload, timeout=30)
        response.raise_for_status()
    except requests.RequestException as error:
        # Requests exceptions can contain the webhook URL and its credentials.
        status_code = error.response.status_code if error.response is not None else None
        detail = f'（HTTP {status_code}）' if status_code is not None else ''
        print(f'Discord通知の送信に失敗しました{detail}。', file=sys.stderr)
        return False

    print('Discord通知を送信しました。', flush=True)
    return True


def run(job: Path, editor: Path, method: str, title: str, env_file: Path) -> int:
    project = job / 'UnityProject'
    completion = job / 'completed.txt'
    failure = job / 'failure.txt'
    before_completion = modification_time(completion)
    before_failure = modification_time(failure)

    log = job / 'unity.log'
    if log.exists():
        log = job / f'unity_{datetime.now():%Y%m%d_%H%M%S_%f}.log'
    command = [str(editor), '-batchmode', '-nographics', '-projectPath', str(project),
               '-executeMethod', method, '-logFile', str(log)]
    print(f'推論開始 {title} | ログ {log}', flush=True)
    result = subprocess.run(command, cwd=project, check=False)

    after_completion = modification_time(completion)
    after_failure = modification_time(failure)
    new_completion = after_completion is not None and after_completion != before_completion
    new_failure = after_failure is not None and after_failure != before_failure
    completion_text = completion.read_text(encoding='utf-8-sig').strip() if new_completion else ''
    succeeded = result.returncode == 0 and bool(completion_text) and not new_failure
    if succeeded:
        summary = completion_text
    elif new_failure:
        summary = f'評価ジョブが失敗を記録しました。終了コード {result.returncode}。'
    elif result.returncode != 0:
        summary = f'Unityが終了コード {result.returncode} で停止しました。'
    else:
        summary = '今回の評価の完了記録を確認できませんでした。'
    print(summary, flush=True)

    notified = notify_discord(env_file, title, f'{summary}\nログ `{log.name}`', succeeded)
    return (0 if notified else 2) if succeeded else (result.returncode or 1)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('job_dir', type=Path, help='推論ジョブのフォルダ。直下に UnityProject が必要。')
    parser.add_argument('execute_method', help='Unityの -executeMethod に渡すメソッド名。')
    parser.add_argument('--unity', type=Path, help='Unity.exe のパス。省略時は ProjectVersion.txt に従う。')
    parser.add_argument('--title', help='Discordの実験名。省略時はジョブのフォルダ名。')
    parser.add_argument('--discord-env', type=Path, default=Path.home() / 'rl-discord-bot/.env',
                        help='既存の RL_DISCORD_WEBHOOK 設定ファイル。')
    args = parser.parse_args()
    job = args.job_dir.resolve()
    project = job / 'UnityProject'
    if not project.is_dir():
        parser.error(f'Unity作業コピーが見つかりません。{project}')
    try:
        editor = args.unity.resolve() if args.unity else unity_editor(project)
        if not editor.is_file():
            parser.error(f'Unity Editorが見つかりません。{editor}')
        return run(job, editor, args.execute_method, args.title or job.name, args.discord_env.resolve())
    except (OSError, IndexError, ValueError) as error:
        print(f'推論ジョブを実行できませんでした。{error}', file=sys.stderr)
        return 1


if __name__ == '__main__':
    raise SystemExit(main())
