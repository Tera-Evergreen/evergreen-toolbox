/// <reference types="node" />
import assert from 'node:assert/strict';
import test from 'node:test';
import { decode, defaults, encode, formatTime, initial, sceneFor, step } from './timer';
import type { Action } from './types';

const start = new Date(2026, 11, 25, 10).getTime();
const minute = 60_000;
const toggle = { type: 'toggle' } as const;
const tick = { type: 'tick' } as const;

test('four manually started sessions earn a long break and reset on returning to focus', () => {
  let now = start;
  let t = initial(now);
  assert.equal(sceneFor(t), 3);
  for (let i = 1; i <= 4; i++) {
    t = step(t, toggle, now);
    now += 25 * minute;
    assert.equal(step(t, tick, now - 1).remainingMs, 1);
    t = step(t, tick, now);
    assert.deepEqual(
      [t.mode, t.phase, t.today, t.minutes, t.cans, sceneFor(t)],
      ['ready', i === 4 ? 'long' : 'short', i, 25 * i, i, i === 4 ? 5 : 1],
    );
    assert.deepEqual(step(t, tick, now + minute), t);
    if (i === 4) {
      const short = step(t, { type: 'select', phase: 'short' }, now);
      assert.equal(short.cans, 4);
      assert.equal(step(short, { type: 'select', phase: 'focus' }, now).cans, 0);
    }
    t = step(t, toggle, now);
    now += (i === 4 ? 15 : 5) * minute;
    t = step(t, toggle, now);
    assert.deepEqual([t.phase, t.mode, t.today, t.cans], ['focus', 'ready', i, i % 4]);
  }
});

test('edits preserve running and paused durations, resume uses exact milliseconds', () => {
  const original = Object.freeze(step(initial(start), toggle, start));
  const prefs = { ...defaults, focus: 1, short: 2, scene: 4 as const };
  const running = step(original, { type: 'settings', prefs }, start + 999);
  prefs.focus = 3;
  assert.equal(running.prefs.focus, 1);
  assert.equal(original.prefs.focus, 25);
  assert.equal(sceneFor(running), 4);
  assert.equal(running.deadline, start + 25 * minute);
  const paused = step(step(running, toggle, start + 1234), { type: 'settings', prefs }, start + 2000);
  assert.equal(paused.deadline, null);
  assert.equal(paused.remainingMs, 25 * minute - 1234);
  const later = start + 90 * minute;
  assert.deepEqual(decode(encode(paused), later), paused);
  assert.equal(step(paused, { type: 'reset' }, later).remainingMs, 3 * minute);
  const resumed = step(paused, toggle, later);
  const done = step(resumed, tick, later + paused.remainingMs);
  assert.deepEqual([done.minutes, done.remainingMs], [25, 2 * minute]);
});

test('a saved deadline survives restart and any input at expiry settles exactly once', () => {
  const running = step(initial(start), toggle, start);
  const raw = encode(running);
  const due = start + 25 * minute;
  assert.equal(decode(raw, due - 1).remainingMs, 1);
  const recovered = decode(raw, due + 60 * minute);
  assert.deepEqual(recovered, running);
  const actions: Action[] = [
    tick,
    toggle,
    { type: 'skip' },
    { type: 'reset' },
    { type: 'select', phase: 'long' },
    { type: 'settings', prefs: { ...defaults, short: 12 } },
  ];
  for (const action of actions) {
    for (const now of [due, due + 60 * minute]) {
      const done = step(recovered, action, now);
      assert.deepEqual(
        [done.phase, done.mode, done.today, done.minutes, done.remainingMs, done.deadline],
        ['short', 'ready', 1, 25, 5 * minute, null],
      );
      assert.deepEqual(step(decode(encode(done), now), tick, now + minute), done);
    }
  }
});

test('partial intervals give no credit', () => {
  const running = step(initial(start), toggle, start);
  const active = step(running, { type: 'select', phase: 'focus' }, start + minute);
  assert.equal(active.mode, 'running');
  const skipped = step(active, { type: 'skip' }, start + minute);
  assert.equal(skipped.phase, 'short');
  assert.deepEqual(step(skipped, { type: 'skip' }, start + minute), initial(start));
});

test('rollback during a run preserves progress and the countdown immediately continues', () => {
  const running = step(initial(start), toggle, start);
  const active = step(running, tick, start + 5 * minute);
  const now = start + 4 * minute;
  const adjusted = step(active, tick, now);
  assert.equal(adjusted.remainingMs, 20 * minute);
  assert.equal(adjusted.deadline, now + 20 * minute);
  assert.equal(step(adjusted, tick, now + 1).remainingMs, 20 * minute - 1);
  assert.equal(step(adjusted, tick, now + 20 * minute).today, 1);
});

