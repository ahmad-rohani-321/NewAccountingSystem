import { calendar, language } from './preferences'
import { locales, calendarDate, dateText } from './calendar'

const formats = new Map()
export function reportNumber(value) {
  if (value == null) return '—'
  const locale = locales[language.value]
  if (!formats.has(locale)) formats.set(locale, new Intl.NumberFormat(locale, { maximumFractionDigits: 3 }))
  return formats.get(locale).format(value)
}
export function reportDate(value) {
  return value ? dateText(calendarDate(value.slice(0, 10), calendar.value)) : '—'
}
