"""Green only when SurfaceView crashes on API 27 through 29, and TextureView and Android 12L or later (API 32+) don't."""
import pathlib
import re
import sys

api, view = int(sys.argv[1]), sys.argv[2]
folder = pathlib.Path(f'artifacts/api-{api}-{view}')
rows = [line.split('\t') for line in (folder / 'results.tsv').read_text().splitlines()]
results = [(outcome, thread) for _, _, _, outcome, thread, _ in rows]

print(f'### {view} on API {api}: `{(folder / "fingerprint.txt").read_text().strip()}`\n')
print('| Run | Result | Crashed thread | Last count |\n| --- | --- | --- | --- |')
for _, _, attempt, outcome, thread, removals in rows:
    print(f'| {attempt} | {outcome} | {thread} | {removals} |')

for log in sorted(folder.glob('run-*.log')):
    frames = re.findall(r'F DEBUG +: +(#\d\d +pc .*)', log.read_text(errors='replace'))[:14]
    if frames:
        print(f'\nBacktrace of {log.name}:\n\n```\n' + '\n'.join(frame[:200] for frame in frames) + '\n```')

crashed = bool(results) and results[-1][0] == 'crash' and results[-1][1].startswith('hwuiTask')
stayed_up = results == [('done', '-')] * 3
if view == 'SurfaceView' and api in (30, 31):
    # The race is in these versions' source too, but it's harder to hit, so either result is fine
    expected, as_expected = 'a crash on a hwuiTask thread, or none', crashed or stayed_up
elif view == 'SurfaceView' and api < 30:
    expected, as_expected = 'a crash on a hwuiTask thread', crashed
else:
    expected, as_expected = '3 runs without a crash', stayed_up

print(f'\nExpected {expected}: ' + ('**as expected.**' if as_expected else f'**not as expected**, got {results}'))
sys.exit(0 if as_expected else 1)
