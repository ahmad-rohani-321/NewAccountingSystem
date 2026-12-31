import { language, calendar } from '../../preferences'
import { localized, t } from '../../locale'
import { digits, money, quantity, numberKind } from '../../numberFormat'
import { reportDate } from '../../reportFormat'
import { timeZone, locales } from '../../calendar'
import { reportTotals } from './totals'
import { dashboard, balanceSheet } from './analytical'

function tableModel(table, report) {
  const context = table.title === 'journalActivity' ? undefined : report
  const heading = key => localized(key, language.value, context)
  const convert = row => table.columns.map((key, i) => {
    const value = row[i]
    if (value == null) return '—'
    if (key === 'date') return reportDate(value)
    if (key === 'action') {
      if (value === 'سیسټم ته ننوتل') return t('signIn')
      if (/^(warehouses|categories|units)\./.test(value)) return value.split('.').map(t).join(' · ')
      return t(value)
    }
    if (key === 'details' && value === 'یوزر سیسټم ته داخل سو.') return t('loginRecorded')
    if (key === 'number') return digits(value)
    if (key === 'transactionType' || key === 'purchaseStatus') return t(value)
    return value
  })
  return {
    title: table.label || heading(table.title), keys: table.columns, kinds: table.columns.map(key => numberKind(key, table.title)), headers: table.columns.map(heading),
    rows: table.rows.map(convert), totals: reportTotals(table, t), collapsible: table.collapsible,
  }
}

function operations(data) {
  const first = data.tables[0]
  const metrics = []
  if (first.title === 'stockSummary' || first.title === 'accountSummary') {
    for (const row of first.rows) first.columns.forEach((key, i) => {
      if (typeof row[i] === 'number') metrics.push({ kind: numberKind(key, first.title), label: t(key) + ' · ' + row[first.title === 'stockSummary' ? 2 : 0], value: row[i] })
    })
  } else {
    for (const row of reportTotals(first, t)) first.columns.forEach((key, i) => {
      if (typeof row[i] === 'number' && (first.title !== 'WarehouseActivity' || ['reportOpening', 'reportClosing'].includes(key)))
        metrics.push({ kind: numberKind(key, first.title), label: [t(key), ...row[0].split(' · ').slice(1)].join(' · '), value: row[i] })
    })
  }
  return { tables: data.tables, metrics: metrics.length ? metrics : [{ kind: 'count', label: t('records'), value: first.rows.length }] }
}

export function formatCell(value, kind) {
  if (typeof value !== 'number') return String(value ?? '')
  if (kind === 'count') return digits(value)
  return kind === 'inventory' ? quantity(value) : money(value)
}
export function makeDocument(report, data, panel, applied) {
  const content = report === 'BalanceSheet' ? balanceSheet(data) : report.endsWith('Dashboard')
    ? dashboard(report, data, applied.currencyId) : operations(data)
  const company = panel.companyInfo || {}
  const date = new Intl.DateTimeFormat('sv-SE', { timeZone }).format(applied.time)
  const time = new Intl.DateTimeFormat(locales[language.value], { timeZone, hour: '2-digit', minute: '2-digit' }).format(applied.time)
  const period = data.startDate && data.endDate ? [data.startDate, data.endDate] : data.closing ? [data.from || data.opening?.date, data.closing.date] : []
  const filters = [...applied.filters]
  if (period.length) filters.unshift(t('reportPeriod') + ' · ' + period.filter(Boolean).map(reportDate).join(' — '))
  return {
    title: t(report), reference: applied.reference, filters, company: panel.company,
    contacts: [company.address, company.firstPhone, company.secondPhone, company.email].filter(Boolean),
    logo: panel.hasLogo ? '/api/panel/logo' : '', user: panel.profile?.name?.trim() || panel.profile?.userName || panel.actor,
    generated: reportDate(date) + ' · ' + digits(time), language: language.value, calendar: calendar.value, rtl: language.value !== 'en',
    variant: content.charts ? 'analytical' : ['StockCard', 'WarehouseActivity'].includes(report) ? 'inventory' : 'standard',
    signatures: ['preparedBy', 'checkedBy', 'authorizedBy'].map(t),
    ...content, tables: content.tables.map(table => tableModel(table, report)),
  }
}
