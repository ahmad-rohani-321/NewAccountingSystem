import test from 'node:test'
import assert from 'node:assert/strict'
import { applyNumberSettings, digits, displayValue, money, quantity, useNumericField } from '../src/numberFormat.js'

test('numeric inputs format on blur without overwriting precise prices', () => {
  applyNumberSettings({ numberOfDecimalsAccounting: 2, numberOfDecimalsInventory: 3 })
  const field = useNumericField()
  const row = { price: '1234.56789', quantity: '1.5', number: '0007' }
  assert.equal(field(row, 'price').modelValue, '1,234.57')
  field(row, 'price').onFocus()
  assert.equal(field(row, 'price').modelValue, '1234.56789')
  field(row, 'price').onBlur()
  assert.equal(row.price, '1234.56789')
  assert.equal(field(row, 'quantity', 'inventory').modelValue, '1.500')
  assert.equal(field(row, 'number', 'number').modelValue, '0007')
})

test('input converts pasted Eastern digits and sends raw values to calculations', () => {
  applyNumberSettings({ useArabicNumbers: true })
  const field = useNumericField()
  const row = { price: '' }
  const update = (line, key, value) => { line[key] = value }
  const input = () => field(row, 'price', 'accounting', update)
  input().onFocus()
  input()['onUpdate:modelValue']('۱٬۲۳۴٫۵۶۷')
  assert.equal(row.price, '1234.567')
  assert.equal(input().modelValue, '۱۲۳۴٫۵۶۷')
  input().onBlur()
  assert.equal(input().modelValue, '۱٬۲۳۴٫۵۷')
  input()['onUpdate:modelValue']('')
  assert.equal(row.price, '')
})

test('legacy settings use two decimals and Latin digits', () => {
  applyNumberSettings({})
  assert.equal(money(12), '12.00')
  assert.equal(quantity('12.526'), '12.53')
  assert.equal(digits('۱۲۳٤٥٦'), '123456')
})

test('accounting, stock and counts use separate display precision', () => {
  applyNumberSettings({ numberOfDecimalsAccounting: 0, numberOfDecimalsInventory: 4 })
  assert.equal(displayValue('unitPrice', '12.50'), '13')
  assert.equal(displayValue('quantity', '12.50'), '12.5000')
  assert.equal(displayValue('reportOpening', '12.5', 'WarehouseActivity'), '12.5000')
  assert.equal(displayValue('reportOpening', '12.5', 'BalanceSheet'), '13')
  assert.equal(displayValue('lineCount', 3), '3')
  assert.equal(displayValue('code', 'ACC003'), 'ACC003')
  assert.equal(money('123456789012345678.55'), '123,456,789,012,345,679')
})

test('digit choice is independent of language and preserves identifiers', () => {
  applyNumberSettings({ numberOfDecimalsAccounting: 3, numberOfDecimalsInventory: 0, useArabicNumbers: true })
  assert.equal(money('12.52'), '۱۲٫۵۲۰')
  assert.equal(quantity('12.52'), '۱۳')
  assert.equal(displayValue('number', '0017'), '۰۰۱۷')
  assert.equal(displayValue('sku', 'A123'), 'A123')
  assert.equal(displayValue('date', '1405-10-10'), '۱۴۰۵-۱۰-۱۰')
})
