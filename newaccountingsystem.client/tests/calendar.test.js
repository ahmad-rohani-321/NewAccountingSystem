import test from 'node:test'
import assert from 'node:assert/strict'
import { calendarDate, formatDate } from '../src/calendar.js'

test('Switching calendars preserves leap days and the Afghan new year', () => {
  for (const [iso, expected] of [
    ['2024-02-29', '10 Hut 1402'],
    ['2025-03-20', '30 Hut 1403'],
    ['2025-03-21', '1 Hamal 1404'],
    ['2026-03-21', '1 Hamal 1405'],
  ]) {
    const date = calendarDate(iso, 'persian')
    assert.equal(formatDate(date, 'en'), expected)
    assert.equal(calendarDate(date.toString(), 'gregory').toString(), iso)
  }
})

test('Afghan month names follow the selected language', () => {
  const date = calendarDate('2026-03-21', 'persian')
  assert.equal(formatDate(date, 'ps'), '۱ وری ۱۴۰۵')
  assert.equal(formatDate(date, 'fa'), '۱ حمل ۱۴۰۵')
  assert.equal(formatDate(calendarDate(date.toString(), 'gregory'), 'en'), '21 March 2026')
})
