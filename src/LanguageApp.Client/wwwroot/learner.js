// The few browser features Blazor cannot reach by itself.
const synth = window.speechSynthesis;
const voiceFor = lang => synth?.getVoices().find(v => (lang === 'zh' ? /^(zh[-_](CN|Hans)|cmn)/i : new RegExp('^' + lang, 'i')).test(v.lang));

export function start(app) {
  synth?.addEventListener?.('voiceschanged', () => app.invokeMethodAsync('VoicesChanged'));
  document.addEventListener('visibilitychange', () => { if (!document.hidden) app.invokeMethodAsync('CameBack'); });
  // A button with data-key="x" is pressed by the x key.
  addEventListener('keydown', e => {
    if (e.ctrlKey || e.metaKey || e.altKey || e.repeat || document.querySelector('dialog[open]') || /INPUT|SELECT|TEXTAREA/.test(e.target.tagName)) return;
    if (e.key === ' ' && /BUTTON|A/.test(e.target.tagName)) return;     // these are pressed by the space bar anyway
    if (e.key === 'Enter' && /BUTTON|A/.test(e.target.tagName) && !e.target.matches('.tile')) return;     // Enter presses what has the focus, but checks the answer from a tile
    const button = document.querySelector(`[data-key="${CSS.escape(e.key)}"]`) ?? (e.key === ' ' && document.querySelector('[data-key=space]'));
    if (button && !button.disabled) { e.preventDefault(); button.click(); }
  });
}
export const load = () => { try { return JSON.parse(localStorage.getItem('learner') || '{}'); } catch { return {}; } };
export const save = prefs => { try { localStorage.setItem('learner', JSON.stringify(prefs)); } catch { } };
export const setLanguage = lang => { document.documentElement.dataset.lang = lang; };
export const canSay = lang => !!voiceFor(lang);
export function speak(text, lang) {
  const voice = voiceFor(lang);
  if (!voice) return;
  synth.cancel();
  const u = new SpeechSynthesisUtterance(text);
  u.voice = voice; u.lang = voice.lang; u.rate = .85;
  synth.speak(u);
}
export const hush = () => synth?.cancel();
export const scrollToTop = () => document.getElementById('main')?.scrollTo(0, 0);
export const showModal = dialog => dialog.showModal();
