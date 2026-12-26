import type { ReactNode } from 'react';
import {
  Image,
  KeyboardAvoidingView,
  Modal,
  Platform,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  View,
  useWindowDimensions,
} from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import Ionicons from '@expo/vector-icons/Ionicons';
import { LinearGradient } from 'expo-linear-gradient';
import { Label, Pill, Round } from './Controls';
import { fonts, scenes, themes, type Theme } from './theme';
import type { Preferences } from './types';

type Props = {
  title?: string;
  theme: Theme;
  quiet: boolean;
  close: () => void;
  children: ReactNode;
  backdrop?: ReactNode;
  settings?: ReactNode;
  full?: boolean;
};

export function Sheet({ title, theme: t, quiet, close, children, backdrop, settings, full }: Props) {
  const inset = useSafeAreaInsets();
  const { width, height } = useWindowDimensions();
  const wide = width >= 580 && width > height && !settings;
  return (
    <Modal
      transparent
      visible
      onRequestClose={close}
      animationType={quiet ? 'none' : 'fade'}
      supportedOrientations={['portrait', 'portrait-upside-down', 'landscape']}
      statusBarTranslucent
      navigationBarTranslucent
    >
      <KeyboardAvoidingView
        behavior={Platform.OS === 'web' ? undefined : 'padding'}
        style={[s.layer, { justifyContent: title ? 'flex-end' : 'center', paddingTop: full ? 0 : inset.top }]}
      >
        <Pressable style={StyleSheet.absoluteFill} accessible={false} onPress={close} />
        <View
          accessibilityViewIsModal
          style={[
            s.box,
            { backgroundColor: full ? t.bg : t.panel },
            title
              ? [s.sheet, wide && { maxWidth: Math.min(800, width - inset.left - inset.right) }]
              : full
                ? s.full
                : s.dialog,
          ]}
        >
          {backdrop}
          {!!title && (
            <View style={s.header}>
              <Label color={t.text}>{title}</Label>
              <Round theme={t} icon="close" label="Close" tap={close} />
            </View>
          )}
          {!!settings && (
            <View
              key="settings"
              style={{
                display: full ? 'none' : 'flex',
                flexShrink: 1,
                paddingHorizontal: 18,
                paddingBottom: Math.max(16, inset.bottom + 8),
              }}
            >
              {settings}
            </View>
          )}
          {(!settings || full) && (
            <ScrollView
              keyboardShouldPersistTaps="handled"
              showsVerticalScrollIndicator={false}
              style={{ flexGrow: full ? 1 : 0 }}
              contentContainerStyle={{
                flexGrow: 1,
                alignItems: 'center',
                justifyContent: 'center',
                paddingHorizontal: title ? 18 : 22,
                paddingTop: title ? 4 : full ? inset.top + 18 : 24,
                paddingBottom: Math.max(22, inset.bottom + 12),
              }}
            >
              <View style={{ width: '100%', maxWidth: wide ? 760 : 480 }}>{children}</View>
            </ScrollView>
          )}
        </View>
      </KeyboardAvoidingView>
    </Modal>
  );
}

export function Picker({
  theme: t,
  selected,
  choose,
}: {
  theme: Theme;
  selected: Preferences['scene'];
  choose: (id: Preferences['scene']) => void;
}) {
  const { width, height } = useWindowDimensions();
  const wide = width >= 580 && width > height;
  return (
    <View style={s.grid}>
      {([0, ...scenes] as const).map((id) => {
        const label = id ? themes[id].name : 'Automatic';
        const on = selected === id;
        return (
          <Pressable
            key={id}
            accessibilityLabel={label}
            accessibilityRole="radio"
            aria-checked={on}
            onPress={() => choose(id)}
            style={({ pressed }) => [
              s.tile,
              wide && { width: '16.4%' },
              { borderColor: on ? t.accent : 'transparent', opacity: pressed ? 0.76 : 1 },
            ]}
          >
            <View style={[s.tileInner, { backgroundColor: t.surface }]}>
              {id ? (
                <Image source={themes[id].art} resizeMode="cover" style={{ width: '100%', height: '100%' }} />
              ) : (
                <Ionicons name="shuffle" size={40} color={t.accent} style={{ marginBottom: 18 }} />
              )}
              {id !== 0 && (
                <LinearGradient
                  colors={['transparent', '#05091AA8', '#05091AF2']}
                  style={{ ...StyleSheet.absoluteFill, top: '41%' }}
                />
              )}
              <Text
                style={[s.tileText, { color: id ? '#fff' : t.text, fontSize: width < 360 || wide ? 12 : 14 }]}
              >
                {label}
              </Text>
              {on && (
                <View style={[s.check, { backgroundColor: t.accent }]}>
                  <Ionicons size={17} name="checkmark" color={t.onAccent} />
                </View>
              )}
            </View>
          </Pressable>
        );
      })}
      <Text style={[s.copy, { width: '100%', color: t.sub }]}>
        Automatic follows the timer. Pick a favorite to keep it.
      </Text>
    </View>
  );
}

export function Confirm({
  theme: t,
  close,
  discard,
}: {
  theme: Theme;
  close: () => void;
  discard: () => void;
}) {
  return (
    <View style={{ gap: 12 }}>
      <Label color={t.text}>Discard this interval?</Label>
      <Text style={[s.copy, { color: t.sub, marginBottom: 8 }]}>
        You’ll lose the time on this interval. Completed sessions stay saved.
      </Text>
      <Pill label="Keep going" theme={t} tap={close} />
      <Pill label="Discard" theme={t} tone="danger" tap={discard} />
    </View>
  );
}

const s = StyleSheet.create({
  layer: { flex: 1, backgroundColor: '#040818AA', alignItems: 'center' },
  box: { overflow: 'hidden', maxHeight: '94%' },
  sheet: { width: '100%', maxWidth: 520, borderTopLeftRadius: 30, borderTopRightRadius: 30 },
  dialog: { width: '90%', maxWidth: 390, borderRadius: 30 },
  full: { width: '100%', height: '100%', maxHeight: '100%' },
  header: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    padding: 12,
    paddingLeft: 20,
  },
  grid: { flexDirection: 'row', flexWrap: 'wrap', justifyContent: 'space-between', rowGap: 10 },
  tile: { width: '32%', aspectRatio: 2 / 3, borderWidth: 2, padding: 2, borderRadius: 21 },
  tileInner: {
    flex: 1,
    borderRadius: 17,
    overflow: 'hidden',
    alignItems: 'center',
    justifyContent: 'center',
  },
  tileText: {
    position: 'absolute',
    bottom: 10,
    left: 3,
    right: 3,
    textAlign: 'center',
    fontFamily: fonts.bold,
  },
  check: { position: 'absolute', top: 6, right: 6, borderRadius: 16, padding: 4 },
  copy: { fontSize: 15, lineHeight: 21, fontFamily: fonts.semi, textAlign: 'center', alignSelf: 'center' },
});
