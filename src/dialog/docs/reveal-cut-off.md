# Reveal cut-off at high refresh rates

A tester reported that at 144 Hz a paragraph in the dialog sometimes never finishes fading in: its first line shows
and the lines under it stay faded out. Which paragraph it hits varies. At 60 Hz it does not happen. This is the
analysis, the reproduction and the fix ([Fix](#fix)).

## Root cause

`DialogColumnNode.Reveal` adds the paragraph to the column, waits one `SceneTree.ProcessFrame`, and then reads
`control.Size.Y` as the paragraph's height. It hands that height to `reveal.gdshader` once, as the `height`
uniform. The shader's soft edge stops at `reveal * (height + softness)`. If the height read is too small, the tween
still runs `reveal` to 1, the queue moves on, and everything below `height + softness` stays transparent for good.

Waiting one `ProcessFrame` assumes that the column has laid the paragraph out by then. Whether it has depends on
where in Godot's frame the paragraph was added:

1. `AddChild` makes the column call `queue_sort`, which is deferred: it only runs when the message queue is flushed.
2. In Godot 4.7, `Main::iteration` flushes the message queue at the end of each physics tick and once after
   `SceneTree.process`. `SceneTree.process` emits `process_frame` *before* its own flush
   (`scene/main/scene_tree.cpp`: `emit_signal("process_frame")`, then `MessageQueue::flush()`).
3. Input is handled before `Main::iteration`, in `DisplayServer.process_events`. Pressing a choice button
   (`Pick` → `ChoicePicked` → `DialogNode` → bus → story → `LineShown` → `ShowLine`) adds the next paragraph there,
   synchronously.
4. If that frame then runs a physics tick, the tick's flush lays the paragraph out before `process_frame`, and
   the height is right. If it runs **no** physics tick, `process_frame` resumes `Reveal` before any flush. The
   paragraph still has its size from before layout (6 px), and that is what the shader is given.

Physics runs at 60 ticks per second. At 60 Hz nearly every frame runs one tick, so step 4 always takes the good
branch. At 144 Hz only about 60 of 144 frames run a tick. A line added from input is then measured too early
about 58 % of the time, depending on where the press falls between ticks. That is why the paragraph that breaks
varies.

Lines that arrive while the previous line's tween finishes (`LineRevealed` → next `ShowLine`, inside
`process_tweens`) are safe at any refresh rate, because the flush after `SceneTree.process` lays them out before
the next frame. So in practice the paragraph that breaks is the **first one after a choice is picked**. In the
report's screenshot, "In a boardroom on the other end of …" follows a `[Continue]`. The same applies to:
- the first line of a dialogue after a conversation or mission is picked on the map;
- `ShowEnd` and `ShowFailure` reached from a pick;
- anything that reaches the column from a C# `Task` continuation, which Godot runs after the frame's last flush.

As a side effect, `ContentGrew` also carries the reveal time for the stale height, so `DialogScrollNode` glides
for the minimum time to a bottom that has not been laid out yet.

## Reproduction

Before the fix, a first version of `tests/godot/reveal-probe.tscn` drove a copy of the city map's dialog panel through
60 rounds. Each round was a narration line, a speech line, and a `[Continue]` pressed with a real `ui_accept` after a
random wait. It compared the height the reveal measured with the height the paragraph was laid out at. Results with
Godot 4.7 headless, `--fixed-fps`:

| Frame rate | Physics ticks/s | Cut off after Continue (input) | Cut off after LineRevealed (tween) | All cut-offs measured with 0 ticks in between |
| --- | --- | --- | --- | --- |
| 60 | 60 | 0 / 59 | 0 / 60 | — |
| 75 | 60 | 15 / 59 | 0 / 60 | yes |
| 120 | 60 | 22 / 59 | 0 / 60 | yes |
| **144** | **60** | **33 / 59** | 0 / 60 (49 with 0 ticks) | yes |
| 144 | 144 | 0 / 59 | 0 / 60 | — |
| 60 | 30 | 32 / 59 | 0 / 60 | yes |

Every cut-off paragraph measured 6 px where it was laid out at 148 px. Every one was added from input and measured
with no physics tick in between. The controls rule out refresh rate as such: when physics ticks as often as frames
are drawn (144/144) the bug goes away, and when physics ticks less often than frames are drawn at 60 fps (60/30) it
appears. What matters is whether a physics tick, and so a message-queue flush, falls between the press and the next
`process_frame`.

The bus telemetry cannot show this, since no domain event carries a paragraph's height. One thing a tester's
session CSV can confirm: the cut-off paragraph should be the first line after a `StoryChoiceSelectedEvent`
(or a `MapOptionChosenEvent`).

## A second, separate cut-off

The probe's first version, without choices, also found a cut-off that does not depend on refresh rate. When the
text first outgrows the panel, `ScrollContainer` shows its vertical scrollbar, and the column narrows by the
scrollbar's width (396 → 388 px in the probe). Paragraphs that were already revealed re-wrap, and one that gains a
line keeps its old `height` uniform, so its new last line stays faded (111 px measured, 148 px laid out). Whether it
happens depends on the window size and the text. Resizing the window would do the same. The `height` uniform is
measured once and never follows the paragraph's size.

`DialogScrollNode` had the same race. When told the content grew, it read the scroll bar's bottom once. For content
added from input before layout, that bottom was stale, and the view did not scroll at all.

## Fix

Nothing reads the layout at a guessed moment any more. The reveal and the scroll follow the size the paragraph has
in each frame, so it no longer matters when in the frame a line arrives or when the column lays it out.

- `reveal.gdshader` takes `edge`, how far down the sweep has come in pixels, in place of `reveal` and `height`.
- `DialogColumnNode` starts the sweep as soon as a paragraph is its turn. Every frame (`_Process`) it moves the
  edge down by the pace's speed × delta (the reading speed, or the fast-forward speed while the advance is held) and reads the paragraph's `Size.Y` again. The reveal ends once the edge has
  passed that height plus `RevealSoftness`, so a paragraph laid out late only makes the sweep run longer.
- Once revealed, a paragraph loses its reveal material. It is drawn plainly from then on, so wrapping it anew later
  (scroll bar, window size) cannot hide part of it.
- `ContentGrew` is raised when the sweep starts, and again whenever the paragraph's height changes during it, with
  the time the rest still takes.
- `DialogScrollNode` no longer reads the bottom once. Every frame of a glide it moves towards the current bottom,
  covering what is left of the distance in what is left of the time.

Signals, their connections and the tuning settings are unchanged, so the scenes need no changes.

`tests/godot/reveal-probe.tscn` now checks the fix ([tests/godot/README.md](../../../tests/godot/README.md#reveal-cut-off-probe)).
It plays 40 rounds and narrows the panel halfway, so revealed paragraphs wrap anew. Every fourth round, a
three-button choice follows the Continue directly, so content grows from input. It passes at all six frame and
tick rates in the table, synchronously and deferred. To check that the probe catches each part:
- keeping the reveal material after the reveal leaves 40 paragraphs cut off once the panel narrows;
- the old `DialogScrollNode` leaves the view 150 px short of the buttons at 144 fps, though not at 60 fps.
