import type { Action, Phase, Preferences, Scene, Timer } from './types';

const minute = 60_000;
const lastTimestamp = Date.UTC(10000, 0) - 1;
const dailyLimit = 2_880; // Windows allows for a repeated calendar day.
const version = 1;
const scenes: Record<Phase, Scene> = { focus: 3, short: 1, long: 5 };

export const defaults: Preferences = Object.freeze({
  focus: 25,
  short: 5,
  long: 15,
  scene: 0,
  color: 0,
  sound: true,
  haptics: true,
  alerts: false,
  dimArt: true,
  reduceMotion: false,
  sparkles: true,
  startCue: true,
  message: 'Congratulations, you earned a break!',
});

export function sceneFor(t: Timer): Scene {
  return t.prefs.scene || scenes[t.phase];
}

const pad = (n: number) => String(n).padStart(2, '0');

export function formatTime(ms: number): string {
  const seconds = Math.max(0, Math.ceil(ms / 1000));
  return pad(Math.floor(seconds / 60)) + ':' + pad(seconds % 60);
}

function integer(n: unknown, min: number, max: number): n is number {
  return typeof n === 'number' && Number.isInteger(n) && n >= min && n <= max;
}

function localDay(now: number): string {
  const date = new Date(now);
  if (!integer(now, 0, lastTimestamp) || date.getFullYear() > 9999) throw new RangeError('Invalid timestamp');
  return [date.getFullYear(), pad(date.getMonth() + 1), pad(date.getDate())].join('-');
}

export function initial(now: number): Timer {
  const durationMs = defaults.focus * minute;
  return {
    phase: 'focus',
    mode: 'ready',
    durationMs,
    remainingMs: durationMs,
    deadline: null,
    day: localDay(now),
    cans: 0,
    today: 0,
    minutes: 0,
    prefs: { ...defaults },
  };
}

function ready(t: Timer, phase: Phase): Timer {
  const durationMs = t.prefs[phase] * minute;
  return {
    ...t,
    phase,
    mode: 'ready',
    durationMs,
    remainingMs: durationMs,
    deadline: null,
    cans: phase === 'focus' && t.cans === 4 ? 0 : t.cans,
  };
}

function refresh(t: Timer, now: number): Timer {
  const day = localDay(now);
  if (day !== t.day) t = { ...t, day, today: 0, minutes: 0 };
  // Keep expired saves running until step can report the transition to the UI.
  if (t.deadline === null || t.deadline <= now) return t;
  const remainingMs = t.deadline - now;
  // A clock rollback moves the deadline back without restoring elapsed time.
  if (remainingMs > t.remainingMs) return { ...t, deadline: now + t.remainingMs };
  return remainingMs === t.remainingMs ? t : { ...t, remainingMs };
}

export function step(state: Timer, action: Action, now: number): Timer {
  const t = refresh(state, now);
  // Consume the triggering input so a late pause cannot start the next interval.
  if (t.deadline !== null && now >= t.deadline) {
    if (t.phase !== 'focus') return ready(t, 'focus');
    const cans = t.cans + 1;
    const expiredToday = localDay(t.deadline) === t.day;
    return ready(
      {
        ...t,
        cans,
        today: expiredToday ? Math.min(dailyLimit, t.today + 1) : t.today,
        minutes: expiredToday ? Math.min(dailyLimit, t.minutes + t.durationMs / minute) : t.minutes,
      },
      cans === 4 ? 'long' : 'short',
    );
  }

  switch (action.type) {
    case 'tick':
      return t;
    case 'toggle': {
      if (t.mode === 'running') return { ...t, mode: 'paused', deadline: null };
      const deadline = now + t.remainingMs;
      if (deadline > lastTimestamp) throw new RangeError('Invalid deadline');
      return { ...t, mode: 'running', deadline };
    }
    case 'reset':
      return ready(t, t.phase);
    case 'skip':
      return ready(t, t.phase === 'focus' ? 'short' : 'focus');
    case 'select':
      if (!validPhase(action.phase)) throw new RangeError('Invalid phase');
      return action.phase === t.phase ? t : ready(t, action.phase);
    case 'settings': {
      if (!validPrefs(action.prefs)) throw new RangeError('Invalid preferences');
      const changed = { ...t, prefs: { ...action.prefs } };
      return t.mode === 'ready' ? ready(changed, t.phase) : changed;
    }
    default:
      throw new TypeError('Invalid timer action');
  }
}

function record(value: unknown): value is Record<string, unknown> {
  return value !== null && typeof value === 'object' && !Array.isArray(value);
}

function validPhase(p: unknown): p is Phase {
  return p === 'focus' || p === 'short' || p === 'long';
}

function validPrefs(p: unknown): p is Preferences {
  return (
    record(p) &&
    Object.keys(p).length === Object.keys(defaults).length &&
    integer(p.focus, 1, 120) &&
    integer(p.short, 1, 60) &&
    integer(p.long, 1, 60) &&
    integer(p.scene, 0, 5) &&
    integer(p.color, 0, 5) &&
    [p.sound, p.haptics, p.alerts, p.dimArt, p.reduceMotion, p.sparkles, p.startCue].every(
      (flag) => typeof flag === 'boolean',
    ) &&
    typeof p.message === 'string' &&
    p.message.length <= 80 &&
    !/[\x00-\x1f\x7f-\x9f\u2028\u2029]/.test(p.message)
  );
}

function validDay(day: unknown): boolean {
  if (typeof day !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(day) || day.startsWith('0000')) return false;
  const date = new Date(day + 'T00:00:00Z');
  return Number.isFinite(date.getTime()) && date.toISOString().slice(0, 10) === day;
}

function validate(t: unknown): asserts t is Timer {
  if (
    !record(t) ||
    Object.keys(t).length !== 10 ||
    !validPrefs(t.prefs) ||
    !validPhase(t.phase) ||
    !validDay(t.day) ||
    !integer(t.cans, 0, t.phase === 'focus' ? 3 : 4) ||
    !integer(t.today, 0, dailyLimit) ||
    !integer(t.minutes, t.today, Math.min(dailyLimit, 120 * t.today)) ||
    !integer(t.durationMs, minute, (t.phase === 'focus' ? 120 : 60) * minute) ||
    t.durationMs % minute !== 0 ||
    !integer(t.remainingMs, 1, t.durationMs) ||
    (t.mode !== 'running' && t.mode !== 'paused' && t.mode !== 'ready') ||
    (t.mode === 'running' ? !integer(t.deadline, t.remainingMs, lastTimestamp) : t.deadline !== null) ||
    (t.mode === 'ready' && (t.remainingMs !== t.durationMs || t.durationMs !== t.prefs[t.phase] * minute))
  )
    throw new Error('Invalid timer state');
}

export function encode(state: Timer): string {
  validate(state);
  return JSON.stringify({ version, state });
}

export function decode(raw: string, now: number): Timer {
  if (typeof raw !== 'string' || raw.length > 65_536) throw new Error('Invalid timer save');
  const data: unknown = JSON.parse(raw);
  if (!record(data) || data.version !== version) throw new Error('Unsupported timer save version');
  if (Object.keys(data).length !== 2) throw new Error('Invalid timer save');
  validate(data.state);
  return refresh(data.state, now);
}
