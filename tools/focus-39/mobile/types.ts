export type Phase = 'focus' | 'short' | 'long';
export type Mode = 'ready' | 'running' | 'paused';
export type Scene = 1 | 2 | 3 | 4 | 5;
export interface Preferences {
  focus: number;
  short: number;
  long: number;
  scene: 0 | Scene;
  sound: boolean;
  haptics: boolean;
  alerts: boolean;
  dimArt: boolean;
  reduceMotion: boolean;
  sparkles: boolean;
  startCue: boolean;
  color: 0 | Scene;
  message: string;
}
export interface Timer {
  phase: Phase;
  mode: Mode;
  remainingMs: number;
  durationMs: number;
  deadline: number | null;
  cans: number;
  day: string;
  today: number;
  minutes: number;
  prefs: Preferences;
}
export type Action =
  | { type: 'toggle' | 'reset' | 'skip' | 'tick' }
  | { type: 'select'; phase: Phase }
  | { type: 'settings'; prefs: Preferences };
