import { sum } from '../../purchaseAmounts.js'

const totalsByTable = {
  WarehouseActivity: ['unit'], stockSummary: ['unit'], cashMovements: ['currency'],
  currencyMovements: ['currency'], accountMovements: ['currency'], balanceComparison: ['currency'],
  openDocuments: ['currency'], currentOutstanding: ['currency'], ItemTradeHistory: ['currency', 'transactionType'],
  journalActivity: ['currency'],
}
const additive = ['credit', 'debit', 'net', 'totalAmount', 'paid', 'remainingAmount', 'profit', 'docCount', 'reportCount', 'balance']

// Aggregate only additive fields. Running balances and prices must never be summed.
export function reportTotals({ title, columns, rows, totals, groupBy, sumKeys }, t) {
  if (totals) return totals
  const dimensions = groupBy || totalsByTable[title]
  if (!dimensions) return []
  const keys = sumKeys || (dimensions.includes('unit') ? columns.slice(3)
    : additive.filter(k => k !== 'balance' || title === 'balanceComparison'))
  const groups = new Map()
  for (const row of rows) {
    const values = dimensions.map(k => row[columns.indexOf(k)])
    const id = JSON.stringify(values)
    if (!groups.has(id)) groups.set(id, { values, rows: [] })
    groups.get(id).rows.push(row)
  }
  return Array.from(groups.values(), group => columns.map((key, i) => {
    if (!i) return [t(groups.size > 1 ? 'reportSubtotal' : 'reportTotal'),
      ...group.values.map(x => /^entry\d+$/.test(x) ? t(x) : x)].join(' · ')
    if (!keys.includes(key)) return ''
    const numbers = group.rows.map(row => row[i]).filter(v => typeof v === 'number')
    return numbers.length ? Number(sum(numbers)) : ''
  }))
}
