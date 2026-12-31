import { calendar, language } from './preferences'
import { calendarDate, dateText } from './calendar'

import { digits } from './numberFormat'
export { money as reportNumber } from './numberFormat'

export function reportDate(value) {
  return value ? digits(dateText(calendarDate(value.slice(0, 10), calendar.value))) : '—'
}
