import { useCallback, useEffect, useRef, useState } from 'react';
import { AppState, Platform } from 'react-native';
import AsyncStorage from '@react-native-async-storage/async-storage';
import { decode, encode, initial, step } from './timer';
import { feedback, syncReminder } from './feedback';
import type { Action, Timer } from './types';

const key = 'focus39.timer';

export function useTimer() {
  const [timer, render] = useState<Timer>();
  const [finished, setFinished] = useState<Timer>();
  const [unreadable, setUnreadable] = useState(false);
  const [writeError, setWriteError] = useState(false);
  const [alertError, setAlertError] = useState(false);
  const [offerAlerts, offer] = useState(false);
  const [reload, retry] = useState(0);
  const current = useRef<Timer | undefined>(undefined);
  const writes = useRef(Promise.resolve());
  const active = useRef(AppState.currentState !== 'background');
  const timeout = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

  // A single ordered stream of snapshots. No writes on ordinary clock ticks.
  const save = useCallback((value: Timer) => {
    writes.current = writes.current
      .then(() => AsyncStorage.setItem(key, encode(value)))
      .then(
        () => setWriteError(false),
        () => setWriteError(true),
      );
  }, []);

  const dispatch = useCallback(
    function advance(action: Action, restoring = false) {
      const before = current.current;
      if (!before) return;
      const now = Date.now();
      const expired = before.deadline !== null && before.deadline <= now;
      const next = step(before, action, now);
      current.current = next;
      render(next);

      if (expired) {
        setFinished(before);
        if (!restoring) feedback('finish', before.prefs);
      } else if (action.type !== 'tick') {
        feedback('press', next.prefs);
      }

      if (action.type !== 'tick' || before.day !== next.day || before.deadline !== next.deadline) save(next);
      if (next.prefs.alerts || (before.mode === 'running' && next.mode !== 'running')) offer(false);
      if (
        restoring ||
        before.deadline !== next.deadline ||
        before.prefs.alerts !== next.prefs.alerts ||
        before.prefs.sound !== next.prefs.sound
      ) {
        void syncReminder(next).then((ok) => setAlertError(!ok));
      }

      clearTimeout(timeout.current);
      if (active.current) {
        const midnight = new Date(now).setHours(24, 0, 0, 0);
        const wait =
          next.deadline === null
            ? midnight - now
            : Math.min(midnight - now, ((next.remainingMs - 1) % 1000) + 1);
        timeout.current = setTimeout(() => advance({ type: 'tick' }), wait + 5);
      }
    },
    [save],
  );

  useEffect(() => {
    let alive = true;
    setUnreadable(false);
    void AsyncStorage.getItem(key)
      .then((raw) => {
        if (!alive) return;
        const now = Date.now();
        current.current = raw === null ? initial(now) : decode(raw, now);
        offer(raw === null && Platform.OS !== 'web');
        // Persist a deadline corrected by decode after a backward clock change.
        if (raw && current.current.deadline && current.current.deadline > now) save(current.current);
        dispatch({ type: 'tick' }, true);
      })
      .catch(() => {
        if (alive) setUnreadable(true);
      });

    const subscription = AppState.addEventListener('change', (state) => {
      // Control Center leaves the foreground clock running. Returning from
      // background via inactive must still suppress a second completion bell.
      if (state === 'inactive') return;
      const wasActive = active.current;
      active.current = state === 'active';
      if (state === 'active') dispatch({ type: 'tick' }, !wasActive);
      if (!active.current) clearTimeout(timeout.current);
    });
    return () => {
      alive = false;
      clearTimeout(timeout.current);
      subscription.remove();
    };
  }, [dispatch, reload, save]);

  function startFresh() {
    current.current = initial(Date.now());
    setUnreadable(false);
    dispatch({ type: 'reset' }, true);
  }

  return {
    timer,
    dispatch,
    finished,
    dismiss: () => setFinished(undefined),
    offerAlerts,
    hideOffer: () => offer(false),
    unreadable,
    retry: () => retry((i) => i + 1),
    startFresh,
    retrySave: () => current.current && save(current.current),
    writeError,
    alertError,
  };
}
