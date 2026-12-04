---
title: Development links command
description: Show or change the web links this CLI prints and opens.
---

# Development links command

`xbox dev-links` shows which set of web links this CLI prints in Help, errors, and output, and
`xbox dev-links <mode>` selects one. The CLI ships one set, `release`, whose links point at the
public documentation and issue tracker.

```console
$ xbox dev-links
Links               release
Development links   not in this build
```

A build compiled with a development link set can switch to it:

```console
$ xbox dev-links development
✓ Saved             development            used from now on
Development links   compiled in
```

Selecting a mode takes effect immediately for the links the CLI prints from then on.

## When a build has no development links

The development link set is supplied at build time, so only builds compiled with one can switch to
it. In any other build, selecting `development` is saved but has no effect: the CLI keeps using the
release links, and the command's output says the build has no development links.

## Where the selection is saved

The selected mode is saved in `links.json` in the CLI state directory, beside
[context](context.md)'s saved values. A file that is missing, unreadable, or unparsable reads as no
selection, so the build's default links apply.

## Output

The selection, a row each, goes to stdout; `--output json` and `--output json-compact` write it as
JSON, such as `{"mode":"release","developmentLinks":false}`, and a change adds `"saved": true`.
`--output table` is refused. The command exits `0` when it succeeds, `1` if it fails, and `130`,
with nothing more written, if you press Ctrl+C.
