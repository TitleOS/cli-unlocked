---
title: Telemetry command
description: Show or change the telemetry branch the CLI collects telemetry with.
---

# Telemetry command

`xbox telemetry` shows which telemetry branch this CLI collects with, and `xbox telemetry
<branch>` selects one. A branch names a telemetry behavior; the CLI ships one branch, `removed`,
which collects nothing.

```console
$ xbox telemetry
Branch        removed
Telemetry     disabled
```

To collect telemetry, select another branch. The name is free-form, so it can match the branch of
the repository whose telemetry behavior your build carries:

```console
$ xbox telemetry main
✓ Saved       main                   takes effect from the next run
Telemetry     enabled
```

The selection takes effect from the next command you run: the one that changes it collects under
the selection it was started with.

## Where the selection is saved

The selected branch is saved in `telemetry.json` in the CLI state directory, beside
[context](context.md)'s saved values. A file that is missing, unreadable, or unparsable reads as
`removed`, so a broken selection can never turn telemetry on.

## Other ways to turn telemetry off

`XBOX_TELEMETRY_OPTOUT` and `--disable-telemetry` turn telemetry off whatever branch is selected —
for a session and for one command respectively. See [Telemetry](../telemetry.md#opt-out).

## Output

The selection, a row each, goes to stdout; `--output json` and `--output json-compact` write it as
JSON, such as `{"branch":"removed","telemetry":"disabled"}`, and a change adds `"saved": true`.
`--output table` is refused. The command exits `0` when it succeeds, `1` if it fails, and `130`,
with nothing more written, if you press Ctrl+C.
