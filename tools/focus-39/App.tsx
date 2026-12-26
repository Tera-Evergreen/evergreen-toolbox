import { useEffect, useRef, useState } from 'react';
import { AccessibilityInfo, StyleSheet, Text, View, type GestureResponderEvent } from 'react-native';
import { SafeAreaProvider, useSafeAreaInsets } from 'react-native-safe-area-context';
import { StatusBar } from 'expo-status-bar';
import { useFonts } from 'expo-font';
import Ionicons from '@expo/vector-icons/Ionicons';
import { useTimer } from './mobile/useTimer';
import { phases, themes } from './mobile/theme';
import { sceneFor } from './mobile/timer';
import type { Action, Preferences } from './mobile/types';
import { Pill } from './mobile/Controls';
import { Player } from './mobile/Player';
import { Confirm, Picker, Sheet } from './mobile/Sheets';
import { Settings } from './mobile/Settings';
import { Burst, Celebration } from './mobile/Effects';

type Panel = 'settings' | 'picker' | { pending: Action };

export default function App() {
  return (
    <SafeAreaProvider>
      <Focus />
    </SafeAreaProvider>
  );
}

function Focus() {
  const [loaded, fontError] = useFonts({
    ...Ionicons.font,
    QuicksandBold: require('./assets/fonts/Quicksand-Bold.ttf'),
    QuicksandSemi: require('./assets/fonts/Quicksand-SemiBold.ttf'),
    QuicksandMedium: require('./assets/fonts/Quicksand-Medium.ttf'),
  });
  const {
    timer,
    dispatch,
    finished,
    dismiss,
    unreadable,
    retry,
    startFresh,
    writeError,
    retrySave,
    alertError,
    offerAlerts,
    hideOffer,
  } = useTimer();
  const inset = useSafeAreaInsets();
  const [panel, show] = useState<Panel>();
  const [preview, setPreview] = useState<Preferences>();
  const [systemQuiet, reduce] = useState(false);
  const [point, setPoint] = useState<{ x: number; y: number; id: number }>();
  const [cue, announce] = useState('');
  const [activity, touched] = useState(0);
  const cueTimer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

  useEffect(() => {
    void AccessibilityInfo.isReduceMotionEnabled().then(reduce);
    const listener = AccessibilityInfo.addEventListener('reduceMotionChanged', reduce);
    return () => {
      listener.remove();
      clearTimeout(cueTimer.current);
    };
  }, []);
  useEffect(() => {
    if (!finished) return;
    setPreview(undefined);
    show((current) => (current === 'settings' ? current : undefined));
  }, [finished]);

  useEffect(() => {
    if (panel || finished || !timer?.prefs.sparkles || timer.prefs.reduceMotion || systemQuiet)
      setPoint(undefined);
  }, [panel, finished, timer?.prefs.sparkles, timer?.prefs.reduceMotion, systemQuiet]);

  if (unreadable)
    return (
      <View style={s.error}>
        <Text style={s.errorText}>
          We couldn’t open your saved timer. Starting fresh will replace your saved settings and progress.
        </Text>
        <Pill theme={themes[3]} label="Try again" tap={retry} />
        <Pill theme={themes[3]} label="Start fresh" tone="danger" tap={startFresh} />
      </View>
    );
  if (!timer || (!loaded && !fontError)) return <View style={s.error} />;

  const { prefs, phase, mode } = timer;
  const celebrating = !!(finished || preview);
  const visible = celebrating || !!panel;
  const t = themes[sceneFor(finished ?? timer)];
  const effects = finished?.prefs ?? preview ?? prefs;
  const quiet = effects.reduceMotion || systemQuiet;
  const color = effects.color ? themes[effects.color] : t;
  const focus = !finished || finished.phase === 'focus';
  const save = (next: Preferences) => dispatch({ type: 'settings', prefs: next });

  function touch(e: GestureResponderEvent) {
    touched((i) => i + 1);
    if (!prefs.sparkles || quiet) return;
    const { pageX: x, pageY: y } = e.nativeEvent;
    setPoint({ x, y, id: Date.now() });
  }

  function toggle() {
    clearTimeout(cueTimer.current);
    if (mode !== 'running' && prefs.startCue) {
      announce(phases[phase] + (mode === 'ready' ? ' started' : ' resumed'));
      cueTimer.current = setTimeout(() => announce(''), 1150);
    } else announce('');
    dispatch({ type: 'toggle' });
  }

  function request(action: Action) {
    if (mode === 'ready') dispatch(action);
    else show({ pending: action });
  }

  function close() {
    if (finished) dismiss();
    else if (preview) setPreview(undefined);
    else show(undefined);
  }

  return (
    <View style={s.page} onTouchStart={touch}>
      <StatusBar style={celebrating && t.light ? 'dark' : 'light'} />
      <Player
        cue={!visible && mode === 'running' ? cue : ''}
        timer={timer}
        quiet={quiet}
        activity={activity}
        blocked={visible}
        offerAlerts={offerAlerts && mode === 'running'}
        settings={() => {
          hideOffer();
          show('settings');
        }}
        picker={() => show('picker')}
        sound={() => save({ ...prefs, sound: !prefs.sound })}
        pin={(scene) => save({ ...prefs, scene })}
        toggle={toggle}
        reset={() => request({ type: 'reset' })}
        skip={() => request({ type: 'skip' })}
        select={(next) => {
          if (next !== phase) request({ type: 'select', phase: next });
        }}
      />
      {!visible && (writeError || alertError) && (
        <Text
          style={[s.warning, { top: inset.top + 10 }]}
          accessibilityRole="button"
          onPress={writeError ? retrySave : () => show('settings')}
        >
          {writeError ? 'Couldn’t save. Tap to retry.' : 'Check device reminders in Settings.'}
        </Text>
      )}
      {point && !visible && prefs.sparkles && !quiet && <Burst key={point.id} theme={color} point={point} />}
      {visible && (
        <Sheet
          theme={t}
          quiet={quiet}
          full={celebrating}
          close={close}
          title={
            celebrating
              ? undefined
              : panel === 'settings'
                ? 'Focus 39 · Settings'
                : panel === 'picker'
                  ? 'Choose scene'
                  : undefined
          }
          backdrop={celebrating && !quiet && focus && effects.sparkles ? <Burst theme={color} /> : undefined}
          settings={
            panel === 'settings' && (
              <Settings
                alertError={alertError}
                theme={t}
                prefs={prefs}
                preview={setPreview}
                save={(p) => {
                  save(p);
                  close();
                }}
              />
            )
          }
        >
          {celebrating ? (
            <Celebration
              key={preview ? 'preview' : 'complete'}
              theme={t}
              prefs={effects}
              quiet={quiet}
              focus={focus}
              preview={!finished}
              dismiss={close}
              start={() => {
                dismiss();
                toggle();
              }}
            />
          ) : panel === 'picker' ? (
            <Picker
              theme={t}
              selected={prefs.scene}
              choose={(scene) => {
                save({ ...prefs, scene });
                close();
              }}
            />
          ) : typeof panel === 'object' ? (
            <Confirm
              theme={t}
              close={close}
              discard={() => {
                dispatch(panel.pending);
                close();
              }}
            />
          ) : null}
        </Sheet>
      )}
    </View>
  );
}

const s = StyleSheet.create({
  page: { flex: 1, backgroundColor: '#11172C' },
  error: { backgroundColor: '#11172C', padding: 24, gap: 14, flex: 1, justifyContent: 'center' },
  errorText: { color: '#F2F5FF', fontSize: 17, textAlign: 'center' },
  warning: {
    position: 'absolute',
    alignSelf: 'center',
    color: 'white',
    backgroundColor: '#602340',
    borderRadius: 24,
    padding: 12,
  },
});
