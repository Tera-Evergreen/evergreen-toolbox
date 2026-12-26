import { registerRootComponent } from 'expo';
import App from './App';

// Keep horizontal artwork swipes from triggering browser history navigation.
if (typeof document !== 'undefined') {
  document.documentElement.style.overscrollBehaviorX = 'none';
  document.documentElement.style.touchAction = 'pan-y pinch-zoom';
}
registerRootComponent(App);
