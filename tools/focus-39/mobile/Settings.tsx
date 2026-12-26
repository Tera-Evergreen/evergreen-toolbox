import { useState } from 'react';
import { LinearGradient } from 'expo-linear-gradient';
import {
  Keyboard,
  Linking,
  Platform,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
} from 'react-native';
import { requestAlerts } from './feedback';
import { themes, type Theme } from './theme';
import { defaults } from './timer';
import type { Phase, Preferences } from './types';

type Props = {
  prefs: Preferences;
  theme: Theme;
  alertError: boolean;
  save: (prefs: Preferences) => void;
  preview: (prefs: Preferences) => void;
};

const durations = [
  ['focus', 'Focus', 120],
  ['short', 'Short break', 60],
  ['long', 'Long break', 60],
] as const;
const colors = ['Theme', 'Green', 'Sky', 'Mint', 'Indigo', 'Rose'];
const colorIds = [0, 1, 2, 3, 4, 5] as const;
type Toggle = 'sound' | 'haptics' | 'alerts' | 'dimArt' | 'reduceMotion' | 'startCue' | 'sparkles';

export function Settings({ prefs, theme: t, save, preview, alertError }: Props) {
  const [tab, setTab] = useState<'Timer' | 'Effects'>('Timer');
  const [draft, setDraft] = useState(prefs);
  const [minutes, setMinutes] = useState({
    focus: String(prefs.focus),
    short: String(prefs.short),
    long: String(prefs.long),
  });
  const [editing, setEditing] = useState<Phase | 'message' | null>(null);
  const [attempted, setAttempted] = useState(false);
  const [permission, setPermission] = useState<'idle' | 'asking' | 'denied'>('idle');
  const asking = permission === 'asking';
  const invalid = durations.filter(([key, , max]) => {
    const value = minutes[key];
    return !/^\d+$/.test(value) || Number(value) < 1 || Number(value) > max;
  });

  function update(patch: Partial<Preferences>) {
    setDraft((current) => ({ ...current, ...patch }));
  }

  async function toggle(key: Toggle) {
    if (key !== 'alerts' || draft.alerts) {
      update({ [key]: !draft[key] });
      return;
    }
    if (asking) return;
    setPermission('asking');
    try {
      if (await requestAlerts()) {
        update({ alerts: true });
        setPermission('idle');
        return;
      }
    } catch {
      // A device without notification support also leaves reminders off.
    }
    setPermission('denied');
  }

  function submit(action: Props['save']) {
    Keyboard.dismiss();
    if (invalid.length) {
      setAttempted(true);
      setTab('Timer');
      return;
    }
    action({
      ...draft,
      focus: Number(minutes.focus),
      short: Number(minutes.short),
      long: Number(minutes.long),
      message: draft.message.trim() || defaults.message,
    });
  }

  function row(key: Toggle, label: string) {
    const checked = draft[key];
    const busy = key === 'alerts' && asking;
    return (
      <Pressable
        accessibilityRole="switch"
        accessibilityLabel={label}
        aria-checked={checked}
        aria-busy={busy}
        disabled={busy}
        onPress={() => toggle(key)}
        style={({ pressed }) => [s.row, (pressed || busy) && s.dim]}
      >
        <Text style={[s.label, { color: t.text }]}>{label}</Text>
        <View style={[s.track, { backgroundColor: checked ? t.accent : t.track }]}>
          <View
            style={[
              s.thumb,
              {
                alignSelf: checked ? 'flex-end' : 'flex-start',
                backgroundColor: checked ? t.onAccent : t.text,
              },
            ]}
          />
        </View>
      </Pressable>
    );
  }

  const field = (key: typeof editing, error = false) => [
    s.field,
    {
      color: t.text,
      backgroundColor: t.surface,
      borderColor: error ? t.danger : editing === key ? t.accent : t.edge,
    },
  ];

  return (
    <View style={{ flexShrink: 1, gap: 12 }}>
      <ScrollView
        keyboardShouldPersistTaps="handled"
        style={{ flexGrow: 0 }}
        contentContainerStyle={s.content}
      >
        <View accessibilityRole="tablist" style={[s.tabs, { backgroundColor: t.surface }]}>
          {(['Timer', 'Effects'] as const).map((name) => {
            const selected = name === tab;
            return (
              <Pressable
                key={name}
                accessibilityRole="tab"
                aria-selected={selected}
                onPress={() => {
                  Keyboard.dismiss();
                  setTab(name);
                }}
                style={({ pressed }) => [s.tab, pressed && s.dim]}
              >
                {selected && <View style={[s.tint, { backgroundColor: t.accent }]} />}
                <Text style={[s.bold, { color: selected ? t.accent : t.sub }]}>{name}</Text>
              </Pressable>
            );
          })}
        </View>

        {tab === 'Timer' ? (
          <>
            <View style={s.group}>
              <View style={s.heading}>
                <Text style={[s.bold, { color: t.text }]}>Minutes</Text>
                <Text style={[s.note, { color: t.sub }]}>Focus 1–120 · Breaks 1–60</Text>
              </View>
              <View style={s.columns}>
                {durations.map(([key, label, max]) => (
                  <View key={key} style={s.duration}>
                    <Text style={[s.caption, { color: t.sub }]}>{label}</Text>
                    <TextInput
                      accessibilityLabel={label + ' minutes'}
                      accessibilityHint={'1 to ' + max}
                      keyboardType="number-pad"
                      returnKeyType="done"
                      selectTextOnFocus
                      value={minutes[key]}
                      selectionColor={t.accent}
                      onFocus={() => setEditing(key)}
                      onBlur={() => setEditing(null)}
                      onChangeText={(value) => setMinutes((current) => ({ ...current, [key]: value }))}
                      style={[field(key, attempted && invalid.some(([id]) => id === key)), s.number]}
                    />
                  </View>
                ))}
              </View>
              {attempted && invalid.length > 0 && (
                <Text accessibilityRole="alert" style={[s.note, { color: t.danger }]}>
                  Enter whole minutes within the ranges above.
                </Text>
              )}
            </View>
            <View style={[s.divider, { borderColor: t.edge }]}>
              {row('sound', 'Sound')}
              {row('haptics', 'Haptics')}
              {row('dimArt', 'Dim artwork after 8 seconds')}
              {Platform.OS !== 'web' && row('alerts', 'Device reminders')}
              {(permission === 'denied' || (alertError && draft.alerts)) && (
                <View>
                  <Text accessibilityRole="alert" style={[s.note, { color: t.danger }]}>
                    Reminders are unavailable. Check that notifications are allowed for Focus 39.
                  </Text>
                  <Pressable
                    accessibilityRole="button"
                    onPress={() => void Linking.openSettings().catch(() => {})}
                    style={s.reset}
                  >
                    <Text style={[s.caption, { color: t.accent }]}>Open device settings</Text>
                  </Pressable>
                </View>
              )}
            </View>
          </>
        ) : (
          <>
            <View>
              {row('reduceMotion', 'Reduce motion')}
              {row('startCue', 'Start banner')}
              {row('sparkles', 'Sparkles')}
            </View>
            <View style={[s.divider, { borderColor: t.edge }]}>
              <View style={s.heading}>
                <Text style={[s.bold, { color: t.text }]}>Effect color</Text>
                <Text style={[s.caption, { color: t.sub }]}>
                  {draft.color === 0 ? 'Follow theme' : colors[draft.color]}
                </Text>
              </View>
              <View accessibilityRole="radiogroup" accessibilityLabel="Effect color" style={s.palette}>
                {colorIds.map((id) => {
                  const checked = draft.color === id;
                  const color = id === 0 ? t : themes[id];
                  return (
                    <Pressable
                      key={id}
                      accessibilityRole="radio"
                      accessibilityLabel={colors[id]}
                      aria-checked={checked}
                      onPress={() => update({ color: id })}
                      style={({ pressed }) => [s.choice, pressed && s.dim]}
                    >
                      {id === 0 ? (
                        <Text
                          style={[
                            s.caption,
                            s.themeChip,
                            {
                              color: checked ? t.onAccent : t.sub,
                              backgroundColor: checked ? t.accent : t.surface,
                            },
                          ]}
                        >
                          Theme
                        </Text>
                      ) : (
                        <View style={[s.ring, { borderColor: checked ? t.text : 'transparent' }]}>
                          <View style={[s.swatch, { backgroundColor: color.accent }]} />
                        </View>
                      )}
                    </Pressable>
                  );
                })}
              </View>
              <View style={s.heading}>
                <Text style={[s.bold, { color: t.text }]}>Completion message</Text>
                <Pressable
                  accessibilityRole="button"
                  accessibilityLabel="Reset completion message"
                  onPress={() => update({ message: defaults.message })}
                  style={({ pressed }) => [s.reset, pressed && s.dim]}
                >
                  <Text style={[s.caption, { color: t.accent }]}>Reset</Text>
                </Pressable>
              </View>
              <TextInput
                accessibilityLabel="Completion message"
                maxLength={80}
                value={draft.message}
                placeholder={defaults.message}
                placeholderTextColor={t.sub}
                selectionColor={t.accent}
                returnKeyType="done"
                onFocus={() => setEditing('message')}
                onBlur={() => setEditing(null)}
                style={field('message')}
                onChangeText={(value) =>
                  update({ message: value.replace(/[\x00-\x1f\x7f-\x9f\u2028\u2029]/g, ' ') })
                }
              />
              <Text style={[s.note, s.count, { color: t.sub }]}>{draft.message.length}/80</Text>
            </View>
          </>
        )}
      </ScrollView>
      <View style={s.columns}>
        {tab === 'Effects' && (
          <Pressable
            accessibilityRole="button"
            accessibilityLabel="Preview celebration"
            onPress={() => submit(preview)}
            style={({ pressed }) => [s.button, { backgroundColor: t.surface }, pressed && s.dim]}
          >
            <Text style={[s.bold, { color: t.accent }]}>Preview</Text>
          </Pressable>
        )}
        <Pressable
          accessibilityRole="button"
          accessibilityLabel="Save settings"
          accessibilityState={{ disabled: asking }}
          disabled={asking}
          onPress={() => submit(save)}
          style={({ pressed }) => [s.button, { backgroundColor: t.accent }, (pressed || asking) && s.dim]}
        >
          <LinearGradient
            pointerEvents="none"
            colors={[t.accent, t.end]}
            start={{ x: 0, y: 0 }}
            end={{ x: 1, y: 0.25 }}
            style={StyleSheet.absoluteFill}
          />
          <Text style={[s.bold, { color: t.onAccent }]}>Save settings</Text>
        </Pressable>
      </View>
    </View>
  );
}

