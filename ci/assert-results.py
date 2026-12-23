"""Green only when SurfaceView crashes on Android before 12L (API 32), and TextureView and newer Android versions don't."""
import pathlib
import re
import sys

api = int(sys.argv[1])
folder = pathlib.Path(f'artifacts/api-{api}')
rows = [line.split('\t') for line in (folder / 'results.tsv').read_text().splitlines()]
problems = []

print(f'### API {api}: `{(folder / "fingerprint.txt").read_text().strip()}`\n')
print('| View type | Run | Result | Crashed thread | Last count |\n| --- | --- | --- | --- | --- |')
for _, view, attempt, outcome, thread, removals in rows:
    print(f'| {view} | {attempt} | {outcome} | {thread} | {removals} |')

for view in ('TextureView', 'SurfaceView'):
    outcomes = [(outcome, thread) for _, row_view, _, outcome, thread, _ in rows if row_view == view]
    if view == 'SurfaceView' and api < 32:
        if not outcomes or outcomes[-1][0] != 'crash' or not outcomes[-1][1].startswith('hwuiTask'):
            problems.append(f'{view}: expected a crash on a hwuiTask thread, got {outcomes}')
    elif outcomes != [('done', '-')] * 3:
        problems.append(f'{view}: expected 3 runs without a crash, got {outcomes}')

for log in sorted(folder.glob('SurfaceView-*.log')):
    frames = re.findall(r'F DEBUG +: +(#\d\d pc .*)', log.read_text(errors='replace'))[:14]
    if frames:
        print(f'\nBacktrace of {log.name}:\n\n```\n' + '\n'.join(frame[:200] for frame in frames) + '\n```')

print('\n' + ('**As expected.**' if not problems else '**Not as expected:** ' + '; '.join(problems)))
sys.exit(1 if problems else 0)
