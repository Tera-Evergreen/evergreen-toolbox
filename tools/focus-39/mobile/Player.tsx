import { Image, Pressable, ScrollView, StyleSheet, Text, View, useWindowDimensions } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import Ionicons from '@expo/vector-icons/Ionicons';
import { can, fonts, phases, scenes, themes, type Theme } from './theme';
import { formatTime, sceneFor } from './timer';
import type { Phase, Scene, Timer } from './types';
import { Pill, Round, Wave } from './Controls';
import { Portrait } from './Portrait';

type Props = {
  cue: string;
  offerAlerts: boolean;
  timer: Timer;
  quiet: boolean;
  activity: number;
  blocked: boolean;
  picker: () => void;
  settings: () => void;
  sound: () => void;
  pin: (id: Scene) => void;
  toggle: () => void;
  reset: () => void;
  skip: () => void;
  select: (phase: Phase) => void;
};

function Clock({
  timer,
  width,
  compact,
  theme: t,
}: {
  timer: Timer;
  width: number;
  compact: boolean;
  theme: Theme;
}) {
  const time = formatTime(timer.remainingMs);
  const size = Math.floor(Math.min(compact ? 88 : 124, width / (time.length === 5 ? 3.06 : 3.74)));
  const progress = 1 - timer.remainingMs / timer.durationMs;
  return (
    <View accessible accessibilityRole="timer" accessibilityLabel={time}>
      <View style={[s.row, { justifyContent: 'center', marginVertical: compact ? 1 : 5 }]}>
        {time.split('').map((digit, i) => (
          <Text
            key={i}
            allowFontScaling={false}
            style={{
              fontFamily: fonts.bold,
              fontSize: size,
              textAlign: 'center',
              color: t.text,
              width: size * (digit === ':' ? 0.3 : 0.68),
              lineHeight: Math.round(size * 1.18),
              includeFontPadding: false,
              transform: [{ translateY: digit === ':' ? -size * 0.09 : 0 }],
            }}
          >
            {digit}
          </Text>
        ))}
      </View>
      <View style={[s.track, { backgroundColor: t.track }]}>
        <View style={[s.fill, { backgroundColor: t.accent, width: `${progress * 100}%` }]} />
        <View style={[s.thumb, { backgroundColor: t.accent, left: `${progress * 100}%` }]} />
      </View>
    </View>
  );
}

