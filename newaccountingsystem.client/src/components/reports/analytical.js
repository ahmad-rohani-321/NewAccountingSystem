import { computed } from 'vue'
import { localized, t } from '../../locale'
import { language } from '../../preferences'
import { reportDate, reportNumber } from '../../reportFormat'
import { sum, remaining } from '../../purchaseAmounts'

export function dashboard(report, data, currencyId) {
  const sales = report === 'SalesDashboard'
  const heading = key => localized(key, language.value, report)
  const accounts = computed(() => {
    const groups = new Map()
    const series = new Map()
    for (const row of data.rows || []) {
      if (currencyId && row.currencyId !== currencyId) continue
      const key = 'currency' + row.currencyId
      series.set(key, { key, label: row.currencyName })
      if (!groups.has(row.accountId)) groups.set(row.accountId, {
        id: row.accountId, label: row.accountName + ' (' + row.code + ')', name: row.accountName,
        code: row.code, type: row.accountTypeID, balances: [],
      })
      const group = groups.get(row.accountId)
      group.balances.push(row)
      group[key] = row.balance
    }
    return { rows: [...groups.values()], categories: [...series.values()] }
  })
  const metrics = [
    ['completedCount', 'i-lucide-check-check'], ['holdCount', 'i-lucide-pause'],
    ['refundedCount', 'i-lucide-undo-2'], ['stockAffectedCount', 'i-lucide-warehouse'],
  ]
  const count = sales ? 'salesCount' : 'purchasesCount'
  const trend = computed(() => data.chart.map(row => ({ label: reportDate(row.date), count: row[count] })))
  if (report === 'AccountBalancesDashboard') {
    const { rows, categories } = accounts.value
    const balances = data.rows.filter(r => !currencyId || r.currencyId === currencyId)
    return {
      metrics: [{ kind: 'count', label: t('accounts'), value: rows.length }],
      charts: [{ title: t('balanceComparison'), rows, categories }],
      tables: [{ title: 'balanceComparison', columns: ['account', 'accountType', 'currency', 'balance'],
        rows: balances.map(r => [r.code + ' · ' + r.accountName, t('type' + r.accountTypeID), r.currencyName, r.balance]) }],
    }
  }
  const tables = computed(() => {
    const d = data
    const person = sales ? 'customerName' : 'supplierName'
    const staff = sales ? 'sellerName' : 'purchaserName'
    const people = sales ? 'topCustomers' : 'topSuppliers'
    const users = sales ? 'topSellers' : 'topPurchasers'
    const recent = sales ? 'recentSales' : 'recentPurchases'
    return [
      { title: 'currencySummary', columns: ['currency', 'reportCount', 'totalAmount', sales ? 'receivedAmount' : 'paid',
        'remainingAmount', ...sales ? ['profit'] : []],
        rows: d.currencySummary.map(x => [x.currencyName, x[count], x.totalAmount, sales ? x.receivedAmount : x.paidAmount,
          x.remainingAmount, x.profit]) },
      { title: 'topItems', columns: ['item', 'quantity', 'reportCount'],
        rows: d.topItems.map(x => [x.itemName, x.quantity, x[count]]) },
      { title: people, columns: [sales ? 'customer' : 'supplier', 'reportCount'], rows: d[people].map(x => [x[person], x[count]]) },
      { title: users, columns: [sales ? 'reportSeller' : 'reportBuyer', 'reportCount'], rows: d[users].map(x => [x[staff], x[count]]) },
      { title: 'journalActivity', columns: ['transactionType', 'currency', 'reportCount', 'debit', 'credit'],
        rows: d.journalActivity.map(x => ['entry' + x.transactionTypeID, x.currencyName, x.entryCount, x.debit, x.credit]) },
      { title: recent, columns: ['number', 'date', sales ? 'customer' : 'supplier', 'currency', 'totalAmount',
        ...sales ? ['profit'] : ['paid', 'remainingAmount'], 'purchaseStatus'],
        rows: d[recent].map(x => [x.saleNo ?? x.purchaseNo, x.creationDate, x[person], x.currencyName, x.totalAmount,
          ...sales ? [x.profit] : [x.receivedAmount, x.remainingAmount],
          x.isRefunded ? 'refunded' : x.isHolded ? 'held' : 'completedCount']) },
    ]
  })
  return {
    metrics: [
      ...metrics.map(([key, icon]) => ({ kind: 'count', label: heading(key), icon, value: data[key] })),
      ...data.currencySummary.map(x => ({ label: t(sales ? 'profit' : 'totalAmount') + ' · ' + x.currencyName,
        value: sales ? x.profit : x.totalAmount })),
    ],
    charts: [{ kind: 'count', title: t(sales ? 'salesTrend' : 'purchaseTrend'), rows: trend.value,
      categories: [{ key: 'count', label: heading(sales ? 'sales' : 'purchases') }] }],
    tables: tables.value,
  }
}

export function balanceSheet(data) {
  const sections = ['assets', 'liabilities', 'equity']
  const snapshots = computed(() => data.opening ? ['opening', 'closing'] : ['closing'])
  const title = key => t(key === 'opening' ? 'reportOpening' : 'reportClosing')
  const difference = (end, start) => Number(remaining(end, start))
  const grouped = computed(() => sections.map(section => {
    const groups = new Map()
    for (const key of ['closing', 'opening']) {
      for (const row of data[key]?.rows || []) {
        if (row.section !== section) continue
        if (!groups.has(row.group)) groups.set(row.group, new Map())
        const accounts = groups.get(row.group)
        const id = JSON.stringify([row.name, row.code])
        if (!accounts.has(id)) accounts.set(id, { label: [row.code, row.name].filter(Boolean).join(' · '), opening: 0, closing: 0 })
        const account = accounts.get(id)
        account[key] = Number(sum([account[key], row.amount]))
      }
    }
    return { section, groups: Array.from(groups, ([name, accounts]) => {
      const values = [...accounts.values()]
      const total = key => Number(sum(values.map(row => row[key])))
      const opening = total('opening')
      const closing = total('closing')
      const comparison = (label, start, end) => data.opening
        ? [label, start, end, difference(end, start)] : [label, end]
      return { name, id: JSON.stringify([section, name]), label: t(section) + ' · ' + name, opening, closing,
        rows: [...values.map(row => comparison(row.label, row.opening, row.closing)), comparison(t('totalAmount'), opening, closing)] }
    }) }
  }))
  const columns = computed(() => data.opening ? ['account', 'reportOpening', 'reportClosing', 'reportChange'] : ['account', 'reportClosing'])
  const groups = grouped.value.flatMap(s => s.groups)
  return {
    metrics: [...sections, 'liabilitiesAndEquity'].map(key => ({ label: t(key), value: data.closing[key],
      detail: data.opening ? title('opening') + ' ' + reportNumber(data.opening[key]) + ' · ' + t('reportChange') +
        ' ' + reportNumber(difference(data.closing[key], data.opening[key])) : '' })),
    notes: snapshots.value.flatMap(key => [
      [title(key), reportDate(data[key].date), ...sections.map(s => t(s) + ' ' + reportNumber(data[key][s])),
        t('difference') + ' ' + reportNumber(data[key].difference)].join(' · '),
      ...data[key].warnings,
    ]),
    charts: [{ title: t('sectionComparison'), rows: groups, categories: snapshots.value.map(key => ({ key, label: title(key) })) }],
    tables: groups.map(group => ({ label: group.label, columns: columns.value, rows: group.rows.slice(0, -1),
      totals: group.rows.slice(-1), collapsible: true })),
  }
}
