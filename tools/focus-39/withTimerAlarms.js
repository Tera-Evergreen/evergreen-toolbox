const { withAndroidManifest } = require('expo/config-plugins');

// A countdown is the app's core function. Android 12 uses the older permission,
// while Android 13+ uses the dedicated exact-alarm permission for timer apps.
// https://developer.android.com/reference/android/Manifest.permission#USE_EXACT_ALARM
module.exports = function withTimerAlarms(config) {
  return withAndroidManifest(config, (config) => {
    const manifest = config.modResults.manifest;
    const current = manifest['uses-permission'] ?? [];
    const legacy = 'android.permission.SCHEDULE_EXACT_ALARM';
    const modern = 'android.permission.USE_EXACT_ALARM';
    manifest['uses-permission'] = [
      ...current.filter((item) => ![legacy, modern].includes(item.$['android:name'])),
      { $: { 'android:name': legacy, 'android:maxSdkVersion': '32' } },
      { $: { 'android:name': modern } },
    ];
    return config;
  });
};
