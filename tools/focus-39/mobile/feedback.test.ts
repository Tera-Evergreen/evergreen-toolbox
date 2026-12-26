import assert from 'node:assert/strict';
import Module from 'node:module';
import test from 'node:test';
import { setImmediate as flushFeedback } from 'node:timers/promises';
import type { AudioMode } from 'expo-audio';
import type { NotificationHandler, NotificationRequestInput } from 'expo-notifications';
import { initial } from './timer';
import type { Timer } from './types';

function running(): Timer {
  const t = initial(Date.now());
  return { ...t, mode: 'running', deadline: Date.now() + 60_000, prefs: { ...t.prefs, alerts: true } };
}

// Load a fresh module for each simulated launch. Restore Node's cache before any awaits.
function launch(os = 'android') {
  const events: string[] = [];
  const modes: Partial<AudioMode>[] = [];
  const requests: NotificationRequestInput[] = [];
  const app = { currentState: 'active' };
  let handler: NotificationHandler | undefined;
  const notifications = {
    AndroidImportance: { DEFAULT: 5, NONE: 2 },
    IosAuthorizationStatus: { PROVISIONAL: 3 },
    SchedulableTriggerInputTypes: { DATE: 'date' },
    setNotificationHandler: (value: NotificationHandler) => {
      handler = value;
    },
    async getPermissionsAsync() {
      return { granted: true, canAskAgain: true };
    },
    async requestPermissionsAsync() {
      events.push('prompt');
      return { granted: true };
    },
    async setNotificationChannelAsync(id: string, options: { sound: string | null }) {
      events.push('channel:' + options.sound);
      return { id, importance: 5 };
    },
    async scheduleNotificationAsync(request: NotificationRequestInput) {
      requests.push(request);
      events.push('schedule');
      return request.identifier;
    },
    async cancelScheduledNotificationAsync(id: string) {
      events.push('cancel:' + id);
    },
  };
  const mocks = {
    'react-native': { Platform: { OS: os, Version: 35 }, AppState: app },
    'expo-notifications': notifications,
    'expo-haptics': {
      async selectionAsync() {
        events.push('tap');
      },
    },
    'expo-audio': {
      async setAudioModeAsync(mode: Partial<AudioMode>) {
        modes.push(mode);
        events.push('mode');
      },
      createAudioPlayer: () => ({
        play() {
          events.push('bell');
        },
        async seekTo(time: number) {
          events.push('seek:' + time);
        },
      }),
    },
    '../assets/bell.wav': 1,
  };
  const path = require.resolve(os === 'web' ? './feedback.web' : './feedback');
  const saved = new Map<string, NodeModule | undefined>([[path, require.cache[path]]]);
  try {
    delete require.cache[path];
    for (const [name, value] of Object.entries(mocks)) {
      const key = require.resolve(name);
      saved.set(key, require.cache[key]);
      require.cache[key] = Object.assign(new Module(key), { loaded: true, exports: value });
    }
    const api: typeof import('./feedback') = require(path);
    return { ...api, events, modes, requests, app, handler, notifications };
  } finally {
    for (const [key, value] of saved) {
      if (value) require.cache[key] = value;
      else delete require.cache[key];
    }
  }
}

test('only the explicit toggle prompts, after Android channel creation', async () => {
  const f = launch();
  f.notifications.getPermissionsAsync = async () => ({ granted: false, canAskAgain: true });
  assert.equal(await f.syncReminder(running()), false);
  assert.equal(f.requests.length, 0);
  assert.equal(await f.requestAlerts(), true);
  assert.deepEqual(f.events, ['cancel:focus-39.interval', 'channel:bell.wav', 'prompt']);
});

test('sound changes replace one pending request and a fresh launch can cancel it', async () => {
  const f = launch();
  const t = running();
  assert.equal(await f.syncReminder(t), true);
  await f.syncReminder({ ...t, phase: 'long', prefs: { ...t.prefs, sound: false } });
  const [first, second] = f.requests;
  assert.equal(first.identifier, second.identifier);
  assert.equal(first.content.sound, 'bell.wav');
  assert.equal(second.content.sound, false);
  assert.equal(second.content.title, 'Break over');
  assert.deepEqual(first.trigger, { type: 'date', date: t.deadline, channelId: 'interval-bell' });
  assert.deepEqual(second.trigger, { type: 'date', date: t.deadline, channelId: 'interval-silent' });
  assert.deepEqual(f.events, ['channel:bell.wav', 'schedule', 'channel:null', 'schedule']);
  const restarted = launch();
  for (const state of [
    initial(Date.now()),
    { ...t, deadline: Date.now() },
    { ...t, mode: 'paused' as const },
  ]) {
    assert.equal(await restarted.syncReminder(state), true);
  }
  assert.deepEqual(restarted.events, Array(3).fill('cancel:' + first.identifier));
});