const s = StyleSheet.create({
  content: { gap: 14 },
  group: { gap: 9 },
  tabs: { flexDirection: 'row', padding: 4, borderRadius: 28 },
  tab: { flex: 1, minHeight: 40, alignItems: 'center', justifyContent: 'center' },
  tint: { ...StyleSheet.absoluteFill, opacity: 0.15, borderRadius: 24 },
  bold: { fontFamily: 'QuicksandBold', fontSize: 16, textAlign: 'center' },
  label: { fontFamily: 'QuicksandSemi', fontSize: 16, flex: 1 },
  caption: { fontFamily: 'QuicksandSemi', fontSize: 14, textAlign: 'center' },
  note: { fontFamily: 'QuicksandMedium', fontSize: 13 },
  heading: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    flexWrap: 'wrap',
    columnGap: 6,
  },
  columns: { flexDirection: 'row', flexWrap: 'wrap', gap: 10 },
  duration: { flexGrow: 1, flexBasis: 78, gap: 6, justifyContent: 'flex-end' },
  field: {
    borderRadius: 16,
    borderWidth: 1,
    minHeight: 48,
    paddingHorizontal: 13,
    paddingVertical: 9,
    fontFamily: 'QuicksandSemi',
    fontSize: 16,
  },
  number: { fontFamily: 'QuicksandBold', fontSize: 24, textAlign: 'center', paddingHorizontal: 3 },
  divider: { borderTopWidth: 1, paddingTop: 9 },
  row: { flexDirection: 'row', alignItems: 'center', gap: 12, minHeight: 46, paddingVertical: 6 },
  track: { width: 46, padding: 3, borderRadius: 16 },
  thumb: { width: 20, height: 20, borderRadius: 10 },
  palette: { flexDirection: 'row', justifyContent: 'space-between', flexWrap: 'wrap', marginTop: 5 },
  choice: { minWidth: 44, minHeight: 44, alignItems: 'center', justifyContent: 'center' },
  themeChip: { paddingHorizontal: 6, paddingVertical: 7, borderRadius: 20, overflow: 'hidden' },
  ring: { borderWidth: 2, borderRadius: 20, padding: 3 },
  swatch: { width: 25, height: 25, borderRadius: 13 },
  reset: { minHeight: 44, minWidth: 44, justifyContent: 'center' },
  count: { textAlign: 'right', marginTop: 3 },
  button: {
    flexGrow: 1,
    flexBasis: 124,
    minHeight: 50,
    borderRadius: 28,
    alignItems: 'center',
    justifyContent: 'center',
    padding: 8,
    overflow: 'hidden',
  },
  dim: { opacity: 0.65 },
});
