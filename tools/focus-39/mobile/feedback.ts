import { AppState, Platform } from 'react-native';
import { createAudioPlayer, setAudioModeAsync, type AudioPlayer } from 'expo-audio';
import * as Haptics from 'expo-haptics';
import * as Notifications from 'expo-notifications';
import type { Preferences, Timer } from './types';

const reminderId = 'focus-39.interval';
const bell = 'bell.wav';
const bellAsset: number = require('../assets/bell.wav');

// Only the timer completes an interval. The OS owns presentation in the background.
Notifications.setNotificationHandler({
  handleNotification: async () => ({
    shouldShowBanner: false,
    shouldShowList: false,
    shouldPlaySound: false,
    shouldSetBadge: false,
  }),
});

function allowed(status: Notifications.NotificationPermissionsStatus): boolean {
  return status.granted || status.ios?.status === Notifications.IosAuthorizationStatus.PROVISIONAL;
}

// Android channel sounds cannot be changed after creation.
async function ensureChannel(sound: boolean) {
  if (Platform.OS !== 'android' || Platform.Version < 26) return;
  return Notifications.setNotificationChannelAsync(sound ? 'interval-bell' : 'interval-silent', {
    name: sound ? 'Timer with bell' : 'Silent timer',
    importance: Notifications.AndroidImportance.DEFAULT,
    sound: sound ? bell : null,
    enableVibrate: false,
    showBadge: false,
  });
}

export async function requestAlerts(): Promise<boolean> {
  try {
    // Create a channel before prompting on Android 13+.
    await ensureChannel(true);
    const status = await Notifications.getPermissionsAsync();
    if (allowed(status) || !status.canAskAgain) return allowed(status);
    return allowed(
      await Notifications.requestPermissionsAsync({
        ios: { allowAlert: true, allowSound: true, allowBadge: false },
        android: {},
      }),
    );
  } catch {
    return false;
  }
}

type Reminder = Pick<Timer, 'deadline' | 'phase'> & Pick<Preferences, 'alerts' | 'sound'>;
let pending: Reminder | undefined;
let syncing: Promise<boolean> | undefined;

async function reconcile({ deadline, phase, alerts, sound }: Reminder): Promise<boolean> {
  if (!alerts || deadline === null || !(deadline > Date.now())) {
    // Never rely on a JS cache: a previous launch may have left a pending request.
    await Notifications.cancelScheduledNotificationAsync(reminderId);
    return true;
  }

  const permitted = allowed(await Notifications.getPermissionsAsync());
  if (pending) return true;
  const channel = permitted ? await ensureChannel(sound) : undefined;
  if (pending) return true;
  const expired = deadline <= Date.now();
  if (expired || !permitted || channel?.importance === Notifications.AndroidImportance.NONE) {
    await Notifications.cancelScheduledNotificationAsync(reminderId);
    return expired;
  }

  // Replace in place. Cancelling first could lose a valid alarm if the app suspends.
  // SDK 58 truncates iOS date triggers to whole seconds. Never ring before expiry.
  const date = Platform.OS === 'ios' ? Math.ceil(deadline / 1000) * 1000 : deadline;
  const focus = phase === 'focus';
  await Notifications.scheduleNotificationAsync({
    identifier: reminderId,
    content: {
      title: focus ? 'Focus complete' : 'Break over',
      body: focus ? 'Take a break ♡' : 'Ready when you are',
      sound: sound ? bell : false,
    },
    trigger: { type: Notifications.SchedulableTriggerInputTypes.DATE, date, channelId: channel?.id },
  });
  return true;
}

async function drain(): Promise<boolean> {
  let success = true;
  while (pending) {
    const next = pending;
    pending = undefined;
    try {
      success = await reconcile(next);
    } catch {
      success = !next.alerts;
    }
  }
  syncing = undefined;
  return success;
}

// All callers in a burst see the result of the newest state, even during native I/O.
export async function syncReminder(timer: Timer): Promise<boolean> {
  pending = {
    deadline: timer.mode === 'running' ? timer.deadline : null,
    phase: timer.phase,
    alerts: timer.prefs.alerts,
    sound: timer.prefs.sound,
  };
  syncing ??= Promise.resolve().then(drain);
  return syncing;
}

let player: AudioPlayer | undefined;

async function ring(): Promise<void> {
  await setAudioModeAsync({ playsInSilentMode: false, interruptionMode: 'mixWithOthers' });
  if (player) await player.seekTo(0);
  else player = createAudioPlayer(bellAsset);
  if (AppState.currentState !== 'background') player.play();
}

export function feedback(kind: 'press' | 'finish', prefs: Preferences): void {
  if (AppState.currentState === 'background') return;
  if (kind === 'press' && prefs.haptics) void Haptics.selectionAsync().catch(() => {});
  if (kind === 'finish' && prefs.sound) void ring().catch(() => {});
}
