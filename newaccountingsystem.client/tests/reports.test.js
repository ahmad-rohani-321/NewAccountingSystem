import test from 'node:test'
import assert from 'node:assert/strict'
import { reportTotals } from '../src/components/reports/totals.js'

const t = key => key

test('account totals keep currencies separate and exclude running balances', () => {
  const rows = [['A', 'USD', 0.1, 0, 10], ['B', 'AFN', 40, 2, 38], ['C', 'USD', 0.2, 4, 6]]
  assert.deepEqual(reportTotals({ title: 'accountMovements', columns: ['account', 'currency', 'credit', 'debit', 'balance'], rows }, t), [
    ['reportSubtotal · USD', '', 0.3, 4, ''], ['reportSubtotal · AFN', '', 40, 2, ''],
  ])
})

test('warehouse totals distinguish units and retain negative movements', () => {
  const rows = [['A', 'kg', 10, -4, 6], ['B', 'kg', 1, 0, 1], ['A', 'bag', 2, -1, 1]]
  assert.deepEqual(reportTotals({ title: 'WarehouseActivity', columns: ['warehouse', 'unit', 'reportOpening', 'entry5', 'reportClosing'],
    sumKeys: ['reportOpening', 'entry5', 'reportClosing'], rows }, t), [
    ['reportSubtotal · kg', '', 11, -4, 7], ['reportSubtotal · bag', '', 2, -1, 1],
  ])
})

test('trade totals distinguish sale and purchase without adding unit prices', () => {
  const rows = [['A', 'entry5', 'USD', 2, 8], ['B', 'entry6', 'USD', 4, 20]]
  assert.deepEqual(reportTotals({ title: 'ItemTradeHistory', columns: ['item', 'transactionType', 'currency', 'unitPrice', 'totalAmount'], rows }, t), [
    ['reportSubtotal · USD · entry5', '', '', '', 8], ['reportSubtotal · USD · entry6', '', '', '', 20],
  ])
})

test('explicit totals are preserved and unspecified reports do not invent totals', () => {
  const totals = [['Net', 50]]
  assert.deepEqual(reportTotals({ totals }, t), totals)
  assert.deepEqual(reportTotals({ title: 'activity', rows: [] }, t), [])
})
