import i18n from 'i18next';
import { initReactI18next, useTranslation } from 'react-i18next';
import en from './en.json';
import tr from './tr.json';

// English source texts are the keys. en.json only names values the server stores as codes. A missing Turkish text falls back to readable English, and tests/i18n.mjs reports it.
export type Language = 'en' | 'tr';
const saved = localStorage.getItem('rm_lang');
const initial: Language = saved === 'tr' || saved === 'en' ? saved : navigator.language.toLowerCase().startsWith('tr') ? 'tr' : 'en';

void i18n.use(initReactI18next).init({
  resources: { en: { translation: en }, tr: { translation: tr } },
  lng: initial, fallbackLng: 'en', keySeparator: false, nsSeparator: false,
  returnEmptyString: false, interpolation: { escapeValue: false }
});
document.documentElement.lang = initial;

export function setLanguage(language: Language) {
  localStorage.setItem('rm_lang', language);
  document.documentElement.lang = language;
  void i18n.changeLanguage(language);
}

/** Marks a text for extraction where no translation function is available, such as column definitions. */
export const k = (text: string) => text;

const locale = () => (i18n.language === 'tr' ? 'tr-TR' : 'en-GB');
export const format = {
  number: (value: unknown, digits = 0) => value == null ? '–' : Number(value).toLocaleString(locale(), { maximumFractionDigits: digits }),
  money: (value: unknown, currency?: string | null, digits = 2) =>
    value == null ? '–' : `${Number(value).toLocaleString(locale(), { minimumFractionDigits: 2, maximumFractionDigits: digits })}${currency ? ' ' + currency : ''}`,
  time: (value: unknown) => value ? new Date(String(value)).toLocaleString(locale(), { dateStyle: 'short', timeStyle: 'short' }) : '–',
  // Dates without a time are stored as midnight UTC. Local time zones must not move them to another day.
  day: (value: unknown) => value ? new Date(String(value)).toLocaleDateString(locale(), { timeZone: 'UTC' }) : '–',
  bytes: (value: unknown) => {
    let size = Number(value ?? 0), unit = 0;
    while (size >= 1024 && unit < 4) { size /= 1024; unit++; }
    return `${size.toLocaleString(locale(), { maximumFractionDigits: unit ? 1 : 0 })} ${['B', 'KB', 'MB', 'GB', 'TB'][unit]}`;
  }
};

export function useT() {
  const { t } = useTranslation();
  return t as unknown as (text: string, values?: Record<string, unknown>) => string;
}
export default i18n;
