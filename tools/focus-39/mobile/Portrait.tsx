import { useEffect, useMemo, useRef, useState } from 'react';
import { Animated, Image, PanResponder, StyleSheet, Text, View } from 'react-native';
import { LinearGradient } from 'expo-linear-gradient';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { Wave } from './Controls';
import { fonts, themes } from './theme';
import type { Scene } from './types';

type Props = {
  cue: string;
  scene: Scene;
  swipe: (scene: Scene) => void;
  quiet: boolean;
  dim: boolean;
  activity: number;
  side: boolean;
};

export function Portrait({ cue, scene, swipe, quiet, dim, activity, side }: Props) {
  const inset = useSafeAreaInsets();
  const theme = themes[scene];
  const [{ width, height }, measure] = useState({ width: 0, height: 0 });
  const shade = useRef(new Animated.Value(0)).current;
  const opacity = useRef(new Animated.Value(1)).current;
  const [previous, remember] = useState(scene);
  const latest = useRef(swipe);
  latest.current = swipe;
  const pan = useMemo(
    () =>
      PanResponder.create({
        onMoveShouldSetPanResponder: (_, g) => Math.abs(g.dx) > 12 && Math.abs(g.dx) > 1.5 * Math.abs(g.dy),
        onPanResponderRelease: (_, g) => {
          if (Math.abs(g.dx) > 42) latest.current((((scene + (g.dx < 0 ? 0 : 3)) % 5) + 1) as Scene);
        },
      }),
    [scene],
  );

  useEffect(() => {
    shade.setValue(0);
    if (!dim) return;
    const delay = setTimeout(
      () =>
        Animated.timing(shade, {
          toValue: 0.4,
          duration: quiet ? 0 : 420,
          useNativeDriver: true,
        }).start(),
      8000,
    );
    return () => {
      clearTimeout(delay);
      shade.stopAnimation();
    };
  }, [dim, activity, quiet, shade]);

  function reveal() {
    if (scene === previous || quiet) return remember(scene);
    Animated.timing(opacity, { toValue: 1, duration: 360, useNativeDriver: true }).start(({ finished }) => {
      if (finished) remember(scene);
    });
  }

  // Fit by width on phones and follow the eye line as the viewport gets shorter.
  const artWidth = Math.max(width, height / 1.5);
  const artHeight = artWidth * 1.5;
  const frame = (id: Scene) => ({
    width: artWidth,
    height: artHeight,
    left: (width - artWidth) / 2,
    top: Math.max(height - artHeight, Math.min(0, height * 0.49 - artHeight * themes[id].focal)),
  });
  const transitioning = previous !== scene && !quiet;
  return (
    <View
      {...pan.panHandlers}
      onLayout={(e) => measure(e.nativeEvent.layout)}
      style={[s.art, side ? { marginRight: -32 } : { marginBottom: -32 }]}
    >
      {transitioning && <Image source={themes[previous].art} style={[s.image, frame(previous)]} />}
      <Animated.Image
        key={scene}
        source={themes[scene].art}
        fadeDuration={0}
        onLoadStart={() => opacity.setValue(transitioning ? 0 : 1)}
        onLoad={reveal}
        style={[s.image, frame(scene), { opacity: transitioning ? opacity : 1 }]}
      />
      <LinearGradient colors={['#05092080', 'transparent']} style={s.top} pointerEvents="none" />
      <Animated.View
        pointerEvents="none"
        style={[StyleSheet.absoluteFill, { backgroundColor: '#070B17', opacity: shade }]}
      />
      {!!cue && (
        <View
          pointerEvents="none"
          style={[
            s.notice,
            { right: side ? 32 : 0 },
            height < 328 ? { top: inset.top + 6 } : { bottom: side ? inset.bottom + 18 : 46 },
          ]}
        >
          <View
            style={[
              s.cue,
              {
                backgroundColor: theme.panel,
                borderColor: theme.edge,
                paddingVertical: height < 328 ? 7 : 11,
              },
            ]}
          >
            <Wave color={theme.accent} />
            <Text
              accessibilityLiveRegion="polite"
              maxFontSizeMultiplier={1.25}
              style={{ fontFamily: fonts.bold, color: theme.text, fontSize: height < 328 ? 15 : 17 }}
            >
              {cue}
            </Text>
          </View>
        </View>
      )}
    </View>
  );
}
const s = StyleSheet.create({
  art: { flex: 1, overflow: 'hidden', backgroundColor: '#11172C' },
  notice: { position: 'absolute', left: 0, alignItems: 'center' },
  cue: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 10,
    borderRadius: 40,
    borderWidth: 1,
    paddingHorizontal: 20,
  },
  image: { position: 'absolute' },
  top: { position: 'absolute', top: 0, left: 0, right: 0, height: 90 },
});
