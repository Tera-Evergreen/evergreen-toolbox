import type { ComponentProps, ReactNode } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import Ionicons from '@expo/vector-icons/Ionicons';
import { LinearGradient } from 'expo-linear-gradient';
import { fonts, type Theme } from './theme';

type Icon = ComponentProps<typeof Ionicons>['name'];
type Button = { label: string; tap: () => void; theme: Theme };

export function Round({ label, tap, icon, theme: t, size = 44 }: Button & { icon: Icon; size?: number }) {
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={label}
      onPress={tap}
      style={({ pressed }) => [
        s.round,
        {
          width: size,
          height: size,
          borderWidth: size > 44 && t.light ? 1 : 0,
          borderColor: t.edge,
          backgroundColor: pressed ? t.track : size > 44 ? t.surface : 'transparent',
        },
        pressed && s.down,
      ]}
    >
      <Ionicons name={icon} size={size > 44 ? 25 : 23} color={size > 44 ? t.text : t.sub} />
    </Pressable>
  );
}

export function Pill({
  label,
  tap,
  icon,
  theme: t,
  tone = 'primary',
  height = 54,
}: Button & { icon?: Icon; tone?: 'primary' | 'danger' | 'quiet'; height?: number }) {
  const primary = tone === 'primary';
  const color = primary ? t.onAccent : tone === 'danger' ? t.danger : t.text;
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={label}
      onPress={tap}
      style={({ pressed }) => [
        s.pill,
        { minHeight: height, backgroundColor: primary ? t.accent : t.surface },
        pressed && s.down,
      ]}
    >
      {primary && (
        <LinearGradient
          style={StyleSheet.absoluteFill}
          colors={[t.accent, t.end]}
          start={{ x: 0, y: 0 }}
          end={{ x: 1, y: 1 }}
        />
      )}
      {icon && <Ionicons name={icon} color={color} size={22} />}
      <Text maxFontSizeMultiplier={1.5} style={[s.label, { color, fontSize: icon ? 19 : 16 }]}>
        {label}
      </Text>
    </Pressable>
  );
}

export function Wave({ color }: { color: string }) {
  return (
    <View style={s.wave}>
      {[10, 19, 26, 16, 8].map((height) => (
        <View key={height} style={{ width: 3, height, backgroundColor: color, borderRadius: 2 }} />
      ))}
    </View>
  );
}

export function Label({ children, color }: { children: ReactNode; color: string }) {
  return <Text style={[s.label, { fontSize: 21, color }]}>{children}</Text>;
}

const s = StyleSheet.create({
  round: { alignItems: 'center', justifyContent: 'center', borderRadius: 99 },
  pill: {
    borderRadius: 99,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    gap: 8,
    overflow: 'hidden',
    paddingVertical: 8,
    paddingHorizontal: 12,
  },
  down: { transform: [{ scale: 0.97 }], opacity: 0.85 },
  label: { fontFamily: fonts.bold, textAlign: 'center', flexShrink: 1 },
  wave: { flexDirection: 'row', alignItems: 'center', gap: 2.4 },
});
