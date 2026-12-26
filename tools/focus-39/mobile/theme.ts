import type { Scene, Phase } from './types';

export type Theme = {
  name: string;
  art: number;
  bg: string;
  panel: string;
  text: string;
  sub: string;
  accent: string;
  end: string;
  onAccent: string;
  track: string;
  surface: string;
  edge: string;
  danger: string;
  light: boolean;
  focal: number;
};

export const themes: Record<Scene, Theme> = {
  1: {
    name: 'Lime Cream',
    art: require('../assets/scenes/001-lime.jpg'),
    focal: 0.4,
    light: true,
    bg: '#F7EFD6',
    panel: '#FFFBEA',
    text: '#143F35',
    sub: '#526448',
    accent: '#156548',
    end: '#41722B',
    onAccent: '#FFFFFF',
    track: '#D7DAB2',
    surface: '#EFEED5',
    edge: '#C4CFA5',
    danger: '#A33158',
  },
  2: {
    name: 'Blue Signal',
    art: require('../assets/scenes/002-signal.jpg'),
    focal: 0.38,
    light: false,
    bg: '#061A2A',
    panel: '#11364A',
    text: '#E9F9FF',
    sub: '#AFD3EA',
    accent: '#78E9FF',
    end: '#34C5FF',
    onAccent: '#052535',
    track: '#33586D',
    surface: '#1C465C',
    edge: '#3C7388',
    danger: '#FF9ACA',
  },
  3: {
    name: 'Midnight Soda',
    art: require('../assets/scenes/003-midnight.jpg'),
    focal: 0.32,
    light: false,
    bg: '#0E1224',
    panel: '#191F36',
    text: '#F2F5FF',
    sub: '#B0BAD6',
    accent: '#65F4DF',
    end: '#4DDCFA',
    onAccent: '#072B32',
    track: '#353E5C',
    surface: '#232C48',
    edge: '#384565',
    danger: '#FF97BA',
  },
  4: {
    name: 'Snow Day',
    art: require('../assets/scenes/004-snow.jpg'),
    focal: 0.32,
    light: true,
    bg: '#E1EBFF',
    panel: '#F5F9FF',
    text: '#213659',
    sub: '#495C83',
    accent: '#364EAC',
    end: '#6353B3',
    onAccent: '#FFFFFF',
    track: '#C6D3F3',
    surface: '#E2EBFF',
    edge: '#BDCDEF',
    danger: '#A92150',
  },
  5: {
    name: 'Encore',
    art: require('../assets/scenes/005-encore.jpg'),
    focal: 0.32,
    light: false,
    bg: '#200E28',
    panel: '#371D40',
    text: '#FFF3F7',
    sub: '#DFBEDA',
    accent: '#FF9DB8',
    end: '#FF79A3',
    onAccent: '#350E24',
    track: '#644063',
    surface: '#4C2A51',
    edge: '#744261',
    danger: '#FFB4CC',
  },
};
export const scenes: Scene[] = [1, 2, 3, 4, 5];
export const phases: Record<Phase, string> = { focus: 'Focus', short: 'Short break', long: 'Long break' };
export const fonts = { bold: 'QuicksandBold', semi: 'QuicksandSemi', medium: 'QuicksandMedium' };
export const can = require('../assets/can.png');
export const sticker = require('../assets/cheer.png');
