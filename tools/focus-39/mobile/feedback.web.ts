import { createAudioPlayer, type AudioPlayer } from 'expo-audio';
import type { Preferences, Timer } from './types';

export async function requestAlerts(): Promise<boolean> {
  return false;
}

export async function syncReminder(timer: Timer): Promise<boolean> {
  return !timer.prefs.alerts;
}

let player: AudioPlayer | undefined;

async function ring(): Promise<void> {
  if (player) await player.seekTo(0);
  else player = createAudioPlayer(require('../assets/bell.wav'));
  player.play();
}

export function feedback(kind: 'press' | 'finish', prefs: Preferences): void {
  if (kind === 'finish' && prefs.sound && typeof document !== 'undefined' && !document.hidden) {
    void ring().catch(() => {});
  }
}
