// Ad network bridge. One build of the game, a thin layer per network for "ready" and the install button.
// __NETWORK__ and __STORE__ are replaced at build time (see build.mjs).
//   mraid      AppLovin, Unity Ads, ironSource, Liftoff/Vungle, Moloco, Chartboost and other MRAID networks
//   google     Google Ads (ExitApi)
//   meta       Meta / Facebook Audience Network (FbPlayableAd)
//   mintegral  Mintegral (gameReady / install / gameEnd)
//   tiktok     TikTok / Pangle (openAppStore)
//   preview    plain browser: the button opens the store link in a new tab
/* global __NETWORK__, __STORE__ */
export const NETWORK = __NETWORK__;
const STORE = __STORE__;

function storeUrl() {
  const ua = navigator.userAgent || '';
  if (/iPhone|iPad|iPod|Macintosh/.test(ua) && 'ontouchend' in document) return STORE.ios || STORE.web;
  if (/Android/.test(ua)) return STORE.android || STORE.web;
  return STORE.web;
}

/** Calls start() once the ad may begin: MRAID ready and on screen, or straight away elsewhere. */
export function whenReady(start) {
  let started = false;
  const go = () => { if (!started) { started = true; start(); } };
  const m = window.mraid;
  if (NETWORK === 'mraid' && m) {
    const viewable = () => {
      if (m.isViewable && !m.isViewable()) {
        const on = (v) => { if (v) { m.removeEventListener('viewableChange', on); go(); } };
        m.addEventListener('viewableChange', on);
      } else go();
    };
    if (m.getState && m.getState() === 'loading') m.addEventListener('ready', viewable);
    else viewable();
    return;
  }
  if (NETWORK === 'mintegral' && window.gameReady) window.gameReady();
  go();
}

/** Calls onChange(true/false) when the ad goes off or back on screen (MRAID viewability or the page being hidden). */
export function onPause(onChange) {
  let mraidHidden = false;
  const update = () => onChange(mraidHidden || document.hidden);
  document.addEventListener('visibilitychange', update);
  const m = window.mraid;
  if (NETWORK === 'mraid' && m) {
    try { m.addEventListener('viewableChange', (v) => { mraidHidden = !v; update(); }); } catch (e) { /* older containers */ }
  }
}

/** The install / play button. */
export function cta() {
  const url = storeUrl();
  try {
    switch (NETWORK) {
      case 'mraid':
        if (window.mraid && window.mraid.open) { window.mraid.open(url); return; }
        break;
      case 'google':
        if (window.ExitApi && window.ExitApi.exit) { window.ExitApi.exit(); return; }
        break;
      case 'meta':
        if (window.FbPlayableAd && window.FbPlayableAd.onCTAClick) { window.FbPlayableAd.onCTAClick(); return; }
        break;
      case 'mintegral':
        if (window.install) { window.install(); return; }
        break;
      case 'tiktok':
        if (window.playableSDK && window.playableSDK.openAppStore) { window.playableSDK.openAppStore(); return; }
        if (window.openAppStore) { window.openAppStore(); return; }
        break;
    }
  } catch (e) { /* fall through to the plain link */ }
  window.open(url, '_blank');
}

/** Tells networks that track it that the playable part is over. */
export function gameEnd() {
  try {
    if (NETWORK === 'mintegral' && window.gameEnd) window.gameEnd();
    if (NETWORK === 'tiktok' && window.playableSDK && window.playableSDK.reportGameEnd) window.playableSDK.reportGameEnd();
  } catch (e) { /* optional */ }
}

// Mintegral calls these on the ad.
if (NETWORK === 'mintegral') {
  window.gameStart = window.gameStart || (() => {});
  window.gameClose = window.gameClose || (() => {});
}