test('reload after a large rollback reanchors the saved remainder exactly once', () => {
  const running = step(initial(start), toggle, start);
  const saved = step(running, tick, start + 1234);
  const now = start - 60 * minute;
  const restored = decode(encode(saved), now);
  const due = now + saved.remainingMs;
  assert.deepEqual(restored, { ...saved, deadline: due });
  const reloaded = decode(encode(restored), now + minute);
  assert.equal(reloaded.deadline, due);
  assert.equal(reloaded.remainingMs, saved.remainingMs - minute);
  assert.equal(step(reloaded, tick, due).minutes, 25);
});

test('local midnight clears daily totals and keeps the set', () => {
  const late = new Date(2026, 11, 25, 23, 59).getTime();
  const t = { ...initial(late), today: 2, minutes: 50, cans: 2 };
  const tomorrow = late + minute;
  assert.equal(t.day, '2026-12-25');
  assert.deepEqual(decode(encode(t), tomorrow), { ...initial(tomorrow), cans: 2 });
  const done = step(step(t, toggle, late), tick, late + 25 * minute);
  assert.deepEqual([done.day, done.today, done.minutes, done.cans], ['2026-12-26', 1, 25, 3]);
});

test('relaunch the day after expiry awards the fourth can without adding daily totals', () => {
  const late = new Date(2026, 11, 25, 23, 34).getTime();
  const tomorrow = new Date(2026, 11, 26, 0, 1).getTime();
  const running = step({ ...initial(late), today: 3, minutes: 75, cans: 3 }, toggle, late);
  const recovered = decode(encode(running), tomorrow);
  assert.equal(recovered.deadline, running.deadline);
  const done = step(recovered, tick, tomorrow);
  assert.deepEqual(
    [done.day, done.today, done.minutes, done.cans, done.phase, done.mode],
    ['2026-12-26', 0, 0, 4, 'long', 'ready'],
  );
  assert.deepEqual(step(done, tick, tomorrow + minute), done);
});

test('ready duration follows settings and boundary values survive a round trip', () => {
  const prefs = { ...defaults, focus: 120, short: 1, long: 60, message: 'x'.repeat(80) };
  const t = step(initial(start), { type: 'settings', prefs }, start);
  assert.equal(t.remainingMs, 120 * minute);
  assert.deepEqual(decode(encode(t), start), t);
  assert.equal(step(t, { type: 'skip' }, start).remainingMs, minute);
});

test('invalid saves and preferences fail before recovery can mask corruption', () => {
  const t = initial(start);
  for (const raw of ['{', 'null', '[]', '{}', JSON.stringify({ version: 2, state: t })])
    assert.throws(() => decode(raw, start));
  const invalid = (state: unknown) =>
    assert.throws(() => decode(JSON.stringify({ version: 1, state }), start));
  for (const patch of [
    { phase: 'rest' },
    { mode: 'other' },
    { mode: 'running' },
    { deadline: start },
    { mode: 'running', deadline: -1 },
    { mode: 'running', deadline: start + 0.5 },
    { mode: 'running', deadline: Date.UTC(10000, 0) },
    { mode: 'running', deadline: 1 },
    { mode: 'paused', durationMs: 121 * minute },
    { mode: 'paused', phase: 'short', durationMs: 61 * minute },
    { durationMs: minute + 1 },
    { day: '2026-02-29' },
    { day: '2026-1-1' },
    { today: 1 },
    { minutes: 1 },
    { today: 1, minutes: 121 },
    { today: 25, minutes: 2881 },
    { cans: 4 },
    { cans: -1 },
    { remainingMs: 0 },
    { remainingMs: 1 },
    { remainingMs: 26 * minute },
    { prefs: null },
  ])
    invalid({ ...t, ...patch });
  for (const patch of [
    { focus: 0 },
    { focus: 121 },
    { long: 61 },
    { short: 1.5 },
    { sound: undefined },
    { color: -1 },
    { scene: 6 },
    { alerts: 'yes' },
    { message: 'a\nb' },
    { message: 'x'.repeat(81) },
  ]) {
    const prefs = { ...defaults, ...patch };
    invalid({ ...t, prefs });
    assert.throws(() => step(t, { type: 'settings', prefs } as Action, start));
  }
  assert.throws(() => encode({ ...t, mode: 'running' }));
});

test('display rounds up until the last millisecond', () => {
  assert.deepEqual([-1, 0, 1, 59_999, 60_001, 120 * minute].map(formatTime), [
    '00:00',
    '00:00',
    '00:01',
    '01:00',
    '01:01',
    '120:00',
  ]);
});