test('a new deadline during permission lookup supersedes the stale iOS request', async () => {
  const f = launch('ios');
  const started = Promise.withResolvers<void>();
  const release = Promise.withResolvers<void>();
  f.notifications.getPermissionsAsync = async () => {
    started.resolve();
    await release.promise;
    return { granted: true, canAskAgain: true };
  };
  const first = f.syncReminder(running());
  await started.promise;
  const deadline = Math.floor(Date.now() / 1000) * 1000 + 90_123;
  const latest = f.syncReminder({ ...running(), deadline, phase: 'short' });
  release.resolve();
  assert.deepEqual(await Promise.all([first, latest]), [true, true]);
  assert.equal(f.requests.length, 1);
  assert.equal(f.requests[0].content.title, 'Break over');
  assert.deepEqual(f.requests[0].trigger, { type: 'date', date: deadline + 877, channelId: undefined });
});

test('a slow failing schedule cannot overwrite a newer reset or poison the queue', async () => {
  const f = launch('ios');
  const started = Promise.withResolvers<void>();
  const release = Promise.withResolvers<void>();
  const schedule = f.notifications.scheduleNotificationAsync;
  f.notifications.scheduleNotificationAsync = async () => {
    started.resolve();
    await release.promise;
    throw new Error('unavailable');
  };
  const first = f.syncReminder(running());
  await started.promise;
  const next = f.syncReminder(running());
  const reset = f.syncReminder(initial(Date.now()));
  assert.deepEqual(f.events, []);
  release.resolve();
  assert.deepEqual(await Promise.all([first, next, reset]), [true, true, true]);
  assert.deepEqual(f.events, ['cancel:focus-39.interval']);
  assert.equal(await f.syncReminder(running()), false);
  f.notifications.scheduleNotificationAsync = schedule;
  assert.equal(await f.syncReminder(running()), true);
});

test('foreground alerts are suppressed and only enabled cues play', async () => {
  const f = launch('ios');
  assert.ok(f.handler);
  const behavior = await f.handler.handleNotification(
    {} as Parameters<NotificationHandler['handleNotification']>[0],
  );
  assert.ok(Object.values(behavior).every((value) => value === false));
  const { prefs } = running();
  f.feedback('press', { ...prefs, haptics: false });
  f.feedback('finish', { ...prefs, sound: false });
  f.feedback('press', prefs);
  f.feedback('finish', prefs);
  await flushFeedback();
  assert.deepEqual(f.events, ['tap', 'mode', 'bell']);
});

test('native bells mix with music and respect silent mode before playback', async () => {
  for (const os of ['ios', 'android']) {
    const f = launch(os);
    f.feedback('finish', running().prefs);
    assert.deepEqual(f.events, ['mode']);
    assert.deepEqual(f.modes, [{ playsInSilentMode: false, interruptionMode: 'mixWithOthers' }]);
    await flushFeedback();
    assert.deepEqual(f.events, ['mode', 'bell']);
  }
});

test('inactive iOS still gives press feedback and rings on first play and replay', async () => {
  const f = launch('ios');
  const { prefs } = running();
  f.app.currentState = 'inactive';
  f.feedback('press', prefs);
  f.feedback('finish', prefs);
  await flushFeedback();
  f.feedback('finish', prefs);
  await flushFeedback();
  assert.deepEqual(f.events, ['tap', 'mode', 'bell', 'mode', 'seek:0', 'bell']);
});

test('background suppresses new cues and a bell already awaiting audio setup', async () => {
  const f = launch('ios');
  const { prefs } = running();
  f.feedback('finish', prefs);
  f.app.currentState = 'background';
  f.feedback('press', prefs);
  f.feedback('finish', prefs);
  await flushFeedback();
  assert.deepEqual(f.events, ['mode']);
});

test('web cannot enable alerts or schedule a notification', async () => {
  const web = launch('web');
  assert.equal(await web.requestAlerts(), false);
  assert.equal(await web.syncReminder(running()), false);
  assert.equal(await web.syncReminder(initial(Date.now())), true);
  assert.deepEqual(web.events, []);
});
