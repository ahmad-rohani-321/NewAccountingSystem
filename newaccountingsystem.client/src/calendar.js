import { GregorianCalendar, PersianCalendar, parseDate, toCalendar } from '@internationalized/date'

const calendars = { gregory: new GregorianCalendar(), persian: new PersianCalendar() }
const months = {
  en: 'Hamal Sawr Jawza Saratan Asad Sunbula Mizan Aqrab Qaws Jadi Dalwa Hut',
  ps: 'وری غویی غبرګولی چنګاښ زمری وږی تله لړم لیندۍ مرغومی سلواغه کب',
  fa: 'حمل ثور جوزا سرطان اسد سنبله میزان عقرب قوس جدی دلو حوت',
}
export const locales = { en: 'en-GB', ps: 'ps-AF', fa: 'fa-AF' }
export const timeZone = 'Asia/Kabul'

// Keep date-only API values in Gregorian ISO format without a timezone conversion.
export function calendarDate(iso, system) {
  return toCalendar(parseDate(iso), calendars[system])
}

export function formatDate(date, language, includeDay = true) {
  const locale = locales[language]
  const number = new Intl.NumberFormat(locale, { useGrouping: false })
  const month = date.calendar.identifier === 'persian'
    ? months[language].split(' ')[date.month - 1]
    : new Intl.DateTimeFormat(locale, { calendar: 'gregory', month: 'long', timeZone })
      .format(date.toDate(timeZone))
  const heading = month + ' ' + number.format(date.year)
  return includeDay ? number.format(date.day) + ' ' + heading : heading
}