export function Player(props: Props) {
  const { timer, activity, quiet } = props;
  const { width, height } = useWindowDimensions();
  const insets = useSafeAreaInsets();
  const scene = sceneFor(timer);
  const t = themes[scene];
  const side = width > height && width >= 580;
  const available = height - insets.bottom - insets.top;
  const compact = side ? available < 480 : available < 700;
  const pad = width < 360 ? 16 : 23;
  const panelWidth = side ? Math.min(width * 0.62, 560, Math.max(362, width * 0.53)) : width;
  const inner = Math.min(panelWidth - pad * 2 - (side ? insets.right : 0), 420);
  const action = timer.mode === 'running' ? 'Pause' : timer.mode === 'paused' ? 'Resume' : 'Start';
  const auto = !timer.prefs.scene;
  const gap = compact ? 10 : 16;

  return (
    <View style={{ flex: 1, flexDirection: side ? 'row' : 'column', backgroundColor: t.bg }}>
      <Portrait
        cue={props.cue}
        scene={scene}
        swipe={props.pin}
        quiet={quiet}
        side={side}
        activity={activity}
        dim={!props.blocked && timer.prefs.dimArt && timer.mode === 'running'}
      />
      <View
        style={[
          s.panel,
          {
            backgroundColor: t.bg,
            width: panelWidth,
            maxHeight: side ? '100%' : '68%',
            borderTopRightRadius: side ? 0 : 32,
            borderBottomLeftRadius: side ? 32 : 0,
          },
        ]}
      >
        <ScrollView
          style={{ flexGrow: side ? 1 : 0 }}
          showsVerticalScrollIndicator={false}
          contentContainerStyle={{
            alignItems: 'center',
            justifyContent: 'center',
            flexGrow: 1,
            paddingTop: (side ? insets.top : 0) + (compact ? 10 : 18),
            paddingRight: side ? insets.right : 0,
            paddingBottom: Math.max(compact ? 12 : 26, insets.bottom + 6),
          }}
        >
          <View style={{ width: inner }}>
            <View style={[s.row, { marginRight: -8, marginBottom: gap }]}>
              <Pressable
                accessibilityRole="button"
                accessibilityLabel="Choose scene"
                accessibilityValue={{ text: t.name + (auto ? ', automatic' : '') }}
                onPress={props.picker}
                style={({ pressed }) => [
                  s.row,
                  { flex: 1, gap: 10, minHeight: 44, opacity: pressed ? 0.72 : 1 },
                ]}
              >
                <Wave color={t.accent} />
                <View style={{ flexShrink: 1, gap: 5 }}>
                  <View style={[s.row, { gap: 4 }]}>
                    <Text
                      maxFontSizeMultiplier={1.25}
                      style={{
                        fontFamily: fonts.bold,
                        color: t.text,
                        fontSize: inner < 305 ? 16 : 18,
                        flexShrink: 1,
                      }}
                    >
                      {t.name}
                    </Text>
                    <Ionicons name="chevron-down" size={15} color={t.sub} />
                    {auto && (
                      <Text
                        allowFontScaling={false}
                        style={[s.tag, { color: t.accent, backgroundColor: t.surface }]}
                      >
                        Auto
                      </Text>
                    )}
                  </View>
                  <View style={[s.row, { gap: 4 }]}>
                    {scenes.map((id) => (
                      <View
                        key={id}
                        style={{
                          borderRadius: 3,
                          height: 5,
                          width: id === scene ? 15 : 5,
                          backgroundColor: id === scene ? t.accent : t.track,
                        }}
                      />
                    ))}
                  </View>
                </View>
              </Pressable>
              <Round
                theme={t}
                icon={timer.prefs.sound ? 'volume-high-outline' : 'volume-mute-outline'}
                label={timer.prefs.sound ? 'Mute' : 'Unmute'}
                tap={props.sound}
              />
              <Round theme={t} icon="settings-outline" label="Settings" tap={props.settings} />
            </View>
            <View style={[s.row, s.modes, { backgroundColor: t.panel }]}>
              {(Object.keys(phases) as Phase[]).map((phase) => {
                const selected = phase === timer.phase;
                return (
                  <Pressable
                    key={phase}
                    accessibilityRole="tab"
                    aria-selected={selected}
                    accessibilityLabel={phases[phase]}
                    onPress={() => props.select(phase)}
                    style={({ pressed }) => [
                      s.mode,
                      {
                        backgroundColor: selected ? t.accent + '28' : pressed ? t.surface : 'transparent',
                        minHeight: compact ? 38 : 41,
                      },
                    ]}
                  >
                    <Text
                      maxFontSizeMultiplier={1.6}
                      style={[
                        s.text,
                        { color: selected ? t.accent : t.sub, fontSize: inner < 310 ? 13 : 15 },
                      ]}
                    >
                      {phases[phase]}
                    </Text>
                  </Pressable>
                );
              })}
            </View>
            <Clock timer={timer} theme={t} width={inner} compact={compact} />
            <View style={[s.row, { gap: inner < 310 ? 10 : 16, marginTop: compact ? 20 : 29 }]}>
              <Round
                label="Reset"
                theme={t}
                icon="refresh-outline"
                size={compact ? 48 : 54}
                tap={props.reset}
              />
              <View style={{ flex: 1 }}>
                <Pill
                  label={action}
                  theme={t}
                  icon={action === 'Pause' ? 'pause' : 'play'}
                  tap={props.toggle}
                  height={compact ? 54 : 64}
                />
              </View>
              <Round
                label="Skip"
                theme={t}
                icon="play-skip-forward-outline"
                size={compact ? 48 : 54}
                tap={props.skip}
              />
            </View>
            <View
              style={[
                s.row,
                {
                  marginTop: compact ? 14 : 24,
                  paddingTop: compact ? 10 : 16,
                  borderTopWidth: 1,
                  borderColor: t.surface,
                  gap: 8,
                  justifyContent: 'space-between',
                  flexWrap: 'wrap',
                },
              ]}
            >
              {props.offerAlerts ? (
                <Pressable
                  accessibilityRole="button"
                  onPress={props.settings}
                  style={[s.row, { width: '100%', justifyContent: 'center', minHeight: 44, gap: 8 }]}
                >
                  <Ionicons name="notifications-outline" size={18} color={t.accent} />
                  <Text style={[s.text, { color: t.accent, flexShrink: 1 }]}>
                    Set a reminder for the lock screen
                  </Text>
                </Pressable>
              ) : (
                <>
                  <View
                    accessible
                    accessibilityLabel={timer.cans + ' of 4 focus sessions'}
                    style={[s.row, { gap: 2 }]}
                  >
                    {[1, 2, 3, 4].map((i) => (
                      <Image
                        key={i}
                        source={can}
                        resizeMode="contain"
                        style={{
                          width: inner < 322 ? 21 : 23,
                          height: 30,
                          opacity: i <= timer.cans ? 1 : 0.56,
                        }}
                      />
                    ))}
                    <Text style={[s.text, { color: t.sub, marginLeft: 4 }]}>{timer.cans}/4</Text>
                  </View>
                  <Text
                    style={[
                      s.text,
                      { color: t.sub, fontFamily: fonts.semi, fontSize: inner < 310 ? 13 : 14 },
                    ]}
                  >
                    {inner < 322 || timer.minutes > 99
                      ? timer.minutes + ' min today'
                      : 'Today  ' +
                        timer.today +
                        (timer.today === 1 ? ' session' : ' sessions') +
                        ' · ' +
                        timer.minutes +
                        ' min'}
                  </Text>
                </>
              )}
            </View>
          </View>
        </ScrollView>
      </View>
    </View>
  );
}

const s = StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center' },
  panel: { borderTopLeftRadius: 32, overflow: 'hidden' },
  tag: {
    fontSize: 11,
    fontFamily: fonts.bold,
    borderRadius: 10,
    paddingVertical: 2,
    paddingHorizontal: 7,
    overflow: 'hidden',
  },
  text: { fontSize: 14, fontFamily: fonts.bold, textAlign: 'center' },
  modes: { borderRadius: 32, padding: 4 },
  mode: { flex: 1, alignItems: 'center', justifyContent: 'center', paddingVertical: 6, borderRadius: 28 },
  track: { height: 5, borderRadius: 3, marginTop: 5, marginHorizontal: 6 },
  fill: { borderRadius: 3, height: 5 },
  thumb: { width: 12, height: 12, borderRadius: 6, position: 'absolute', top: -3.5, marginLeft: -6 },
});
