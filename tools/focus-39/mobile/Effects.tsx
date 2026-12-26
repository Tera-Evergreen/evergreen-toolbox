import { useEffect, useRef } from 'react';
import { Animated, Easing, StyleSheet, Text, View, useWindowDimensions } from 'react-native';
import { fonts, sticker, themes, type Theme } from './theme';
import { defaults } from './timer';
import { Pill } from './Controls';
import type { Preferences } from './types';

export function Burst({ theme, point }: { theme: Theme; point?: { x: number; y: number } }) {
  const progress = useRef(new Animated.Value(0)).current;
  const { width, height } = useWindowDimensions();
  useEffect(() => {
    const animation = Animated.timing(progress, {
      toValue: 1,
      duration: point ? 480 : 2450,
      easing: point ? Easing.out(Easing.quad) : Easing.linear,
      useNativeDriver: true,
    });
    animation.start();
    return () => animation.stop();
  }, [progress, point]);

  const opacity = progress.interpolate({ inputRange: [0, 0.55, 1], outputRange: [1, 1, 0] });
  return (
    <View pointerEvents="none" style={[StyleSheet.absoluteFill, { overflow: 'hidden' }]}>
      {point && (
        <Animated.View
          style={{
            left: point.x - 21,
            top: point.y - 21,
            width: 42,
            height: 42,
            borderRadius: 21,
            borderColor: theme.accent,
            borderWidth: 1.5,
            opacity,
            transform: [{ scale: progress.interpolate({ inputRange: [0, 1], outputRange: [0.2, 1.7] }) }],
          }}
        />
      )}
      {Array.from({ length: point ? 7 : 52 }, (_, i) => {
        const angle = 2 * Math.PI * (i / 7 + 0.04);
        const reach = 32 + (i % 3) * 10;
        const seed = (k: number) => Math.abs(Math.sin((i + 1) * k) * 43758.5453) % 1;
        const x = point ? Math.cos(angle) * reach : (seed(45) - 0.5) * width * 1.24;
        const y = point ? Math.sin(angle) * reach : (0.88 + seed(7) * 0.73) * height;
        const travel = (values: number[]) =>
          progress.interpolate({ inputRange: [0, 0.28, 1], outputRange: values });
        const color = [theme.accent, theme.end, theme.text, theme.accent][i % 4];
        return (
          <Animated.View
            key={i}
            style={{
              position: 'absolute',
              left: (point?.x ?? width / 2) - 6,
              top: (point?.y ?? height * 0.43) - 8,
              opacity,
              transform: [
                { translateX: travel([0, x * 0.75, x]) },
                { translateY: travel([0, point ? y * 0.75 : -height * (0.12 + seed(29) * 0.38), y]) },
                {
                  rotate: progress.interpolate({
                    inputRange: [0, 1],
                    outputRange: [seed(13) * 120 + 'deg', point ? '90deg' : (i % 2 ? 510 : -410) + 'deg'],
                  }),
                },
              ],
            }}
          >
            {point || i % 4 === 0 ? (
              <Text allowFontScaling={false} style={{ color, fontSize: 13 + seed(9) * 5 }}>
                {!point && i % 8 ? '♥' : '✦'}
              </Text>
            ) : (
              <View
                style={{
                  width: 5 + seed(3) * 3,
                  height: 7 + seed(17) * 7,
                  borderRadius: 2,
                  backgroundColor: color,
                }}
              />
            )}
          </Animated.View>
        );
      })}
    </View>
  );
}

interface Props {
  prefs: Preferences;
  theme: Theme;
  preview: boolean;
  quiet: boolean;
  focus: boolean;
  dismiss: () => void;
  start: () => void;
}

export function Celebration({ prefs, theme: t, preview, quiet, focus, dismiss, start }: Props) {
  const lift = useRef(new Animated.Value(0)).current;
  const { height, width } = useWindowDimensions();
  useEffect(() => {
    if (quiet) return;
    const animation = Animated.timing(lift, {
      toValue: 1,
      duration: 900,
      easing: Easing.linear,
      useNativeDriver: true,
    });
    animation.start();
    return () => animation.stop();
  }, [quiet, lift]);

  const size = Math.min(244, height * 0.3, width * 0.6);
  return (
    <View style={{ alignItems: 'center', gap: 22, paddingVertical: 18 }}>
      <Animated.Image
        source={sticker}
        resizeMode="contain"
        style={{
          width: size,
          height: size,
          transform: [
            {
              translateY: lift.interpolate({
                inputRange: [0, 0.19, 0.33, 0.47, 0.62, 0.77, 1],
                outputRange: [6, -18, -20, -4, 3, -4, 0],
              }),
            },
          ],
        }}
      />
      <Text
        accessibilityRole="header"
        style={{
          fontFamily: fonts.bold,
          fontSize: width < 355 ? 24 : 28,
          textAlign: 'center',
          color: t.text,
          maxWidth: 375,
        }}
      >
        {!focus
          ? 'Break over. Ready to focus?'
          : prefs.message === defaults.message
            ? 'Congratulations,\nyou earned a break!'
            : prefs.message}
      </Text>
      <View style={{ gap: 10, width: '100%', maxWidth: 294 }}>
        {!preview && <Pill theme={t} icon="play" label={focus ? 'Start break' : 'Start focus'} tap={start} />}
        <Pill
          theme={t}
          label={preview ? 'Back to settings' : 'Dismiss'}
          tone={preview ? 'primary' : 'quiet'}
          tap={dismiss}
        />
      </View>
    </View>
  );
}
