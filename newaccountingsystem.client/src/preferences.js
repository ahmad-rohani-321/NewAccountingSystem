import { ref, watch } from 'vue'
import { applyNumberSettings } from './numberFormat'

export const languages = [
  { label: 'English', value: 'en' },
  { label: 'پښتو', value: 'ps' },
  { label: 'دری', value: 'fa' },
]

function preference(key, options, fallback) {
  const saved = localStorage.getItem(key)
  const value = ref(options.includes(saved) ? saved : fallback)
  watch(value, next => localStorage.setItem(key, next))
  return value
}

const preferred = navigator.language.split('-')[0]
export const language = preference('accounting.language', languages.map(item => item.value),
  ['ps', 'fa'].includes(preferred) ? preferred : 'en')
export const calendar = preference('accounting.calendar', ['gregory', 'persian'],
  language.value === 'en' ? 'gregory' : 'persian')

export const languageCodes = { En: 'en', Ps: 'ps', Dr: 'fa' }

export function applySettings(settings) {
  applyNumberSettings(settings)
  language.value = languageCodes[settings.systemLanguage]
  calendar.value = settings.systemDate === 'HJ' ? 'persian' : 'gregory'
}
